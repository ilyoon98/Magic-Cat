using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Stage 2 맵의 이동 가능한 벽 오브젝트 관리.
///
/// 벽은 타일 위에 배치된 물리 오브젝트로,
/// · 유닛 이동 불가 (Tile.IsWall = true)
/// · Golem 스킬 발동 시 공격 방향으로 슬라이드
/// · 슬라이드 경로에서 플레이어를 만나면 데미지
/// · 몬스터를 만나면 피해 없이 그 앞에서 정지
/// · 다른 벽 또는 보드 끝 직전 타일에서 정지
/// </summary>
public class WallManager : MonoBehaviour
{
    public static WallManager Instance { get; private set; }

    private readonly Dictionary<Vector2Int, GameObject> walls =
        new Dictionary<Vector2Int, GameObject>();

    // 진행 중인 슬라이드 애니메이션 — 같은 벽이 연속으로 밀릴 때 중복 실행을 막는다.
    private readonly Dictionary<GameObject, Coroutine> slideRoutines =
        new Dictionary<GameObject, Coroutine>();

    private static Sprite wallSprite;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ── 벽 배치 ─────────────────────────────────────────────────────────────
    public void PlaceWall(Vector2Int pos)
    {
        Tile tile = BoardManager.Instance.GetTile(pos);
        if (tile == null) return;

        // 이미 벽이 있으면 제거 후 재배치
        if (walls.ContainsKey(pos))
        {
            StopSlide(walls[pos]);
            Destroy(walls[pos]);
            walls.Remove(pos);
        }

        tile.SetWall(true);
        walls[pos] = CreateWallVisual(pos);
    }

    // ── 전체 벽 제거 (맵 전환 시) ────────────────────────────────────────────
    public void ClearAll()
    {
        foreach (var kv in walls)
        {
            BoardManager.Instance.GetTile(kv.Key)?.SetWall(false);
            if (kv.Value != null)
            {
                StopSlide(kv.Value);
                Destroy(kv.Value);
            }
        }
        walls.Clear();
        slideRoutines.Clear();
    }

    // ── 현재 배치된 벽 위치 목록 반환 ────────────────────────────────────────
    public List<Vector2Int> GetWallPositions()
    {
        return new List<Vector2Int>(walls.Keys);
    }

    internal const float WallImpactDelay = 0.25f;

    /// <summary>각 후보 칸에 플레이어가 있다고 가정해, 같은 순서로 벽의 경로를 계산한다.</summary>
    internal void AddProjectedDanger(Vector2Int origin, List<Vector2Int> launchWalls, HashSet<Vector2Int> danger,
        Dictionary<Vector2Int, Vector2Int> routes)
    {
        if (launchWalls.Count == 0) return;

        var board = BoardManager.Instance;
        var projectedWalls = new HashSet<Vector2Int>();
        for (int x = 0; x < board.Width; x++)
        for (int y = 0; y < board.Height; y++)
        {
            var candidate = new Vector2Int(x, y);
            if (danger.Contains(candidate)) continue;
            Tile tile = board.GetTile(candidate);
            if (tile == null || tile.IsWall) continue;
            if (tile.IsOccupied && !(tile.OccupiedUnit is PlayerUnit)) continue;

            projectedWalls.Clear();
            projectedWalls.UnionWith(walls.Keys);
            foreach (Vector2Int source in launchWalls)
            {
                if (!projectedWalls.Contains(source)) continue;
                Vector2Int dir = GridUtil.SnapToCardinal(source - origin);
                var (stop, hit) = TraceWall(source, dir, projectedWalls, candidate);
                if (hit.HasValue)
                {
                    danger.Add(candidate);
                    // 직격 경고 밖에서 벽에 맞는 칸에만 실제 충돌 방향을 덧붙인다.
                    routes[candidate] = dir;
                    routes[source] = dir;
                    break;
                }
                if (stop == source) continue;
                projectedWalls.Remove(source);
                projectedWalls.Add(stop);
            }
        }
    }

    /// <summary>벽의 도착 칸을 예약하고 슬라이드를 시작한다. 피해는 공격자가 접촉 시점에 처리한다.</summary>
    internal PlayerUnit LaunchWall(Vector2Int wallPos, Vector2Int dir)
    {
        if (!walls.TryGetValue(wallPos, out GameObject visual) || dir == Vector2Int.zero) return null;

        var board = BoardManager.Instance;
        var (stop, hit) = TraceWall(wallPos, dir, null, null);
        PlayerUnit target = hit.HasValue ? board.GetTile(hit.Value)?.OccupiedUnit as PlayerUnit : null;
        if (stop != wallPos)
        {
            board.GetTile(wallPos)?.SetWall(false);
            walls.Remove(wallPos);
            board.GetTile(stop)?.SetWall(true);
            walls[stop] = visual;
        }

        if (visual != null && (stop != wallPos || target != null))
        {
            Vector3 dest = board.GridToWorld(stop);
            dest.z = -0.3f;
            Vector3 contact = dest;
            if (target != null)
            {
                Vector3 targetCenter = board.GridToWorld(hit.Value);
                targetCenter.z = dest.z;
                contact = Vector3.Lerp(dest, targetCenter, 0.23f);
            }
            StopSlide(visual);
            slideRoutines[visual] = StartCoroutine(SlideWall(visual, dest, contact));
        }

        return target;
    }

    private (Vector2Int Stop, Vector2Int? Hit) TraceWall(Vector2Int source, Vector2Int dir,
        HashSet<Vector2Int> projectedWalls, Vector2Int? projectedPlayer)
    {
        var board = BoardManager.Instance;
        Vector2Int stop = source;
        for (Vector2Int pos = source + dir; board.IsInBounds(pos); pos += dir)
        {
            Tile tile = board.GetTile(pos);
            if (tile == null) break;
            // 이동 가능한 벽은 예측 위치를 사용해도 땅 원소 벽은 항상 실제 위치에 남는다.
            bool blockedByWall = projectedWalls == null ? tile.IsWall
                : projectedWalls.Contains(pos) || (tile.IsWall && !walls.ContainsKey(pos));
            if (blockedByWall) break;

            if (tile.IsOccupied)
            {
                if (!(tile.OccupiedUnit is PlayerUnit player)) break;
                if (projectedWalls == null)
                    return (stop, player.IsAlive ? pos : (Vector2Int?)null);
            }
            if (projectedPlayer == pos) return (stop, pos);
            stop = pos;
        }
        return (stop, null);
    }

    /// <summary>해당 벽의 진행 중인 슬라이드 코루틴을 중단한다.</summary>
    private void StopSlide(GameObject visual)
    {
        if (visual == null) return;
        if (slideRoutines.TryGetValue(visual, out Coroutine running))
        {
            if (running != null) StopCoroutine(running);
            slideRoutines.Remove(visual);
        }
    }

    private IEnumerator SlideWall(GameObject visual, Vector3 dest, Vector3 contact)
    {
        yield return MoveWallVisual(visual, contact, WallImpactDelay);
        if (visual != null)
            EffectManager.Instance?.PlayWallImpact(contact);
        if (contact != dest)
            yield return MoveWallVisual(visual, dest, 0.08f);
        if (visual != null) slideRoutines.Remove(visual);
    }

    private static IEnumerator MoveWallVisual(GameObject visual, Vector3 destination, float duration)
    {
        if (visual == null) yield break;
        Vector3 start = visual.transform.position;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (visual == null) yield break;
            elapsed += Time.deltaTime;
            visual.transform.position = Vector3.Lerp(start, destination, elapsed / duration);
            yield return null;
        }
        if (visual != null) visual.transform.position = destination;
    }

    // ── 시각 오브젝트 생성 ────────────────────────────────────────────────────
    private GameObject CreateWallVisual(Vector2Int pos)
    {
        var go = new GameObject($"Wall_{pos.x}_{pos.y}");
        go.transform.SetParent(transform);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite       = GetWallSprite();
        sr.sortingOrder = 3;                               // 타일(1)보다 위, 유닛(5)보다 아래

        Vector3 worldPos = BoardManager.Instance.GridToWorld(pos);
        worldPos.z = -0.3f;
        go.transform.position   = worldPos;
        go.transform.localScale = Vector3.one * 0.80f;
        return go;
    }

    private static Sprite GetWallSprite()
    {
        if (wallSprite != null) return wallSprite;
        const int size = 48;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "StoneWall",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[size * size];
        var mortar = new Color(0.19f, 0.15f, 0.13f);
        var slate = new Color(0.48f, 0.41f, 0.32f);
        var light = new Color(0.73f, 0.66f, 0.52f);
        for (int y = 5; y < size - 5; y++)
        for (int x = 2; x < size - 2; x++)
        {
            int row = (y - 5) / 13;
            int course = (y - 5) % 13;
            int joint = (x + row % 2 * 8) % 17;
            Color color = course < 2 || joint < 2 ? mortar
                : course > 10 ? light
                : slate * (0.92f + 0.10f * ((x + row % 2 * 8) / 17 % 3));
            color.a = 1f;
            pixels[y * size + x] = color;
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        wallSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return wallSprite;
    }
}
