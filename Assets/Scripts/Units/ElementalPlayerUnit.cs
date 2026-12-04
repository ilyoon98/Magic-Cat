using UnityEngine;

/// <summary>
/// 1스테이지 — 원소마법사
///
/// [행동 구조]
///   평타: 현재 원소 속성으로 직선 발사. 대상 없어도 공격 발사.
///   Q   : 원소포설 — 원하는 빈 칸에 원소를 깔기. 쿨타임 3. (Q 재입력으로 취소)
///   E   : 원소선택 — 불·땅·나무·물 중 하나를 장착. 행동 소모 없음.
///
/// [원소 포설 효과] — 유닛이 밟는 순간 발동 후 사라짐
///   불  → 화상
///   땅  → 이동과 공격을 막는 벽
///   나무 → 전도(다음 원소 바닥 효과 2배)
///   물  → 밀치기
/// </summary>
public class ElementalPlayerUnit : PlayerUnit
{
    public enum Element { Fire, Earth, Wood, Water }

    public Element CurrentElement { get; private set; } = Element.Fire;

    protected override System.Action<PlayerUnit> CaptureCharacterResources()
    {
        Element element = CurrentElement;
        var cooldowns = (skill1 as Skill_ElementPlace)?.CaptureMapEntryCooldowns();
        return player =>
        {
            var elemental = (ElementalPlayerUnit)player;
            elemental.CurrentElement = element;
            if (cooldowns.HasValue && elemental.skill1 is Skill_ElementPlace skill)
                skill.RestoreMapEntryCooldowns(cooldowns.Value);
        };
    }

    // 투사체 색상 — 원소별
    protected override Color AttackColor => CurrentElement switch
    {
        Element.Fire  => new Color(1f,  0.4f, 0.1f),
        Element.Earth => new Color(0.9f,0.7f, 0.1f),
        Element.Wood  => new Color(0.2f,0.85f,0.2f),
        Element.Water => new Color(0.2f,0.6f, 1f),
        _             => Color.white
    };

    protected override float AttackSpeed => 16f;

    protected override void Awake()
    {
        base.Awake();
        skill1 = gameObject.AddComponent<Skill_ElementPlace>();   // Q
        skill2 = gameObject.AddComponent<Skill_ElementChange>();  // E (free)
    }

    // ── 평타 데미지/이펙트 — 원소 비주얼 적용 (상태이상은 바닥 원소로) ──────
    public override void Attack(Unit target) => ApplyElementalHit(target, CurrentElement);

    protected override System.Action<Unit> CaptureBasicAttackImpact()
    {
        Element elementAtLaunch = CurrentElement;
        return target => ApplyElementalHit(target, elementAtLaunch);
    }

    private void ApplyElementalHit(Unit target, Element element)
    {
        if (target == null || !target.IsAlive) return;

        // 원소별 이펙트
        var fx = EffectManager.Instance;
        if (fx != null)
        {
            switch (element)
            {
                case Element.Fire:  fx.PlayFireHit(target.transform.position);  break;
                case Element.Earth: fx.PlayEarthHit(target.transform.position); break;
                case Element.Wood:  fx.PlayWoodHit(target.transform.position);  break;
                case Element.Water: fx.PlayWaterHit(target.transform.position); break;
            }
        }

        target.TakeDamage(attackDamage);
    }

    internal void SetElement(Element element) => CurrentElement = element;

    internal bool TrySelectElement(Element element)
    {
        if (GameManager.Instance?.CurrentState != GameManager.GameState.PlayerTurn || GameManager.IsResolvingVictory
            || skill2 is not Skill_ElementChange selection || !selection.TrySelect(this, element)) return false;
        PresentSkillUse(selection, 2);
        return true;
    }
}
