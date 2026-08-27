using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// ToonFX 이펙트를 위치에 스폰하는 매니저
/// </summary>
public class EffectManager : MonoBehaviour
{
    private enum FallbackFxStyle
    {
        Attack, Critical, Explosion, Heal,
        Fire, Water, Earth, Wood, PlayerHit, Blood, SkillQ, SkillE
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
    public GameObject fxBlood;       // Blood — 적 피격

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        LoadEffects();
    }

    private void LoadEffects()
    {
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
    public void PlayBlood(Vector3 pos)      => Spawn(fxBlood, pos, FallbackFxStyle.Blood);
    public void PlaySkillCast(Vector3 pos, int skillIndex) =>
        Spawn(null, pos, skillIndex == 1 ? FallbackFxStyle.SkillQ : FallbackFxStyle.SkillE);

    private void Spawn(GameObject prefab, Vector3 pos, FallbackFxStyle fallbackStyle)
    {
        // AssetDatabase를 사용할 수 없는 플레이어 빌드에서도 피드백이 사라지지 않게 한다.
        if (prefab == null)
        {
            SpawnFallback(pos, fallbackStyle);
            return;
        }

        var go = Instantiate(prefab, pos, Quaternion.identity);

        // 루트 파티클에만 stopAction 설정 (sub-emitter에는 금지)
        var rootPs = go.GetComponent<ParticleSystem>();
        if (rootPs != null)
        {
            var main = rootPs.main;
            main.loop       = false;
            main.stopAction = ParticleSystemStopAction.Destroy;
        }

        // ── 모든 파티클 렌더러를 타일·유닛 위로 올림 ──────────────────────
        // 타일 Inner sortingOrder=1, 유닛=5, DamagePopup=20
        // 이펙트는 유닛 바로 위(6)에 렌더링
        foreach (var pr in go.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            pr.sortingLayerName = "Default";
            pr.sortingOrder     = 6;
        }

        // 안전망: 최대 지속 시간 후 강제 제거
        Destroy(go, 3f);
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
            case FallbackFxStyle.Blood:
                colorA = new Color(1f, 0.24f, 0.22f); colorB = new Color(0.45f, 0.02f, 0.04f);
                count = 14; minSize = 0.06f; maxSize = 0.15f; minSpeed = 0.8f; maxSpeed = 1.8f; lifetime = 0.50f;
                break;
            case FallbackFxStyle.SkillQ:
                colorA = new Color(0.58f, 0.95f, 1f); colorB = new Color(0.12f, 0.48f, 1f);
                count = 26; minSize = 0.055f; maxSize = 0.14f; minSpeed = 0.75f; maxSpeed = 1.75f; lifetime = 0.72f;
                break;
            case FallbackFxStyle.SkillE:
                colorA = new Color(0.92f, 0.62f, 1f); colorB = new Color(0.42f, 0.12f, 1f);
                count = 26; minSize = 0.055f; maxSize = 0.14f; minSpeed = 0.75f; maxSpeed = 1.75f; lifetime = 0.72f;
                break;
            default:
                colorA = new Color(1f, 0.92f, 0.45f); colorB = new Color(1f, 0.45f, 0.12f);
                count = 14; minSize = 0.06f; maxSize = 0.16f; minSpeed = 1.0f; maxSpeed = 2.0f; lifetime = 0.45f;
                break;
        }

        var go = new GameObject($"FallbackFX_{style}");
        go.transform.position = pos + new Vector3(0f, 0.05f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.startSize = 0.1f;
        main.maxParticles = 40;
        main.stopAction = ParticleSystemStopAction.Destroy;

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
        Destroy(go, lifetime + 0.5f);
    }
}
