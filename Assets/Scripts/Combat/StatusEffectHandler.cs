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

    // ── 화상 ──────────────────────────────────────────────────────────────
    public void ApplyBurn(int damagePerTurn, int turns)
    {
        // 데미지·턴 모두 더 강한 쪽을 유지 — 약한 화상이 강한 화상을 덮어쓰지 않게 한다.
        burnDamage = Mathf.Max(burnDamage, damagePerTurn);
        burnTurns  = Mathf.Max(burnTurns,  turns);
    }

    // ── 전도 ──────────────────────────────────────────────────────────────
    /// <summary>전도 적용 — 다음 원소 바닥 효과가 2배</summary>
    public void ApplyConductive()
    {
        conductive = true;
        Debug.Log($"[상태이상] {unit.name} 전도 적용");
    }

    /// <summary>전도 소비 — 발동 시 호출. 전도 상태였으면 true 반환 후 해제</summary>
    public bool ConsumeConductive()
    {
        if (!conductive) return false;
        conductive = false;
        Debug.Log($"[상태이상] {unit.name} 전도 소비 (2배 효과)");
        return true;
    }

    // ── 매 턴 시작 처리 ───────────────────────────────────────────────────
    public void TickEffects()
    {
        if (burnTurns > 0)
        {
            unit.TakeDamage(burnDamage);
            burnTurns--;
            Debug.Log($"[화상] {unit.name} {burnDamage} 화상 데미지, 남은 턴: {burnTurns}");

            // 만료 — 다음에 걸리는 화상이 이전 데미지를 물려받지 않도록 초기화
            if (burnTurns == 0) burnDamage = 0;
        }
    }

    public bool HasAnyEffect() => burnTurns > 0 || conductive;
}
