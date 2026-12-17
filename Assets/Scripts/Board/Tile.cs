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
    private SpriteRenderer occupantShadow;
    private SpriteRenderer occupantRing;
    private SpriteRenderer aimBrackets;
    private SpriteRenderer teleportLandingMark;
    private readonly HashSet<(EnemyUnit Enemy, bool SpecialPattern)> dangerSources = new();
    private SpriteRenderer waveShelterRenderer;
    private Transform waveShelterRoot;
    private Sprite defaultSprite;
    private Color targetHighlightColor = Color.clear;
    private static Sprite waveShelterSprite;
    private static Sprite dangerMarkerSprite;
    private static Sprite occupantShadowSprite;
    private static Sprite occupantRingSprite;
    private static Sprite aimBracketsSprite;
    private static readonly Color waveThreatColor = new Color(0.70f, 0.55f, 1f, 0.88f);
    private static readonly Color waveShelterColor = new Color(0.19f, 0.78f, 0.60f, 0.25f);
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

        if (CurrentHighlight == HighlightType.RecommendedMove && aimBrackets != null)
            UpdateRecommendedMarker();
    }

    public void Init(Vector2Int pos)
    {
        GridPos = pos;
        SetHighlight(HighlightType.None);
    }

    public enum HighlightType
    {
        None, Move, RecommendedMove, Attack, Selected, Danger, Skill, InvalidTarget, EchoPath, DoubleHit,
        TeleportLanding, TeleportTarget
    }

    /// <summary>현재 설정된 하이라이트 타입 (마우스 호버 복원에 사용)</summary>
    public HighlightType CurrentHighlight { get; private set; } = HighlightType.None;

    /// <summary>타일 안쪽의 행동 표시와 별도로 보이는 적 공격 예고.</summary>
    public bool IsDanger { get; private set; } = false;
    public bool IsWaveShelter { get; private set; } = false;
    public int WaveThreatTurns { get; private set; }

    public void SetWaveExposure(int turns)
    {
        if (WaveThreatTurns == turns) return;
        WaveThreatTurns = turns;
        BoardManager.Instance?.NotifyThreatMarkersChanged();
        RefreshDangerMarker();
        if (IsTeleportHighlight(CurrentHighlight)) SetHighlight(CurrentHighlight);
    }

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
        BoardManager.Instance?.NotifyThreatMarkersChanged();
        RefreshDangerMarker();
        SetHighlight(CurrentHighlight);
    }

    private void RefreshDangerMarker()
    {
        bool visible = (IsDanger || WaveThreatTurns > 0) && !IsWall;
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
        {
            dangerMarker.enabled = visible;
            if (WaveThreatTurns == 1)
            {
                dangerMarker.sprite = Stripe;
                dangerMarker.color = new Color(1,.55f,.58f,.20f);
                return;
            }
            var warning = IsDanger ? BattlePixelStyle.LoadSprite("DangerMark") : null;
            dangerMarker.sprite = warning != null ? warning : GetDangerMarkerSprite();
            dangerMarker.color = warning != null ? Color.white
                : IsDanger ? dangerColor : waveThreatColor;
        }
    }

    private static Sprite stripe, beam, dots;
    private SpriteRenderer primaryPath, echoPath;
    private static Sprite Stripe => stripe != null ? stripe : stripe = Pattern(true,false);

    private static Sprite Pattern(bool hatch, bool dotted)
    {
        const int n = 64;
        var pixels = new Color32[n*n];
        for (int y=0;y<n;y++)
        for (int x=0;x<n;x++)
        {
            bool ink = hatch ? (x-y+n)%16 < 2 : y>=31 && y<=33 && (!dotted || x%16<10);
            if (ink) pixels[y*n+x] = Color.white;
        }
        var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
        tex.SetPixels32(pixels);
        tex.Apply(false,true);
        return Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f,n,0,SpriteMeshType.FullRect);
    }

    internal void ShowPath(bool echo,Vector2Int dir)
    {
        ref SpriteRenderer line = ref (echo ? ref echoPath : ref primaryPath);
        if (line == null)
        {
            line = new GameObject(echo ? "EchoPath" : "CastPath").AddComponent<SpriteRenderer>();
            line.transform.SetParent(transform,false);
            if (dots == null) dots = Pattern(false,true);
            if (beam == null) beam = Pattern(false,false);
            line.sprite = echo ? dots : beam;
            line.color = echo ? StarLayout.Mint : StarLayout.Gold;
        }
        // Keep the aim line behind floor art so it does not bisect a heart or a trap.
        line.sortingOrder = FloorObjectManager.Instance?.GetAt(GridPos) != null ? 2 : 4;
        line.enabled = true;
        line.transform.localRotation = Quaternion.Euler(0,0,dir.y==0 ? 0 : 90);
        line.transform.localPosition = (dir.y==0 ? Vector3.up : Vector3.right)*(echo ? -.065f : .04f);
    }
    internal void HidePath()
    {
        if (echoPath != null) echoPath.enabled = false;
        if (primaryPath != null) primaryPath.enabled = false;
    }

    internal static Sprite GetDangerMarkerSprite()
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
        if (IsWaveShelter == sheltered) return;
        IsWaveShelter = sheltered;
        BoardManager.Instance?.NotifyThreatMarkersChanged();
        EnsureWaveShelterVisual();
        if (waveShelterRoot != null) waveShelterRoot.gameObject.SetActive(sheltered);
        SetHighlight(CurrentHighlight);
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

    internal static Sprite GetWaveShelterSprite()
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
    // Both dash and launched-wall forecasts use the same chevrons.
    internal static void PlaceRouteMarker(SpriteRenderer marker, Vector2Int cell, Vector2Int direction)
    {
        Vector3 center = BoardManager.Instance.GridToWorld(cell);
        bool compact = FloorObjectManager.Instance?.GetAt(cell) != null;
        if (compact) center += (direction.y == 0 ? Vector3.down : Vector3.right) * .265f;
        var view = marker.transform;
        // Markers are pooled under bosses whose uniform sprite scales differ.
        float parentScale = Mathf.Max(.01f, Mathf.Abs(view.parent.lossyScale.x));
        view.localScale = Vector3.one * ((compact ? .625f : 1f) / parentScale);
        view.SetPositionAndRotation(center,
            Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
        marker.enabled = true;
    }

    public void SetWall(bool wall)
    {
        if (IsWall != wall) BoardManager.Instance?.NotifyLayoutChanged();
        IsWall = wall;
        FloorObjectManager.Instance?.GetAt(GridPos)?.SetCoveredByWall(wall);
        RefreshDangerMarker();
        SetHighlight(HighlightType.None); // 색상 갱신
    }

    public void SetHighlight(HighlightType type)
    {
        if (type == HighlightType.None) HidePath();
        CurrentHighlight = type;
        RefreshOccupantMarker();
        RefreshTeleportLandingMark();
        if (spriteRenderer == null) return;

        // 바닥 원화는 흰색으로 유지하고 이동/공격 표시는 별도 오버레이로 표현한다.
        // Highlight 자식이 없는 예전 프리팹은 기존 색상 변경 방식으로 폴백한다.
        if (highlightRenderer != null)
        {
            spriteRenderer.color = IsWall ? wallColor : GroundTint;
            targetHighlightColor = IsWall ? Color.clear : GetHighlightOverlayColor(type);
            if (!Application.isPlaying)
                highlightRenderer.color = targetHighlightColor;
            return;
        }

        if (IsWall) { spriteRenderer.color = wallColor; return; }
        spriteRenderer.color = GetLegacyHighlightColor(type);
    }

    /// <summary>스테이지의 절제된 픽셀 전투판 색을 적용한다.</summary>
    public void SetStageVisual(int stage)
    {
        if (spriteRenderer == null) return;

        normalColor = stage switch
        {
            2 => new Color32(56, 69, 82, 255),
            3 => new Color32(68, 61, 79, 255),
            _ => new Color32(62, 80, 77, 255)
        };
        spriteRenderer.sprite = defaultSprite;
        spriteRenderer.transform.localScale = Vector3.one * 0.975f;
        SetHighlight(CurrentHighlight);
    }

    private Color GetLegacyHighlightColor(HighlightType type)
    {
        if (IsTeleportHighlight(type)) return WithAlpha(GetTeleportOverlayColor(type), 1f);
        if (type == HighlightType.None && IsDanger) return dangerColor;
        return type switch
        {
            HighlightType.Move     => highlightColor,
            HighlightType.RecommendedMove => new Color(0.63f, 0.94f, 1f),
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
        if (IsTeleportHighlight(type)) return GetTeleportOverlayColor(type);
        if (type == HighlightType.None && IsDanger)
            return new Color(0.62f, 0.30f, 0.32f, 0.38f);
        if (type == HighlightType.None && IsWaveShelter)
            return waveShelterColor;

        return type switch
        {
            HighlightType.Move     => WithAlpha(StarLayout.Mint, IsDanger ? .10f : .21f),
            HighlightType.RecommendedMove => new Color(0.49f, 0.89f, 1f, 0.70f),
            HighlightType.Attack   => WithAlpha(selectedColor, 0.52f),
            HighlightType.InvalidTarget => WithAlpha(dangerColor, 0.40f),
            HighlightType.Danger   => WithAlpha(dangerColor, 0.45f),
            HighlightType.Selected => IsOccupied ? WithAlpha(selectedColor, 0.50f) : new Color(0.26f, 1f, 0.73f, 0.52f),
            HighlightType.Skill    => WithAlpha(skillColor, 0.44f),
            HighlightType.EchoPath => new Color(0.54f, 0.64f, 1f, 0.48f),
            HighlightType.DoubleHit => new Color(1f, 0.54f, 0.91f, 0.72f),
            _                      => Color.clear
        };
    }

    private static bool IsTeleportHighlight(HighlightType type) =>
        type is HighlightType.TeleportLanding or HighlightType.TeleportTarget;

    private Color GetTeleportOverlayColor(HighlightType type)
    {
        if (IsDanger) return WithAlpha(dangerColor, 0.38f);
        if (WaveThreatTurns > 0) return WithAlpha(waveThreatColor, 0.29f);
        if (IsWaveShelter) return waveShelterColor;
        return WithAlpha(highlightColor, type == HighlightType.TeleportTarget ? 0.32f : 0.19f);
    }

    internal void RefreshTeleportLandingMark()
    {
        // Fire already has its own animated movement corners.
        bool move = CurrentHighlight == HighlightType.Move && FloorObjectManager.Instance?.GetAt(GridPos)?.IsFireFloor != true;
        bool visible = (IsTeleportHighlight(CurrentHighlight) || move) && !IsWall;
        if (visible && teleportLandingMark == null)
        {
            teleportLandingMark = AddFootSprite("StepCorners",GetDangerMarkerSprite(),5,1f,1f);
            teleportLandingMark.transform.localPosition = Vector3.zero;
            if (highlightRenderer != null)
                teleportLandingMark.sortingLayerID = highlightRenderer.sortingLayerID;
        }
        if (teleportLandingMark == null) return;

        teleportLandingMark.enabled = visible;
        if (!visible) return;
        bool selected = CurrentHighlight == HighlightType.TeleportTarget;
        teleportLandingMark.color = selected ? new Color(0.80f, 0.97f, 1f) : StarLayout.Mint;
        teleportLandingMark.transform.localScale = selected
            ? Vector3.one * .86f : Vector3.one;
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }



    public void SetUnit(Unit unit)
    {
        if (ReferenceEquals(OccupiedUnit, unit)) return;
        OccupiedUnit = unit;
        RefreshOccupantMarker();
        BoardManager.Instance?.NotifyLayoutChanged();
    }

    public void ClearUnit() => SetUnit(null);

    private Color GroundTint => Color.Lerp(normalColor, new Color32(120, 145, 123, 255),
        Mathf.Max(0, 4 - (GridPos.x + GridPos.y) / 3) * 0.0125f);

    private void RefreshOccupantMarker()
    {
        bool occupied = OccupiedUnit is PlayerUnit or EnemyUnit;
        bool player = OccupiedUnit is PlayerUnit;
        if (occupied && occupantShadow == null)
        {
            if (occupantShadowSprite == null) occupantShadowSprite = MakeFootSprite(ring: false);
            if (occupantRingSprite == null) occupantRingSprite = MakeFootSprite(ring: true);
            occupantShadow = AddFootSprite("OccupantShadow", occupantShadowSprite, 3, 0.81f, 0.39f);
            occupantRing = AddFootSprite("OccupantRing", occupantRingSprite, 4, 0.71f, 0.24f);
            occupantShadow.color = new Color(0.025f, 0.035f, 0.042f, 0.94f);
        }
        if (occupantShadow != null)
        {
            occupantShadow.enabled = occupied;
            occupantRing.enabled = occupied;
            bool aimedOccupant = CurrentHighlight is HighlightType.Attack or HighlightType.Selected or HighlightType.DoubleHit;
            occupantRing.sprite = player ? BattlePixelStyle.LoadSprite("PlayerRing") ?? occupantRingSprite : occupantRingSprite;
            occupantRing.color = player ? BattlePixelStyle.Paper
                : aimedOccupant ? new Color(1f, 0.83f, 0.48f, 1f) : new Color(0.91f, 0.64f, 0.50f, 0.72f);
        }
        bool recommended = CurrentHighlight == HighlightType.RecommendedMove;
        bool teleportTarget = CurrentHighlight == HighlightType.TeleportTarget;
        bool aimed = recommended || teleportTarget || CurrentHighlight == HighlightType.Selected || (OccupiedUnit is EnemyUnit &&
            CurrentHighlight is HighlightType.Attack or HighlightType.DoubleHit);
        if (aimed && aimBrackets == null)
        {
            var bracketObject = new GameObject("AimBrackets");
            bracketObject.transform.SetParent(transform, false);
            aimBrackets = bracketObject.AddComponent<SpriteRenderer>();
            aimBrackets.sprite = GetAimBracketsSprite();
            aimBrackets.sortingOrder = 9;
        }
        if (aimBrackets != null)
        {
            aimBrackets.enabled = aimed;
            if (!recommended) aimBrackets.transform.localScale = Vector3.one * (teleportTarget ? 0.78f : 1f);
            if (recommended)
            {
                aimBrackets.color = new Color(0.63f, 0.96f, 1f);
                UpdateRecommendedMarker();
                return;
            }
            aimBrackets.color = CurrentHighlight == HighlightType.DoubleHit
                ? new Color(1f, 0.66f, 0.94f)
                : teleportTarget ? new Color(0.80f, 0.97f, 1f)
                : OccupiedUnit is EnemyUnit ? new Color(1f, 0.85f, 0.47f) : new Color(0.46f, 1f, 0.82f);
        }
    }

    private void UpdateRecommendedMarker()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
        float scale = 0.77f + 0.12f * pulse * CombatPresentationSettings.MotionScale;
        aimBrackets.transform.localScale = new Vector3(scale, scale, 1f);
    }

    internal static Sprite GetAimBracketsSprite()
    {
        if (aimBracketsSprite == null) aimBracketsSprite = MakeAimBrackets();
        return aimBracketsSprite;
    }

    internal void ApplyHighlightImmediately()
    {
        if (highlightRenderer != null) highlightRenderer.color = targetHighlightColor;
    }

    private SpriteRenderer AddFootSprite(string objectName, Sprite sprite, int order, float width, float height)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, -0.30f, 0f);
        go.transform.localScale = new Vector3(width, height, 1f);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        return renderer;
    }

    private static Sprite MakeFootSprite(bool ring)
    {
        const int size = 48;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float radius = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f).magnitude * 2f;
            float alpha = ring ? Mathf.Clamp01(1f - Mathf.Abs(radius - 0.80f) * 13f)
                : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 1f, radius));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = ring ? "BoardFootRing" : "BoardFootShadow",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            size, 0, SpriteMeshType.FullRect);
    }

    private static Sprite MakeAimBrackets()
    {
        const int size = 64;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 3; x < 9; x++)
        {
            int height = Mathf.Abs(y - size / 2);
            if (height > 15 || (height < 12 && x > 5)) continue;
            var color = new Color32(255, 255, 255, 255);
            pixels[y * size + x] = color;
            pixels[y * size + size - x - 1] = color;
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "BoardAimBrackets",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            size, 0, SpriteMeshType.FullRect);
    }
}
