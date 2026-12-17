using UnityEngine;
using System.Collections;

/// <summary>
/// 턴 구조
///
/// [플레이어 턴]
///   이동 / 평타 / 스킬 중 최대 2행동 선택
///   · 2행동 소진 → 보통 자동 종료. 원소마법사는 E와 수동 턴 종료를 기다린다.
///   · 1행동 후 Space → 수동으로 적 턴으로 전환
///
/// [AI 턴]
///   각 적이 아래 우선순위로 1가지만 수행 후 턴 종료
///     1. 공격 준비 완료 → 공격 실행
///     2. 플레이어가 사거리 안 → 공격 준비 (이동 없음)
///     3. 플레이어가 사거리 밖 → 1칸 이동
/// </summary>
public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance { get; private set; }

    public enum TurnPhase { PlayerTurn, EnemyTurn }
    public TurnPhase CurrentPhase { get; private set; }
    public int TurnCount { get; private set; }

    private PlayerUnit player;
    private bool isProcessing; // 적 처리 중 중복 입력 방지
    private int forecastLayoutVersion = -1;

    private void LateUpdate()
    {
        var board = BoardManager.Instance;
        if (board == null || GameManager.Instance?.CurrentState != GameManager.GameState.PlayerTurn
            || GameManager.IsResolvingVictory || forecastLayoutVersion == board.ThreatLayoutVersion)
            return;

        RefreshAllEnemyWarnings();
        GameUI.Instance?.RefreshTacticalGuidance();
        GameManager.Instance.RefreshCombatPressure();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void SetPlayer(PlayerUnit p) { player = p; }
    public PlayerUnit GetPlayer() => player;

    /// <summary>게임 재시작 시 처리 중 상태와 턴 수를 초기화</summary>
    public void Reset(int completedTurns = 0)
    {
        StopAllCoroutines();
        isProcessing = false;
        forecastLayoutVersion = -1;
        CurrentPhase = TurnPhase.PlayerTurn;
        TurnCount    = Mathf.Max(0, completedTurns);
    }

    private void TickAllStatusEffects()
    {
        player?.GetComponent<StatusEffectHandler>()?.TickEffects();

        // 플레이어가 화상으로 쓰러진 틱에는 적 상태이상을 더 처리하지 않는다.
        // 마지막 적까지 동시에 죽으면 GameOver와 MapClear가 경쟁하는 결과가 된다.
        if (player == null || !player.IsAlive) return;

        var snapshot = new System.Collections.Generic.List<EnemyUnit>(
            EnemyManager.Instance.GetActiveEnemies());
        foreach (var enemy in snapshot)
            enemy?.GetComponent<StatusEffectHandler>()?.TickEffects();
    }

    // ── 플레이어 턴 시작 ──────────────────────────────────────────────────
    public void StartPlayerTurn()
    {
        if (player == null) return;
        TurnCount++;
        CurrentPhase = TurnPhase.PlayerTurn;
        isProcessing = false;
        player.StartTurn();
        FloorObjectManager.Instance?.OnTurnStart();
        GameManager.Instance?.RefreshCombatPressure();
        GameUI.Instance?.Refresh();
        GameUI.Instance?.ShowTurnBanner(true);
        player.GetComponent<PlayerInputController>()?.RefreshMoveHighlight();
    }

    // ── 플레이어 행동 1개 완료 시 호출 ───────────────────────────────────
    /// <summary>
    /// 행동을 모두 쓰면, 원소변경이 가능한 턴을 제외하고 자동으로 적 턴을 시작한다.
    /// </summary>
    public void OnPlayerActed()
    {
        if (isProcessing) return;
        if (GameManager.Instance?.CurrentState != GameManager.GameState.PlayerTurn || GameManager.IsResolvingVictory) return;

        GameManager.Instance?.RefreshCombatPressure();
        GameUI.Instance?.Refresh();

        if (player == null || !player.HasActedThisTurn) return;

        if (player.GetSkill(2) is Skill_ElementChange)
        {
            player.GetComponent<PlayerInputController>()?.ClearBoardPreviews();
            return;
        }

        EndPlayerTurn();
    }

    // ── 플레이어 턴 종료 (2행동 소진 or 수동 스킵) ───────────────────────
    private void EndPlayerTurn()
    {
        if (isProcessing) return;
        isProcessing = true;
        // Only discard an unused echo. A fired echo finishes fading with its projectile.
        if (player is ArcanePlayerUnit arcane && arcane.HasSpatialEcho)
            arcane.ClearSpatialEchoImmediate();
        GameManager.Instance?.ChangeState(GameManager.GameState.EnemyTurn);
        player?.GetComponent<PlayerInputController>()?.RefreshMoveHighlight();
        GameUI.Instance?.Refresh();
        StartCoroutine(RunEnemyTurn());
    }

    // ── 수동 턴 종료 (Space) — 행동 수와 무관하게 즉시 적 턴 ─────────────
    public void SkipTurn()
    {
        if (CurrentPhase != TurnPhase.PlayerTurn || isProcessing || GameManager.IsResolvingVictory) return;
        if (GameUI.BlocksBattleInput) return;
        if (GameManager.Instance?.CurrentState != GameManager.GameState.PlayerTurn) return;
        EndPlayerTurn();
    }

    // ── 적 턴 처리 ────────────────────────────────────────────────────────
    private IEnumerator RunEnemyTurn()
    {
        CurrentPhase = TurnPhase.EnemyTurn;
        GameUI.Instance?.Refresh();
        player?.GetComponent<PlayerInputController>()?.RefreshMoveHighlight();

        yield return null;

        // 두 번째 행동이 장거리 투사체라면 실제 명중 결과가 확정된 뒤 적 턴을 진행한다.
        // 고정 지연만 두면 보드 반대편으로 발사한 공격이 적 이동보다 늦게 도착할 수 있다.
        float projectileWait = 0f;
        while ((SkillProjectile.HasActiveProjectiles || (player != null && player.IsInBoardMotion))
            && projectileWait < 1.25f)
        {
            projectileWait += Time.deltaTime;
            yield return null;
        }

        var stateAfterProjectile = GameManager.Instance?.CurrentState;
        if (stateAfterProjectile == GameManager.GameState.MapClear ||
            stateAfterProjectile == GameManager.GameState.GameOver ||
            stateAfterProjectile == GameManager.GameState.Idle || GameManager.IsResolvingVictory)
        {
            yield break;
        }

        GameUI.Instance?.ShowTurnBanner(false);
        TickAllStatusEffects();

        // 화상 같은 턴 시작 지속 피해로 플레이어가 사망하면 적 행동을 진행하지 않는다.
        if (player == null || !player.IsAlive)
        {
            GameManager.Instance?.OnPlayerDead();
            yield break;
        }

        // 지속 피해로 마지막 적이 쓰러지면 EnemyManager의 짧은 사망 연출 뒤
        // MapClearSequence가 시작된다. 그 사이 PlayerTurn으로 잠깐 복귀하지 않는다.
        if (EnemyManager.Instance.GetActiveEnemies().Count == 0)
            yield break;

        ClearAllEnemyWarnings();

        yield return EnemyManager.Instance.ExecuteAllEnemyTurns(player);

        // 고정 지연으로는 장거리 돌진·다중 이동·물 원소 연쇄 넉백이 끝나기 전에
        // 플레이어 턴이 열릴 수 있다. 실제 월드 위치가 논리 그리드에 도착할 때까지 기다린다.
        float enemyMotionWait = 0f;
        yield return null; // 이번 프레임에 시작된 이동 코루틴이 첫 좌표를 선점하도록 보장
        while (EnemyManager.Instance != null
               && EnemyManager.Instance.HasMovingEnemies()
               && enemyMotionWait < 1.5f)
        {
            enemyMotionWait += Time.deltaTime;
            yield return null;
        }

        // 공격 모션의 정점에서 피해가 들어가는 동안 다음 턴이나 생존 판정을 먼저 열지 않는다.
        float impactWait = 0f;
        while (EnemyAttackQueue.HasPending && impactWait < 1.2f)
        {
            impactWait += Time.deltaTime;
            yield return null;
        }

        if (player == null || !player.IsAlive)
        {
            GameManager.Instance?.OnPlayerDead();
            yield break;
        }

        var gs = GameManager.Instance.CurrentState;
        if (gs == GameManager.GameState.MapClear ||
            gs == GameManager.GameState.GameOver  ||
            gs == GameManager.GameState.Idle)
        {
            yield break;
        }

        RefreshAllEnemyWarnings(afterEnemyTurn: true);
        GameManager.Instance.ChangeState(GameManager.GameState.PlayerTurn);
    }

    private void ClearAllEnemyWarnings()
    {
        foreach (var enemy in EnemyManager.Instance.GetActiveEnemies())
            enemy?.ClearWarning();
    }

    private void RefreshAllEnemyWarnings(bool afterEnemyTurn = false)
    {
        var enemies = EnemyManager.Instance.GetActiveEnemies();
        // 3-2에서는 부엉이와 복제체의 사선을 번갈아 예고한다. 다른 적이 사선을
        // 가리고 있어도 처치 시 열릴 수 있으므로 표시를 만들기 전에 준비 상태로 판단한다.
        const int chronoOwl = 14;
        if (afterEnemyTurn && enemies.Exists(e => e != null && e.EnemyIndex == chronoOwl && e.IsPreparingStrike))
            foreach (var enemy in enemies)
                if (enemy is DoppelgangerUnit copy && copy.IsPreparingStrike)
                    copy.CancelPreparedStrike();

        foreach (var enemy in enemies)
            enemy?.RefreshWarning();
        if (afterEnemyTurn)
            foreach (var enemy in enemies)
                if (enemy is GolemUnit golem) golem.EnsureEscape(player, enemies);
        forecastLayoutVersion = BoardManager.Instance?.ThreatLayoutVersion ?? -1;
    }
}
