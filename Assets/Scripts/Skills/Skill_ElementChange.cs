using UnityEngine;

/// <summary>
/// E 스킬 — 선택한 원소를 행동 소모 없이 장착한다.
/// </summary>
public class Skill_ElementChange : SkillBase
{
    /// <summary>행동 소모 없는 자유 스킬</summary>
    public override bool IsFree => true;

    private void Awake()
    {
        skillName   = "원소 선택";
        description = "사용할 원소를 고릅니다. 행동 소모 없음.";
        maxCooldown = 0;
    }

    internal bool TrySelect(ElementalPlayerUnit caster, ElementalPlayerUnit.Element element)
    {
        if (!caster.IsAlive || !CanUse() || caster.CurrentElement == element) return false;
        var previous = caster.CurrentElement;
        caster.SetElement(element);
        EffectManager.Instance?.PlayElementShift(caster.transform.position, previous, element);
        return true;
    }

    protected override bool OnUse(PlayerUnit caster, Vector2Int targetPos) => false;
}
