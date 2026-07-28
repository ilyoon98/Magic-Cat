using UnityEngine;

public class Tile : MonoBehaviour
{
    public Vector2Int GridPos { get; private set; }
    public Unit OccupiedUnit { get; private set; }
    public bool IsOccupied => OccupiedUnit != null;

    /// <summary>땅 원소 포설로 생성된 벽 타일 — 유닛 이동 불가</summary>
    public bool IsWall { get; private set; } = false;

    [SerializeField] private SpriteRenderer spriteRenderer;
    private static readonly Color wallColor   = new Color(0.38f, 0.28f, 0.16f); // 땅벽 갈색
    [SerializeField] private Color normalColor = new Color(0.8f, 0.85f, 0.9f);
    [SerializeField] private Color highlightColor = new Color(0.5f, 0.8f, 1f);
    [SerializeField] private Color selectedColor = new Color(1f, 0.9f, 0.3f);
    [SerializeField] private Color dangerColor = new Color(1f, 0.4f, 0.4f);
    [SerializeField] private Color skillColor = new Color(0.25f, 1f, 0.65f);   // 스킬 경로 미리보기 (청록)

    private void Awake()
    {
        // 코드로 생성된 경우 [SerializeField]가 null → Inner 자식에서 자동 탐색
        if (spriteRenderer == null)
        {
            var inner = transform.Find("Inner");
            if (inner != null) spriteRenderer = inner.GetComponent<SpriteRenderer>();
            else               spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
    }

    public void Init(Vector2Int pos)
    {
        GridPos = pos;
        SetHighlight(HighlightType.None);
    }

    public enum HighlightType { None, Move, Attack, Selected, Danger, Skill }

    /// <summary>현재 설정된 하이라이트 타입 (마우스 호버 복원에 사용)</summary>
    public HighlightType CurrentHighlight { get; private set; } = HighlightType.None;

    /// <summary>
    /// 적 공격 예고 — 하이라이트 슬롯과 <b>별개로</b> 유지되는 레이어.
    ///
    /// 예전에는 HighlightType.Danger를 같은 슬롯에 넣었는데, 미리보기가 타일을
    /// 한 번 덮어쓰면 "원래 Danger였다"는 정보가 사라져 해제 시 복구가 불가능했다.
    /// (미리보기를 올렸다 치우면 위험 표시가 영구히 지워지는 버그)
    /// 이제는 별도 플래그라 어떤 하이라이트가 지나가도 살아남는다.
    /// </summary>
    public bool IsDanger { get; private set; } = false;

    /// <summary>공격 예고 설정/해제 — 현재 하이라이트는 건드리지 않고 색만 재계산한다.</summary>
    public void SetDanger(bool danger)
    {
        IsDanger = danger;
        SetHighlight(CurrentHighlight);
    }

    /// <summary>벽 상태 설정 — true 시 갈색으로 변하고 이동 불가</summary>
    public void SetWall(bool wall)
    {
        IsWall = wall;
        SetHighlight(HighlightType.None); // 색상 갱신
    }

    public void SetHighlight(HighlightType type)
    {
        CurrentHighlight = type;
        if (spriteRenderer == null) return;
        if (IsWall) { spriteRenderer.color = wallColor; return; } // 벽은 항상 갈색

        // 위에 얹힌 하이라이트가 없으면 공격 예고가 드러난다.
        // 미리보기(Skill/Attack/Move/Selected)는 예고 위에 잠시 덮였다가,
        // 해제되어 None이 되는 순간 자동으로 빨간색으로 되돌아온다.
        if (type == HighlightType.None && IsDanger)
        {
            spriteRenderer.color = dangerColor;
            return;
        }

        spriteRenderer.color = type switch
        {
            HighlightType.Move     => highlightColor,
            HighlightType.Attack   => dangerColor,
            HighlightType.Danger   => dangerColor,
            HighlightType.Selected => selectedColor,
            HighlightType.Skill    => skillColor,    // 스킬 경로 미리보기 (청록)
            _                      => normalColor
        };
    }

    public void SetUnit(Unit unit)
    {
        OccupiedUnit = unit;
    }

    public void ClearUnit()
    {
        OccupiedUnit = null;
    }
}
