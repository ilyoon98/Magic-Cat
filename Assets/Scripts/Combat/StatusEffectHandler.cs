using UnityEngine;

/// <summary>
/// 상태이상 관리
///   화상(DoT)  — ApplyBurn(damage, turns)
///   전도       — ApplyConductive() : 다음 원소 바닥 효과 2배 (1회 소비)
///
/// 이동봉쇄(스턴/속박)는 호출부가 없어 제거했다. 다시 넣을 때 주의할 점:
/// TickEffects()는 적이 행동하기 **직전**(RunEnemyTurn)에 돌기 때문에,
/// 감소를 여기에 두면 1턴짜리 봉쇄가 대상이 움직이기 전에 풀려 효과가 0이 된다.
/// 감소 시점은 "해당 유닛이 행동한 뒤"여야 한다.
/// </summary>
public class StatusEffectHandler : MonoBehaviour
{
    private Unit unit;
    private UnitStatusDisplay statusDisplay;

    // 화상 (DoT)
    private int burnDamage;
    private int burnTurns;

    // 전도 (1회용 — 다음 바닥 원소 효과 2배)
    private bool conductive;
    public bool IsConductive => conductive;

    private void Awake()
    {
        unit = GetComponent<Unit>();
    }

    private void OnEnable()
    {
        if (burnTurns > 0) SetStatusMarker(UnitStatusDisplay.Kind.Burn, true, animate: false);
        if (conductive) SetStatusMarker(UnitStatusDisplay.Kind.Conductive, true, animate: false);
        if (unit is ArchmageUnit archmage && archmage.IsStaggered)
            SetStatusMarker(UnitStatusDisplay.Kind.Stagger, true, animate: false);
    }

    private void OnDisable() => ClearStatusVisuals();

    internal (int BurnDamage, int BurnTurns, bool Conductive) CaptureMapEntryEffects() =>
        (burnDamage, burnTurns, conductive);

    internal void RestoreMapEntryEffects((int BurnDamage, int BurnTurns, bool Conductive) effects)
    {
        burnDamage = effects.BurnDamage;
        burnTurns = effects.BurnTurns;
        conductive = effects.Conductive;
        SetStatusMarker(UnitStatusDisplay.Kind.Burn, burnTurns > 0, animate: false);
        SetStatusMarker(UnitStatusDisplay.Kind.Conductive, conductive, animate: false);
    }

    // ── 화상 ──────────────────────────────────────────────────────────────
    internal int PreviewBurnDamage(int damagePerTurn) => Mathf.Max(burnDamage, damagePerTurn);

    public void ApplyBurn(int damagePerTurn, int turns)
    {
        int previousDamage = burnDamage;
        int previousTurns = burnTurns;
        // 데미지·턴 모두 더 강한 쪽을 유지 — 약한 화상이 강한 화상을 덮어쓰지 않게 한다.
        burnDamage = PreviewBurnDamage(damagePerTurn);
        burnTurns  = Mathf.Max(burnTurns,  turns);
        if (burnTurns > 0 && (burnDamage != previousDamage || burnTurns != previousTurns))
            SetStatusMarker(UnitStatusDisplay.Kind.Burn, true);
    }

    // ── 전도 ──────────────────────────────────────────────────────────────
    /// <summary>전도 적용 — 다음 원소 바닥 효과가 2배</summary>
    public void ApplyConductive()
    {
        bool wasConductive = conductive;
        conductive = true;
        if (!wasConductive) SetStatusMarker(UnitStatusDisplay.Kind.Conductive, true);
        Debug.Log($"[상태이상] {unit.name} 전도 적용");
    }

    /// <summary>전도 소비 — 발동 시 호출. 전도 상태였으면 true 반환 후 해제</summary>
    public bool ConsumeConductive()
    {
        if (!conductive) return false;
        conductive = false;
        SetStatusMarker(UnitStatusDisplay.Kind.Conductive, false);
        Debug.Log($"[상태이상] {unit.name} 전도 소비 (2배 효과)");
        return true;
    }

    // ── 매 턴 시작 처리 ───────────────────────────────────────────────────
    public void TickEffects()
    {
        if (burnTurns > 0)
        {
            if (unit is PlayerUnit)
                unit.TakeImpact(burnDamage, new CombatHitSource(null, "Burn"));
            else
                unit.TakeDamage(burnDamage, element: ElementalPlayerUnit.Element.Fire, fromFloor: true);
            burnTurns--;
            Debug.Log($"[화상] {unit.name} {burnDamage} 화상 데미지, 남은 턴: {burnTurns}");

            // 만료 — 다음에 걸리는 화상이 이전 데미지를 물려받지 않도록 초기화
            if (burnTurns == 0)
            {
                burnDamage = 0;
                SetStatusMarker(UnitStatusDisplay.Kind.Burn, false);
            }
        }
    }

    internal void SetStaggerMarker(bool active) => SetStatusMarker(UnitStatusDisplay.Kind.Stagger, active);

    internal void ClearStatusVisuals()
    {
        if (statusDisplay != null) statusDisplay.gameObject.SetActive(false);
    }

    private void SetStatusMarker(UnitStatusDisplay.Kind kind, bool active, bool animate = true)
    {
        if (unit == null || !unit.IsAlive || !isActiveAndEnabled) return;
        if (statusDisplay == null)
        {
            if (!active) return;
            var root = new GameObject("StatusMarkers");
            root.transform.SetParent(transform, false);
            // 공격 예고와 반대쪽에 쌓는다. 대마법사의 파동 카운트다운은 오른쪽에 있다.
            root.transform.localPosition = unit is EnemyUnit
                ? new Vector3(unit is ArchmageUnit ? -.32f : .32f, .04f, 0f)
                : new Vector3(0f, -.355f, 0f);
            statusDisplay = root.AddComponent<UnitStatusDisplay>();
        }

        if (active && !statusDisplay.gameObject.activeSelf)
            statusDisplay.gameObject.SetActive(true);
        statusDisplay.SetStatus(kind, active, animate);
    }

    public bool HasAnyEffect() => burnTurns > 0 || conductive;
}
