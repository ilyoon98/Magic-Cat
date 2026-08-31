using UnityEngine;

/// <summary>
/// 도플갱어 — INDEX 10 (스테이지 3 몬스터 2)
///
/// 주인공의 복제체. 매우 긴 일반 공격(Enemy.csv ATTackRange를 크게 잡아 사실상
/// 보드 전체 직선)과 순간이동을 사용한다.
///
/// [AI 행동 우선순위]
///   1. 공격 준비 완료 → 공격 실행 (기본 EnemyUnit AI)
///   2. 플레이어와 사선이 맞음(IsInAttackRange) → 공격 준비 (기본 EnemyUnit AI)
///   3. 사선이 맞지 않음 → moveSpeed(teleportRange) 내에서 플레이어와 사선이 맞는
///      빈 칸으로 순간이동. 순간이동한 턴에는 공격하지 않고 사선을 예고한다.
///   4. 순간이동 가능한 칸이 없으면 BFS 1칸 이동으로 대체.
///
/// 사거리 판정과 예고 하이라이트는 Unit.GetAttackableTiles/IsInAttackRange(직선+벽 차단)를
/// 그대로 재사용 — 별도 오버라이드 불필요.
/// </summary>
public class DoppelgangerUnit : EnemyUnit
{
    /// <summary>순간이동 가능 거리 — Enemy.csv MoveSpeed 컬럼을 재사용</summary>
    private int TeleportRange => moveSpeed;

    protected override void Awake() { base.Awake(); }

    public override void ExecuteTurn(PlayerUnit player)
    {
        if (!IsAlive || player == null) return;

        // ① 공격 준비 완료 → 공격 실행
        if (willAttackNextTurn)
        {
            ClearWarning();
            willAttackNextTurn = false;
            GameUI.Instance?.ShowNotify($"⚠ {name} 공격!", 1.0f);

            if (IsInAttackRange(player))
            {
                Vector3 targetPos = BoardManager.Instance.GridToWorld(player.GridPos);
                EffectManager.Instance?.PlayAttack(targetPos);
                Attack(player);
            }
            return;
        }

        // ② 플레이어와 사선이 맞음 → 공격 준비 (이동 없음)
        if (IsInAttackRange(player))
        {
            willAttackNextTurn = true;
            return;
        }

        // ③ 사선이 맞지 않음 → 사선이 맞는 위치로 순간이동하고 다음 턴 공격 예고
        Vector2Int? dest = FindTeleportAlignSpot(player);
        if (dest != null)
        {
            PlaceOnBoard(dest.Value);
            willAttackNextTurn = true;
            EffectManager.Instance?.PlayExplosion(BoardManager.Instance.GridToWorld(dest.Value));
            GameUI.Instance?.ShowNotify($"⚡ {name} 순간이동 — 공격 사선 예고!", 1.2f);
            return;
        }

        // ④ 순간이동 불가 → BFS 1칸 이동으로 대체
        Vector2Int? next = BFSNextStep(GridPos, player.GridPos);
        if (next != null)
        {
            Tile tile = BoardManager.Instance.GetTile(next.Value);
            if (tile != null && !tile.IsOccupied && !tile.IsWall)
                PlaceOnBoard(next.Value);
        }
    }

    /// <summary>
    /// TeleportRange 내에서 플레이어와 같은 행/열이면서 시야가 트인(벽 없음) 빈 칸을 찾는다.
    /// 여러 후보 중 현재 위치에서 가장 가까운 칸을 선택한다.
    /// </summary>
    private Vector2Int? FindTeleportAlignSpot(PlayerUnit player)
    {
        Vector2Int? best = null;
        int bestDist = int.MaxValue;

        for (int dx = -TeleportRange; dx <= TeleportRange; dx++)
        {
            for (int dy = -TeleportRange; dy <= TeleportRange; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int dist = Mathf.Abs(dx) + Mathf.Abs(dy);
                if (dist > TeleportRange) continue;

                Vector2Int candidate = GridPos + new Vector2Int(dx, dy);
                bool inLine = candidate.x == player.GridPos.x || candidate.y == player.GridPos.y;
                if (!inLine) continue;

                Tile tile = BoardManager.Instance.GetTile(candidate);
                if (tile == null || tile.IsWall || tile.IsOccupied) continue;
                if (!GridUtil.HasClearLine(candidate, player.GridPos)) continue;

                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = candidate;
                }
            }
        }
        return best;
    }
}
