using System.Collections.Generic;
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
    private SpriteRenderer dangerMarker;
    private readonly HashSet<(EnemyUnit Enemy, bool SpecialPattern)> dangerSources = new();
    private SpriteRenderer waveShelterRenderer;
    private Transform waveShelterRoot;
    private Sprite defaultSprite;
    private bool usesStageSprite;
    private Color targetHighlightColor = Color.clear;
    private static readonly System.Collections.Generic.Dictionary<int, Sprite> StageSprites =
        new System.Collections.Generic.Dictionary<int, Sprite>();
    private static Sprite waveShelterSprite;
    private static Sprite dangerMarkerSprite;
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
        if (highlightRenderer != null)
        {
            Color target = targetHighlightColor;
            if (CurrentHighlight == HighlightType.Selected)
                target.a *= 0.88f + Mathf.Sin(Time.time * 5.5f) * 0.12f;
            else if (CurrentHighlight == HighlightType.Danger)
                target.a *= 0.68f + (Mathf.Sin(Time.time * 6.2f + GridPos.x * 0.7f + GridPos.y * 0.45f) * 0.5f + 0.5f) * 0.32f;

            float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
            highlightRenderer.color = Color.Lerp(highlightRenderer.color, target, blend);
        }

        if (IsWaveShelter && waveShelterRenderer != null)
        {
            float pulse = 0.86f + (Mathf.Sin(Time.unscaledTime * 4.4f + GridPos.x * 0.5f) * 0.5f + 0.5f) * 0.14f;
            Color color = waveShelterRenderer.color;
            color.a = pulse;
            waveShelterRenderer.color = color;
            if (waveShelterRoot != null)
                waveShelterRoot.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.04f, pulse);
        }
    }

    public void Init(Vector2Int pos)
    {
        GridPos = pos;
        SetHighlight(HighlightType.None);
    }

    public enum HighlightType { None, Move, Attack, Selected, Danger, Skill, InvalidTarget, EchoPath, DoubleHit }

    /// <summary>현재 설정된 하이라이트 타입 (마우스 호버 복원에 사용)</summary>
    public HighlightType CurrentHighlight { get; private set; } = HighlightType.None;

    /// <summary>타일 안쪽의 행동 표시와 별도로 보이는 적 공격 예고.</summary>
    public bool IsDanger { get; private set; } = false;
    public bool IsWaveShelter { get; private set; } = false;

    /// <summary>현재 행동 미리보기를 유지한 채 적 공격 예고를 갱신한다.</summary>
    public void SetDanger(EnemyUnit source, bool danger, bool specialPattern = false)
    {
        var warning = (source, specialPattern);
        if (danger) dangerSources.Add(warning);
        else dangerSources.Remove(warning);
        RefreshDangerState();
    }

    public void ClearDanger()
    {
        dangerSources.Clear();
        RefreshDangerState();
    }

    private void RefreshDangerState()
    {
        bool hasDanger = dangerSources.Count > 0;
        if (IsDanger == hasDanger) return;
        IsDanger = hasDanger;
        BoardManager.Instance?.NotifyLayoutChanged();
        RefreshDangerMarker();
        SetHighlight(CurrentHighlight);
    }

    private void RefreshDangerMarker()
    {
        bool visible = IsDanger && !IsWall;
        if (visible && dangerMarker == null)
        {
            var marker = new GameObject("AttackWarningCorners");
            marker.transform.SetParent(transform, false);
            dangerMarker = marker.AddComponent<SpriteRenderer>();
            dangerMarker.sprite = GetDangerMarkerSprite();
            dangerMarker.color = dangerColor;
            if (highlightRenderer != null)
                dangerMarker.sortingLayerID = highlightRenderer.sortingLayerID;
            dangerMarker.sortingOrder = (highlightRenderer != null ? highlightRenderer.sortingOrder : 2) + 1;
        }

        if (dangerMarker != null)
            dangerMarker.enabled = visible;
    }

    private static Sprite GetDangerMarkerSprite()
    {
        if (dangerMarkerSprite != null) return dangerMarkerSprite;

        const int size = 64;
        var pixels = new Color32[size * size];
        var edge = new Color32(45, 42, 42, 255);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int fromEdgeX = Mathf.Min(x, size - 1 - x);
            int fromEdgeY = Mathf.Min(y, size - 1 - y);
            int near = Mathf.Min(fromEdgeX, fromEdgeY);
            int far = Mathf.Max(fromEdgeX, fromEdgeY);
            if (near < 3 || near > 8 || far > 15) continue;
            pixels[y * size + x] = near == 3 || near == 8 || far == 15 ? edge : (Color32)Color.white;
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "RuntimeAttackWarningCorners",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        dangerMarkerSprite = Sprite.Create(texture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        return dangerMarkerSprite;
    }

    /// <summary>대마법사 파동이 기둥에 가려지는 안전 칸에만 작은 청록 방패를 표시한다.</summary>
    public void SetWaveShelter(bool sheltered)
    {
        IsWaveShelter = sheltered;
        EnsureWaveShelterVisual();
        if (waveShelterRoot != null) waveShelterRoot.gameObject.SetActive(sheltered);
    }

    private void EnsureWaveShelterVisual()
    {
        if (waveShelterRoot != null || !IsWaveShelter) return;

        var root = new GameObject("WaveShelterIndicator");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(0.29f, 0.27f, 0f);
        root.transform.localScale = Vector3.one;
        waveShelterRoot = root.transform;

        var outlineObject = new GameObject("ShieldOutline");
        outlineObject.transform.SetParent(root.transform, false);
        outlineObject.transform.localScale = Vector3.one * 0.30f;
        var outline = outlineObject.AddComponent<SpriteRenderer>();
        outline.sprite = GetWaveShelterSprite();
        outline.color = new Color(0.015f, 0.035f, 0.05f, 0.94f);
        outline.sortingOrder = 11;

        var shieldObject = new GameObject("ShieldCore");
        shieldObject.transform.SetParent(root.transform, false);
        shieldObject.transform.localScale = Vector3.one * 0.23f;
        waveShelterRenderer = shieldObject.AddComponent<SpriteRenderer>();
        waveShelterRenderer.sprite = GetWaveShelterSprite();
        waveShelterRenderer.color = new Color(0.22f, 0.94f, 1f, 0.94f);
        waveShelterRenderer.sortingOrder = 12;
    }

    private static Sprite GetWaveShelterSprite()
    {
        if (waveShelterSprite != null) return waveShelterSprite;

        const int size = 32;
        var texture = new Texture2D(size, size) { name = "RuntimeWaveShelterShield" };
        texture.filterMode = FilterMode.Point;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float nx = x / (float)(size - 1);
            float ny = y / (float)(size - 1);
            float halfWidth = ny < 0.44f
                ? Mathf.Lerp(0.015f, 0.31f, Mathf.Clamp01((ny - 0.08f) / 0.36f))
                : Mathf.Lerp(0.31f, 0.36f, (ny - 0.44f) / 0.50f);
            bool inside = ny >= 0.08f && ny <= 0.94f && Mathf.Abs(nx - 0.5f) <= halfWidth;
            pixels[y * size + x] = inside ? Color.white : Color.clear;
        }
        texture.SetPixels(pixels);
        texture.Apply();
        waveShelterSprite = Sprite.Create(texture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), size);
        waveShelterSprite.name = "RuntimeWaveShelterShieldSprite";
        return waveShelterSprite;
    }

    /// <summary>벽 상태 설정 — true 시 갈색으로 변하고 이동 불가</summary>
    public void SetWall(bool wall)
    {
        if (IsWall != wall) BoardManager.Instance?.NotifyLayoutChanged();
        IsWall = wall;
        RefreshDangerMarker();
        SetHighlight(HighlightType.None); // 색상 갱신
    }

    public void SetHighlight(HighlightType type)
    {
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

    private Color GetLegacyHighlightColor(HighlightType type)
    {
        if (type == HighlightType.None && IsDanger) return dangerColor;
        return type switch
        {
            HighlightType.Move     => highlightColor,
            HighlightType.Attack   => selectedColor,
            HighlightType.InvalidTarget => dangerColor,
            HighlightType.Danger   => dangerColor,
            HighlightType.Selected => selectedColor,
            HighlightType.Skill    => skillColor,
            HighlightType.EchoPath => new Color(0.54f, 0.64f, 1f),
            HighlightType.DoubleHit => new Color(1f, 0.54f, 0.91f),
            _                      => normalColor
        };
    }

    private Color GetHighlightOverlayColor(HighlightType type)
    {
        if (type == HighlightType.None && IsDanger)
            return WithAlpha(dangerColor, 0.24f);

        return type switch
        {
            HighlightType.Move     => WithAlpha(highlightColor, 0.42f),
            HighlightType.Attack   => WithAlpha(selectedColor, 0.52f),
            HighlightType.InvalidTarget => WithAlpha(dangerColor, 0.40f),
            HighlightType.Danger   => WithAlpha(dangerColor, 0.45f),
            HighlightType.Selected => WithAlpha(selectedColor, 0.50f),
            HighlightType.Skill    => WithAlpha(skillColor, 0.44f),
            HighlightType.EchoPath => new Color(0.54f, 0.64f, 1f, 0.48f),
            HighlightType.DoubleHit => new Color(1f, 0.54f, 0.91f, 0.72f),
            _                      => Color.clear
        };
    }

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
            3 => "Tiles/Stage3/Floor_QuietObservatory",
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
        if (ReferenceEquals(OccupiedUnit, unit)) return;
        OccupiedUnit = unit;
        BoardManager.Instance?.NotifyLayoutChanged();
    }

    public void ClearUnit() => SetUnit(null);
}
