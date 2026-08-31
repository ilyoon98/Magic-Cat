using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 별나방 — INDEX 9 (스테이지 3 몬스터 1)
///
/// 빠르게 접근하는 근접 공격형 나방. GoblinUnit/ShadowHandUnit과 동일하게
/// moveSpeed칸까지 추격 이동하고, 공격 준비·공격은 기본 EnemyUnit AI(1칸 근접)를 그대로 쓴다.
/// </summary>
public class StarMothUnit : EnemyUnit
{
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
                Attack(player);
            }
            return;
        }

        // ② 플레이어가 사거리 안 → 공격 준비 (이동 없음)
        if (IsInAttackRange(player))
        {
            willAttackNextTurn = true;
            return;
        }

        // ③ 사거리 밖 → moveSpeed칸 추격 이동 (테이블 값 — 빠른 이동 속도)
        var path = ComputeMovePath(player, maxSteps: moveSpeed);
        if (path.Count == 0) return;

        Vector2Int originalPos = GridPos;
        Vector2Int dest        = path[path.Count - 1];

        BoardManager.Instance.GetTile(GridPos)?.ClearUnit();
        GridPos = dest;
        BoardManager.Instance.GetTile(dest)?.SetUnit(this);

        StartCoroutine(VisualMove(path, originalPos));
    }

    // ── 경로 계산 (타일 임시 반영 후 원복) ─────────────────────────────────
    private List<Vector2Int> ComputeMovePath(PlayerUnit player, int maxSteps)
    {
        var path = new List<Vector2Int>();
        Vector2Int cur = GridPos;

        for (int step = 0; step < maxSteps; step++)
        {
            Vector2Int? next = BFSNextStep(cur, player.GridPos);
            if (next == null) break;

            Tile t = BoardManager.Instance.GetTile(next.Value);
            if (t == null || t.IsWall) break;
            if (next.Value == player.GridPos) break;
            if (t.IsOccupied) break;

            path.Add(next.Value);

            BoardManager.Instance.GetTile(cur)?.ClearUnit();
            BoardManager.Instance.GetTile(next.Value)?.SetUnit(this);
            cur = next.Value;
        }

        if (path.Count > 0)
        {
            BoardManager.Instance.GetTile(cur)?.ClearUnit();
            BoardManager.Instance.GetTile(GridPos)?.SetUnit(this);
        }
        return path;
    }

    // ── 시각적 이동 코루틴 ────────────────────────────────────────────────
    private IEnumerator VisualMove(List<Vector2Int> path, Vector2Int startPos)
    {
        const float stepDuration = 0.09f; // 별나방 — 빠른 접근
        Vector2Int prev = startPos;

        foreach (var pos in path)
        {
            if (this == null || !gameObject.activeInHierarchy) yield break;

            UpdateFacing(prev, pos);

            Vector3 from = transform.position;
            Vector3 to   = BoardManager.Instance.GridToWorld(pos);
            EffectManager.Instance?.PlayEnemyMoveVisual(
                EffectManager.EnemyAttackVisual.StarMothPrism, from, to);

            float elapsed = 0f;
            while (elapsed < stepDuration)
            {
                if (this == null || !gameObject.activeInHierarchy) yield break;
                float t = Mathf.Clamp01(elapsed / stepDuration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                transform.position = Vector3.Lerp(from, to, eased)
                    + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.16f);
                elapsed += Time.deltaTime;
                yield return null;
            }
            transform.position = to;
            prev = pos;
        }

        FloorObjectManager.Instance?.OnUnitEnterTile(this, GridPos);
    }
}
