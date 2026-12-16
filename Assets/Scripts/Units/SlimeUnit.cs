using UnityEngine;

/// <summary>
/// 슬라임 (노말) — INDEX 4
///
/// 기본 AI는 EnemyUnit과 동일.
/// 사망 시 소형슬라임 2마리로 분열.
/// </summary>
public class SlimeUnit : EnemyUnit
{
    /// <summary>
    /// true이면 OnDeath에서 즉시 분열하지 않음.
    /// 흑마법 체인킬 시 ChainKillSplash 이후 OnAfterChainKill에서 분열.
    /// </summary>
    private bool _deferSplit = false;

    protected override void Awake() { base.Awake(); }

    // ── 체인킬 훅 오버라이드 ─────────────────────────────────────────────
    public override void PrepareForChainKill() => _deferSplit = true;
    public override void CancelChainKillPrep() => _deferSplit = false;
    public override void OnAfterChainKill()
    {
        _deferSplit = false;
        SpawnSplitSlimes(); // ChainKillSplash 완료 후 분열
    }

    protected override void OnDeath()
    {
        // 흑마법 체인킬 시에는 OnAfterChainKill에서 분열 → 여기선 억제
        if (!_deferSplit)
            SpawnSplitSlimes();
        base.OnDeath(); // ClearWarning + EnemyManager 해제 + SetActive(false)
    }

    private void SpawnSplitSlimes()
    {
        if (EnemySpawnManager.Instance == null) return;

        Vector2Int[] dirs =
        {
            Vector2Int.up, Vector2Int.down,
            Vector2Int.left, Vector2Int.right
        };

        int spawned = 0;
        foreach (var dir in dirs)
        {
            if (spawned >= 2) break;

            Vector2Int pos  = GridPos + dir;
            Tile        tile = BoardManager.Instance.GetTile(pos);
            if (tile == null || tile.IsOccupied || tile.IsWall) continue;

            if (EnemySpawnManager.Instance.SpawnEnemy(5, pos, GridPos) != null)
                spawned++; // INDEX 5 = 소형슬라임
        }

        if (spawned > 0)
        {
            AudioManager.Instance?.PlaySFX("SFX_SlimeSplit");
            GameUI.Instance?.ShowNotify($"💧 {CombatHitSource.GetEnemyName(this)} 분열!", 1.0f);
        }
    }
}
