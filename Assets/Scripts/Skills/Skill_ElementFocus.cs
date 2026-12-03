using UnityEngine;

/// <summary>
/// Q 스킬 — 원소포설: 원하는 빈 칸에 현재 원소를 바닥에 깔기
/// - 원소별 쿨타임 3턴 (내 턴 시작 시 감소)
/// - 대상 타일: 비어 있는 아무 칸
/// - 기존 바닥 오브젝트를 덮어쓰지 않음
///   불  → 화상 피해 1, 땅 → 이동과 사선을 막는 벽
///   나무 → 다음 원소 효과를 강화하는 전도, 물 → 적을 밀쳐 충돌 피해
/// </summary>
public class Skill_ElementPlace : SkillBase
{
    public override SkillPreviewType PreviewType  => SkillPreviewType.Teleport;

    /// <summary>Q 재입력 시 취소 (토글 방식). 확정은 클릭으로만.</summary>
    public override bool SameKeyConfirms => false;

    // 원소별 개별 쿨타임 (불=0, 땅=1, 나무=2, 물=3)
    private readonly int[] _elementCooldowns = new int[4];

    internal (int Fire, int Earth, int Wood, int Water) CaptureMapEntryCooldowns() =>
        (_elementCooldowns[0], _elementCooldowns[1], _elementCooldowns[2], _elementCooldowns[3]);

    internal void RestoreMapEntryCooldowns((int Fire, int Earth, int Wood, int Water) cooldowns)
    {
        _elementCooldowns[0] = cooldowns.Fire;
        _elementCooldowns[1] = cooldowns.Earth;
        _elementCooldowns[2] = cooldowns.Wood;
        _elementCooldowns[3] = cooldowns.Water;
    }

    private ElementalPlayerUnit.Element CurrentElement =>
        GetComponent<ElementalPlayerUnit>()?.CurrentElement
        ?? ElementalPlayerUnit.Element.Fire;

    /// <summary>현재 원소의 쿨타임을 UI에 표시</summary>
    public override int DisplayCooldown => _elementCooldowns[(int)CurrentElement];

    private void Awake()
    {
        skillName   = "원소포설";
        description = "선택한 빈 칸에 현재 원소를 바닥에 깝니다. 쿨타임 3.";
        maxCooldown = 3;
    }

    public override bool CanUse()
    {
        if (CheatManager.Instance != null && CheatManager.Instance.ZeroCooldown) return true;
        return _elementCooldowns[(int)CurrentElement] <= 0;
    }

    protected override void ApplyCooldown()
    {
        _elementCooldowns[(int)CurrentElement] = maxCooldown;
    }

    /// <summary>내 턴 시작 시 모든 원소의 쿨타임을 줄인다.</summary>
    public override void ReduceCooldown(int amount)
    {
        for (int i = 0; i < _elementCooldowns.Length; i++)
            _elementCooldowns[i] = Mathf.Max(0, _elementCooldowns[i] - amount);
    }

    public override string GetTargetError(PlayerUnit caster, Tile tile)
    {
        if (tile == null || tile.IsOccupied || tile.IsWall) return "빈 칸을 선택하세요";
        return FloorObjectManager.Instance?.GetAt(tile.GridPos) != null
            ? "이미 바닥 오브젝트가 있는 칸입니다"
            : null;
    }

    protected override bool OnUse(PlayerUnit caster, Vector2Int targetPos)
    {
        if (!(caster is ElementalPlayerUnit elemental)) return false;

        string error = GetTargetError(caster, BoardManager.Instance.GetTile(targetPos));
        if (error != null)
        {
            GameUI.Instance?.ShowNotify(error, 0.7f);
            return false;
        }

        // ElementalPlayerUnit.Element → FloorObject.ElementType (값 동일)
        var elemType = (FloorObject.ElementType)(int)elemental.CurrentElement;
        FloorObjectManager.Instance?.SpawnElement(elemType, targetPos);
        EffectManager.Instance?.PlayElementPlacement(
            BoardManager.Instance.GridToWorld(targetPos), elemental.CurrentElement);

        string elemName = GetElementLabel(elemental.CurrentElement);
        GameUI.Instance?.ShowNotify(elemName + " 원소 포설!", 0.9f);
        Debug.Log($"[원소포설] {targetPos}에 {elemental.CurrentElement} 배치");
        return true;
    }

    private static string GetElementLabel(ElementalPlayerUnit.Element e)
    {
        if (e == ElementalPlayerUnit.Element.Fire)  return "불";
        if (e == ElementalPlayerUnit.Element.Earth) return "땅";
        if (e == ElementalPlayerUnit.Element.Wood)  return "나무";
        if (e == ElementalPlayerUnit.Element.Water) return "물";
        return "?";
    }
}
