using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 골렘 (보스) — INDEX 6
///
/// 3턴 주기 5×5 광역 패턴.
///
/// [턴 1 — 이동]
///   BFS 1칸 이동
///
/// [턴 2 — 경고]
///   5×5 사각 범위 Danger 하이라이트
///
/// [턴 3 — 공격]
///   · 5×5 범위 내 플레이어 → attackDamage(3) 피해
///   · 5×5 범위 내 벽 → 골렘→벽 방향으로 WallManager.LaunchWall
///
/// 5×5 범위: 상하좌우 각 2칸 (attackRange=2), 마름모 아닌 정사각형
/// </summary>
public class GolemUnit : EnemyUnit
{
    protected override string AttackIntentName => "광역 공격";
    private const float SlamWindup = 0.15f;
    private int giantTurn = 0;
    // Chosen once per warning. The opening stays put when the player moves.
    private Vector2Int? slamGap;
    private static readonly Vector2Int[] Steps =
        { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
    private readonly Dictionary<Vector2Int, Vector2Int> wallRoutes = new();
    private readonly List<SpriteRenderer> routeMarks = new();

    // 경고 하이라이트 타일 목록
    private readonly HashSet<Vector2Int> aoeDangerTiles = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> projectedDangerTiles = new HashSet<Vector2Int>();

    protected override void Awake() { base.Awake(); }

    // ── 턴 진입점 ────────────────────────────────────────────────────────────
    public override void ExecuteTurn(PlayerUnit player)
    {
        if (!IsAlive || player == null) return;
        giantTurn++;

        switch (giantTurn % 3)
        {
            case 1: ExecuteMoveTurn(player);    break; // 이동
            case 2: ExecuteWarningTurn(); break; // 경고
            case 0: ExecuteAttackTurn(player);  break; // 공격
        }
    }

    // ── 턴 1: 이동 ──────────────────────────────────────────────────────────
    private void ExecuteMoveTurn(PlayerUnit player)
    {
        ClearAoeDanger();
        AdvanceOneTileToward(player.GridPos);
    }

    // ── 턴 2: 5×5 경고 ──────────────────────────────────────────────────────
    private void ExecuteWarningTurn()
    {
        slamGap = null;
        ClearAoeDanger();
        RefreshWarning();
        ShowAttackIntent(true);
        GameUI.Instance?.ShowNotify($"💀 {CombatHitSource.GetEnemyName(this)} 광역 공격 예고!", 1.5f);
    }

    // ── 턴 3: 5×5 공격 + 벽 발사 ─────────────────────────────────────────────
    private void ExecuteAttackTurn(PlayerUnit player)
    {
        ClearAoeDanger();
        GameUI.Instance?.ShowNotify($"💀 {CombatHitSource.GetEnemyName(this)} 광역 공격!", 1.2f);

        bool hitsPlayer = IsInAoeRange(player.GridPos) && player.GridPos != slamGap;
        Vector3 quakeTarget = hitsPlayer
            ? player.transform.position
            : transform.position + Vector3.down * 0.8f;
        PresentAttack(quakeTarget, true);
        // 대상이 범위 밖이어도 내려찍기와 벽 발사는 같은 타격 신호를 사용한다.
        EnemyAttackQueue.Schedule(this, SlamWindup, () => ResolveSlam(player, hitsPlayer, quakeTarget));
    }

    private void ResolveSlam(PlayerUnit player, bool hitsPlayer, Vector3 quakeTarget)
    {
        AudioManager.Instance?.PlaySFX("SFX_GolemSlam");
        PresentQueuedAttackImpact(quakeTarget);
        LaunchSlamWalls();
        if (hitsPlayer) QueueAttackDamage(player, attackDamage, 0f);
    }

    private void LaunchSlamWalls()
    {
        var walls = WallManager.Instance;
        if (walls == null) return;
        foreach (var wp in GetLaunchWalls(walls))
        {
            Vector2Int dir = GridUtil.SnapToCardinal(wp - GridPos);
            Vector3 wallOrigin = BoardManager.Instance.GridToWorld(wp);
            EffectManager.Instance?.PlayEarthHit(wallOrigin);
            PlayerUnit target = walls.LaunchWall(wp, dir);
            if (target != null)
            {
                QueueAttackDamage(target, attackDamage, WallManager.WallImpactDelay,
                    impactOrigin: wallOrigin);
            }
        }
    }

    private List<Vector2Int> GetLaunchWalls(WallManager walls)
    {
        var positions = walls.GetWallPositions();
        positions.RemoveAll(pos => !IsInAoeRange(pos) ||
            (slamGap.HasValue && LaunchCrosses(pos, slamGap.Value)));
        return positions;
    }

    private bool LaunchCrosses(Vector2Int wall, Vector2Int cell)
    {
        Vector2Int delta = cell - wall;
        Vector2Int direction = GridUtil.SnapToCardinal(wall - GridPos);
        int distance = Mathf.Abs(delta.x) + Mathf.Abs(delta.y);
        return distance > 0 && delta == direction * distance;
    }

    // Evaluate the whole board after all enemy intents have been refreshed.
    internal void EnsureEscape(PlayerUnit player, List<EnemyUnit> enemies)
    {
        if (giantTurn % 3 != 2 || !IsAlive || slamGap.HasValue) return;
        var board = BoardManager.Instance;
        var origin = player.GridPos;
        if (!board.GetTile(origin).IsDanger) return;

        // When all neighbors are obstructed, leave the player's current square clear.
        Vector2Int gap = origin;
        int bestCost = int.MaxValue;
        var walls = WallManager.Instance;
        var launchWalls = walls != null ? GetLaunchWalls(walls) : null;
        foreach (var step in Steps)
        {
            var cell = origin + step;
            var tile = board.GetTile(cell);
            if (tile == null || tile.IsWall || tile.IsOccupied) continue;
            var floor = FloorObjectManager.Instance?.GetAt(cell);
            if (floor != null && (floor.Type == FloorObject.ObjectType.Trap || floor.IsFireFloor)) continue;
            if (!tile.IsDanger) return;

            // Prefer opening a single edge tile over interrupting walls or another attacker.
            int cost = 0;
            foreach (var enemy in enemies)
                if (enemy != null && enemy.IsPreparingStrikeAt(cell)) cost += 100;
            if (launchWalls != null)
                foreach (var wall in launchWalls)
                    if (LaunchCrosses(wall, cell)) cost += 10;
            var offset = cell - GridPos;
            cost -= Mathf.Abs(offset.x) + Mathf.Abs(offset.y);
            if (cost >= bestCost) continue;
            bestCost = cost;
            gap = cell;
        }

        slamGap = gap;
        foreach (var enemy in enemies)
            if (enemy != null && enemy.IsPreparingStrikeAt(gap)) enemy.CancelPreparedStrike();
        RefreshWarning();
    }

    // ── 5×5 사각 범위 확인 ──────────────────────────────────────────────────
    private bool IsInAoeRange(Vector2Int pos)
    {
        return Mathf.Abs(pos.x - GridPos.x) <= attackRange &&
               Mathf.Abs(pos.y - GridPos.y) <= attackRange;
    }

    private void CollectAoeDanger(HashSet<Vector2Int> danger)
    {
        for (int dx = -attackRange; dx <= attackRange; dx++)
        for (int dy = -attackRange; dy <= attackRange; dy++)
        {
            if (dx == 0 && dy == 0) continue;
            Vector2Int pos = GridPos + new Vector2Int(dx, dy);
            Tile tile = BoardManager.Instance.GetTile(pos);
            if (tile != null && !tile.IsWall && pos != slamGap) danger.Add(pos);
        }
    }

    // ── 경고 하이라이트 해제 ─────────────────────────────────────────────────
    private void ClearAoeDanger()
    {
        foreach (var pos in aoeDangerTiles)
            BoardManager.Instance.GetTile(pos)?.SetDanger(this, false, specialPattern: true);
        aoeDangerTiles.Clear();
        wallRoutes.Clear();
        ShowWallRoutes();
        HideAttackIntent();
    }

    public override void RefreshWarning()
    {
        if (giantTurn % 3 != 2 || !IsAlive) return;

        projectedDangerTiles.Clear();
        CollectAoeDanger(projectedDangerTiles);
        var walls = WallManager.Instance;
        wallRoutes.Clear();
        if (walls != null)
            walls.AddProjectedDanger(GridPos, GetLaunchWalls(walls), projectedDangerTiles, wallRoutes);
        ShowWallRoutes();

        foreach (var pos in aoeDangerTiles)
            if (!projectedDangerTiles.Contains(pos))
                BoardManager.Instance.GetTile(pos)?.SetDanger(this, false, specialPattern: true);
        foreach (var pos in projectedDangerTiles)
            BoardManager.Instance.GetTile(pos)?.SetDanger(this, true, specialPattern: true);
        aoeDangerTiles.Clear();
        aoeDangerTiles.UnionWith(projectedDangerTiles);
    }

    // 붉은 타일은 기존 위험 판정을 표시하고, 금색 화살표는 벽의 진행 방향만 표시한다.
    private void ShowWallRoutes()
    {
        int used = 0;
        Sprite arrows = wallRoutes.Count == 0 ? null :
            UnitSpriteCache.LoadBoardFrames("Effects/EclipseWallRoute", 1)?[0];
        if (arrows != null)
        {
            foreach (var route in wallRoutes)
            {
                if (used == routeMarks.Count)
                {
                    var mark = new GameObject("WallRoute").AddComponent<SpriteRenderer>();
                    mark.transform.SetParent(transform, true);
                    mark.sortingOrder = 4;
                    mark.sprite = arrows;
                    routeMarks.Add(mark);
                }
                Tile.PlaceRouteMarker(routeMarks[used++], route.Key, route.Value);
            }
        }
        for (int i = used; i < routeMarks.Count; i++) routeMarks[i].enabled = false;
    }

    public override void ClearWarning()
    {
        ClearAoeDanger();
        base.ClearWarning();
    }

}
