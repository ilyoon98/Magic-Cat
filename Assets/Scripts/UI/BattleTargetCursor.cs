using UnityEngine;

/// <summary>선택한 한 칸에 표시하는 전투용 월드 커서.</summary>
public sealed class BattleTargetCursor : MonoBehaviour
{
    private const float TravelDuration = 0.15f;
    private const float RestScale = 0.83f;
    private static Sprite cursorSprite;

    private SpriteRenderer outline;
    private BoardManager shownBoard;
    private Vector2Int shownTile;
    private int shownStage;
    private float tileWidth;
    private bool shownAsMove;
    private Vector3 startPosition;
    private Vector3 targetPosition;
    private Vector2Int direction;
    private float travelStartedAt;
    private bool isMoving;

    public bool IsVisible => outline != null && outline.enabled;

    public static BattleTargetCursor Create(Transform owner)
    {
        var root = new GameObject(nameof(BattleTargetCursor));
        root.transform.SetParent(owner, false);
        var cursor = root.AddComponent<BattleTargetCursor>();
        cursor.enabled = false;
        return cursor;
    }

    public void Show(Vector2Int gridPosition, bool previewsMove)
    {
        BoardManager board = BoardManager.Instance;
        if (!gameObject.activeInHierarchy || board == null || !board.IsInBounds(gridPosition))
        {
            Hide();
            return;
        }

        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        bool sameContext = IsVisible && shownBoard == board && shownStage == stage;
        if (sameContext && shownTile == gridPosition && shownAsMove == previewsMove) return;

        if (outline == null) CreateOutline();
        direction = gridPosition - shownTile;
        isMoving = sameContext && direction != Vector2Int.zero
            && Mathf.Abs(direction.x) <= 1 && Mathf.Abs(direction.y) <= 1
            && CombatPresentationSettings.Density > 0;
        startPosition = outline.transform.position;
        targetPosition = board.GridToWorld(gridPosition);
        travelStartedAt = Time.unscaledTime;
        shownBoard = board;
        shownTile = gridPosition;
        shownStage = stage;
        shownAsMove = previewsMove;
        tileWidth = Mathf.Abs(board.GridToWorld(Vector2Int.right).x - board.GridToWorld(Vector2Int.zero).x);

        outline.color = previewsMove ? new Color(0.76f, 0.9f, 1f)
            : Color.Lerp(Color.white, UnitSpriteCache.GetPlayerAccent(stage), 0.68f);
        // 이동 테두리는 표시말 아래, 전투 조준은 그 위에 그린다.
        outline.sortingOrder = previewsMove ? 4 : 13;
        PresentTravel(isMoving ? 0f : 1f);
        outline.enabled = true;
        enabled = true;
    }

    public void Hide()
    {
        if (outline != null) outline.enabled = false;
        enabled = false;
    }

    private void CreateOutline()
    {
        // 화면의 대상 칸에 고정한다. 플레이어 표시말의 이동이나 찌그러뜨리기에 따라 움직이지 않는다.
        var visual = new GameObject("BattleTargetCursorVisual");
        outline = visual.AddComponent<SpriteRenderer>();
        outline.sprite = GetCursorSprite();

    }

    private void LateUpdate()
    {
        if (outline == null || !outline.enabled || shownBoard == null || shownBoard != BoardManager.Instance)
        {
            Hide();
            return;
        }

        if (!isMoving) return;
        float progress = Mathf.Clamp01((Time.unscaledTime - travelStartedAt) / TravelDuration);
        PresentTravel(progress);
        if (progress >= 1f) isMoving = false;
    }

    private void PresentTravel(float progress)
    {
        if (progress >= 1f)
        {
            outline.transform.position = targetPosition;
            outline.transform.localScale = Vector3.one * (tileWidth * RestScale);
            return;
        }

        float eased = progress * progress * (3f - 2f * progress);
        outline.transform.position = Vector3.LerpUnclamped(startPosition, targetPosition, eased);
        float stretch = 4f * progress * (1f - progress) * CombatPresentationSettings.MotionScale;
        float axis = direction.y == 0 ? 1f : direction.x == 0 ? -1f : 0f;
        float deformation = axis * stretch;
        outline.transform.localScale = new Vector3(
            RestScale + 0.23f * deformation, RestScale - 0.19f * deformation, 1f) * tileWidth;
    }

    private void OnDisable()
    {
        if (outline != null) outline.enabled = false;
    }

    private void OnDestroy()
    {
        if (outline != null) Destroy(outline.gameObject);
    }

    private static Sprite GetCursorSprite()
    {
        if (cursorSprite != null) return cursorSprite;

        const int size = 64;
        var pixels = new Color32[size * size];
        var shadow = new Color32(20, 26, 41, 255);
        var core = new Color32(255, 255, 255, 255);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int edgeX = Mathf.Min(x, size - 1 - x);
            int edgeY = Mathf.Min(y, size - 1 - y);
            // 모서리를 안쪽으로 깎아 칸 끝의 위험 표시와 겹치지 않게 한다.
            int bevel = edgeX + edgeY;
            int border = Mathf.Min(edgeX, edgeY);
            if (bevel < 5 || (bevel > 8 && border > 3)) continue;
            bool lit = bevel >= 6 && bevel <= 7 || border == 1 || border == 2;
            pixels[y * size + x] = lit ? core : shadow;
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "RuntimeBattleTargetCursor",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var rect = new Rect(0, 0, size, size);
        cursorSprite = Sprite.Create(texture, rect, Vector2.one * 0.5f, size, 0, SpriteMeshType.FullRect);
        cursorSprite.name = texture.name;
        return cursorSprite;
    }
}
