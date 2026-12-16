using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Centaurus (보스) — 2턴 주기 돌진 패턴
///
/// [홀수 턴] 예고 or 이동
///   플레이어가 일직선(같은 행/열)에 있으면 → 돌진 예고 (Danger 하이라이트 + 방향 저장)
///   일직선이 아니면 → BFS 1칸 이동
///
/// [짝수 턴] 돌진 or 이동
///   예고가 있었으면(chargeDir != zero) → 저장된 방향으로 돌진
///   예고가 없었으면 → BFS 1칸 이동
///
/// [돌진]
///   저장된 방향으로 벽/맵 끝까지 고속 슬라이드.
///   - 경로에 플레이어 있으면 충돌 데미지
///   - 경로에 Earth 원소 벽 있으면 그 앞에서 멈춤
///   - 경로에 Water 원소 있으면 해당 타일 도달 시 물 효과 발동
/// </summary>
public class CentaurusUnit : EnemyUnit
{
    protected override string AttackIntentName => "돌진";
    private int        centaurusTurn = 0;
    private Vector2Int chargeDir     = Vector2Int.zero;
    private Sprite[] chargeFrames;
    private readonly List<SpriteRenderer> routeMarks = new();

    // 예고 하이라이트 타일 목록 (warningTiles와 별도 관리)
    private readonly List<Vector2Int> chargeDangerTiles = new List<Vector2Int>();
    private readonly List<Vector2Int> projectedChargeTiles = new List<Vector2Int>();

    protected override void Awake()
    {
        base.Awake();
        chargeFrames = UnitSpriteCache.LoadBoardFrames("Units/Stage1/Centaurus_Stage1_Charge", 3, pixelsPerUnit: 64);
    }

    // ── 턴 진입점 ────────────────────────────────────────────────────────
    public override void ExecuteTurn(PlayerUnit player)
    {
        if (!IsAlive || player == null) return;
        centaurusTurn++;

        if (centaurusTurn % 2 == 1)   // 홀수 턴: 예고 or 이동
            ExecuteWarningOrMoveTurn(player);
        else                           // 짝수 턴: 돌진 or 이동
            ExecuteChargeOrMoveTurn(player);
    }

    // ── 홀수 턴: 일직선이면 예고, 아니면 이동 ────────────────────────────
    private void ExecuteWarningOrMoveTurn(PlayerUnit player)
    {
        ClearChargeDanger();
        chargeDir = Vector2Int.zero;

        // 일직선 여부 확인 (같은 행 또는 같은 열)
        bool inLine = player.GridPos.x == GridPos.x || player.GridPos.y == GridPos.y;

        // 일직선이더라도 바로 앞이 벽(땅 원소 포함)으로 막혀 있으면 돌진 포기
        if (inLine)
        {
            Vector2Int dir       = GridUtil.SnapToCardinal(player.GridPos - GridPos);
            Tile       firstTile = BoardManager.Instance.GetTile(GridPos + dir);
            if (firstTile == null || firstTile.IsWall)
                inLine = false;
        }

        if (!inLine)
        {
            // 일직선 아님 or 막힘 → BFS 1칸 이동으로 우회
            AdvanceOneTileToward(player.GridPos);
            return;
        }

        // 일직선 + 경로 열려있음 → 돌진 예고
        chargeDir = GridUtil.SnapToCardinal(player.GridPos - GridPos);

        RefreshWarning();
        ShowAttackIntent(true);

        GameUI.Instance?.ShowNotify($"⚡ {CombatHitSource.GetEnemyName(this)} 돌진 예고!", 1.5f);
    }

    // ── 짝수 턴: 예고 있으면 돌진, 없으면 이동 ──────────────────────────
    private void ExecuteChargeOrMoveTurn(PlayerUnit player)
    {
        if (chargeDir == Vector2Int.zero)
        {
            // 예고 없었음 → BFS 1칸 이동
            AdvanceOneTileToward(player.GridPos);
            return;
        }

        // 돌진 실행
        ClearChargeDanger();

        Vector2Int direction = chargeDir;
        chargeDir = Vector2Int.zero;
        var chargePath = new List<Vector2Int>();
        TraceCharge(direction, false, chargePath, out var target, out var water);

        GameUI.Instance?.ShowNotify($"⚡ {CombatHitSource.GetEnemyName(this)} 돌진!", 1.0f);

        Vector3 chargeEnd = chargePath.Count > 0
            ? BoardManager.Instance.GridToWorld(chargePath[chargePath.Count - 1])
            : BoardManager.Instance.GridToWorld(GridPos + direction);
        if (target != null) chargeEnd = target.transform.position;
        OnAttackPresented(chargeEnd, true);
        EffectManager.Instance?.PlayHoofDust(transform.position, direction);

        StartCoroutine(ChargeCoroutine(BeginBoardMotion(), direction, chargePath, target, water));
    }

    private void TraceCharge(Vector2Int direction, bool forecast, List<Vector2Int> path,
        out PlayerUnit target, out FloorObject water)
    {
        target = null;
        water = null;
        var board = BoardManager.Instance;
        for (Vector2Int pos = GridPos + direction; board.IsInBounds(pos); pos += direction)
        {
            Tile tile = board.GetTile(pos);
            if (tile == null || tile.IsWall) break;
            if (tile.IsOccupied)
            {
                if (!(tile.OccupiedUnit is PlayerUnit player) || !player.IsAlive) break;
                if (!forecast)
                {
                    target = player;
                    break;
                }
            }

            path.Add(pos);
            var floor = FloorObjectManager.Instance?.GetAt(pos);
            if (floor != null && floor.Type == FloorObject.ObjectType.Element && floor.Element == FloorObject.ElementType.Water)
            {
                water = floor;
                break;
            }
        }
    }

    private IEnumerator ChargeCoroutine(int motion, Vector2Int direction, List<Vector2Int> path, PlayerUnit target, FloorObject water)
    {
        const float stepDuration = 0.065f;
        Vector2Int prevPos = GridPos;
        Vector2Int targetedTile = target != null ? target.GridPos : default;
        var renderer = chargeFrames != null ? GetComponent<SpriteRenderer>() : null;
        if (renderer != null)
        {
            UpdateFacing(GridPos, GridPos + direction);
            SetBoardMotionSprite(motion, renderer, chargeFrames[0]);
        }
        bool showedGallop = false;
        foreach (var pos in path)
        {
            if (!OwnsBoardMotion(motion)) yield break;

            UpdateFacing(prevPos, pos);

            Vector3 startPos  = transform.position;
            Vector3 targetPos = BoardManager.Instance.GridToWorld(pos);

            SetBoardPosition(pos);

            float elapsed = 0f;
            while (elapsed < stepDuration)
            {
                if (!OwnsBoardMotion(motion)) yield break;
                if (!showedGallop && renderer != null && elapsed >= 0.025f)
                {
                    SetBoardMotionSprite(motion, renderer, chargeFrames[1]);
                    showedGallop = true;
                }
                transform.position = Vector3.Lerp(startPos, targetPos, elapsed / stepDuration);
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!OwnsBoardMotion(motion)) yield break;
            transform.position = targetPos;
            prevPos = pos;
        }
        if (!OwnsBoardMotion(motion)) yield break;
        if (target != null && target.IsAlive && target.GridPos == targetedTile)
        {
            if (renderer != null)
                SetBoardMotionSprite(motion, renderer, chargeFrames[2]);
            else if (!CompleteBoardMotion(motion))
                yield break;

            EffectManager.Instance?.PlayChargeStop(transform.position, direction, true);
            target.TakeImpact(attackDamage, new CombatHitSource(this));
            if (renderer != null)
            {
                yield return new WaitForSeconds(0.09f);
                CompleteBoardMotion(motion);
            }
            yield break;
        }

        if (!CompleteBoardMotion(motion)) yield break;
        if (water != null && FloorObjectManager.Instance?.GetAt(GridPos) == water)
            ActivateLandingTile(water.GridPos);
        else
        {
            Tile ahead = BoardManager.Instance.GetTile(GridPos + direction);
            EffectManager.Instance?.PlayChargeStop(transform.position, direction,
                ahead != null && (ahead.IsWall || ahead.IsOccupied));
        }
    }

    // ── 예고 하이라이트 관리 ─────────────────────────────────────────────
    private void ClearChargeDanger()
    {
        foreach (var pos in chargeDangerTiles)
            BoardManager.Instance.GetTile(pos)?.SetDanger(this, false, specialPattern: true);
        chargeDangerTiles.Clear();
        foreach (var mark in routeMarks) mark.enabled = false;
        HideAttackIntent();
    }

    /// <summary>TurnManager.RefreshAllEnemyWarnings에서 호출 — 예고 경로 재표시</summary>
    public override void RefreshWarning()
    {
        if (chargeDir == Vector2Int.zero || !IsAlive) return;

        projectedChargeTiles.Clear();
        TraceCharge(chargeDir, true, projectedChargeTiles, out _, out _);
        foreach (var pos in chargeDangerTiles)
            if (!projectedChargeTiles.Contains(pos))
                BoardManager.Instance.GetTile(pos)?.SetDanger(this, false, specialPattern: true);
        foreach (var pos in projectedChargeTiles)
            BoardManager.Instance.GetTile(pos)?.SetDanger(this, true, specialPattern: true);
        chargeDangerTiles.Clear();
        chargeDangerTiles.AddRange(projectedChargeTiles);
        ShowChargeRoute();
    }

    private void ShowChargeRoute()
    {
        // The same chevrons denote a direction of travel in the golem encounter.
        Sprite arrow = UnitSpriteCache.LoadBoardFrames("Effects/EclipseWallRoute", 1)?[0];
        if (arrow == null) return;
        var rotation = Quaternion.Euler(0, 0, Mathf.Atan2(chargeDir.y, chargeDir.x) * Mathf.Rad2Deg);
        int used = 0;
        foreach (var pos in chargeDangerTiles)
        {
            if (used == routeMarks.Count)
            {
                var mark = new GameObject("ChargeRoute").AddComponent<SpriteRenderer>();
                mark.transform.SetParent(transform, true);
                mark.sortingOrder = 4;
                mark.sprite = arrow;
                routeMarks.Add(mark);
            }
            var view = routeMarks[used++];
            view.transform.SetPositionAndRotation(BoardManager.Instance.GridToWorld(pos), rotation);
            view.enabled = true;
        }
        for (int i = used; i < routeMarks.Count; i++) routeMarks[i].enabled = false;
    }

    protected override void OnDeath()
    {
        ClearChargeDanger();
        base.OnDeath();
    }
}
