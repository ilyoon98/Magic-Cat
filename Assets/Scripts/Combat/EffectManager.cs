using UnityEngine;
using System.Collections;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// ToonFX 이펙트를 위치에 스폰하는 매니저
/// </summary>
public class EffectManager : MonoBehaviour
{
    public enum EnemyAttackVisual
    {
        Generic,
        GoblinSlash,
        ShadowClaw,
        StarMothPrism,
        DoppelgangerBeam,
        GolemQuake,
        CentaurusCharge,
        ArchmageRitual
    }

    private enum FallbackFxStyle
    {
        Attack, Critical, Explosion, Heal,
        Fire, Water, Earth, Wood, PlayerHit, PlayerDefeat, Blood, Trap, SkillQ, SkillE,
        BossCharge, BossImminent, BossCancel, BossWave, BossStagger,
        DoppelgangerTransform, ArcaneImpact, EchoImpact
    }

    public static EffectManager Instance { get; private set; }

    // 이펙트 프리팹 참조
    public GameObject fxPunchNormal;
    public GameObject fxPunchCritical;
    public GameObject fxExplosion;
    public GameObject fxHeal;
    public GameObject fxFireHit;
    public GameObject fxWaterHit;
    public GameObject fxEarthHit;
    public GameObject fxWoodHit;
    public GameObject fxPlayerHit;   // HeartsPinkExplosion — 플레이어 피격
    public GameObject fxPlayerTransform; // PoofExplosionDark — 패배 변신
    public GameObject fxBlood;       // Blood — 적 피격

    private Coroutine cameraShakeRoutine;
    private Camera shakeCamera;
    private Vector3 cameraRestPosition;
    private Coroutine hitStopRoutine;
    private float hitStopRestoreScale = 1f;
    private static Sprite impactRingSprite;
    private static Sprite attackStreakSprite;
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
        LoadEffects();
    }

    private void OnDisable()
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

    private void LoadEffects()
    {
        // 패배 변신은 실제 플레이어 빌드에서도 사용하므로 Resources에서 우선 로드한다.
        fxPlayerTransform = Resources.Load<GameObject>("Effects/PoofExplosionDark");
#if UNITY_EDITOR
        // 경로 prefix
        const string P = "Assets/ToonFX/Prefabs/";
        fxPunchNormal   = Load(P + "Punches/PunchNormal.prefab");
        fxPunchCritical = Load(P + "Punches/PunchCritical.prefab");
        fxExplosion     = Load(P + "Explosions/ExplosionBig.prefab");
        fxHeal          = Load(P + "Hearts/HeartsPink.prefab");
        fxFireHit       = Load(P + "Fire/New/FireRed.prefab");
        fxWaterHit      = Load(P + "Water and Bubbles/BubbleBlast.prefab");
        fxEarthHit      = Load(P + "Explosions/ExplosionSimple.prefab");
        fxWoodHit       = Load(P + "Splat/SplatGreen.prefab");
        // 피격에 하트가 터지면 회복으로 오해하기 쉬우므로 타격 계열을 사용한다.
        fxPlayerHit     = Load(P + "Punches/PunchNormal.prefab");
        fxBlood         = Load(P + "Blood/Blood.prefab");
        if (fxPlayerTransform == null)
            fxPlayerTransform = Load(P + "Explosions/PoofExplosionDark.prefab");
#endif
    }

#if UNITY_EDITOR
    private static GameObject Load(string path)
    {
        var go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (go == null) Debug.LogWarning($"[EffectManager] 프리팹 없음: {path}");
        return go;
    }
#endif

    public void PlayAttack(Vector3 pos)     => Spawn(fxPunchNormal, pos, FallbackFxStyle.Attack);
    public void PlayCritical(Vector3 pos)   => Spawn(fxPunchCritical, pos, FallbackFxStyle.Critical);
    public void PlayExplosion(Vector3 pos)  => Spawn(fxExplosion, pos, FallbackFxStyle.Explosion);
    public void PlayHeal(Vector3 pos)       => Spawn(fxHeal, pos, FallbackFxStyle.Heal);
    public void PlayFireHit(Vector3 pos)    => Spawn(fxFireHit, pos, FallbackFxStyle.Fire);
    public void PlayWaterHit(Vector3 pos)   => Spawn(fxWaterHit, pos, FallbackFxStyle.Water);
    public void PlayEarthHit(Vector3 pos)   => Spawn(fxEarthHit, pos, FallbackFxStyle.Earth);
    public void PlayWoodHit(Vector3 pos)    => Spawn(fxWoodHit, pos, FallbackFxStyle.Wood);
    public void PlayPlayerHit(Vector3 pos)  => Spawn(fxPlayerHit, pos, FallbackFxStyle.PlayerHit);
    public void PlayPlayerDefeat(Vector3 pos) => Spawn(null, pos, FallbackFxStyle.PlayerDefeat);
    public void PlayPlayerTransformation(Vector3 pos) =>
        Spawn(fxPlayerTransform, pos, FallbackFxStyle.PlayerDefeat);
    public void PlayBlood(Vector3 pos)      => Spawn(fxBlood, pos, FallbackFxStyle.Blood);
    public void PlayEnemyDefeat(Vector3 pos, bool boss) =>
        StartCoroutine(AnimateEnemyDefeat(pos, boss));
    public void PlayTrap(Vector3 pos)       => Spawn(null, pos, FallbackFxStyle.Trap);
    public void PlaySkillCast(Vector3 pos, int skillIndex) =>
        Spawn(null, pos, skillIndex == 1 ? FallbackFxStyle.SkillQ : FallbackFxStyle.SkillE);
    public void PlayBossCharge(Vector3 pos)    => Spawn(null, pos, FallbackFxStyle.BossCharge);
    public void PlayBossImminent(Vector3 pos)  => Spawn(null, pos, FallbackFxStyle.BossImminent);
    public void PlayBossCancel(Vector3 pos)
    {
        Spawn(null, pos, FallbackFxStyle.BossCancel);
        StartCoroutine(AnimateBossCancel(pos));
    }
    public void PlayBossWave(Vector3 pos)      => Spawn(null, pos, FallbackFxStyle.BossWave);
    public void PlayBossBoardWave(Vector3 origin, List<Vector3> exposedTiles,
        List<Vector3> shelteredTiles)
    {
        Spawn(null, origin, FallbackFxStyle.BossWave);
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

    public void PlayArcaneImpact(Vector3 pos, bool echo) =>
        Spawn(null, pos, echo ? FallbackFxStyle.EchoImpact : FallbackFxStyle.ArcaneImpact);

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
            case EnemyAttackVisual.ShadowClaw:
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(-0.05f, 0.10f),
                    new Color(0.76f, 0.24f, 1f, 0.92f), false, 0f));
                StartCoroutine(AnimateOffsetStreak(from, to, Vector2.zero,
                    new Color(0.30f, 0.04f, 0.48f, 0.92f), false, 0.028f));
                StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0.05f, -0.10f),
                    new Color(0.92f, 0.60f, 1f, 0.78f), false, 0.056f));
                break;
            case EnemyAttackVisual.StarMothPrism:
                StartCoroutine(AnimatePrismBeam(from, to));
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
            default:
                StartCoroutine(AnimateAttackStreak(from, to, new Color(1f, 0.42f, 0.18f, 0.88f), false));
                break;
        }
    }

    public static EnemyAttackVisual ResolveEnemyVisual(EnemyUnit enemy)
    {
        if (enemy is GoblinUnit) return EnemyAttackVisual.GoblinSlash;
        if (enemy is ShadowHandUnit) return EnemyAttackVisual.ShadowClaw;
        if (enemy is StarMothUnit) return EnemyAttackVisual.StarMothPrism;
        if (enemy is DoppelgangerUnit) return EnemyAttackVisual.DoppelgangerBeam;
        if (enemy is GolemUnit) return EnemyAttackVisual.GolemQuake;
        if (enemy is CentaurusUnit) return EnemyAttackVisual.CentaurusCharge;
        if (enemy is ArchmageUnit) return EnemyAttackVisual.ArchmageRitual;
        return EnemyAttackVisual.Generic;
    }

    public void PlayEnemySpawnVisual(EnemyAttackVisual visual, Vector3 pos)
    {
        switch (visual)
        {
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
        FallbackFxStyle style = element switch
        {
            ElementalPlayerUnit.Element.Fire => FallbackFxStyle.Fire,
            ElementalPlayerUnit.Element.Earth => FallbackFxStyle.Earth,
            ElementalPlayerUnit.Element.Wood => FallbackFxStyle.Wood,
            _ => FallbackFxStyle.Water
        };
        SpawnFallback(pos, style);
        Color color = GetElementColor(element);
        StartCoroutine(AnimateImpactAccent(pos, color, 0.92f, false));
        StartCoroutine(AnimateElementSigil(pos, color));
    }

    public void PlayElementShift(Vector3 pos, ElementalPlayerUnit.Element from,
        ElementalPlayerUnit.Element to)
    {
        StartCoroutine(AnimateElementShift(pos, GetElementColor(from), GetElementColor(to)));
    }

    public void PlayBlackMagicLine(Vector3 from, Vector3 to, bool empowered, int lane)
    {
        float laneOffset = lane * 0.045f;
        Color core = empowered
            ? new Color(0.94f, 0.22f, 1f, 0.98f)
            : new Color(0.58f, 0.16f, 0.92f, 0.92f);
        StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, laneOffset), core, empowered, lane * 0.025f));
        StartCoroutine(AnimateOffsetStreak(from, to, new Vector2(0f, laneOffset + 0.04f),
            new Color(0.18f, 0.02f, 0.30f, 0.74f), false, lane * 0.025f + 0.02f));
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

    private IEnumerator AnimateElementShift(Vector3 pos, Color from, Color to)
    {
        StartCoroutine(AnimateImpactAccent(pos, from, 0.72f, false));
        yield return new WaitForSeconds(0.07f);
        StartCoroutine(AnimateImpactAccent(pos, Color.Lerp(from, to, 0.5f), 0.94f, false));
        yield return new WaitForSeconds(0.07f);
        StartCoroutine(AnimateImpactAccent(pos, to, 1.14f, false));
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
        Vector3 center = Vector3.Lerp(from, to, 0.62f);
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
        var exposed = exposedTiles ?? new List<Vector3>();
        var sheltered = shelteredTiles ?? new List<Vector3>();
        exposed.Sort((a, b) => Vector3.Distance(origin, a).CompareTo(Vector3.Distance(origin, b)));

        // 중심에서 번지는 3중 파문. 이후 타일 점등 순서와 같은 방향감을 만든다.
        for (int ring = 0; ring < 3; ring++)
        {
            StartCoroutine(AnimateImpactAccent(origin,
                new Color(0.82f, 0.46f, 1f, 0.88f - ring * 0.16f),
                1.25f + ring * 0.52f, false));
            yield return new WaitForSeconds(0.055f);
        }

        float lastDistance = -1f;
        int batchCount = 0;
        foreach (Vector3 tilePos in exposed)
        {
            float distance = Vector3.Distance(origin, tilePos);
            if (lastDistance >= 0f && distance - lastDistance > 0.18f)
            {
                yield return new WaitForSeconds(0.025f);
                batchCount = 0;
            }

            Color pulse = (Mathf.RoundToInt(tilePos.x + tilePos.y) & 1) == 0
                ? new Color(0.74f, 0.28f, 1f)
                : new Color(0.96f, 0.58f, 1f);
            StartCoroutine(AnimateImpactAccent(tilePos, pulse, 0.78f, false));
            lastDistance = distance;
            batchCount++;
            if (batchCount >= 7)
            {
                batchCount = 0;
                yield return null;
            }
        }

        // 기둥 뒤 안전 칸은 공격색과 반대되는 청록 테두리로 잠시 고정해 차폐 성공을 읽게 한다.
        yield return new WaitForSeconds(0.06f);
        foreach (Vector3 tilePos in sheltered)
        {
            StartCoroutine(AnimateImpactAccent(tilePos, new Color(0.28f, 0.94f, 1f), 0.66f, false));
            yield return null;
        }
    }

    private void Spawn(GameObject prefab, Vector3 pos, FallbackFxStyle fallbackStyle)
    {
        PlayImpactFeedback(fallbackStyle);
        SpawnImpactAccent(pos, fallbackStyle);

        // AssetDatabase를 사용할 수 없는 플레이어 빌드에서도 피드백이 사라지지 않게 한다.
        if (prefab == null)
        {
            SpawnFallback(pos, fallbackStyle);
            return;
        }

        var go = AcquirePrefabEffect(prefab);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.identity;

        // 루트 파티클에만 stopAction 설정 (sub-emitter에는 금지)
        var rootPs = go.GetComponent<ParticleSystem>();
        if (rootPs != null)
        {
            var main = rootPs.main;
            main.loop       = false;
            main.stopAction = ParticleSystemStopAction.None;
        }

        // ── 모든 파티클 렌더러를 타일·유닛 위로 올림 ──────────────────────
        // 타일 Inner sortingOrder=1, 유닛=5, DamagePopup=20
        // 이펙트는 유닛 바로 위(6)에 렌더링
        foreach (var pr in go.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            pr.sortingLayerName = "Default";
            pr.sortingOrder     = 6;
        }

        foreach (var particle in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particle.Play(true);
        }

        // 안전망: 최대 지속 시간 후 풀로 반환
        StartCoroutine(ReturnPrefabEffectAfter(prefab, go, 3f));
    }

    private GameObject AcquirePrefabEffect(GameObject prefab)
    {
        if (!prefabPools.TryGetValue(prefab, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            prefabPools[prefab] = pool;
        }

        GameObject instance = pool.Count > 0 ? pool.Dequeue() : Instantiate(prefab);
        instance.SetActive(true);
        return instance;
    }

    private IEnumerator ReturnPrefabEffectAfter(GameObject prefab, GameObject instance, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (instance == null) yield break;
        foreach (var particle in instance.GetComponentsInChildren<ParticleSystem>(true))
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        instance.SetActive(false);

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
                ShowImpactFlash(new Color(0.95f, 0.10f, 0.22f, 0.17f), 0.25f);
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

    private void StartCameraShake(float duration, float strength)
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
        cameraShakeRoutine = StartCoroutine(CameraShake(duration, strength));
    }

    private IEnumerator CameraShake(float duration, float strength)
    {
        float elapsed = 0f;
        while (elapsed < duration && shakeCamera != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float falloff = 1f - Mathf.Clamp01(elapsed / duration);
            Vector2 offset = Random.insideUnitCircle * strength * falloff;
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
                color = new Color(1f, 0.94f, 0.58f); size = 1.05f; slash = true; break;
            case FallbackFxStyle.Explosion:
                color = new Color(1f, 0.38f, 0.10f); size = 1.22f; slash = false; break;
            case FallbackFxStyle.Heal:
                color = new Color(0.46f, 1f, 0.68f, 0.86f); size = 0.94f; slash = false; break;
            case FallbackFxStyle.PlayerHit:
                color = new Color(1f, 0.30f, 0.22f); size = 0.88f; slash = true; break;
            case FallbackFxStyle.PlayerDefeat:
                color = new Color(0.78f, 0.42f, 1f); size = 1.34f; slash = false; break;
            case FallbackFxStyle.Blood:
                color = new Color(1f, 0.64f, 0.32f, 0.78f); size = 0.68f; slash = true; break;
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
                : Mathf.Lerp(size * 0.24f, size, eased);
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

    private static GameObject CreateImpactAccentObject()
    {
        var root = new GameObject("CombatImpactAccent_Pooled");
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

    private IEnumerator AnimateAttackStreak(Vector3 from, Vector3 to, Color color, bool heavy)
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

        const float duration = 0.13f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float extension = Mathf.Lerp(0.35f, 1f, 1f - Mathf.Pow(1f - t, 3f));
            float width = (heavy ? 0.24f : 0.14f) * Mathf.Sin(t * Mathf.PI);
            // 궤적의 시작을 시전자 쪽에 두고 가장 밝을 때 대상 쪽으로 뻗게 한다.
            go.transform.position = Vector3.Lerp(from, to, extension * 0.5f);
            go.transform.localScale = new Vector3(distance * extension, width, 1f);
            renderer.color = new Color(color.r, color.g, color.b, color.a * (1f - t));
            yield return null;
        }
        ReleasePooledObject(go, attackStreakPool, MaxSpritePoolSize);
    }

    private static GameObject CreateAttackStreakObject()
    {
        var go = new GameObject("CombatAttackStreak_Pooled");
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
                count = 18; minSize = 0.06f; maxSize = 0.14f; minSpeed = 0.7f; maxSpeed = 1.4f; lifetime = 0.78f; rises = true;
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
        main.simulationSpace = ParticleSystemSimulationSpace.World;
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
                position = Random.insideUnitCircle * 0.12f,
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
    private const string ShakeKey = "CombatCameraShake";
    private const string FlashKey = "CombatScreenFlash";
    private const string HitStopKey = "CombatHitStop";

    public static int Density
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(DensityKey, 1), 0, 2);
        set { PlayerPrefs.SetInt(DensityKey, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
    }

    public static bool CameraShakeEnabled
    {
        get => PlayerPrefs.GetInt(ShakeKey, 1) == 1;
        set { PlayerPrefs.SetInt(ShakeKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool FlashEnabled
    {
        get => PlayerPrefs.GetInt(FlashKey, 1) == 1;
        set { PlayerPrefs.SetInt(FlashKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool HitStopEnabled
    {
        get => PlayerPrefs.GetInt(HitStopKey, 1) == 1;
        set { PlayerPrefs.SetInt(HitStopKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static float ParticleScale => Density == 0 ? 0.52f : Density == 2 ? 1.28f : 1f;
    public static float MotionScale => Density == 0 ? 0.62f : Density == 2 ? 1.12f : 1f;
    public static float FlashScale => Density == 0 ? 0.58f : Density == 2 ? 1.08f : 1f;
    public static string DensityLabel => Density == 0 ? "절약" : Density == 2 ? "풍부" : "기본";
}
