using UnityEngine;
using System.Collections.Generic;

public class BoardManager : MonoBehaviour
{
    public static BoardManager Instance { get; private set; }

    [Header("Board Settings")]
    [SerializeField] private int width = 8;
    [SerializeField] private int height = 8;
    [SerializeField] private float tileSize = 1f;
    private float hudScale = 1.12f;

    public int Width  => width;
    public int Height => height;
    internal float WorldWidth => width * tileSize;
    internal int LayoutVersion { get; private set; }
    internal int ThreatLayoutVersion { get; private set; }

    internal void NotifyLayoutChanged()
    {
        LayoutVersion++;
        ThreatLayoutVersion++;
    }

    internal void NotifyThreatMarkersChanged() => LayoutVersion++;

    [Header("Prefabs")]
    [SerializeField] private GameObject tilePrefab;

    public void SetTilePrefab(GameObject prefab) { tilePrefab = prefab; }

    private Tile[,] tiles;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void BuildBoard()
    {
        // 기존 타일 정리
        foreach (Transform child in transform)
            Destroy(child.gameObject);

        tiles = new Tile[width, height];

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Vector3 worldPos = GridToWorld(new Vector2Int(x, y));
                GameObject go = Instantiate(tilePrefab, worldPos, Quaternion.identity, transform);
                go.SetActive(true); // 프리팹이 비활성 상태여도 타일은 활성화
                go.name = $"Tile_{x}_{y}";

                Tile tile = go.GetComponent<Tile>();
                tile.Init(new Vector2Int(x, y));
                tiles[x, y] = tile;
            }
        }

        CenterCamera();
        NotifyLayoutChanged();
        Debug.Log($"[BoardManager] {width}x{height} 보드 생성 완료");
    }

    public Vector3 GridToWorld(Vector2Int gridPos)
    {
        return new Vector3(gridPos.x * tileSize, gridPos.y * tileSize, 0f);
    }

    public Vector2Int WorldToGrid(Vector3 worldPos)
    {
        return new Vector2Int(Mathf.RoundToInt(worldPos.x / tileSize), Mathf.RoundToInt(worldPos.y / tileSize));
    }

    public Tile GetTile(Vector2Int pos)
    {
        if (!IsInBounds(pos)) return null;
        return tiles[pos.x, pos.y];
    }

    public bool IsInBounds(Vector2Int pos)
    {
        return pos.x >= 0 && pos.x < width && pos.y >= 0 && pos.y < height;
    }

    // 인접한 4방향 타일 반환 (상하좌우 +모양)
    public List<Tile> GetAdjacentTiles(Vector2Int pos)
    {
        var result = new List<Tile>();
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        foreach (var dir in dirs)
        {
            Tile t = GetTile(pos + dir);
            if (t != null) result.Add(t);
        }
        return result;
    }

    // 지정 범위 내 타일 반환 (맨해튼 거리 기준)
    public List<Tile> GetTilesInRange(Vector2Int center, int range)
    {
        var result = new List<Tile>();
        for (int x = -range; x <= range; x++)
        {
            for (int y = -range; y <= range; y++)
            {
                if (Mathf.Abs(x) + Mathf.Abs(y) <= range && (x != 0 || y != 0))
                {
                    Tile t = GetTile(center + new Vector2Int(x, y));
                    if (t != null) result.Add(t);
                }
            }
        }
        return result;
    }

    // 전체 타일 하이라이트 초기화
    public void ClearAllHighlights()
    {
        if (tiles == null) return; // 보드 생성 전 호출 가능 (InitStage 순서)
        foreach (var tile in tiles)
        {
            if (tile == null) continue;
            // 공격 예고는 하이라이트와 별개 레이어라 따로 걷어내야 한다.
            // (EnemyManager.Reset은 적을 Destroy만 하고 ClearWarning을 거치지 않으므로,
            //  여기서 지우지 않으면 맵을 옮겨도 빨간 타일이 남는다)
            tile.ClearDanger();
            tile.SetWaveShelter(false);
            tile.SetWaveExposure(0);
            tile.SetHighlight(Tile.HighlightType.None);
        }
    }

    /// <summary>현재 보드의 타일 원화를 스테이지 테마에 맞춰 교체한다.</summary>
    public void ApplyStageVisual(int stage)
    {
        if (tiles == null) return;
        foreach (var tile in tiles)
            if (tile != null) tile.SetStageVisual(stage);
    }

    // 보드 크기 변경 (스테이지별)
    public void ResizeBoard(int newWidth, int newHeight)
    {
        width = newWidth;
        height = newHeight;
        BuildBoard();
    }

    private void CenterCamera()
    {
        float boardCX   = (width  - 1) * tileSize / 2f;
        float boardCY   = (height - 1) * tileSize / 2f;
        var cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[BoardManager] MainCamera 태그가 붙은 카메라가 없어 화면 중앙 정렬을 건너뜁니다.");
            return;
        }

        // 상단 HUD와 보드 좌표 안내가 겹치지 않도록 보드 중심을 프레임 안쪽에 둔다.
        cam.transform.position = new Vector3(boardCX, boardCY + 0.375f, -10f);
        SetHudScale(hudScale);
    }

    private float lastAspect;
    private void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null && !Mathf.Approximately(lastAspect,cam.aspect)) SetHudScale(hudScale);
    }

    internal void SetHudScale(float scale)
    {
        hudScale = scale;
        var camera = Camera.main;
        if (camera == null) return;
        lastAspect = camera.aspect;
        float margin = Mathf.Lerp(1.21f, 1.49f, Mathf.InverseLerp(1f, 1.25f, scale));
        camera.orthographicSize = (Mathf.Max(width, height) * tileSize / 2f + margin) * Mathf.Max(1f, (16f/9f)/camera.aspect);
        PortraitPanel.Instance?.RefreshPortraitLayout();
    }
}
