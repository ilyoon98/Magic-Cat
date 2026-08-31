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
