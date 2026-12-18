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

    protected override Color AttackColor => ElementColor(CurrentElement);

    internal static Color ElementColor(Element element) => element switch
    {
        Element.Fire  => new Color32(255, 72, 32, 255),
        Element.Earth => new Color32(255, 189, 46, 255),
        Element.Wood  => new Color32(108, 242, 57, 255),
        Element.Water => new Color32(37, 175, 255, 255),
        _             => Color.white
    };

    protected override float AttackSpeed => 16f;
    protected override Sprite[] BasicProjectileFrames =>
        UnitSpriteCache.LoadBoardFrames($"Effects/Rune{CurrentElement}Bolt", 8, 48);

    // The blue gem is at 24% from the left and 26% from the top of Lumi's board art.
    internal Vector3 StaffTip
    {
        get
        {
            var body = GetComponent<SpriteRenderer>();
            if (body == null || body.sprite == null) return transform.position;
            var size = body.sprite.bounds.size;
            return transform.TransformPoint(new Vector3((body.flipX ? .26f : -.26f) * size.x, .24f * size.y));
        }
    }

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
        EffectManager.Instance?.PlayRuneSpark(StaffTip, elementAtLaunch);
        AudioManager.Instance?.PlaySFX($"SFX_Rune_{elementAtLaunch}");
        return target => ApplyElementalHit(target, elementAtLaunch);
    }

    private void ApplyElementalHit(Unit target, Element element)
    {
        if (target == null || !target.IsAlive) return;

        AudioManager.Instance?.PlaySFX($"SFX_Land_{element}");
        target.TakeDamage(attackDamage, element: element);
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
