using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // Idle = 게임 시작 전 (타이틀/스테이지 선택 화면) — 입력 완전 차단
    public enum GameState { Idle, PlayerTurn, EnemyTurn, MapClear, GameOver, Paused }
    public GameState CurrentState    { get; private set; } = GameState.Idle;
    private GameState stateBeforePause;
    private Coroutine gameOverRoutine;
    private bool gameOverPending;

    [Header("References")]
    public BoardManager boardManager;
    public TurnManager  turnManager;

    /// <summary>플레이어를 처치한 적 이름 (게임오버 씬 선택에 사용)</summary>
    public static string LastKillerName = "";
    /// <summary>마지막 피해를 준 적 인스턴스. 처치자 자체가 참여하는 패배 연출에 사용.</summary>
    public static EnemyUnit LastKillerUnit;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Time.timeScale = 1f;
        CurrentState = GameState.Idle; // 타이틀 화면 중 입력 차단
    }

    /// <summary>startingStage: 1~3, 해당 스테이지부터 시작</summary>
    public void StartGame(int startingStage = 1)
    {
        CancelPendingGameOver();
        Unit.CancelPendingAttackImpacts();
        LastKillerName = "";
        LastKillerUnit = null;
        SkillProjectile.CancelAll();
        TurnManager.Instance?.Reset();        // 진행 중인 턴 처리 초기화
        StageManager.Instance?.CancelPendingTransition();
        StageManager.Instance?.InitStage(startingStage);
        ChangeState(GameState.PlayerTurn);
    }

    /// <summary>
    /// 진행 중인 턴·적 전멸 판정·맵 전환을 모두 중단하고 비전투 화면으로 돌아간다.
    /// 각 UI가 일부 매니저만 초기화해 이전 전투의 지연 콜백이 남는 일을 막는다.
    /// </summary>
    public void ReturnToIdle()
    {
        CancelPendingGameOver();
        Unit.CancelPendingAttackImpacts();
        SkillProjectile.CancelAll();
        LastKillerName = "";
        LastKillerUnit = null;
        // 이동/피격 애니메이션을 진행하던 플레이어가 메뉴 이탈 후 다시 움직여
        // 숨겨진 보드의 함정·회복 타일을 뒤늦게 발동하지 않도록 먼저 중지한다.
        TurnManager.Instance?.GetPlayer()?.StopAllCoroutines();
        TurnManager.Instance?.Reset();
        StageManager.Instance?.CancelPendingTransition();
        EnemyManager.Instance?.Reset();
        ChangeState(GameState.Idle);
    }

    // ── 일시정지 / 재개 ───────────────────────────────────────────────────
    public void Pause()
    {
        if (CurrentState == GameState.Paused || CurrentState == GameState.Idle) return;
        stateBeforePause = CurrentState;
        CurrentState = GameState.Paused;
        Time.timeScale = 0f;
    }

    public void Resume()
    {
        if (CurrentState != GameState.Paused) return;
        CurrentState = stateBeforePause;
        Time.timeScale = 1f;
        GameUI.Instance?.Refresh();
    }

    public void ChangeState(GameState newState)
    {
        // 이미 게임오버면 무시 — 함정 사망과 적 턴 종료 검사가 모두 OnPlayerDead를
        // 호출해 게임오버 연출·기록이 두 번 실행되는 것을 막는다.
        if (CurrentState == GameState.GameOver && newState == GameState.GameOver) return;

        // 주의: 여기서 Paused 상태를 보호하려 들면 안 된다.
        // GameUI.GoTitle / GoStageSelect는 메뉴(=Paused)에서 Resume 없이 곧바로
        // ChangeState(Idle)로 빠져나간다. 그 전환을 유예하면 Paused에 갇혀
        // 이후 StartGame의 PlayerTurn 전환까지 막히고 입력이 완전히 죽는다.
        if (newState != GameState.Paused)
            Time.timeScale = 1f;

        CurrentState = newState;
        if (newState == GameState.PlayerTurn)
            turnManager.StartPlayerTurn();
        else if (newState == GameState.GameOver)
            OnGameOver();
    }

    public void OnPlayerDead()
    {
        if (CurrentState == GameState.GameOver || gameOverPending) return;

        // 입력과 턴 진행은 즉시 잠그되, 결과 원화는 보드 위 사망 모션이 끝난 뒤 연다.
        gameOverPending = true;
        Time.timeScale = 1f;
        CurrentState = GameState.GameOver;
        SkillProjectile.CancelAll();
        gameOverRoutine = StartCoroutine(ShowGameOverAfterDeath());
    }

    private System.Collections.IEnumerator ShowGameOverAfterDeath()
    {
        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        float presentationDuration =
            Unit.GetPlayerDefeatPresentationDuration(stage, LastKillerName);
        yield return new WaitForSecondsRealtime(presentationDuration);
        gameOverRoutine = null;
        gameOverPending = false;
        OnGameOver();
    }

    private void CancelPendingGameOver()
    {
        if (gameOverRoutine != null) StopCoroutine(gameOverRoutine);
        gameOverRoutine = null;
        gameOverPending = false;
    }

    private void OnGameOver()
    {
        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        string killerKey = Unit.NormalizePlayerKillerKey(LastKillerName);
        Debug.Log($"[GameManager] 게임오버 — Stage{stage}, Killer={killerKey}");

        // 패배 기록 해금 (갤러리용)
        if (!string.IsNullOrEmpty(killerKey))
            ProgressManager.UnlockDefeat(stage, killerKey);

        SpecialSceneController.Instance?.ShowGameOver(stage, killerKey);
    }
}
