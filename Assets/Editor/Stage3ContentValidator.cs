using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 스테이지 3에서 런타임 Resources.Load로 사용하는 핵심 Sprite를 일괄 검증한다.
/// 메뉴 실행과 CI/배치 실행을 모두 지원하며, 배치 모드에서는 누락 시 종료 코드 1을 반환한다.
/// </summary>
public static class Stage3ContentValidator
{
    private static readonly string[] RequiredSpritePaths =
    {
        "Tiles/Stage3/Floor_QuietObservatory",
        "FloorObjects/Generated/Trap_Stage3",
        "SkillIcons/Stage3_Q",
        "SkillIcons/Stage3_E",

        "UI/Generated/StageSelect_Stage3",
        "Units/Player_Stage3",
        "Portraits/Stage3_HP0",
        "Portraits/Stage3_HP1",
        "Portraits/Stage3_HP2",
        "Portraits/Stage3_HP3",

        "Units/Stage3/StarMoth",
        "Units/Stage3/Doppelganger",
        "Units/Stage3/Archmage",

        "Stage/Landscape_Character_3",
        "Stage/StageClear_Character_3",
        "Stage/AllClear",

        "Defeat/GameOver_Stage3_StarMoth",
        "Defeat/GameOver_Stage3_Doppelganger",
        "Defeat/GameOver_Stage3_Archmage",
        "Defeat/GameOver_Stage3_Trap",
    };

    // UnitSpriteCache 또는 전용 타일 로더가 Texture2D를 런타임 Sprite로 변환하는 경로.
    // UI Image가 Resources.Load<Sprite>를 직접 호출하는 경로에는 이 폴백을 허용하지 않는다.
    private static readonly HashSet<string> TextureFallbackPaths = new HashSet<string>
    {
        "Tiles/Stage3/Floor_QuietObservatory",
        "FloorObjects/Generated/Trap_Stage3",
        "Units/Stage3/StarMoth",
        "Units/Stage3/Doppelganger",
        "Units/Stage3/Archmage",
    };

    [MenuItem("QA/Validate Stage 3 Content", false, 50)]
    public static void ValidateFromMenu()
    {
        bool valid = Validate(out string report);
        Debug.Log(report);
        EditorUtility.DisplayDialog(
            valid ? "Stage 3 검증 통과" : "Stage 3 검증 실패",
            report,
            "확인");
    }

    /// <summary>Unity -batchmode -executeMethod Stage3ContentValidator.ValidateBatch 진입점.</summary>
    public static void ValidateBatch()
    {
        bool valid = Validate(out string report);
        if (valid) Debug.Log(report);
        else Debug.LogError(report);

        if (Application.isBatchMode)
            EditorApplication.Exit(valid ? 0 : 1);
    }

    private static bool Validate(out string report)
    {
        var missing = new List<string>();
        var wrongImportType = new List<string>();

        foreach (string resourcePath in RequiredSpritePaths)
        {
            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite != null) continue;

            Texture2D texture = Resources.Load<Texture2D>(resourcePath);
            if (texture != null && TextureFallbackPaths.Contains(resourcePath)) continue;
            if (texture != null) wrongImportType.Add(resourcePath);
            else missing.Add(resourcePath);
        }

        if (missing.Count == 0 && wrongImportType.Count == 0)
        {
            report = $"[Stage3ContentValidator] 핵심 Sprite {RequiredSpritePaths.Length}개 검증 통과";
            return true;
        }

        var lines = new List<string>
        {
            $"[Stage3ContentValidator] 검증 실패 · 누락 {missing.Count} · Sprite 설정 오류 {wrongImportType.Count}"
        };

        foreach (string path in missing)
            lines.Add($"누락: Resources/{path}");
        foreach (string path in wrongImportType)
            lines.Add($"Sprite 설정 필요: Resources/{path}");

        report = string.Join("\n", lines);
        return false;
    }
}
