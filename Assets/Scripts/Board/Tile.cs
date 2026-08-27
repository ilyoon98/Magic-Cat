using UnityEngine;

public class Tile : MonoBehaviour
{
    public Vector2Int GridPos { get; private set; }
    public Unit OccupiedUnit { get; private set; }
    public bool IsOccupied => OccupiedUnit != null;

    /// <summary>땅 원소 포설로 생성된 벽 타일 — 유닛 이동 불가</summary>
    public bool IsWall { get; private set; } = false;

    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private SpriteRenderer highlightRenderer;
    private Sprite defaultSprite;
    private bool usesStageSprite;
    private Color targetHighlightColor = Color.clear;
    private static readonly System.Collections.Generic.Dictionary<int, Sprite> StageSprites =
        new System.Collections.Generic.Dictionary<int, Sprite>();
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

        var highlight = transform.Find("Highlight");
        if (highlight != null)
            highlightRenderer = highlight.GetComponent<SpriteRenderer>();

        if (spriteRenderer != null)
            defaultSprite = spriteRenderer.sprite;
    }

    private void Update()
    {
        if (highlightRenderer == null) return;

        Color target = targetHighlightColor;
        if (CurrentHighlight == HighlightType.Selected)
            target.a *= 0.88f + Mathf.Sin(Time.time * 5.5f) * 0.12f;
        else if (CurrentHighlight == HighlightType.Danger)
            target.a *= 0.68f + (Mathf.Sin(Time.time * 6.2f + GridPos.x * 0.7f + GridPos.y * 0.45f) * 0.5f + 0.5f) * 0.32f;

        float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
        highlightRenderer.color = Color.Lerp(highlightRenderer.color, target, blend);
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
    /// 적 공격 예고 범위에 속하는지를 나타내는 논리 플래그.
    /// SetHighlight(Danger)→true, SetHighlight(None)→false.
    /// Attack/Skill/Move 등 미리보기로 덮어써도 값이 유지되므로,
    /// 미리보기 해제 시 Danger 색상을 안전하게 복원할 수 있음.
    /// </summary>
    public bool IsDangerTile { get; private set; } = false;

    /// <summary>벽 상태 설정 — true 시 갈색으로 변하고 이동 불가</summary>
    public void SetWall(bool wall)
    {
        IsWall = wall;
        SetHighlight(HighlightType.None); // 색상 갱신
    }

    public void SetHighlight(HighlightType type)
    {
        // Danger 논리 플래그: Danger 설정 시 true, None 설정 시 false.
        // 그 외 타입(Attack/Skill/Move 등 미리보기)은 플래그를 건드리지 않음.
        if      (type == HighlightType.Danger) IsDangerTile = true;
        else if (type == HighlightType.None)   IsDangerTile = false;

        CurrentHighlight = type;
        if (spriteRenderer == null) return;

        // 바닥 원화는 흰색으로 유지하고 이동/공격 표시는 별도 오버레이로 표현한다.
        // Highlight 자식이 없는 예전 프리팹은 기존 색상 변경 방식으로 폴백한다.
        if (highlightRenderer != null)
        {
            spriteRenderer.color = IsWall ? wallColor : (usesStageSprite ? Color.white : normalColor);
            targetHighlightColor = IsWall ? Color.clear : GetHighlightOverlayColor(type);
            if (!Application.isPlaying)
                highlightRenderer.color = targetHighlightColor;
            return;
        }

        if (IsWall) { spriteRenderer.color = wallColor; return; }
        spriteRenderer.color = GetLegacyHighlightColor(type);
    }

    /// <summary>스테이지 전용 바닥 원화를 적용한다. 이미지가 없으면 기본 단색 타일을 유지한다.</summary>
    public void SetStageVisual(int stage)
    {
        if (spriteRenderer == null) return;

        Sprite stageSprite = LoadStageSprite(stage);
        usesStageSprite = stageSprite != null;
        spriteRenderer.sprite = stageSprite != null ? stageSprite : defaultSprite;
        spriteRenderer.color = IsWall ? wallColor : (usesStageSprite ? Color.white : normalColor);

        // 새 바닥은 테두리가 없는 저대비 면이므로 칸 사이의 어두운 틈만 얇게 남긴다.
        spriteRenderer.transform.localScale = Vector3.one * (stageSprite != null ? 0.93f : 0.86f);
        SetHighlight(CurrentHighlight);
    }

    private Color GetLegacyHighlightColor(HighlightType type) => type switch
    {
        HighlightType.Move     => highlightColor,
        HighlightType.Attack   => dangerColor,
        HighlightType.Danger   => dangerColor,
        HighlightType.Selected => selectedColor,
        HighlightType.Skill    => skillColor,
        _                      => normalColor
    };

    private Color GetHighlightOverlayColor(HighlightType type) => type switch
    {
        HighlightType.Move     => WithAlpha(highlightColor, 0.42f),
        HighlightType.Attack   => WithAlpha(dangerColor, 0.52f),
        HighlightType.Danger   => WithAlpha(dangerColor, 0.45f),
        HighlightType.Selected => WithAlpha(selectedColor, 0.50f),
        HighlightType.Skill    => WithAlpha(skillColor, 0.44f),
        _                      => Color.clear
    };

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private static Sprite LoadStageSprite(int stage)
    {
        if (StageSprites.TryGetValue(stage, out Sprite cached))
            return cached;

        string path = stage switch
        {
            1 => "Tiles/Stage1/Floor_QuietForest",
            2 => "Tiles/Stage2/Floor_QuietMoonstone",
            _ => null
        };

        if (string.IsNullOrEmpty(path))
        {
            StageSprites[stage] = null;
            return null;
        }

        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture == null)
        {
            StageSprites[stage] = null;
            return null;
        }

        // 긴 변을 1유닛으로 맞춰 타일 한 칸 안에 정확히 들어오게 한다.
        float ppu = Mathf.Max(texture.width, texture.height);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f), ppu);
        StageSprites[stage] = sprite;
        return sprite;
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
