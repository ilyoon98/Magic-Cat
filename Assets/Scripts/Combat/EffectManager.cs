using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// ToonFX 이펙트를 위치에 스폰하는 매니저
/// </summary>
public partial class EffectManager : MonoBehaviour, IEnemyPresentationEffects
{
    private enum FallbackFxStyle
    {
        Attack, Critical, Explosion, Heal,
        Fire, Water, Earth, Wood, PlayerHit, PlayerDefeat, Blood, Trap, SkillQ, SkillE,
        BossCharge, BossImminent, BossCancel, BossWave, BossStagger,
        DoppelgangerTransform, ArcaneImpact, EchoImpact
    }

    public static EffectManager Instance { get; private set; }

    private CombatFxPalette palette;
    private Shader particleShader;
    private Material softParticle;
    private Material healParticle;
    private readonly Dictionary<Material, Material> compatibleMaterials = new();
    private Transform prefabCache;

    private Coroutine cameraShakeRoutine;
    private Camera shakeCamera;
    private Vector3 cameraRestPosition;
    private Coroutine hitStopRoutine;
    private float hitStopRestoreScale = 1f;
    private static Sprite impactRingSprite;
    private static Sprite attackStreakSprite;
    private static Sprite trapTileFlashSprite;
    private readonly Queue<GameObject> impactAccentPool = new Queue<GameObject>();
    private readonly Queue<GameObject> attackStreakPool = new Queue<GameObject>();
    private readonly Queue<GameObject> fallbackParticlePool = new Queue<GameObject>();
    private readonly Dictionary<GameObject, Queue<GameObject>> prefabPools =
        new Dictionary<GameObject, Queue<GameObject>>();
    private const int MaxSpritePoolSize = 72;
    private const int MaxParticlePoolSize = 24;
    private const int MaxPrefabPoolSize = 6;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        palette = Resources.Load<CombatFxPalette>("Effects/CombatFxPalette");
        particleShader = Resources.Load<Shader>("Rendering/CombatParticle");
        var cache = new GameObject("Cached Prefabs");
        prefabCache = cache.transform;
        prefabCache.SetParent(transform, false);
        cache.SetActive(false);
        if (palette != null && particleShader != null && particleShader.isSupported)
            StartCoroutine(WarmPrefabPool());
    }

    private void OnDisable()
    {
        RestoreCameraAndTime();
    }

    private void RestoreCameraAndTime()
    {
        nextImpactAt = 0f;
        pendingSound = null;
        // 씬 전환 중 흔들림 코루틴이 끊겨도 카메라가 오프셋 위치에 남지 않게 한다.
        if (cameraShakeRoutine != null && shakeCamera != null)
            shakeCamera.transform.position = cameraRestPosition;
        cameraShakeRoutine = null;
        shakeCamera = null;
        if (hitStopRoutine != null && Time.timeScale > 0f && Time.timeScale < 0.2f)
            Time.timeScale = hitStopRestoreScale;
        hitStopRoutine = null;
    }

    internal void ClearBattleEffects()
    {
        StopAllCoroutines();
        RestoreCameraAndTime();
        GameUI.Instance?.ClearImpactFlash();
        foreach (Transform effect in transform)
        {
            if (effect == prefabCache) continue;
            effect.gameObject.SetActive(false);
            Destroy(effect.gameObject);
        }
        fallbackParticlePool.Clear();
        impactAccentPool.Clear();
        attackStreakPool.Clear();
    }

    private void OnDestroy()
    {
        foreach (Material material in compatibleMaterials.Values) Destroy(material);
        if (softParticle != null) Destroy(softParticle.mainTexture);
        if (healParticle != null) Destroy(healParticle.mainTexture);
        Destroy(softParticle);
        Destroy(healParticle);
    }

    public void PlayAttack(Vector3 pos)     => Spawn(palette?.hit, pos, FallbackFxStyle.Attack, 1.35f, 1.6f);
    public void PlayCritical(Vector3 pos)   => Spawn(palette?.critical, pos, FallbackFxStyle.Critical, 1.70f, 1.45f);
    public void PlayExplosion(Vector3 pos)  => Spawn(palette?.explosion, pos, FallbackFxStyle.Explosion);
    public void PlayHeal(Vector3 pos)
    {
        PlayPrefab(palette?.heal, pos, 1.38f, 1.3f);
        SpawnFallback(pos, FallbackFxStyle.Heal);
    }

    // Heart pickups keep the normal heal feedback. The wings only appear on collection.
    internal void PlayHeartPickup(Vector3 position)
    {
        var frames = UnitSpriteCache.LoadBoardFrames("Effects/HeartPickup", 16, 56);
        if (frames != null) StartCoroutine(AnimateHeartPickup(position, frames));
    }

    private IEnumerator AnimateHeartPickup(Vector3 position, Sprite[] frames)
    {
        var wings = AcquireMark(frames[0], 8);
        bool reduced = CombatPresentationSettings.Density == 0;
        wings.transform.SetPositionAndRotation(position, Quaternion.identity);
        wings.transform.localScale = Vector3.one * (reduced ? .85f : 1f);
        wings.color = new Color(1f, 1f, 1f, reduced ? .65f : 1f);
        float elapsed = 0f;
        while (elapsed * 24f < frames.Length)
        {
            wings.sprite = frames[(int)(elapsed * 24f)];
            yield return null;
            if (Time.timeScale > 0f) elapsed += Time.unscaledDeltaTime;
        }
        ReleasePooledObject(wings.gameObject, attackStreakPool, MaxSpritePoolSize);
    }

    public void PlayFireHit(Vector3 pos)    => Spawn(palette?.fire, pos, FallbackFxStyle.Fire);
    public void PlayWaterHit(Vector3 pos)   => Spawn(palette?.water, pos, FallbackFxStyle.Water, 1.18f);
    public void PlayEarthHit(Vector3 pos)   => Spawn(palette?.earth, pos, FallbackFxStyle.Earth);
    public void PlayWoodHit(Vector3 pos)    => Spawn(palette?.wood, pos, FallbackFxStyle.Wood);
    internal void PlayPlayerImpact(CombatHitSource source, Vector3 position, int damage, bool lethal)
    {
        string key = source.Key;
        Color color = GetImpactColor(key);
        bool heavy = lethal || damage > 1 || (source.Attacker != null && source.Attacker.IsBoss);
        (FallbackFxStyle style, GameObject prefab, float size, bool slash) = key switch
        {
            "Goblin" => (FallbackFxStyle.PlayerHit, palette?.hit, 0.90f, true),
            "Orc" or "Centaur" => (FallbackFxStyle.PlayerHit, palette?.critical, 1.21f, true),
            "BriarHound" => (FallbackFxStyle.Wood, palette?.wood, 0.81f, true),
            "Slime" => (FallbackFxStyle.Water, palette?.water, 0.76f, false),
            "Eyeball" or "ChronoOwl" => (FallbackFxStyle.SkillQ, palette?.arcane, 0.73f, false),
            "ShadowHand" or "EclipseMarten" or "Doppelganger" => (FallbackFxStyle.SkillE, palette?.ritual, 0.78f, true),
            "Golem" or "WallLaunch" => (FallbackFxStyle.Earth, palette?.earth, 1.04f, false),
            "Burn" => (FallbackFxStyle.Fire, palette?.fire, 0.66f, false),
            "StarMoth" => (FallbackFxStyle.EchoImpact, palette?.heal, 0.88f, false),
            _ => (FallbackFxStyle.PlayerHit, palette?.hit, 0.91f, true)
        };

        if (key == "Trap")
            PlayTrap(source.Origin ?? position);
        else if (key != "Archmage")
        {
            bool flipX = source.Origin.HasValue && source.Origin.Value.x > position.x;
            if (!TryPlayEnemyPixelHit(source.Attacker?.ImpactFramesPath, position, heavy, flipX))
            {
                if (!PlayPrefab(prefab, position, size, 1.52f)) SpawnFallback(position, style);
                if (slash) StartCoroutine(AnimateImpactAccent(position, color, heavy ? 1.32f : 0.92f, true));
            }
        }
        Vector2 direction = source.Origin.HasValue ? (Vector2)(position - source.Origin.Value) : Vector2.down;
        StartCameraShake(heavy ? 0.20f : 0.125f, heavy ? 0.11f : 0.056f, direction);
        if (key != "Trap")
        {
            color.a = heavy ? 0.16f : 0.09f;
            ShowImpactFlash(color, heavy ? 0.23f : 0.15f);
        }
        if (key != "Archmage") StartHitStop(heavy ? 0.038f : 0.021f, 0.08f);
        AudioManager.Instance?.PlaySFX(string.IsNullOrEmpty(key) ? "SFX_Hit" : $"SFX_Impact_{key}");
    }

    internal static Color GetImpactColor(string key) => key switch
    {
        "Goblin" => new Color(1f, 0.61f, 0.26f),
        "Orc" => new Color(0.98f, 0.34f, 0.19f),
        "Centaur" => new Color(1f, 0.74f, 0.25f),
        "BriarHound" => new Color(0.67f, 0.88f, 0.37f),
        "Slime" => new Color(0.72f, 0.44f, 0.95f),
        "Eyeball" => new Color(0.95f, 0.45f, 0.58f),
        "ShadowHand" => new Color(0.75f, 0.44f, 0.98f),
        "Golem" or "WallLaunch" => new Color(0.86f, 0.63f, 0.43f),
        "EclipseMarten" => new Color(0.61f, 0.48f, 0.96f),
        "StarMoth" => new Color(0.47f, 0.94f, 0.96f),
        "Doppelganger" => new Color(0.69f, 0.60f, 1f),
        "ChronoOwl" => new Color(0.62f, 0.77f, 0.98f),
        "Archmage" => new Color(0.85f, 0.60f, 1f),
        "Burn" => new Color(1f, 0.54f, 0.30f),
        _ => new Color(1f, 0.40f, 0.44f)
    };
    public void PlayPlayerDefeat(Vector3 pos) => Spawn(null, pos, FallbackFxStyle.PlayerDefeat);
    public void PlayPlayerTransformation(Vector3 pos)
    {
        // Same unscaled clock as the player-to-doll swap, including hit stop.
        PlayBoardClip("Effects/ArchmageThreads", pos, 1.12f, order: 12, unscaled: true);
    }
    public void PlayBlood(Vector3 pos)      => Spawn(palette?.hit, pos, FallbackFxStyle.Blood, 1.52f, 1.85f);

    private EnemyImpact? pendingSound;
    private EnemyImpact.Tier lastStrength;
    private float nextImpactAt;
    private static Sprite sparkSprite;
    private static Sprite sigilSprite;
    private int elementShiftVersion;

    // 각 적에게는 즉시 반응을 보여 주고, 같은 순간의 카메라·소리는 가장 강한 한 번만 남긴다.
    internal void PlayEnemyHit(Vector3 position, EnemyImpact hit, ElementalPlayerUnit.Element? floor = null)
    {
        Color tint = hit.Tint;
        if (floor.HasValue)
        {
            // 피해 시점에는 바닥의 시전 효과를 반복하지 않고 전경의 불티/물보라만 짧게 재생한다.
            var element = (FloorObject.ElementType)floor.Value;
            StartCoroutine(AnimateFloorPixels(element, position, hit.Heavy ? .93f : .78f, impactOnly: true));
        }
        else PlayHitAccent(position, hit);

        if (Time.unscaledTime < nextImpactAt && hit.Strength <= lastStrength) return;
        nextImpactAt = Time.unscaledTime + Mathf.Max(.075f, hit.Stop);
        lastStrength = hit.Strength;
        pendingSound = hit;
        StartHitStop(hit.Stop, .035f);
        var cam = Camera.main;
        if (cam != null)
            StartCameraShake(hit.Heavy ? .19f : .10f, hit.Shake * 2f * cam.orthographicSize, hit.Direction);
        if (hit.Heavy)
        {
            tint.a = hit.Lethal ? .11f : .065f;
            ShowImpactFlash(tint, .16f);
        }
    }

    private void PlayHitAccent(Vector3 position, EnemyImpact hit)
    {
        Color tint = hit.Tint;
        Color light = Color.Lerp(tint, Color.white, .72f);
        float size = hit.Lethal ? 1.55f : hit.Heavy ? 1.28f : .92f;
        Vector3 center = position + Vector3.up * .05f;
        Vector3 slash = new Vector3(hit.Direction.x < 0f ? -.58f : .58f, .43f) * size;
        StartCoroutine(AnimateAttackStreak(center - slash, center + slash, tint, hit.Heavy,
            hit.Heavy ? .21f : .14f, hit.Heavy ? 1.2f : .72f));
        StartCoroutine(AnimateAttackStreak(center - slash, center + slash, light, false, .13f, .32f));
        if (hit.Heavy)
        {
            slash.y *= -1f;
            StartCoroutine(AnimateAttackStreak(center - slash, center + slash, light, true, .18f, .76f));
            StartCoroutine(AnimateImpactAccent(center, tint, size, false));
            if (hit.Lethal) StartCoroutine(AnimateFinish(center, light));
        }
        StartCoroutine(AnimateSparks(center, tint, size, hit.Heavy ? 12 : 6, hit.Lethal));
    }

    private void LateUpdate()
    {
        if (!pendingSound.HasValue) return;
        AudioManager.Instance?.PlaySFX(pendingSound.Value.Cue);
        pendingSound = null;
    }

    internal void PlayProjectileFade(Vector3 position, Color color) =>
        StartCoroutine(AnimateImpactAccent(position, color, .62f, false));

    private IEnumerator AnimateFinish(Vector3 pos, Color color)
    {
        yield return new WaitForSecondsRealtime(.095f);
        StartCoroutine(AnimateImpactAccent(pos, color, 1.22f, false));
    }

    private SpriteRenderer AcquireMark(Sprite sprite, int order)
    {
        GameObject go = attackStreakPool.Count > 0 ? attackStreakPool.Dequeue() : CreateAttackStreakObject();
        go.SetActive(true);
        var renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        return renderer;
    }

    private static Sprite GetSparkSprite()
    {
        if (sparkSprite == null)
        {
            sparkSprite = MakeMagicSprite("MagicSpark", 16, false);
        }
        return sparkSprite;
    }

    private static Sprite MakeMagicSprite(string name, int size, bool ring)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = Mathf.Abs((x + .5f) * 2f / size - 1f);
            float v = Mathf.Abs((y + .5f) * 2f / size - 1f);
            float r = Mathf.Sqrt(u * u + v * v);
            bool lit = ring ? Mathf.Abs(r - .92f) < .031f || (Mathf.Abs(r - .79f) < .018f && Mathf.Abs(u - v) < .26f)
                : u + v + 3f * u * v <= 1.17f;
            if (lit) pixels[y * size + x] = Color.white;
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size, 0, SpriteMeshType.FullRect);
    }

    private IEnumerator AnimateSparks(Vector3 center, Color tint, float size, int count, bool finishing)
    {
        count = Mathf.RoundToInt(count * CombatPresentationSettings.ParticleScale);
        var sparks = new SpriteRenderer[count];
        var rays = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            var mark = sparks[i] = AcquireMark(GetSparkSprite(), 9);
            float angle = (i + .18f + .27f * Mathf.Sin(5f * i)) * 360f / count;
            mark.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            rays[i] = mark.transform.right * (size * (.42f + .08f * ((i * 3) % 5)));
            mark.color = i % 3 == 0 ? Color.Lerp(tint, Color.white, .75f) : tint;
        }

        float life = finishing ? .44f : .23f;
        for (float age = 0f; age < life; age += Time.unscaledDeltaTime)
        {
            float t = age / life;
            float ease = 1f - (1f - t) * (1f - t);
            for (int i = 0; i < count; i++)
            {
                Transform mark = sparks[i].transform;
                mark.position = center + rays[i] * (.24f + .76f * ease)
                    + Vector3.up * (finishing ? .45f * t : -.11f * t * t);
                float width = size * (i % 3 == 0 ? .108f : .077f) * (1f - t * t);
                mark.localScale = new Vector3(width * (i % 3 == 0 ? 1f : 3.8f - 2.7f * ease), width, 1f);
            }
            yield return null;
        }
        foreach (var spark in sparks) ReleasePooledObject(spark.gameObject, attackStreakPool, MaxSpritePoolSize);
    }

    internal bool TryPlayEnemyPixelHit(string path, Vector3 position, bool heavy, bool flipX = false)
    {
        Sprite[] frames = UnitSpriteCache.LoadBoardFrames(path, 3);
        if (frames == null) return false;
        StartCoroutine(AnimateEnemyPixelHit(position, heavy, flipX, frames));
        return true;
    }

    private IEnumerator AnimateEnemyPixelHit(Vector3 position, bool heavy, bool flipX, Sprite[] frames)
    {
        var effect = new GameObject("EnemyPixelHit").AddComponent<SpriteRenderer>();
        effect.transform.SetParent(transform, false);
        effect.transform.position = position + Vector3.up * 0.08f;
        effect.transform.localScale = Vector3.one * (heavy ? 1.02f : 0.76f);
        effect.sortingOrder = 13;
        effect.flipX = flipX;
        effect.color = new Color(1f, 1f, 1f, CombatPresentationSettings.FlashEnabled ? 1f : 0.67f);

        for (int i = 0; i < frames.Length; i++)
        {
            effect.sprite = frames[i];
            yield return new WaitForSecondsRealtime(i == 0 ? 0.045f : 0.055f);
        }
        Destroy(effect.gameObject);
    }

    public void PlayTrap(Vector3 pos)
    {
        var board = BoardManager.Instance;
        var trap = board != null ? FloorObjectManager.Instance?.GetAt(board.WorldToGrid(pos)) : null;
        if (trap?.HasTrapAttackEffect == true) return;

        Spawn(palette?.trap, pos, FallbackFxStyle.Trap, 1.38f, 1.5f);
        if (trap?.IsPlayingTrapTrigger == true) return;

        StartCoroutine(AnimateTrapTileFlash(pos));
        foreach (Vector3 direction in new[] { Vector3.up, Vector3.left, Vector3.right })
            StartCoroutine(AnimateAttackStreak(pos, pos + direction * 0.66f, new Color(1f, 0.29f, 0.37f), true));
    }
    public void PlaySkillCast(Vector3 pos, SkillBase skill)
    {
        if (skill is Skill_BlackMagic or Skill_WhiteMagic)
        {
            PlayEclipseCast(pos, skill is Skill_BlackMagic);
            return;
        }

        // 순간이동은 실제 출발 및 도착 좌표로 이미 재생한다.
        if (skill is Skill_Teleport) return;
        if (skill is Skill_ArcaneBlast)
        {
            PlaySpellbook(pos, true);
            return;
        }

        Color color = new Color(.54f, .89f, 1f);
        StartCoroutine(AnimateImpactAccent(pos, color, 1.02f, false));
        Vector3 source = pos + Vector3.up * 0.13f;
        for (int side = -1; side <= 1; side += 2)
            StartCoroutine(AnimateAttackStreak(source, source + new Vector3(side * 0.28f, 0.61f, 0f),
                color, false, .24f, .62f));
    }
    // The persistent constellation is attached to the caster so it clears on interruption.
    public void PlayBossCharge(Vector3 pos) => PlayImpactFeedback(FallbackFxStyle.BossCharge);
    public void PlayBossImminent(Vector3 pos) => PlayImpactFeedback(FallbackFxStyle.BossImminent);
    public void PlayBossCancel(Vector3 pos)
    {
        PlayImpactFeedback(FallbackFxStyle.BossCancel);
        PlayBoardClip("Effects/ArchmageBreak", pos, .44f, unscaled: true);
    }
    public void PlayBossWave(Vector3 pos)
    {
        PlayImpactFeedback(FallbackFxStyle.BossWave);
        PlayBoardClip("Effects/ArchmageRelease", pos, .45f, order: 3, unscaled: true);
    }
    public void PlayBossBoardWave(Vector3 origin, List<Vector3> exposedTiles,
        List<Vector3> shelteredTiles)
    {
        PlayBossWave(origin);
        StartCoroutine(AnimateBossBoardWave(origin, exposedTiles, shelteredTiles));
    }
    public void PlayBossStagger(Vector3 pos) => PlayImpactFeedback(FallbackFxStyle.BossStagger);
    public void PlayDoppelgangerTransform(Vector3 pos) =>
        Spawn(null, pos, FallbackFxStyle.DoppelgangerTransform);

    /// <summary>공격자와 대상 사이에 짧은 방향성 궤적을 남긴다. 명중 이펙트는 TakeDamage가 담당한다.</summary>
    public void PlayAttackTrail(Vector3 from, Vector3 to, bool hostile, bool heavy)
    {
        Color color = hostile
            ? (heavy ? new Color(1f, 0.24f, 0.12f) : new Color(1f, 0.62f, 0.24f))
            : (heavy ? new Color(1f, 0.88f, 0.28f) : new Color(0.58f, 0.90f, 1f));
        StartCoroutine(AnimateAttackStreak(from, to, color, heavy));
    }

    public void PlayTeleport(Vector3 from, Vector3 to, SpriteRenderer sourceRenderer, Vector3 sourceScale)
    {
        PlayBoardClip("Effects/AstralFold", from, .36f, order: 4);
        PlayBoardClip("Effects/AstralUnfold", to, .42f, order: 4);
        StartCoroutine(AnimateAttackStreak(from, to, new Color(0.36f, 0.88f, 1f, 0.72f), false));
        ShowImpactFlash(new Color(0.28f, 0.82f, 1f, 0.08f), 0.24f);

        if (sourceRenderer != null && sourceRenderer.sprite != null)
            StartCoroutine(AnimateTeleportGhost(
                from, sourceRenderer.sprite, sourceRenderer.color, sourceRenderer.flipX,
                sourceRenderer.sortingOrder, sourceScale));
    }

    internal void PlayHoofDust(Vector3 pos, Vector2Int direction)
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        PlayBoardClip("Effects/RuneHoofDust", pos + Vector3.down * .18f, .36f, order: 4, angle: angle);
    }

    internal void PlayChargeStop(Vector3 pos, Vector2Int direction, bool blocked)
    {
        if (blocked)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            PlayBoardClip("Effects/RuneBrake", pos + (Vector3)(Vector2)direction * .45f, .28f, angle: angle);
        }
        PlayHoofDust(pos, direction);
    }

    internal void PlaySpellbook(Vector3 pos, bool empowered) =>
        PlayBoardClip("Effects/AstralPages", pos + Vector3.up * .36f,
            empowered ? .32f : .20f, scale: empowered ? .96f : .63f);

    internal void PlayStarSpark(Vector3 pos) =>
        PlayBoardClip("Effects/AstralSparkHit", pos, .22f, scale: .70f);

    public void PlayArcaneImpact(Vector3 pos, bool echo) =>
        PlayBoardClip(echo ? "Effects/AstralEchoHit" : "Effects/AstralCometHit",
            pos, echo ? .24f : .32f, scale: echo ? .84f : 1f);

    /// <summary>
    /// 적 종류를 실루엣과 색만으로도 구분할 수 있는 공격 전조/궤적.
    /// 실제 명중 피드백은 Unit.TakeDamage가 담당하므로 여기서는 피격 파티클을 중복 재생하지 않는다.
    /// </summary>
    public void PlayEnemyAttackVisual(EnemyAttackVisual visual, Vector3 from, Vector3 to)
    {
        switch (visual)
        {
            case EnemyAttackVisual.GoblinSlash:
                StartCoroutine(AnimateAttackStreak(from, to, new Color(1f, 0.58f, 0.14f, 0.95f), false));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0.03f, 0.09f),
                    new Color(1f, 0.90f, 0.42f, 0.68f), false, 0.035f));
                break;
            case EnemyAttackVisual.OrcCleave:
                StartCoroutine(AnimateAttackStreak(from, to, GetImpactColor("Orc"), true));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, -0.11f),
                    new Color(0.83f, 0.34f, 0.13f, 0.70f), true, 0.040f));
                StartCoroutine(AnimateImpactAccent(from, new Color(1f, 0.49f, 0.19f), 1.32f, true));
                break;
            case EnemyAttackVisual.BriarLash:
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, 0.13f),
                    GetImpactColor("BriarHound"), false, 0f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, -0.13f),
                    new Color(0.43f, 0.61f, 0.26f, 0.84f), false, 0.034f));
                break;
            case EnemyAttackVisual.SlimeLunge:
                StartCoroutine(AnimateAttackStreak(from, to, GetImpactColor("Slime"), true));
                StartCoroutine(AnimateImpactAccent(from, GetImpactColor("Slime"), 0.82f, false, collapse: true));
                break;
            case EnemyAttackVisual.SmallSlimePounce:
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, 0.07f),
                    new Color(0.83f, 0.60f, 1f, 0.82f), false, 0f));
                break;
            case EnemyAttackVisual.EyeballRay:
                StartCoroutine(AnimateAttackStreak(from, to, GetImpactColor("Eyeball"), false));
                StartCoroutine(AnimateImpactAccent(from, GetImpactColor("Eyeball"), 0.72f, false, collapse: true));
                break;
            case EnemyAttackVisual.ShadowClaw:
            {
                Vector3 openingOffset = new Vector3(-0.05f, 0.10f, 0f);
                Vector3 openingReach = (to - from).normalized * 0.15f;
                StartCoroutine(AnimateAttackStreak(from + openingOffset - openingReach, to + openingOffset + openingReach,
                    new Color(0.94f, 0.62f, 1f, 1f), false, thickness: 0.44f));
                StartCoroutine(AnimateOffsetStreak(from, to, Vector2.zero,
                    new Color(0.30f, 0.04f, 0.48f, 0.92f), false, 0.028f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0.05f, -0.10f),
                    new Color(0.92f, 0.60f, 1f, 0.78f), false, 0.056f));
                break;
            }
            case EnemyAttackVisual.StarMothPrism:
                PlayStarlightStrike("Effects/StarlightMothStrike", from, to);
                break;
            case EnemyAttackVisual.MartenArc:
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(-0.07f, 0.12f),
                    GetImpactColor("EclipseMarten"), false, 0f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0.07f, -0.10f),
                    new Color(1f, 0.66f, 0.36f, 0.84f), false, 0.046f));
                break;
            case EnemyAttackVisual.OwlPulse:
                PlayStarlightStrike("Effects/StarlightOwlStrike", from, to);
                break;
            case EnemyAttackVisual.DoppelgangerBeam:
                PlayStarlightStrike("Effects/StarlightMirrorStrike", from, to);
                break;
            case EnemyAttackVisual.GolemQuake:
                StartCoroutine(AnimateGroundQuake(from, to));
                break;
            case EnemyAttackVisual.CentaurusCharge:
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, 0.08f),
                    new Color(1f, 0.78f, 0.24f, 0.96f), true, 0f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, -0.08f),
                    new Color(0.92f, 0.24f, 0.10f, 0.72f), true, 0.025f));
                break;
            case EnemyAttackVisual.ArchmageRitual:
                StartCoroutine(AnimateImpactAccent(from, new Color(0.79f, 0.45f, 1f), 1.45f, false, collapse: true));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, 0.08f),
                    new Color(0.76f, 0.34f, 1f, 0.92f), true, 0.055f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, -0.08f),
                    new Color(0.64f, 0.88f, 1f, 0.8f), false, 0.095f));
                break;
            default:
                StartCoroutine(AnimateAttackStreak(from, to, new Color(1f, 0.42f, 0.18f, 0.88f), false));
                break;
        }
    }

    // Authored from right to left over exactly 48 px. Rotate the whole trace for vertical shots.
    private void PlayStarlightStrike(string path, Vector3 from, Vector3 to)
    {
        // Keep the start of the stroke in front of the face, including on short vertical shots.
        from = Vector3.MoveTowards(from, to, .21f);
        Vector3 delta = from - to;
        PlayBoardClip(path, (from + to) * .5f, .21f,
            angle: Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, span: delta.magnitude);
    }

    internal void PlayMirrorReveal(Vector3 pos) =>
        PlayBoardClip("Effects/StarlightGate", pos, .36f, order: 4);

    internal void PlayMothSummon(Vector3 pos) =>
        PlayBoardClip("Effects/StarlightSummon", pos, .60f, order: 4);

    public void PlayEnemySpawnVisual(EnemyAttackVisual visual, Vector3 pos)
    {
        switch (visual)
        {
            case EnemyAttackVisual.SmallSlimePounce:
                TryPlayEnemyPixelHit(EnemyArchetype.SlimeSplashFrames, pos + Vector3.down * 0.32f, false);
                break;
            case EnemyAttackVisual.StarMothPrism:
                StartCoroutine(AnimateImpactAccent(pos, new Color(0.38f, 1f, 0.88f), 0.64f, false));
                break;
            case EnemyAttackVisual.DoppelgangerBeam:
                PlayBoardClip("Effects/StarlightGate", pos, .42f, order: 4);
                break;
            case EnemyAttackVisual.GolemQuake:
                SpawnFallback(pos, FallbackFxStyle.Earth);
                StartCoroutine(AnimateImpactAccent(pos, new Color(0.76f, 0.52f, 0.22f), 1.32f, false));
                break;
            case EnemyAttackVisual.CentaurusCharge:
                SpawnFallback(pos, FallbackFxStyle.Explosion);
                StartCoroutine(AnimateImpactAccent(pos, new Color(1f, 0.72f, 0.24f), 1.18f, false));
                break;
            case EnemyAttackVisual.ArchmageRitual:
                SpawnFallback(pos, FallbackFxStyle.BossCharge);
                StartCoroutine(AnimateImpactAccent(pos, new Color(0.84f, 0.58f, 1f), 1.46f, false));
                break;
            case EnemyAttackVisual.ShadowClaw:
                PlayBoardClip(EclipsePath + "ClawRise", pos, .42f, order: 3);
                break;
            default:
                StartCoroutine(AnimateImpactAccent(pos, new Color(1f, 0.68f, 0.28f), 0.78f, false));
                break;
        }
    }

    public void PlayEnemyMoveVisual(EnemyAttackVisual visual, Vector3 from, Vector3 to)
    {
        switch (visual)
        {
            case EnemyAttackVisual.GoblinSlash:
                StartCoroutine(AnimateAttackStreak(from, to, new Color(1f, 0.58f, 0.18f, 0.46f), false));
                break;
            case EnemyAttackVisual.ShadowClaw:
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, -0.04f),
                    new Color(0.54f, 0.12f, 0.78f, 0.58f), false, 0f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, 0.04f),
                    new Color(0.16f, 0.02f, 0.26f, 0.50f), false, 0.02f));
                break;
            case EnemyAttackVisual.StarMothPrism:
                StartCoroutine(AnimatePrismBeam(from, to));
                break;
            case EnemyAttackVisual.DoppelgangerBeam:
                PlayBoardClip("Effects/StarlightGate", from, .30f, order: 4);
                PlayBoardClip("Effects/StarlightGate", to, .42f, order: 4);
                break;
            case EnemyAttackVisual.GolemQuake:
                StartCoroutine(AnimateImpactAccent(to, new Color(0.72f, 0.48f, 0.20f), 0.88f, false));
                break;
            case EnemyAttackVisual.CentaurusCharge:
                StartCoroutine(AnimateAttackStreak(from, to, new Color(1f, 0.70f, 0.18f, 0.58f), true));
                break;
            default:
                StartCoroutine(AnimateAttackStreak(from, to, new Color(0.72f, 0.80f, 0.88f, 0.28f), false));
                break;
        }
    }

    internal void PlayFloorTrigger(FloorObject.ElementType element, Unit unit, bool doubled = false,
        Vector2Int direction = default, Vector2Int? destination = null)
    {
        AudioManager.Instance?.PlaySFX($"SFX_Floor_{element}");
        Vector3 start = unit.transform.position;
        Vector3 end = destination.HasValue ? BoardManager.Instance.GridToWorld(destination.Value) : start;
        StartCoroutine(AnimateFloorPixels(element, start, doubled ? 1.12f : 1f,
            unit.transform, end, direction));
    }

    internal void PlayEarthCollision(Vector3 position, Vector2Int direction)
    {
        // 충돌한 면에서 파편이 솟는다. 땅벽 자체의 수명과 점유는 바꾸지 않는다.
        Vector3 contact = position + (Vector3)(Vector2)direction * .49f;
        StartCoroutine(AnimateFloorPixels(FloorObject.ElementType.Earth, contact, 1f));
    }

    private IEnumerator AnimateFloorPixels(FloorObject.ElementType element, Vector3 origin, float size,
        Transform follow = null, Vector3 destination = default, Vector2Int direction = default, bool impactOnly = false)
    {
        const int count = 16, ppu = 56;
        string path = $"Effects/Floor{element}";
        var front = UnitSpriteCache.LoadBoardFrames(path + "Front", count, ppu);
        var back = impactOnly ? null : UnitSpriteCache.LoadBoardFrames(path + "Back", count, ppu);
        if (front == null || (!impactOnly && back == null)) yield break;

        var near = AcquireMark(front[0], 8);
        var far = back != null ? AcquireMark(back[0], 4) : null;
        bool reduced = CombatPresentationSettings.Density == 0;
        Color tint = new Color(1f, 1f, 1f, reduced ? .68f : 1f);
        float scale = size * (reduced ? .82f : 1f);
        // 128px 프레임의 발 위치는 위에서 84px. 파도는 실제 이동한 구간만 따라간다.
        Vector3 offset = Vector3.up * (20f / ppu * scale - .34f);
        Vector3 pathDelta = destination - origin;
        near.color = tint;
        near.transform.localScale = Vector3.one * scale;
        near.transform.rotation = Quaternion.identity;
        if (far != null)
        {
            far.color = tint;
            far.transform.localScale = near.transform.localScale;
            far.flipX = direction.x < 0;
            // 밀리는 방향으로 파도만 돌리고 발밑 물보라는 항상 아래에 둔다.
            far.transform.rotation = Quaternion.Euler(0f, 0f, direction.y * 90f);
        }

        float fps = impactOnly ? 48f : 24f;
        Vector3 center = origin;
        bool traveling = follow != null && pathDelta.sqrMagnitude > .001f;
        float holdRemaining = .6f;
        float elapsed = 0;
        while (elapsed * fps < count)
        {
            if (traveling && follow != null)
            {
                float progress = Vector3.Dot(follow.position - origin, pathDelta) / pathDelta.sqrMagnitude;
                center = Vector3.Lerp(origin, destination, progress);
                // 긴 경로에서도 파도가 먼저 꺼지지 않게 마루를 유지한다.
                if (progress >= .999f || !follow.gameObject.activeInHierarchy) traveling = false;
                else if (elapsed > 6f / fps && holdRemaining > 0f)
                {
                    float hold = Mathf.Min(holdRemaining, elapsed - 6f / fps);
                    elapsed -= hold;
                    holdRemaining -= hold;
                }
            }
            int index = (int)(elapsed * fps);
            near.sprite = front[index];
            near.transform.position = center + offset;
            if (far != null)
            {
                far.sprite = back[index];
                far.transform.position = direction.y == 0 ? center + offset : center;
            }
            yield return null;
            if (Time.timeScale > 0f) elapsed += Time.unscaledDeltaTime;
        }
        if (far != null)
        {
            far.flipX = false;
            ReleasePooledObject(far.gameObject, attackStreakPool, MaxSpritePoolSize);
        }
        ReleasePooledObject(near.gameObject, attackStreakPool, MaxSpritePoolSize);
    }

    internal void PlayRuneSpark(Vector3 gem, ElementalPlayerUnit.Element element) =>
        PlayBoardClip($"Effects/Rune{element}Spark", gem, .21f, scale: .82f);

    internal void PlayRuneVictory(ElementalPlayerUnit lumi)
    {
        // Keep the idle pose. A single gem glint remains in reduced effects mode.
        PlayRuneSpark(lumi.StaffTip, lumi.CurrentElement);
        if (CombatPresentationSettings.Density == 0) return;
        Vector3 crown = lumi.transform.position + Vector3.up * .55f;
        for (int i = 0; i < 4; i++)
        {
            float x = i - 1.5f;
            Vector3 point = crown + new Vector3(x * .26f, .20f - x * x * .07f);
            PlayBoardClip($"Effects/Rune{(ElementalPlayerUnit.Element)i}Spark", point, .25f,
                scale: .54f, delay: .035f * i);
        }
    }

    public void PlayElementPlacement(Vector3 gem, Vector3 pos, ElementalPlayerUnit.Element element)
    {
        PlayBoardClip($"Effects/Rune{element}Cast", gem, .43f, scale: .83f);
        StartCoroutine(AnimateElementSigil(pos, element, false));
    }

    public void PlayElementShift(Vector3 pos, ElementalPlayerUnit.Element from, ElementalPlayerUnit.Element to)
    {
        StartCoroutine(AnimateImpactAccent(pos, ElementalPlayerUnit.ElementColor(from), .88f, false, collapse: true));
        StartCoroutine(AnimateElementSigil(pos, to, true, ++elementShiftVersion));
    }

    // Q는 배치한 칸을 따라 펼쳐지고 E는 새 원소 표식이 시전자 위로 떠오른다.
    private IEnumerator AnimateElementSigil(Vector3 pos, ElementalPlayerUnit.Element element, bool shift, int version = 0)
    {
        Color color = ElementalPlayerUnit.ElementColor(element);
        if (sigilSprite == null) sigilSprite = MakeMagicSprite("ElementSigil", 64, true);
        var ring = AcquireMark(sigilSprite, 9);
        ring.transform.rotation = Quaternion.identity;
        var stars = new SpriteRenderer[4];
        for (int i = 0; i < stars.Length; i++) stars[i] = AcquireMark(GetSparkSprite(), 11);
        SpriteRenderer icon = null;
        if (shift)
        {
            Sprite sprite = UnitSpriteCache.LoadSprite($"FloorObjects/Shared/Element_{element}");
            if (sprite != null)
            {
                icon = AcquireMark(sprite, 14);
                icon.transform.rotation = Quaternion.identity;
            }
        }
        float life = shift ? .44f : .43f;
        float motion = CombatPresentationSettings.MotionScale;
        for (float age = 0f; age < life; age += Time.unscaledDeltaTime)
        {
            // Finish via the pool cleanup below when the player picks another element.
            if (shift && version != elementShiftVersion) break;
            float t = age / life;
            float open = 1f - Mathf.Pow(1f - t, 4f);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.48f, 1f, t));
            float radius = .23f + .31f * open;
            float height = shift ? .46f : 1f;
            Vector3 center = pos + Vector3.up * (shift ? -.29f + .64f * motion * t : 0f);
            ring.transform.position = center;
            ring.transform.localScale = new Vector3(1f, height, 1f) * (radius * 2.18f);
            color.a = .88f * fade;
            ring.color = color;
            for (int i = 0; i < stars.Length; i++)
            {
                float angle = 90f * i + (shift ? 160f : 45f) * open * motion;
                Vector3 orbit = Quaternion.Euler(0f, 0f, angle) * Vector3.right;
                orbit.y *= height;
                var star = stars[i];
                star.transform.position = center + orbit * radius;
                star.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                star.transform.localScale = Vector3.one * (.19f * fade);
                star.color = Color.Lerp(color, new Color(1f, 1f, 1f, fade), .65f);
            }
            if (icon != null)
            {
                icon.transform.position = pos + Vector3.up * (.48f + .32f * open * motion);
                icon.transform.localScale = Vector3.one * ((.30f + .24f * open) / icon.sprite.bounds.size.y);
                icon.color = new Color(1f, 1f, 1f, fade);
            }
            yield return null;
        }
        if (icon != null) ReleasePooledObject(icon.gameObject, attackStreakPool, MaxSpritePoolSize);
        foreach (var star in stars) ReleasePooledObject(star.gameObject, attackStreakPool, MaxSpritePoolSize);
        ReleasePooledObject(ring.gameObject, attackStreakPool, MaxSpritePoolSize);
    }

    private IEnumerator AnimateOffsetStreak(Vector3 from, Vector3 to, Vector2 offset,
        Color color, bool heavy, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Vector3 worldOffset = new Vector3(offset.x, offset.y, 0f);
        yield return AnimateAttackStreak(from + worldOffset, to + worldOffset, color, heavy);
    }

    private IEnumerator AnimatePrismBeam(Vector3 from, Vector3 to)
    {
        Color[] colors =
        {
            new Color(0.34f, 1f, 0.92f, 0.90f),
            new Color(1f, 0.84f, 0.26f, 0.82f),
            new Color(0.56f, 0.48f, 1f, 0.72f)
        };
        float[] offsets = { 0.07f, 0f, -0.07f };
        for (int i = 0; i < colors.Length; i++)
        {
            Vector3 offset = new Vector3(0f, offsets[i], 0f);
            StartCoroutine(AnimateAttackStreak(from + offset, to + offset, colors[i], i == 1));
        }
        StartCoroutine(AnimateImpactAccent(to, new Color(0.62f, 1f, 0.88f), 0.92f, false));
        yield return null;
    }

    internal void PlayWallImpact(Vector3 contact) =>
        PlayBoardClip(EclipsePath + "WallCrash", contact, .30f, scale: .95f);

    private IEnumerator AnimateGroundQuake(Vector3 from, Vector3 to)
    {
        float fistOffset = Mathf.Clamp(to.x - from.x, -1f, 1f) * 0.12f;
        Vector3 center = from + new Vector3(fistOffset, -0.33f, 0f);
        PlayBoardClip(EclipsePath + "Slam", center, .56f, order: 4, scale: 1.75f);
        yield return new WaitForSeconds(0.045f);
        StartCoroutine(AnimateImpactAccent(to, new Color(1f, 0.78f, 0.32f), 1.08f, false));
        StartCoroutine(AnimateAttackStreak(from, to, new Color(0.42f, 0.22f, 0.08f, 0.78f), true));
    }

    private IEnumerator AnimateBossBoardWave(Vector3 origin, List<Vector3> exposedTiles,
        List<Vector3> shelteredTiles)
    {
        var wave = new List<(Vector3 position, bool sheltered, float delay)>();
        foreach (Vector3 pos in exposedTiles) wave.Add((pos, false, Vector3.Distance(origin, pos) * 0.088f));
        foreach (Vector3 pos in shelteredTiles) wave.Add((pos, true, Vector3.Distance(origin, pos) * 0.088f));
        wave.Sort((a, b) => a.delay.CompareTo(b.delay));

        float startedAt = Time.unscaledTime;
        int index = 0;
        while (index < wave.Count)
        {
            float elapsed = Time.unscaledTime - startedAt;
            while (index < wave.Count && wave[index].delay <= elapsed)
            {
                var cell = wave[index++];
                if (cell.sheltered)
                    StartCoroutine(AnimateImpactAccent(cell.position, new Color(0.38f, 0.96f, 1f), 0.78f, false));
                else
                {
                    PlayBoardClip("Effects/ArchmageWave", cell.position, .32f, order: 3, unscaled: true);
                }
            }
            yield return null;
        }
    }

    private void Spawn(GameObject prefab, Vector3 pos, FallbackFxStyle fallbackStyle,
        float size = 1f, float speed = 1f)
    {
        PlayImpactFeedback(fallbackStyle);
        if (!PlayPrefab(prefab, pos, size, speed))
        {
            SpawnFallback(pos, fallbackStyle);
        }
        if (prefab == null || fallbackStyle is FallbackFxStyle.Blood or FallbackFxStyle.Critical or FallbackFxStyle.BossWave)
            SpawnImpactAccent(pos, fallbackStyle);
    }

    private bool PlayPrefab(GameObject prefab, Vector3 pos, float size, float speed)
    {
        if (prefab == null || particleShader == null || !particleShader.isSupported) return false;
        var go = AcquirePrefabEffect(prefab);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(pos, prefab.transform.localRotation);
        go.transform.localScale = prefab.transform.localScale * (size * Mathf.Lerp(0.8f, 1f, CombatPresentationSettings.ParticleScale));
        go.SetActive(true);
        var systems = go.GetComponentsInChildren<ParticleSystem>();
        var subEmitters = new HashSet<ParticleSystem>();
        foreach (var particle in systems)
        {
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particle.main;
            main.loop = false;
            main.stopAction = ParticleSystemStopAction.None;
            main.useUnscaledTime = true;
            main.simulationSpeed = speed;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var children = particle.subEmitters;
            for (int i = 0; i < children.subEmittersCount; i++) subEmitters.Add(children.GetSubEmitterSystem(i));
        }
        foreach (var particle in systems)
            if (!subEmitters.Contains(particle)) particle.Play(false);
        StartCoroutine(ReturnPrefabEffectAfter(prefab, go, 3f));
        return true;
    }

    private GameObject AcquirePrefabEffect(GameObject prefab)
    {
        if (!prefabPools.TryGetValue(prefab, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            prefabPools[prefab] = pool;
        }

        if (pool.Count > 0) return pool.Dequeue();
        GameObject instance = Instantiate(prefab, prefabCache);
        instance.SetActive(false);
        foreach (var renderer in instance.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = CompatibleMaterial(materials[i]);
            if (materials.Length == 0) renderer.sharedMaterial = GetParticleMaterial(false);
            else renderer.sharedMaterials = materials;
            if (renderer.trailMaterial != null) renderer.trailMaterial = CompatibleMaterial(renderer.trailMaterial);
            renderer.sortingOrder = 12;
        }
        return instance;
    }

    private IEnumerator WarmPrefabPool()
    {
        foreach (GameObject prefab in palette.Prefabs)
        {
            yield return null;
            if (prefab == null || (prefabPools.TryGetValue(prefab, out var pool) && pool.Count > 0)) continue;
            GameObject instance = AcquirePrefabEffect(prefab);
            prefabPools[prefab].Enqueue(instance);
        }
    }

    private Material CompatibleMaterial(Material original)
    {
        if (original == null) return GetParticleMaterial(false);
        if (compatibleMaterials.TryGetValue(original, out Material material)) return material;
        material = new Material(particleShader) { name = original.name + " (Combat)" };
        if (original.HasProperty("_MainTex"))
        {
            material.mainTexture = original.mainTexture;
            material.mainTextureOffset = original.mainTextureOffset;
            material.mainTextureScale = original.mainTextureScale;
        }
        if (original.HasProperty("_Color")) material.color = original.color;
        compatibleMaterials.Add(original, material);
        return material;
    }

    private IEnumerator ReturnPrefabEffectAfter(GameObject prefab, GameObject instance, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (instance == null) yield break;
        foreach (var particle in instance.GetComponentsInChildren<ParticleSystem>(true))
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        instance.SetActive(false);
        instance.transform.SetParent(prefabCache, false);

        if (!prefabPools.TryGetValue(prefab, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            prefabPools[prefab] = pool;
        }
        if (pool.Count < MaxPrefabPoolSize) pool.Enqueue(instance);
        else Destroy(instance);
    }

    /// <summary>
    /// 파티클과 별개로 화면 전체에 전달되는 타격감.
    /// 일반 적 피격은 타일 위 이펙트로 전달하고, 화면 연출은 플레이어 피격이나 강한 효과에 사용한다.
    /// </summary>
    private void PlayImpactFeedback(FallbackFxStyle style)
    {
        switch (style)
        {
            case FallbackFxStyle.Critical:
                StartHitStop(0.060f, 0.055f);
                StartCameraShake(0.13f, 0.085f);
                ShowImpactFlash(new Color(1f, 0.70f, 0.16f, 0.13f), 0.24f);
                break;
            case FallbackFxStyle.Explosion:
                StartHitStop(0.035f, 0.10f);
                StartCameraShake(0.16f, 0.105f);
                ShowImpactFlash(new Color(1f, 0.30f, 0.08f, 0.15f), 0.27f);
                break;
            case FallbackFxStyle.PlayerHit:
                StartHitStop(0.045f, 0.075f);
                StartCameraShake(0.13f, 0.070f);
                ShowImpactFlash(new Color(1f, 0.16f, 0.12f, 0.14f), 0.22f);
                break;
            case FallbackFxStyle.PlayerDefeat:
                StartHitStop(0.075f, 0.080f);
                StartCameraShake(0.30f, 0.105f);
                ShowImpactFlash(new Color(0.58f, 0.12f, 0.72f, 0.20f), 0.42f);
                break;
            case FallbackFxStyle.Trap:
                StartCameraShake(0.16f, 0.090f);
                ShowImpactFlash(new Color(0.95f, 0.10f, 0.22f, 0.035f), 0.12f);
                break;
            case FallbackFxStyle.BossCharge:
                ShowImpactFlash(new Color(0.42f, 0.18f, 0.92f, 0.08f), 0.38f);
                break;
            case FallbackFxStyle.BossImminent:
                StartCameraShake(0.18f, 0.045f);
                ShowImpactFlash(new Color(0.78f, 0.18f, 1f, 0.14f), 0.32f);
                break;
            case FallbackFxStyle.BossCancel:
                StartCameraShake(0.22f, 0.080f);
                ShowImpactFlash(new Color(0.22f, 0.92f, 1f, 0.17f), 0.36f);
                break;
            case FallbackFxStyle.BossWave:
                StartHitStop(0.085f, 0.035f);
                StartCameraShake(0.42f, 0.145f);
                ShowImpactFlash(new Color(0.72f, 0.35f, 1f, 0.23f), 0.48f);
                break;
            case FallbackFxStyle.BossStagger:
                StartCameraShake(0.14f, 0.035f);
                ShowImpactFlash(new Color(1f, 0.88f, 0.30f, 0.10f), 0.24f);
                break;
            case FallbackFxStyle.DoppelgangerTransform:
                StartCameraShake(0.18f, 0.055f);
                ShowImpactFlash(new Color(0.62f, 0.18f, 1f, 0.13f), 0.30f);
                break;
        }
    }

    private void StartHitStop(float duration, float frozenScale)
    {
        if (!CombatPresentationSettings.HitStopEnabled) return;
        if (!isActiveAndEnabled || Time.timeScale <= 0f) return;

        if (hitStopRoutine != null)
        {
            StopCoroutine(hitStopRoutine);
            if (Time.timeScale > 0f && Time.timeScale < 0.2f)
                Time.timeScale = hitStopRestoreScale;
        }

        hitStopRestoreScale = Time.timeScale;
        hitStopRoutine = StartCoroutine(HitStop(duration, frozenScale));
    }

    private static void ShowImpactFlash(Color color, float duration)
    {
        if (!CombatPresentationSettings.FlashEnabled) return;
        color.a *= CombatPresentationSettings.FlashScale;
        GameUI.Instance?.ShowImpactFlash(color, duration);
    }

    private IEnumerator HitStop(float duration, float frozenScale)
    {
        Time.timeScale = frozenScale;
        float end = Time.unscaledTime + duration;
        do { yield return null; } while (Time.unscaledTime < end);
        if (Time.timeScale > 0f && Time.timeScale < 0.2f)
            Time.timeScale = hitStopRestoreScale;
        hitStopRoutine = null;
    }

    private void StartCameraShake(float duration, float strength, Vector2 direction = default)
    {
        if (!CombatPresentationSettings.CameraShakeEnabled) return;
        Camera cam = Camera.main;
        if (cam == null || !isActiveAndEnabled) return;

        if (cameraShakeRoutine != null)
        {
            StopCoroutine(cameraShakeRoutine);
            if (shakeCamera != null) shakeCamera.transform.position = cameraRestPosition;
        }

        strength *= CombatPresentationSettings.MotionScale;
        shakeCamera = cam;
        cameraRestPosition = cam.transform.position;
        Vector2 axis = direction.sqrMagnitude > 0.01f ? direction.normalized : new Vector2(0.86f, 0.51f);
        cameraShakeRoutine = StartCoroutine(CameraShake(duration, strength, axis));
    }

    private IEnumerator CameraShake(float duration, float strength, Vector2 axis)
    {
        float elapsed = 0f;
        Vector2 cross = new Vector2(-axis.y, axis.x);
        while (elapsed < duration && shakeCamera != null)
        {
            float falloff = 1f - Mathf.Clamp01(elapsed / duration);
            float oscillation = elapsed * 84f;
            Vector2 offset = (axis * Mathf.Cos(oscillation) + cross * (0.30f * Mathf.Sin(oscillation * 1.19f)))
                * (strength * falloff * falloff);
            shakeCamera.transform.position = cameraRestPosition + new Vector3(offset.x, offset.y, 0f);
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        if (shakeCamera != null) shakeCamera.transform.position = cameraRestPosition;
        cameraShakeRoutine = null;
    }

    private void SpawnImpactAccent(Vector3 pos, FallbackFxStyle style)
    {
        Color color;
        float size;
        bool slash;
        switch (style)
        {
            case FallbackFxStyle.Attack:
                color = new Color(1f, 0.78f, 0.25f); size = 0.72f; slash = true; break;
            case FallbackFxStyle.Critical:
                color = new Color(1f, 0.94f, 0.58f); size = 1.55f; slash = true; break;
            case FallbackFxStyle.Explosion:
                color = new Color(1f, 0.38f, 0.10f); size = 1.22f; slash = false; break;
            case FallbackFxStyle.Heal:
                color = new Color(0.46f, 1f, 0.68f, 0.86f); size = 0.94f; slash = false; break;
            case FallbackFxStyle.PlayerHit:
                color = new Color(1f, 0.30f, 0.22f); size = 0.88f; slash = true; break;
            case FallbackFxStyle.PlayerDefeat:
                color = new Color(0.78f, 0.42f, 1f); size = 1.34f; slash = false; break;
            case FallbackFxStyle.Blood:
                color = new Color(1f, 0.74f, 0.43f, 0.95f); size = 1.29f; slash = true; break;
            case FallbackFxStyle.Trap:
                color = new Color(1f, 0.18f, 0.34f); size = 0.92f; slash = false; break;
            case FallbackFxStyle.SkillQ:
                color = new Color(0.36f, 0.92f, 1f); size = 0.84f; slash = false; break;
            case FallbackFxStyle.SkillE:
            case FallbackFxStyle.DoppelgangerTransform:
                color = new Color(0.76f, 0.36f, 1f); size = 0.94f; slash = false; break;
            case FallbackFxStyle.ArcaneImpact:
                color = new Color(1f, 0.84f, 0.22f); size = 0.92f; slash = true; break;
            case FallbackFxStyle.EchoImpact:
                color = new Color(0.38f, 0.84f, 1f); size = 0.72f; slash = false; break;
            case FallbackFxStyle.BossWave:
                color = new Color(0.84f, 0.54f, 1f); size = 1.48f; slash = false; break;
            default:
                return;
        }

        StartCoroutine(AnimateImpactAccent(pos, color, size, slash));
    }

    private IEnumerator AnimateImpactAccent(Vector3 pos, Color color, float size, bool slash,
        bool collapse = false)
    {
        GameObject root = AcquireImpactAccent();
        root.transform.position = pos + new Vector3(0f, 0.02f, 0f);
        root.transform.localScale = Vector3.one;
        root.transform.rotation = Quaternion.identity;

        var ringRenderer = root.GetComponent<SpriteRenderer>();
        ringRenderer.sprite = GetImpactRingSprite();
        ringRenderer.color = color;
        ringRenderer.sortingOrder = 10;
        ringRenderer.enabled = !slash;

        SpriteRenderer slashA = root.transform.Find("ImpactSlashA").GetComponent<SpriteRenderer>();
        SpriteRenderer slashB = root.transform.Find("ImpactSlashB").GetComponent<SpriteRenderer>();
        slashA.gameObject.SetActive(slash);
        slashB.gameObject.SetActive(slash);
        if (slash)
        {
            ConfigureSlash(slashA, 34f, color);
            ConfigureSlash(slashB, -34f, new Color(1f, 1f, 1f, color.a));
        }

        const float duration = 0.19f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float ringSize = collapse
                ? Mathf.Lerp(size, size * 0.24f, t * t)
                : Mathf.Lerp(size * (slash ? 0.62f : 0.24f), size, eased);
            root.transform.localScale = Vector3.one * ringSize;
            root.transform.rotation = Quaternion.Euler(0f, 0f, t * 24f);
            float alpha = color.a * (1f - t);
            ringRenderer.color = new Color(color.r, color.g, color.b, alpha);
            if (slash) slashA.color = new Color(color.r, color.g, color.b, alpha);
            if (slash) slashB.color = new Color(1f, 1f, 1f, alpha * 0.85f);
            yield return null;
        }

        ReleasePooledObject(root, impactAccentPool, MaxSpritePoolSize);
    }

    private GameObject AcquireImpactAccent()
    {
        GameObject root = impactAccentPool.Count > 0
            ? impactAccentPool.Dequeue()
            : CreateImpactAccentObject();
        root.SetActive(true);
        return root;
    }

    private GameObject CreateImpactAccentObject()
    {
        var root = new GameObject("CombatImpactAccent_Pooled");
        root.transform.SetParent(transform, false);
        root.AddComponent<SpriteRenderer>();
        CreateSlashRenderer(root.transform, "ImpactSlashA");
        CreateSlashRenderer(root.transform, "ImpactSlashB");
        return root;
    }

    private static void CreateSlashRenderer(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<SpriteRenderer>();
    }

    private static void ConfigureSlash(SpriteRenderer renderer, float rotation, Color color)
    {
        renderer.transform.localPosition = Vector3.zero;
        renderer.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        renderer.transform.localScale = new Vector3(1.20f, 0.42f, 1f);
        renderer.sprite = GetAttackStreakSprite();
        renderer.color = color;
        renderer.sortingOrder = 11;
    }

    private IEnumerator AnimateAttackStreak(Vector3 from, Vector3 to, Color color, bool heavy,
        float duration = 0.13f, float thickness = 0f)
    {
        Vector3 delta = to - from;
        float distance = Mathf.Max(0.25f, delta.magnitude);
        var renderer = AcquireMark(GetAttackStreakSprite(), 9);
        GameObject go = renderer.gameObject;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        renderer.color = color;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float extension = Mathf.Lerp(0.35f, 1f, 1f - Mathf.Pow(1f - t, 3f));
            float width = (thickness > 0f ? thickness : heavy ? 0.24f : 0.14f) * Mathf.Sin(t * Mathf.PI);
            // 궤적의 시작을 시전자 쪽에 두고 가장 밝을 때 대상 쪽으로 뻗게 한다.
            go.transform.position = Vector3.Lerp(from, to, extension * 0.5f);
            go.transform.localScale = new Vector3(distance * extension, width, 1f);
            renderer.color = new Color(color.r, color.g, color.b, color.a * (1f - t));
            yield return null;
        }
        ReleasePooledObject(go, attackStreakPool, MaxSpritePoolSize);
    }

    private IEnumerator AnimateTrapTileFlash(Vector3 position)
    {
        GameObject mark = attackStreakPool.Count > 0
            ? attackStreakPool.Dequeue()
            : CreateAttackStreakObject();
        mark.transform.SetPositionAndRotation(position, Quaternion.identity);
        mark.transform.localScale = Vector3.one;

        var renderer = mark.GetComponent<SpriteRenderer>();
        renderer.sprite = GetTrapTileFlashSprite();
        renderer.sortingOrder = 8;
        mark.SetActive(true);

        const float duration = 0.24f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float progress = elapsed / duration;
            renderer.color = new Color(1f, 0.54f, 0.29f, 1f - progress * progress);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        ReleasePooledObject(mark, attackStreakPool, MaxSpritePoolSize);
    }

    private static Sprite GetTrapTileFlashSprite()
    {
        if (trapTileFlashSprite != null) return trapTileFlashSprite;

        const int size = 48;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int horizontalInset = Mathf.Min(x, size - 1 - x);
            int verticalInset = Mathf.Min(y, size - 1 - y);
            int edge = Mathf.Min(horizontalInset, verticalInset);
            int corner = horizontalInset + verticalInset;
            if (edge < 2 || corner < 7) continue;

            bool outline = edge < 4 || corner < 10;
            pixels[y * size + x] = new Color32(255, 255, 255, outline ? (byte)245 : (byte)62);
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Trap Tile Flash" };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        trapTileFlashSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return trapTileFlashSprite;
    }

    private GameObject CreateAttackStreakObject()
    {
        var go = new GameObject("CombatAttackStreak_Pooled");
        go.transform.SetParent(transform, false);
        go.AddComponent<SpriteRenderer>();
        return go;
    }

    private static void ReleasePooledObject(GameObject go, Queue<GameObject> pool, int capacity)
    {
        if (go == null) return;
        go.SetActive(false);
        if (pool.Count < capacity) pool.Enqueue(go);
        else Destroy(go);
    }

    private IEnumerator AnimateTeleportGhost(Vector3 position, Sprite sprite, Color color,
        bool flipX, int sortingOrder, Vector3 sourceScale)
    {
        var go = new GameObject("TeleportAfterimage");
        go.transform.SetParent(transform, false);
        go.transform.position = position;
        go.transform.localScale = sourceScale;
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.flipX = flipX;
        renderer.sortingOrder = sortingOrder - 1;

        Color cyan = Color.Lerp(color, new Color(0.32f, 0.88f, 1f, color.a), 0.72f);
        const float duration = 0.34f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            go.transform.position = position + Vector3.up * (t * 0.14f);
            go.transform.localScale = sourceScale * Mathf.Lerp(1f, 1.16f, t);
            renderer.color = new Color(cyan.r, cyan.g, cyan.b, (1f - t) * 0.58f);
            yield return null;
        }
        Destroy(go);
    }

    private static Sprite GetImpactRingSprite()
    {
        if (impactRingSprite != null) return impactRingSprite;

        const int size = 64;
        var texture = new Texture2D(size, size) { name = "RuntimeImpactRing" };
        var pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float outer = size * 0.47f;
        float inner = size * 0.37f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = Vector2.Distance(new Vector2(x, y), center);
            float outerFade = Mathf.Clamp01((outer - distance) / 2f);
            float innerFade = Mathf.Clamp01((distance - inner) / 2f);
            pixels[y * size + x] = new Color(1f, 1f, 1f, outerFade * innerFade);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        impactRingSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        impactRingSprite.name = "RuntimeImpactRingSprite";
        return impactRingSprite;
    }

    private static Sprite GetAttackStreakSprite()
    {
        if (attackStreakSprite != null) return attackStreakSprite;

        const int width = 64;
        const int height = 16;
        var texture = new Texture2D(width, height) { name = "RuntimeAttackStreak" };
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float horizontal = Mathf.Sin((x / (float)(width - 1)) * Mathf.PI);
            float vertical = 1f - Mathf.Abs((y - (height - 1) * 0.5f) / (height * 0.5f));
            pixels[y * width + x] = new Color(1f, 1f, 1f, horizontal * vertical * vertical);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        attackStreakSprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), width);
        attackStreakSprite.name = "RuntimeAttackStreakSprite";
        return attackStreakSprite;
    }

    /// <summary>
    /// ToonFX를 직접 참조할 수 없는 런타임 빌드용 가벼운 2D 파티클.
    /// 외부 텍스처 없이 색·크기·방향만으로 공격 종류가 구분된다.
    /// </summary>
    private void SpawnFallback(Vector3 pos, FallbackFxStyle style)
    {
        if (particleShader == null || !particleShader.isSupported) return;
        Color colorA;
        Color colorB;
        int count;
        float minSize;
        float maxSize;
        float minSpeed;
        float maxSpeed;
        float lifetime;
        bool rises = false;

        switch (style)
        {
            case FallbackFxStyle.Critical:
                colorA = new Color(1f, 0.95f, 0.35f); colorB = new Color(1f, 0.20f, 0.05f);
                count = 22; minSize = 0.09f; maxSize = 0.20f; minSpeed = 1.3f; maxSpeed = 2.8f; lifetime = 0.55f;
                break;
            case FallbackFxStyle.Explosion:
                colorA = new Color(1f, 0.75f, 0.15f); colorB = new Color(1f, 0.12f, 0.02f);
                count = 26; minSize = 0.08f; maxSize = 0.22f; minSpeed = 1.0f; maxSpeed = 2.5f; lifetime = 0.62f;
                break;
            case FallbackFxStyle.Heal:
                colorA = new Color(0.55f, 1f, 0.72f); colorB = new Color(0.10f, 0.95f, 0.45f);
                count = 11; minSize = 0.17f; maxSize = 0.28f; minSpeed = 0.7f; maxSpeed = 1.55f; lifetime = 0.73f; rises = true;
                break;
            case FallbackFxStyle.Fire:
                colorA = new Color(1f, 0.85f, 0.20f); colorB = new Color(1f, 0.16f, 0.03f);
                count = 20; minSize = 0.07f; maxSize = 0.18f; minSpeed = 0.8f; maxSpeed = 1.8f; lifetime = 0.62f; rises = true;
                break;
            case FallbackFxStyle.Water:
                colorA = new Color(0.45f, 0.92f, 1f); colorB = new Color(0.12f, 0.42f, 1f);
                count = 22; minSize = 0.06f; maxSize = 0.15f; minSpeed = 1.0f; maxSpeed = 2.1f; lifetime = 0.68f;
                break;
            case FallbackFxStyle.Earth:
                colorA = new Color(0.86f, 0.67f, 0.34f); colorB = new Color(0.34f, 0.22f, 0.10f);
                count = 18; minSize = 0.08f; maxSize = 0.19f; minSpeed = 0.7f; maxSpeed = 1.6f; lifetime = 0.58f;
                break;
            case FallbackFxStyle.Wood:
                colorA = new Color(0.55f, 1f, 0.35f); colorB = new Color(0.10f, 0.55f, 0.16f);
                count = 18; minSize = 0.07f; maxSize = 0.16f; minSpeed = 0.8f; maxSpeed = 1.7f; lifetime = 0.65f;
                break;
            case FallbackFxStyle.PlayerHit:
                colorA = new Color(1f, 0.78f, 0.40f); colorB = new Color(1f, 0.22f, 0.18f);
                count = 16; minSize = 0.07f; maxSize = 0.17f; minSpeed = 1.0f; maxSpeed = 2.0f; lifetime = 0.48f;
                break;
            case FallbackFxStyle.PlayerDefeat:
                colorA = new Color(0.92f, 0.70f, 1f); colorB = new Color(0.28f, 0.04f, 0.42f);
                count = 36; minSize = 0.055f; maxSize = 0.19f; minSpeed = 0.55f; maxSpeed = 2.25f; lifetime = 0.82f; rises = true;
                break;
            case FallbackFxStyle.Blood:
                colorA = new Color(1f, 0.24f, 0.22f); colorB = new Color(0.45f, 0.02f, 0.04f);
                count = 14; minSize = 0.06f; maxSize = 0.15f; minSpeed = 0.8f; maxSpeed = 1.8f; lifetime = 0.50f;
                break;
            case FallbackFxStyle.Trap:
                colorA = new Color(1f, 0.28f, 0.22f); colorB = new Color(0.48f, 0.02f, 0.10f);
                count = 24; minSize = 0.055f; maxSize = 0.17f; minSpeed = 1.4f; maxSpeed = 2.8f; lifetime = 0.52f;
                break;
            case FallbackFxStyle.SkillQ:
                colorA = new Color(0.58f, 0.95f, 1f); colorB = new Color(0.12f, 0.48f, 1f);
                count = 26; minSize = 0.055f; maxSize = 0.14f; minSpeed = 0.75f; maxSpeed = 1.75f; lifetime = 0.72f;
                break;
            case FallbackFxStyle.SkillE:
                colorA = new Color(0.92f, 0.62f, 1f); colorB = new Color(0.42f, 0.12f, 1f);
                count = 26; minSize = 0.055f; maxSize = 0.14f; minSpeed = 0.75f; maxSpeed = 1.75f; lifetime = 0.72f;
                break;
            case FallbackFxStyle.BossCharge:
                colorA = new Color(0.78f, 0.62f, 1f); colorB = new Color(0.24f, 0.08f, 0.62f);
                count = 28; minSize = 0.055f; maxSize = 0.16f; minSpeed = 0.45f; maxSpeed = 1.25f; lifetime = 1.00f; rises = true;
                break;
            case FallbackFxStyle.BossImminent:
                colorA = new Color(1f, 0.45f, 0.92f); colorB = new Color(0.48f, 0.05f, 0.72f);
                count = 34; minSize = 0.065f; maxSize = 0.19f; minSpeed = 1.1f; maxSpeed = 2.4f; lifetime = 0.72f;
                break;
            case FallbackFxStyle.BossCancel:
                colorA = new Color(0.55f, 1f, 1f); colorB = new Color(0.95f, 0.78f, 0.22f);
                count = 38; minSize = 0.055f; maxSize = 0.18f; minSpeed = 1.5f; maxSpeed = 3.0f; lifetime = 0.64f;
                break;
            case FallbackFxStyle.BossWave:
                colorA = new Color(0.92f, 0.78f, 1f); colorB = new Color(0.30f, 0.04f, 0.68f);
                count = 40; minSize = 0.08f; maxSize = 0.24f; minSpeed = 2.0f; maxSpeed = 4.2f; lifetime = 0.88f;
                break;
            case FallbackFxStyle.BossStagger:
                colorA = new Color(1f, 0.94f, 0.45f); colorB = new Color(0.52f, 0.34f, 0.08f);
                count = 22; minSize = 0.06f; maxSize = 0.16f; minSpeed = 0.8f; maxSpeed = 1.8f; lifetime = 0.62f; rises = true;
                break;
            case FallbackFxStyle.DoppelgangerTransform:
                colorA = new Color(0.86f, 0.52f, 1f); colorB = new Color(0.28f, 0.03f, 0.62f);
                count = 34; minSize = 0.055f; maxSize = 0.18f; minSpeed = 0.55f; maxSpeed = 1.65f; lifetime = 0.82f; rises = true;
                break;
            case FallbackFxStyle.ArcaneImpact:
                colorA = new Color(1f, 0.94f, 0.42f); colorB = new Color(0.72f, 0.34f, 1f);
                count = 30; minSize = 0.06f; maxSize = 0.18f; minSpeed = 1.1f; maxSpeed = 2.8f; lifetime = 0.58f;
                break;
            case FallbackFxStyle.EchoImpact:
                colorA = new Color(0.70f, 0.96f, 1f); colorB = new Color(0.18f, 0.46f, 1f);
                count = 20; minSize = 0.05f; maxSize = 0.14f; minSpeed = 0.8f; maxSpeed = 2.0f; lifetime = 0.50f;
                break;
            default:
                colorA = new Color(1f, 0.92f, 0.45f); colorB = new Color(1f, 0.45f, 0.12f);
                count = 14; minSize = 0.06f; maxSize = 0.16f; minSpeed = 1.0f; maxSpeed = 2.0f; lifetime = 0.45f;
                break;
        }

        count = Mathf.Clamp(Mathf.RoundToInt(count * CombatPresentationSettings.ParticleScale), 4, 56);
        GameObject go = AcquireFallbackParticle();
        go.name = $"FallbackFX_{style}_Pooled";
        go.transform.position = pos + new Vector3(0f, 0.05f, 0f);
        var ps = go.GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.useUnscaledTime = true;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.startSize = 0.1f;
        main.maxParticles = 40;
        main.stopAction = ParticleSystemStopAction.None;

        var emission = ps.emission;
        emission.enabled = false;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = fade;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = GetParticleMaterial(style == FallbackFxStyle.Heal);
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingLayerName = "Default";
        renderer.sortingOrder = 7;

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = rises
                ? new Vector2(Random.Range(-0.45f, 0.45f), Random.Range(0.65f, 1.0f)).normalized
                : Random.insideUnitCircle.normalized;
            if (direction.sqrMagnitude < 0.01f) direction = Vector2.up;

            var emit = new ParticleSystem.EmitParams
            {
                position = Random.insideUnitCircle * (style == FallbackFxStyle.Heal ? 0.27f : 0.12f),
                velocity = (Vector3)(direction * Random.Range(minSpeed, maxSpeed)),
                startColor = Color.Lerp(colorA, colorB, Random.value),
                startSize = Random.Range(minSize, maxSize),
                startLifetime = lifetime * Random.Range(0.72f, 1.08f)
            };
            ps.Emit(emit, 1);
        }

        ps.Play();
        StartCoroutine(ReturnFallbackParticleAfter(go, ps, lifetime + 0.5f));
    }

    private Material GetParticleMaterial(bool heal)
    {
        Material existing = heal ? healParticle : softParticle;
        if (existing != null) return existing;
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = heal ? "Healing Cross" : "Particle Glow",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / size * 2f - Vector2.one;
            float inner = Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.y));
            float outer = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
            float alpha = heal ? Mathf.Clamp01(Mathf.Min(0.26f - inner, 0.87f - outer) * 16f)
                : Mathf.Pow(1f - Mathf.Clamp01(p.magnitude), 1.5f);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        var material = new Material(particleShader) { name = texture.name, mainTexture = texture };
        if (heal) healParticle = material;
        else softParticle = material;
        return material;
    }

    private GameObject AcquireFallbackParticle()
    {
        GameObject go;
        if (fallbackParticlePool.Count > 0)
        {
            go = fallbackParticlePool.Dequeue();
        }
        else
        {
            go = new GameObject("FallbackFX_Pooled");
            go.transform.SetParent(transform, false);
            go.AddComponent<ParticleSystem>();
        }
        go.SetActive(true);
        return go;
    }

    private IEnumerator ReturnFallbackParticleAfter(GameObject go, ParticleSystem particle, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (go == null) yield break;
        if (particle != null)
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ReleasePooledObject(go, fallbackParticlePool, MaxParticlePoolSize);
    }
}

/// <summary>전투 연출 접근성 옵션. 모든 값은 즉시 적용되고 다음 실행에도 유지된다.</summary>
public static class CombatPresentationSettings
{
    private const string DensityKey = "CombatVfxDensity";

    public static int Density
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(DensityKey, 1), 0, 2);
        set { PlayerPrefs.SetInt(DensityKey, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
    }

    public static bool CameraShakeEnabled => Density > 0;
    public static bool FlashEnabled => Density > 0;
    public static bool HitStopEnabled => Density > 0;

    public static float ParticleScale => Density == 0 ? 0.52f : Density == 2 ? 1.28f : 1f;
    public static float MotionScale => Density == 0 ? 0.62f : Density == 2 ? 1.12f : 1f;
    public static float FlashScale => Density == 0 ? 0.58f : Density == 2 ? 1.08f : 1f;
    public static string DensityLabel => Density == 0 ? "절약" : Density == 2 ? "풍부" : "기본";
}
