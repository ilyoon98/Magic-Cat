using UnityEngine;

/// <summary>
/// 3스테이지 — 비전마법사
/// 평타: 직선 방향 금빛 투사체 (TryAttackToward가 처리)
/// 스킬1 [Q]: 순간이동 — 최대 3칸, 충전 최대 2회 (플레이어 턴 2회마다 자동 충전)
/// 스킬2 [E]: 마나탄 — 직선 관통 2데미지
/// 연계: 순간이동 출발 지점에 공간 잔상을 남기고, 같은 턴 마나탄 사용 시
///       잔상에서도 직선 관통 1데미지 마나탄을 추가 발사
/// </summary>
public class ArcanePlayerUnit : PlayerUnit
{
    private bool spatialEchoActive;
    private Vector2Int spatialEchoPos;
    private GameObject spatialEchoVisual;
    private GameObject fadingSpatialEchoVisual;
    private SpriteRenderer spatialEchoRenderer;
    private Vector3 spatialEchoBaseScale;

    public bool HasSpatialEcho => spatialEchoActive;
    public Vector2Int SpatialEchoPos => spatialEchoPos;

    protected override Color AttackColor  => new Color(0.9f, 0.85f, 0.3f); // 금색
    protected override float AttackSpeed  => 14f;
    protected override Sprite[] BasicProjectileFrames =>
        UnitSpriteCache.LoadBoardFrames("Effects/AstralSpark", 8, 48);

    protected override System.Action<Unit> CaptureBasicAttackImpact()
    {
        EffectManager.Instance?.PlaySpellbook(transform.position, false);
        AudioManager.Instance?.PlaySFX("SFX_AstralSpark");
        return base.CaptureBasicAttackImpact();
    }

    protected override System.Action<PlayerUnit> CaptureCharacterResources()
    {
        if (skill1 is not Skill_Teleport blink) return null;
        var charges = blink.CaptureMapEntryCharges();
        return player =>
        {
            if (((ArcanePlayerUnit)player).skill1 is Skill_Teleport skill)
                skill.RestoreMapEntryCharges(charges);
        };
    }

    protected override void Awake()
    {
        base.Awake();
        attackRange = 999; // 사거리 무제한 (TryAttackToward가 방향 탐색 처리)
        skill1 = gameObject.AddComponent<Skill_Teleport>();
        skill2 = gameObject.AddComponent<Skill_ArcaneBlast>();
    }

    /// <summary>턴 시작: 순간이동 충전 회복 판정 (2턴마다 1회)</summary>
    public override void StartTurn()
    {
        base.StartTurn();
        ClearSpatialEchoImmediate();
        if (skill1 is Skill_Teleport teleport)
            teleport.OnPlayerTurnStart();
    }

    public void CreateSpatialEcho(Vector2Int origin, Vector3 departureScale)
    {
        ClearSpatialEchoImmediate();
        spatialEchoPos = origin;
        spatialEchoActive = true;

        var source = GetComponent<SpriteRenderer>();
        if (source == null || source.sprite == null) return;

        spatialEchoVisual = new GameObject("SpatialEchoVisual");
        spatialEchoVisual.transform.position = BoardManager.Instance.GridToWorld(origin);
        spatialEchoBaseScale = departureScale * 0.96f;
        spatialEchoVisual.transform.localScale = spatialEchoBaseScale;
        spatialEchoRenderer = spatialEchoVisual.AddComponent<SpriteRenderer>();
        spatialEchoRenderer.sprite = source.sprite;
        spatialEchoRenderer.flipX = source.flipX;
        spatialEchoRenderer.sortingOrder = source.sortingOrder - 1;
        spatialEchoRenderer.color = new Color(0.38f, 0.82f, 1f, 0.46f);
    }

    public void ConsumeSpatialEcho()
    {
        spatialEchoActive = false;
        if (spatialEchoVisual != null)
            StartCoroutine(FadeSpatialEcho());
    }

    public void RefillTeleportForNewMap()
    {
        if (skill1 is Skill_Teleport teleport)
            teleport.RefillForNewMap();
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (!spatialEchoActive || spatialEchoVisual == null || spatialEchoRenderer == null) return;
        float pulse = (Mathf.Sin(Time.unscaledTime * 5.5f) + 1f) * 0.5f;
        spatialEchoVisual.transform.localScale = spatialEchoBaseScale * Mathf.Lerp(0.94f, 1.05f, pulse);
        spatialEchoVisual.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 2.4f) * 1.8f);
        spatialEchoRenderer.color = new Color(0.38f, 0.82f, 1f, Mathf.Lerp(0.30f, 0.52f, pulse));
    }

    private System.Collections.IEnumerator FadeSpatialEcho()
    {
        GameObject visual = spatialEchoVisual;
        SpriteRenderer renderer = spatialEchoRenderer;
        fadingSpatialEchoVisual = visual;
        spatialEchoVisual = null;
        spatialEchoRenderer = null;

        yield return new WaitForSecondsRealtime(0.28f);
        const float duration = 0.22f;
        float elapsed = 0f;
        Vector3 startScale = visual != null ? visual.transform.localScale : Vector3.one;
        while (visual != null && renderer != null && elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            visual.transform.localScale = startScale * Mathf.Lerp(1f, 1.22f, t);
            renderer.color = new Color(0.38f, 0.82f, 1f, (1f - t) * 0.42f);
            yield return null;
        }
        if (visual != null) Destroy(visual);
        if (fadingSpatialEchoVisual == visual) fadingSpatialEchoVisual = null;
    }

    internal void ClearSpatialEchoImmediate()
    {
        spatialEchoActive = false;
        if (spatialEchoVisual != null) Destroy(spatialEchoVisual);
        if (fadingSpatialEchoVisual != null) Destroy(fadingSpatialEchoVisual);
        spatialEchoVisual = null;
        fadingSpatialEchoVisual = null;
        spatialEchoRenderer = null;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        ClearSpatialEchoImmediate();
    }

    /// <summary>비전 평타 — 도착한 투사체의 피해와 작은 별빛을 같은 시점에 표시한다.</summary>
    public override void Attack(Unit target)
    {
        if (target == null || !target.IsAlive) return;
        Vector3 position = target.transform.position;
        target.TakeDamage(attackDamage);
        EffectManager.Instance?.PlayStarSpark(position);
    }
}
