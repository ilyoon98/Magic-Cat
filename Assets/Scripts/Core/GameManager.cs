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
    /// <summary>일시정지 중에 상태 전환이 유예되었는가 (Resume 시 부수효과 실행 여부 판단)</summary>
    private bool      pendingStateChange;

    [Header("References")]
    public BoardManager boardManager;
    public TurnManager  turnManager;

    /// <summary>플레이어를 처치한 적 이름 (게임오버 씬 선택에 사용)</summary>
    public static string LastKillerName = "";

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        CurrentState = GameState.Idle; // 타이틀 화면 중 입력 차단
    }

    /// <summary>startingStage: 1~3, 해당 스테이지부터 시작</summary>
    public void StartGame(int startingStage = 1)
    {
        LastKillerName = "";
        TurnManager.Instance?.Reset();        // 진행 중인 턴 처리 초기화
        StageManager.Instance?.InitStage(startingStage);
        ChangeState(GameState.PlayerTurn);
    }

    // ── 일시정지 / 재개 ───────────────────────────────────────────────────
    public void Pause()
    {
        if (CurrentState == GameState.Paused || CurrentState == GameState.Idle) return;
        stateBeforePause   = CurrentState;
        pendingStateChange = false;
        CurrentState       = GameState.Paused;
    }

    public void Resume()
    {
        if (CurrentState != GameState.Paused) return;

        GameState target   = stateBeforePause;
        bool      deferred = pendingStateChange;
        pendingStateChange = false;
        CurrentState       = target;

        // 일시정지 중 유예된 전환이 있었을 때만 전환 부수효과를 실행한다.
        // (메뉴만 열었다 닫은 경우 StartPlayerTurn을 다시 부르면 행동 횟수가 초기화된다)
        if (deferred)
        {
            if      (target == GameState.PlayerTurn) turnManager.StartPlayerTurn();
            else if (target == GameState.GameOver)   OnGameOver();
        }

        GameUI.Instance?.Refresh();
    }

    public void ChangeState(GameState newState)
    {
        // 이미 게임오버면 무시 — 함정 사망과 적 턴 종료 검사가 모두 OnPlayerDead를
        // 호출해 게임오버 연출·기록이 두 번 실행되는 것을 막는다.
        if (CurrentState == GameState.GameOver && newState == GameState.GameOver) return;

        // 일시정지 중 진행된 코루틴이 Paused를 덮어쓰지 않도록,
        // 복귀 대상만 바꾸고 현재 상태는 Paused로 유지한다.
        if (CurrentState == GameState.Paused && newState != GameState.Paused)
        {
            stateBeforePause   = newState;
            pendingStateChange = true;
            return;
        }

        CurrentState = newState;
        if (newState == GameState.PlayerTurn)
            turnManager.StartPlayerTurn();
        else if (newState == GameState.GameOver)
            OnGameOver();
    }

    public void OnPlayerDead()
    {
        if (CurrentState == GameState.GameOver) return;
        ChangeState(GameState.GameOver);
    }

    private void OnGameOver()
    {
        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        Debug.Log($"[GameManager] 게임오버 — Stage{stage}, Killer={LastKillerName}");

        // 패배 기록 해금 (갤러리용)
        if (!string.IsNullOrEmpty(LastKillerName))
            ProgressManager.UnlockDefeat(stage, LastKillerName);

        SpecialSceneController.Instance?.ShowGameOver(stage, LastKillerName);
    }
}
