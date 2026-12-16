using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    public static bool IsResolvingVictory => EnemyManager.Instance?.IsAwaitingMapClear == true;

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
        ResetBattleCallbacks();
        TurnManager.Instance?.Reset();        // 진행 중인 턴 처리 초기화
        StageManager.Instance?.InitStage(startingStage);
        ChangeState(GameState.PlayerTurn);
    }

    public bool TryRetryCurrentMap()
    {
        var stage = StageManager.Instance;
        if (CurrentState is not (GameState.GameOver or GameState.Paused)
            || stage?.CanRetryCurrentMap != true) return false;

        ResetBattleCallbacks();
        if (!stage.RetryCurrentMap()) return false;
        ChangeState(GameState.PlayerTurn);
        return true;
    }

    /// <summary>
    /// 진행 중인 턴·적 전멸 판정·맵 전환을 모두 중단하고 비전투 화면으로 돌아간다.
    /// 각 UI가 일부 매니저만 초기화해 이전 전투의 지연 콜백이 남는 일을 막는다.
    /// </summary>
    public void ReturnToIdle()
    {
        ResetBattleCallbacks();
        // 숨겨진 보드의 이동 코루틴이 이후에 함정·회복 타일을 발동하지 않게 한다.
        var player = TurnManager.Instance?.GetPlayer();
        if (player != null)
        {
            player.CancelBoardMotion();
            player.StopAllCoroutines();
        }
        TurnManager.Instance?.Reset();
        StageManager.Instance?.ForgetCurrentMap();
        BoardBackground.Instance?.SetStage(0);
        EffectManager.Instance?.ClearBattleEffects();
        EnemyManager.Instance?.Reset();
        FloorObjectManager.Instance?.ClearAll();
        WallManager.Instance?.ClearAll();
        boardManager?.ClearAllHighlights();
        ChangeState(GameState.Idle);
    }

    private void ResetBattleCallbacks()
    {
        CancelPendingGameOver();
        EnemyAttackQueue.CancelAll();
        SkillProjectile.CancelAll();
        LastKillerName = "";
        LastKillerUnit = null;
        StageManager.Instance?.CancelPendingTransition();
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
        {
            EndBattlePresentation();
            OnGameOver(StageManager.Instance?.CurrentStage ?? 1, Unit.NormalizePlayerKillerKey(LastKillerName));
        }
        else if (newState == GameState.MapClear || newState == GameState.Idle)
            EndBattlePresentation();
    }

    public void OnPlayerDead()
    {
        if (CurrentState is GameState.Idle or GameState.MapClear or GameState.GameOver || gameOverPending) return;

        // 입력과 턴 진행은 즉시 잠그고, 보드와 초상화의 패배 연출을 끝까지 보여준다.
        gameOverPending = true;
        if (CurrentState == GameState.Paused) Time.timeScale = 1f;
        CurrentState = GameState.GameOver;
        SkillProjectile.CancelAll();
        EndBattlePresentation();
        int stage = StageManager.Instance?.CurrentStage ?? 1;
        string killerKey = Unit.NormalizePlayerKillerKey(LastKillerName);
        SpecialSceneController.Instance?.PreloadDefeatArt(stage, killerKey);
        gameOverRoutine = StartCoroutine(ShowGameOverAfterDeath(turnManager?.GetPlayer(), stage, killerKey));
    }

    private void EndBattlePresentation()
    {
        AudioManager.Instance?.StopBossWarningLoop();
        AudioManager.Instance?.EndBattleAmbience(immediate: CurrentState == GameState.Idle);
        var player = turnManager?.GetPlayer();
        if (player is ArcanePlayerUnit arcane) arcane.ClearSpatialEchoImmediate();
        player?.GetComponent<PlayerInputController>()?.ClearBoardPreviews();
        GameUI.Instance?.HideTileInfo();
        GameUI.Instance?.Refresh();
        RefreshCombatPressure();
    }

    public void RefreshCombatPressure()
    {
        if (CurrentState == GameState.Paused) return;

        float pressure = 0f;
        var player = turnManager?.GetPlayer();
        if ((CurrentState == GameState.PlayerTurn || CurrentState == GameState.EnemyTurn)
            && player != null && player.IsAlive)
        {
            pressure = player.currentHp <= 1 ? 0.90f : player.currentHp < player.maxHp ? 0.42f : 0.16f;
            if (StageManager.Instance?.IsBossMap == true) pressure = Mathf.Max(pressure, 0.48f);
            if (boardManager?.GetTile(player.GridPos)?.IsDanger == true) pressure = Mathf.Max(pressure, 0.74f);
        }

        AudioManager.Instance?.SetCombatPressure(pressure);
    }

    private System.Collections.IEnumerator ShowGameOverAfterDeath(PlayerUnit player, int stage, string killerKey)
    {
        float timeout = Time.unscaledTime + Unit.GetPlayerDefeatPresentationDuration(stage, killerKey) + 0.35f;
        yield return null;
        while ((player != null && player.IsPlayingDefeatPresentation && Time.unscaledTime < timeout)
               || PortraitPanel.Instance?.IsPlayingDefeatPortrait == true)
            yield return null;
        gameOverRoutine = null;
        gameOverPending = false;
        OnGameOver(stage, killerKey);
    }

    private void CancelPendingGameOver()
    {
        if (gameOverRoutine != null) StopCoroutine(gameOverRoutine);
        gameOverRoutine = null;
        gameOverPending = false;
    }

    private void OnGameOver(int stage, string killerKey)
    {
        Debug.Log($"[GameManager] 게임오버 — Stage{stage}, Killer={killerKey}");
        SpecialSceneController.Instance?.ShowGameOver(stage, killerKey);
    }
}
