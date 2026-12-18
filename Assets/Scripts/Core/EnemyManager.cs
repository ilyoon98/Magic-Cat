using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class EnemyManager : MonoBehaviour
{
    public static EnemyManager Instance { get; private set; }

    private List<EnemyUnit> activeEnemies = new List<EnemyUnit>();

    /// <summary>
    /// MapClear 체크 대기 중 여부.
    /// 여러 적이 동시에 사망해도 체크는 1회만 실행.
    /// </summary>
    private bool _mapClearCheckPending = false;
    private float enemyDefeatPresentationEndAt;
    public bool IsAwaitingMapClear => _mapClearCheckPending && activeEnemies.Count == 0;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void RegisterEnemy(EnemyUnit enemy)
    {
        if (!activeEnemies.Contains(enemy))
        {
            activeEnemies.Add(enemy);
            if (_mapClearCheckPending) GameUI.Instance?.Refresh();
            else GameUI.Instance?.RefreshEnemyTracker();
        }
    }

    public void OnEnemyDefeated(EnemyUnit enemy)
    {
        activeEnemies.Remove(enemy);
        enemyDefeatPresentationEndAt = Mathf.Max(enemyDefeatPresentationEndAt, enemy.EnemyDefeatPresentationEndAt);
        Debug.Log($"[EnemyManager] 적 처치. 남은: {activeEnemies.Count}");
        // 1프레임 지연 후 체크 — 슬라임 분열 등 사망 직후 스폰이 완료된 뒤 판정
        if (activeEnemies.Count == 0 && !_mapClearCheckPending)
        {
            _mapClearCheckPending = true;
            TurnManager.Instance?.GetPlayer()?.GetComponent<PlayerInputController>()?.ClearBoardPreviews();
            StartCoroutine(CheckMapClearNextFrame());
        }
        GameUI.Instance?.Refresh();
        GameManager.Instance?.RefreshCombatPressure();
    }

    private IEnumerator CheckMapClearNextFrame()
    {
        yield return null; // 이번 프레임의 분열 스폰 등 완료 대기
        // 마지막 적의 사망 페이드가 보인 뒤 클리어 화면으로 전환한다.
        yield return new WaitForSeconds(0.32f);
        while (activeEnemies.Count == 0 && (SkillProjectile.HasActiveProjectiles || Time.time < enemyDefeatPresentationEndAt))
            yield return null;
        _mapClearCheckPending = false;

        if (activeEnemies.Count != 0) yield break;

        var gameState = GameManager.Instance?.CurrentState;
        if (gameState == GameManager.GameState.PlayerTurn
            || gameState == GameManager.GameState.EnemyTurn)
            StageManager.Instance?.OnMapCleared();
    }

    public void SpawnBoss(EnemyUnit boss)
    {
        boss.SetAsBoss();
        RegisterEnemy(boss);
    }

    /// <summary>
    /// 적을 한 마리씩 처리한다. 예전에는 같은 프레임에 전부 실행되어 이동과 공격이
    /// 겹쳤고, 첫 공격으로 플레이어가 쓰러져도 뒤쪽 적의 지연 타격이 함께 예약됐다.
    /// 각 행동의 이동/명중이 끝난 뒤 다음 적을 열어 연출과 처치자를 일치시킨다.
    /// </summary>
    public IEnumerator ExecuteAllEnemyTurns(PlayerUnit player)
    {
        foreach (var enemy in new List<EnemyUnit>(activeEnemies))
        {
            // 앞선 적의 공격으로 플레이어가 쓰러졌다면 나머지 적은 행동하지 않는다.
            // 계속 순회하면 실제 처치자 이후의 공격 알림과 킬러 기록이 덮어써진다.
            if (player == null || !player.IsAlive) break;

            if (enemy != null && enemy.IsAlive)
            {
                enemy.ExecuteTurn(player);

                // 이번 프레임에 시작한 코루틴이 논리 좌표와 화면 좌표를 벌려놓을 시간을 준다.
                yield return null;

                float motionWait = 0f;
                while (HasMovingEnemies() && motionWait < 1.2f)
                {
                    motionWait += Time.deltaTime;
                    yield return null;
                }

                float impactWait = 0f;
                while (EnemyAttackQueue.HasPending && impactWait < 0.8f)
                {
                    impactWait += Time.deltaTime;
                    yield return null;
                }

                if (player == null || !player.IsAlive) break;
            }
        }
    }

    /// <summary>
    /// 논리 그리드 좌표는 선점됐지만 화면상의 적이 아직 해당 칸에 도착하지 않은 상태인지 확인한다.
    /// 센타우루스 돌진·고블린 다중 이동·물 원소 넉백을 하나의 기준으로 기다릴 수 있다.
    /// </summary>
    public bool HasMovingEnemies()
    {
        if (BoardManager.Instance == null) return false;

        foreach (var enemy in activeEnemies)
        {
            if (enemy == null || !enemy.IsAlive || !enemy.gameObject.activeInHierarchy) continue;
            Vector3 expected = BoardManager.Instance.GridToWorld(enemy.GridPos);
            if ((enemy.transform.position - expected).sqrMagnitude > 0.0004f)
                return true;
        }
        return false;
    }

    public void Reset()
    {
        // 마지막 적 사망 뒤 대기 중인 맵 클리어 판정이 새 게임/타이틀에서
        // 뒤늦게 실행되지 않도록 보류 중인 코루틴까지 함께 정리한다.
        StopAllCoroutines();
        _mapClearCheckPending = false;
        enemyDefeatPresentationEndAt = 0f;

        foreach (var enemy in activeEnemies)
        {
            if (enemy == null) continue;
            enemy.ClearWarning();
            Tile tile = BoardManager.Instance?.GetTile(enemy.GridPos);
            if (tile?.OccupiedUnit == enemy) tile.ClearUnit();
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }
        activeEnemies.Clear();
        GameUI.Instance?.RefreshEnemyTracker();
    }

    /// <summary>
    /// 활성 적 목록의 복사본. 순회 도중 적이 죽으면 OnEnemyDefeated가 내부 리스트를
    /// 수정하므로, 원본을 그대로 넘기면 순회 중 예외가 난다.
    /// </summary>
    public List<EnemyUnit> GetActiveEnemies() => new List<EnemyUnit>(activeEnemies);
}
