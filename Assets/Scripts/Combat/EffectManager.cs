using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// ToonFX 이펙트를 위치에 스폰하는 매니저
/// </summary>
public class EffectManager : MonoBehaviour, IEnemyPresentationEffects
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
    public void PlayPlayerTransformation(Vector3 pos) =>
        Spawn(palette?.transformation, pos, FallbackFxStyle.PlayerDefeat);
    public void PlayBlood(Vector3 pos)      => Spawn(palette?.hit, pos, FallbackFxStyle.Blood, 1.52f, 1.85f);

    public void PlayEnemyHit(Vector3 position, bool critical)
    {
        if (critical) PlayCritical(position);
        else PlayBlood(position);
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

    public void PlayEnemyDefeat(Vector3 pos, bool boss) =>
        StartCoroutine(AnimateEnemyDefeat(pos, boss));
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
    public void PlaySkillCast(Vector3 pos, int skillIndex)
    {
        Color color = skillIndex == 1 ? new Color(0.54f, 0.89f, 1f) : new Color(0.81f, 0.59f, 1f);
        Vector3 source = pos + Vector3.up * 0.13f;
        for (int side = -1; side <= 1; side += 2)
            StartCoroutine(AnimateAttackStreak(source, source + new Vector3(side * 0.28f, 0.61f, 0f),
                color, false, 0.20f));
    }
    public void PlayBossCharge(Vector3 pos)    => Spawn(palette?.ritual, pos, FallbackFxStyle.BossCharge, 1.6f);
    public void PlayBossImminent(Vector3 pos)  => Spawn(palette?.ritual, pos, FallbackFxStyle.BossImminent, 2.1f);
    public void PlayBossCancel(Vector3 pos)
    {
        Spawn(null, pos, FallbackFxStyle.BossCancel);
        StartCoroutine(AnimateBossCancel(pos));
    }
    public void PlayBossWave(Vector3 pos)      => Spawn(palette?.ritual, pos, FallbackFxStyle.BossWave, 2.0f);
    public void PlayBossBoardWave(Vector3 origin, List<Vector3> exposedTiles,
        List<Vector3> shelteredTiles)
    {
        PlayBossWave(origin);
        StartCoroutine(AnimateBossBoardWave(origin, exposedTiles, shelteredTiles));
    }
    public void PlayBossStagger(Vector3 pos)   => Spawn(null, pos, FallbackFxStyle.BossStagger);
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
        SpawnFallback(from, FallbackFxStyle.SkillQ);
        SpawnFallback(to, FallbackFxStyle.SkillQ);
        SpawnImpactAccent(from, FallbackFxStyle.SkillQ);
        SpawnImpactAccent(to, FallbackFxStyle.SkillQ);
        StartCoroutine(AnimateAttackStreak(from, to, new Color(0.36f, 0.88f, 1f, 0.72f), false));
        ShowImpactFlash(new Color(0.28f, 0.82f, 1f, 0.08f), 0.24f);

        if (sourceRenderer != null && sourceRenderer.sprite != null)
            StartCoroutine(AnimateTeleportGhost(
                from, sourceRenderer.sprite, sourceRenderer.color, sourceRenderer.flipX,
                sourceRenderer.sortingOrder, sourceScale));
    }

    public void PlayArcaneImpact(Vector3 pos, bool echo)
    {
        Spawn(palette?.arcane, pos, echo ? FallbackFxStyle.EchoImpact : FallbackFxStyle.ArcaneImpact,
            echo ? 1.08f : 1.5f, 1.4f);
        Color spark = echo ? new Color(0.42f, 0.82f, 1f) : new Color(0.96f, 0.79f, 0.32f);
        float radius = echo ? 0.49f : 0.79f;
        foreach (Vector3 direction in new[] { Vector3.up, Vector3.left, Vector3.down, Vector3.right })
            StartCoroutine(AnimateAttackStreak(pos, pos + direction * radius, spark, !echo, 0.20f));
    }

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
                StartCoroutine(AnimatePrismBeam(from, to));
                break;
            case EnemyAttackVisual.MartenArc:
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(-0.07f, 0.12f),
                    GetImpactColor("EclipseMarten"), false, 0f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0.07f, -0.10f),
                    new Color(1f, 0.66f, 0.36f, 0.84f), false, 0.046f));
                break;
            case EnemyAttackVisual.OwlPulse:
                StartCoroutine(AnimateAttackStreak(from, to, GetImpactColor("ChronoOwl"), false));
                StartCoroutine(AnimateImpactAccent(from, GetImpactColor("ChronoOwl"), 1.04f, false, collapse: true));
                break;
            case EnemyAttackVisual.DoppelgangerBeam:
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(-0.035f, 0f),
                    new Color(0.74f, 0.24f, 1f, 0.92f), true, 0f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0.035f, 0f),
                    new Color(0.30f, 0.86f, 1f, 0.78f), false, 0.045f));
                StartCoroutine(AnimateImpactAccent(to, new Color(0.70f, 0.28f, 1f), 0.94f, false));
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

    public void PlayEnemySpawnVisual(EnemyAttackVisual visual, Vector3 pos)
    {
        switch (visual)
        {
            case EnemyAttackVisual.SmallSlimePounce:
                TryPlayEnemyPixelHit(EnemyArchetype.SlimeSplashFrames, pos + Vector3.down * 0.32f, false);
                break;
            case EnemyAttackVisual.StarMothPrism:
                SpawnFallback(pos, FallbackFxStyle.SkillQ);
                StartCoroutine(AnimateImpactAccent(pos, new Color(0.38f, 1f, 0.88f), 0.96f, false));
                break;
            case EnemyAttackVisual.DoppelgangerBeam:
                SpawnFallback(pos, FallbackFxStyle.DoppelgangerTransform);
                StartCoroutine(AnimateImpactAccent(pos, new Color(0.72f, 0.28f, 1f), 1.02f, false));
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
                SpawnFallback(pos, FallbackFxStyle.SkillE);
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
                SpawnFallback(from, FallbackFxStyle.DoppelgangerTransform);
                SpawnFallback(to, FallbackFxStyle.DoppelgangerTransform);
                StartCoroutine(AnimateImpactAccent(to, new Color(0.70f, 0.30f, 1f), 0.86f, false));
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

    public void PlayElementPlacement(Vector3 pos, ElementalPlayerUnit.Element element)
    {
        (GameObject prefab, FallbackFxStyle style) = GetElementEffect(element);
        if (!PlayPrefab(prefab, pos, 1.32f, 1.4f)) SpawnFallback(pos, style);
        StartCoroutine(AnimateElementSigil(pos, GetElementColor(element)));
    }

    public void PlayElementShift(Vector3 pos, ElementalPlayerUnit.Element from,
        ElementalPlayerUnit.Element to)
    {
        StartCoroutine(AnimateElementShift(pos, from, to));
    }

    private (GameObject prefab, FallbackFxStyle style) GetElementEffect(ElementalPlayerUnit.Element element) =>
        element switch
        {
            ElementalPlayerUnit.Element.Fire => (palette?.fire, FallbackFxStyle.Fire),
            ElementalPlayerUnit.Element.Earth => (palette?.earth, FallbackFxStyle.Earth),
            ElementalPlayerUnit.Element.Wood => (palette?.wood, FallbackFxStyle.Wood),
            _ => (palette?.water, FallbackFxStyle.Water)
        };

    public void PlayBlackMagicLine(Vector3 from, Vector3 to, bool empowered, int lane)
    {
        Vector3 direction = (to - from).normalized;
        if (direction == Vector3.zero) return;
        Color core = empowered
            ? new Color(0.93f, 0.44f, 1f, 1f)
            : new Color(0.74f, 0.31f, 1f, 0.97f);
        Vector2 edge = new Vector2(-direction.y, direction.x) * 0.10f;
        StartCoroutine(AnimateOffsetStreak(from, to, -edge, new Color(0.30f, 0.06f, 0.65f, 0.85f), true, 0f));
        StartCoroutine(AnimateAttackStreak(from, to, core, true, 0.30f, 0.33f));
        StartCoroutine(AnimateOffsetStreak(from, to, edge, new Color(0.98f, 0.75f, 1f, 0.91f), false, 0.035f));
        if (lane == 0) PlayBlackMagicBurst(from);
    }

    public void PlayBlackMagicBurst(Vector3 pos)
    {
        if (!PlayPrefab(palette?.ritual, pos, 1.22f, 1.6f)) SpawnFallback(pos, FallbackFxStyle.SkillE);
    }
    public void PlayHolyGroundPlacement(Vector3 pos, int order, bool empowered)
    {
        StartCoroutine(AnimateDelayedHolySigil(pos, Mathf.Max(0, order) * 0.045f, empowered));
    }

    private static Color GetElementColor(ElementalPlayerUnit.Element element)
    {
        return element switch
        {
            ElementalPlayerUnit.Element.Fire => new Color(1f, 0.32f, 0.08f),
            ElementalPlayerUnit.Element.Earth => new Color(0.88f, 0.66f, 0.22f),
            ElementalPlayerUnit.Element.Wood => new Color(0.24f, 0.92f, 0.34f),
            _ => new Color(0.20f, 0.68f, 1f)
        };
    }

    private IEnumerator AnimateElementSigil(Vector3 pos, Color color)
    {
        Vector3[] directions = { Vector3.up, Vector3.right, Vector3.down, Vector3.left };
        for (int i = 0; i < directions.Length; i++)
        {
            Vector3 edge = pos + directions[i] * 0.33f;
            StartCoroutine(AnimateAttackStreak(edge, pos, new Color(color.r, color.g, color.b, 0.72f), false));
        }
        yield return null;
    }

    private IEnumerator AnimateElementShift(Vector3 pos, ElementalPlayerUnit.Element from, ElementalPlayerUnit.Element to)
    {
        Color fading = GetElementColor(from);
        for (int side = -1; side <= 1; side += 2)
            StartCoroutine(AnimateAttackStreak(pos + new Vector3(side * 0.40f, 0.17f, 0f), pos, fading, false));
        yield return new WaitForSecondsRealtime(0.08f);
        var next = GetElementEffect(to);
        if (!PlayPrefab(next.prefab, pos, 0.78f, 1.65f)) SpawnFallback(pos, next.style);
    }

    private IEnumerator AnimateDelayedHolySigil(Vector3 pos, float delay, bool empowered)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Color color = empowered
            ? new Color(1f, 0.90f, 0.38f)
            : new Color(0.68f, 0.94f, 1f);
        StartCoroutine(AnimateImpactAccent(pos, color, empowered ? 1.04f : 0.84f, false));
        SpawnFallback(pos, FallbackFxStyle.Heal);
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

    private IEnumerator AnimateGroundQuake(Vector3 from, Vector3 to)
    {
        float fistOffset = Mathf.Clamp(to.x - from.x, -1f, 1f) * 0.12f;
        Vector3 center = from + new Vector3(fistOffset, -0.33f, 0f);
        StartCoroutine(AnimateImpactAccent(center, new Color(0.86f, 0.56f, 0.22f), 1.42f, false));
        yield return new WaitForSeconds(0.045f);
        StartCoroutine(AnimateImpactAccent(to, new Color(1f, 0.78f, 0.32f), 1.08f, false));
        StartCoroutine(AnimateAttackStreak(from, to, new Color(0.42f, 0.22f, 0.08f, 0.78f), true));
    }

    private IEnumerator AnimateEnemyDefeat(Vector3 pos, bool boss)
    {
        StartCoroutine(AnimateImpactAccent(pos, new Color(1f, 0.93f, 0.64f), boss ? 1.10f : 0.72f, false));
        yield return new WaitForSecondsRealtime(0.065f);
        StartCoroutine(AnimateImpactAccent(pos, new Color(1f, 0.70f, 0.24f, 0.72f),
            boss ? 1.48f : 0.98f, false));
    }

    private IEnumerator AnimateBossCancel(Vector3 pos)
    {
        StartCoroutine(AnimateImpactAccent(pos, new Color(0.78f, 0.39f, 1f, 0.88f),
            1.55f, false, collapse: true));
        yield return new WaitForSecondsRealtime(0.075f);
        StartCoroutine(AnimateImpactAccent(pos, new Color(0.48f, 1f, 0.90f), 1.22f, true));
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
                    Vector3 direction = (cell.position - origin).normalized;
                    StartCoroutine(AnimateAttackStreak(cell.position - direction * 0.44f, cell.position + direction * 0.44f,
                        new Color(0.81f, 0.39f, 1f, 0.95f), true, 0.29f, 0.43f));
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
        yield return new WaitForSecondsRealtime(duration);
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
            elapsed += Time.unscaledDeltaTime;
            float falloff = 1f - Mathf.Clamp01(elapsed / duration);
            float oscillation = elapsed * 84f;
            Vector2 offset = (axis * Mathf.Cos(oscillation) + cross * (0.30f * Mathf.Sin(oscillation * 1.19f)))
                * (strength * falloff * falloff);
            shakeCamera.transform.position = cameraRestPosition + new Vector3(offset.x, offset.y, 0f);
            yield return null;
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
        GameObject go = attackStreakPool.Count > 0
            ? attackStreakPool.Dequeue()
            : CreateAttackStreakObject();
        go.SetActive(true);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);

        var renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = GetAttackStreakSprite();
        renderer.color = color;
        renderer.sortingOrder = 9;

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
