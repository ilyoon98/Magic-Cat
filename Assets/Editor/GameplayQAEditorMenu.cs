using UnityEditor;
using UnityEngine;

/// <summary>
/// 플레이 모드 자동 QA가 실제 적 사망과 맵 전환 경로를 빠르게 반복할 수 있게 한다.
/// Editor 어셈블리에만 포함되므로 게임 빌드 UI와 입력에는 영향을 주지 않는다.
/// </summary>
public static class GameplayQAEditorMenu
{
    [MenuItem("QA/Defeat Current Map Enemies", false, 10)]
    private static void DefeatCurrentMapEnemies()
    {
        CheatManager.Instance?.DefeatAllEnemies();
        Debug.Log("[QA] 현재 맵의 활성 적 전멸 요청");
    }

    [MenuItem("QA/Defeat Current Map Enemies", true)]
    private static bool CanDefeatCurrentMapEnemies()
    {
        return Application.isPlaying && EnemyManager.Instance != null;
    }

    [MenuItem("QA/Advance to Next Map", false, 20)]
    private static void AdvanceToNextMap()
    {
        ResultScreen.Instance?.Hide();
        StageManager.Instance?.AdvanceMap();
        Debug.Log("[QA] 다음 맵 진행 요청");
    }

    [MenuItem("QA/Advance to Next Map", true)]
    private static bool CanAdvanceToNextMap()
    {
        return Application.isPlaying
            && StageManager.Instance != null
            && StageManager.Instance.CurrentMap < 3;
    }

    [MenuItem("QA/End Player Turn", false, 30)]
    private static void EndPlayerTurn()
    {
        TurnManager.Instance?.SkipTurn();
        Debug.Log("[QA] 플레이어 턴 종료 요청");
    }

    [MenuItem("QA/End Player Turn", true)]
    private static bool CanEndPlayerTurn()
    {
        return Application.isPlaying
            && GameManager.Instance != null
            && GameManager.Instance.CurrentState == GameManager.GameState.PlayerTurn;
    }

    [MenuItem("QA/Trigger Stage 1 Goblin Defeat", false, 34)]
    private static void TriggerStage1GoblinDefeat()
    {
        TriggerDefeat(1, "Goblin", "고블린 전리품");
    }

    [MenuItem("QA/Trigger Stage 1 Goblin Defeat", true)]
    private static bool CanTriggerStage1GoblinDefeat()
    {
        return CanTriggerDefeat(1);
    }

    [MenuItem("QA/Trigger Stage 1 BriarHound Defeat", false, 35)]
    private static void TriggerStage1BriarHoundDefeat()
    {
        TriggerDefeat(1, "BriarHound", "가시 사냥개 덩굴 포획");
    }

    [MenuItem("QA/Trigger Stage 1 BriarHound Defeat", true)]
    private static bool CanTriggerStage1BriarHoundDefeat()
    {
        return CanTriggerDefeat(1);
    }

    [MenuItem("QA/Trigger Stage 2 EclipseMarten Defeat", false, 36)]
    private static void TriggerStage2EclipseMartenDefeat()
    {
        TriggerDefeat(2, "EclipseMarten", "월식 담비 마력 강탈");
    }

    [MenuItem("QA/Trigger Stage 2 EclipseMarten Defeat", true)]
    private static bool CanTriggerStage2EclipseMartenDefeat()
    {
        return CanTriggerDefeat(2);
    }

    [MenuItem("QA/Trigger Stage 3 ChronoOwl Defeat", false, 37)]
    private static void TriggerStage3ChronoOwlDefeat()
    {
        TriggerDefeat(3, "ChronoOwl", "시계 부엉이 시간 정지");
    }

    [MenuItem("QA/Trigger Stage 3 ChronoOwl Defeat", true)]
    private static bool CanTriggerStage3ChronoOwlDefeat()
    {
        return CanTriggerDefeat(3);
    }

    [MenuItem("QA/Trigger Stage 3 Archmage Defeat", false, 38)]
    private static void TriggerStage3ArchmageDefeat()
    {
        TriggerDefeat(3, "Archmage", "대마법사 인형화");
    }

    [MenuItem("QA/Trigger Stage 3 Archmage Defeat", true)]
    private static bool CanTriggerStage3ArchmageDefeat()
    {
        return CanTriggerDefeat(3);
    }

    [MenuItem("QA/Trigger Stage 3 Trap Defeat", false, 39)]
    private static void TriggerStage3TrapDefeat()
    {
        TriggerDefeat(3, "Trap", "함정 포획");
    }

    [MenuItem("QA/Trigger Stage 3 Trap Defeat", true)]
    private static bool CanTriggerStage3TrapDefeat()
    {
        return CanTriggerDefeat(3);
    }

    [MenuItem("QA/Trigger Stage 3 StarMoth Defeat", false, 40)]
    private static void TriggerStage3StarMothDefeat()
    {
        TriggerDefeat(3, "StarMoth", "별나방 최면");
    }

    [MenuItem("QA/Trigger Stage 3 StarMoth Defeat", true)]
    private static bool CanTriggerStage3StarMothDefeat()
    {
        return CanTriggerDefeat(3);
    }

    [MenuItem("QA/Trigger Stage 3 Doppelganger Defeat", false, 41)]
    private static void TriggerStage3DoppelgangerDefeat()
    {
        TriggerDefeat(3, "Doppelganger", "도플갱어 대체");
    }

    [MenuItem("QA/Trigger Stage 3 Doppelganger Defeat", true)]
    private static bool CanTriggerStage3DoppelgangerDefeat()
    {
        return CanTriggerDefeat(3);
    }

    private static void TriggerDefeat(int stage, string killerKey, string label)
    {
        PlayerUnit player = TurnManager.Instance?.GetPlayer();
        if (player == null) return;

        GameManager.LastKillerName = killerKey;
        GameManager.LastKillerUnit = null;
        if (killerKey == "Doppelganger" && EnemyManager.Instance != null)
        {
            foreach (EnemyUnit enemy in EnemyManager.Instance.GetActiveEnemies())
            {
                if (enemy is DoppelgangerUnit)
                {
                    GameManager.LastKillerUnit = enemy;
                    break;
                }
            }
        }
        player.DefeatInstantly();
        GameManager.Instance?.OnPlayerDead();
        Debug.Log($"[QA] 스테이지 {stage} {label} 패배 요청");
    }

    private static bool CanTriggerDefeat(int stage)
    {
        PlayerUnit player = TurnManager.Instance?.GetPlayer();
        return Application.isPlaying
            && StageManager.Instance != null
            && StageManager.Instance.CurrentStage == stage
            && GameManager.Instance != null
            && GameManager.Instance.CurrentState != GameManager.GameState.GameOver
            && player != null
            && player.IsAlive;
    }

    [MenuItem("QA/Show All Clear Result", false, 40)]
    private static void ShowAllClearResult()
    {
        SpecialSceneController.Instance?.ShowAllClear();
        Debug.Log("[QA] 올클리어 결과 화면 표시 요청");
    }

    [MenuItem("QA/Show All Clear Result", true)]
    private static bool CanShowAllClearResult()
    {
        return Application.isPlaying && SpecialSceneController.Instance != null;
    }
}
