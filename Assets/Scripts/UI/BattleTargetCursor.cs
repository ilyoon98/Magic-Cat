using UnityEngine;

/// <summary>게임패드가 선택한 칸에만 표시하는 전투용 월드 커서.</summary>
public sealed class BattleTargetCursor : MonoBehaviour
{
    private const float SettleDuration = 0.14f;
    private static Sprite cursorSprite;

    private SpriteRenderer outline;
    private BoardManager shownBoard;
    private Vector2Int shownTile;
    private int shownStage;
    private float tileWidth;
    private float settleStartedAt;
    private float initialInset;

    public static BattleTargetCursor Create(Transform owner)
    {
        var root = new GameObject(nameof(BattleTargetCursor));
        root.transform.SetParent(owner, false);
        var cursor = root.AddComponent<BattleTargetCursor>();
        cursor.enabled = false;
        return cursor;
    }

    public void Show(Vector2Int gridPosition)
    {
        BoardManager board = BoardManager.Instance;
        if (!gameObject.activeInHierarchy || board == null || !board.IsInBounds(gridPosition))
        {
            Hide();
            return;
        }

        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        if (outline != null && outline.enabled && shownBoard == board && shownTile == gridPosition && shownStage == stage)
            return;

        if (outline == null) CreateOutline();
        shownBoard = board;
        shownTile = gridPosition;
        shownStage = stage;
        tileWidth = Mathf.Abs(board.GridToWorld(Vector2Int.right).x - board.GridToWorld(Vector2Int.zero).x);
        settleStartedAt = Time.unscaledTime;
        initialInset = CombatPresentationSettings.Density == 0 || !CombatPresentationSettings.FlashEnabled
            ? 0f : 0.045f * CombatPresentationSettings.MotionScale;

        outline.color = Color.Lerp(Color.white, UnitSpriteCache.GetPlayerAccent(stage), 0.68f);
        outline.transform.position = board.GridToWorld(gridPosition);
        outline.transform.localScale = Vector3.one * (tileWidth * (1f - initialInset));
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
        // 발밑의 강조와 방패보다 위에 놓고, 면을 비워 표시말과 상태 문양을 읽을 수 있게 한다.
        outline.sortingOrder = 13;
    }

    private void LateUpdate()
    {
        if (outline == null || !outline.enabled || shownBoard == null || shownBoard != BoardManager.Instance)
        {
            Hide();
            return;
        }

        if (initialInset <= 0f) return;
        float progress = Mathf.Clamp01((Time.unscaledTime - settleStartedAt) / SettleDuration);
        float remaining = 1f - progress;
        outline.transform.localScale = Vector3.one * (tileWidth * (1f - initialInset * remaining * remaining));
        if (progress >= 1f) initialInset = 0f;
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
            int centerX = Mathf.Abs(x * 2 + 1 - size);
            int centerY = Mathf.Abs(y * 2 + 1 - size);
            // 모서리의 빨간 위험 표식은 그대로 보이도록 각 변의 중앙에만 커서를 그린다.
            int depth = centerX <= 19 ? edgeY : centerY <= 19 ? edgeX : -1;
            if (depth < 0 || depth > 4) continue;
            bool lit = depth >= 1 && depth <= 3 && (centerX <= 15 || centerY <= 15);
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
