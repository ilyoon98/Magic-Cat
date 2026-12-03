using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 스테이지 3에서 런타임 Resources.Load로 사용하는 핵심 Sprite를 일괄 검증한다.
/// 메뉴 실행과 CI/배치 실행을 모두 지원하며, 배치 모드에서는 누락 시 종료 코드 1을 반환한다.
/// </summary>
public static class Stage3ContentValidator
{
    private const int ChronoOwlIndex = 14;

    private static readonly string[] RequiredSpritePaths =
    {
        "Tiles/Stage3/Floor_QuietObservatory",
        "FloorObjects/Stage3/Trap_Stage3",
        "SkillIcons/Stage3/Stage3_Q",
        "SkillIcons/Stage3/Stage3_E",

        "UI/StageSelect/StageSelect_Stage3A",
        "Units/Stage3/Player_Stage3A",
        "Units/Stage3/Player_Stage3A_Doll",
        "Portraits/Stage3/Stage3A_HP0",
        "Portraits/Stage3/Stage3A_HP0_ArchmageDoll",
        "Portraits/Stage3/Stage3A_HP0_Trap",
        "Portraits/Stage3/Stage3A_HP0_StarMoth",
        "Portraits/Stage3/Stage3A_HP0_Doppelganger",
        "Portraits/Stage3/Stage3B_HP0_ChronoOwl",
        "Portraits/Stage3/Stage3A_HP1",
        "Portraits/Stage3/Stage3A_HP2",
        "Portraits/Stage3/Stage3A_HP3",

        "Units/Stage3/StarMoth",
        "Units/Stage3/Doppelganger",
        "Units/Stage3/Archmage",
        "Units/Stage3/ChronoOwl",

        "Stage/Stage3/Landscape_Character_3A",
        "Stage/Stage3/StageClear_Character_3A",
        "Stage/Shared/AllClear",

        "Defeat/Stage3/GameOver_Stage3A_StarMoth",
        "Defeat/Stage3/GameOver_Stage3A_Doppelganger",
        "Defeat/Stage3/GameOver_Stage3A_Archmage",
        "Defeat/Stage3/GameOver_Stage3A_ChronoOwl",
        "Defeat/Stage3/GameOver_Stage3A_Trap",
    };

    // UnitSpriteCache 또는 전용 타일 로더가 Texture2D를 런타임 Sprite로 변환하는 경로.
    // UI Image가 Resources.Load<Sprite>를 직접 호출하는 경로에는 이 폴백을 허용하지 않는다.
    private static readonly HashSet<string> TextureFallbackPaths = new HashSet<string>
    {
        "Tiles/Stage3/Floor_QuietObservatory",
        "FloorObjects/Stage3/Trap_Stage3",
        "Units/Stage3/Player_Stage3A_Doll",
        "Units/Stage3/StarMoth",
        "Units/Stage3/Doppelganger",
        "Units/Stage3/Archmage",
        "Units/Stage3/ChronoOwl",
    };

    private static readonly string[] DefeatArtPaths =
    {
        "Defeat/Stage3/GameOver_Stage3A_StarMoth",
        "Defeat/Stage3/GameOver_Stage3A_Doppelganger",
        "Defeat/Stage3/GameOver_Stage3A_Archmage",
        "Defeat/Stage3/GameOver_Stage3A_ChronoOwl",
        "Defeat/Stage3/GameOver_Stage3A_Trap",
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
        var dataErrors = new List<string>();

        foreach (string resourcePath in RequiredSpritePaths)
        {
            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite != null) continue;

            Texture2D texture = Resources.Load<Texture2D>(resourcePath);
            if (texture != null && TextureFallbackPaths.Contains(resourcePath)) continue;
            if (texture != null) wrongImportType.Add(resourcePath);
            else missing.Add(resourcePath);
        }

        ValidateDefeatArt(dataErrors);
        ValidateEnemyTable(dataErrors);
        ValidateSpawnTable(dataErrors);

        if (missing.Count == 0 && wrongImportType.Count == 0 && dataErrors.Count == 0)
        {
            report = $"[Stage3ContentValidator] 핵심 Sprite {RequiredSpritePaths.Length}개, " +
                     $"패배 원화 {DefeatArtPaths.Length}개, 적/스폰 테이블 규칙 검증 통과";
            return true;
        }

        var lines = new List<string>
        {
            $"[Stage3ContentValidator] 검증 실패 · 누락 {missing.Count} · " +
            $"Sprite 설정 오류 {wrongImportType.Count} · 데이터 오류 {dataErrors.Count}"
        };

        foreach (string path in missing)
            lines.Add($"누락: Resources/{path}");
        foreach (string path in wrongImportType)
            lines.Add($"Sprite 설정 필요: Resources/{path}");
        foreach (string error in dataErrors)
            lines.Add($"데이터: {error}");

        report = string.Join("\n", lines);
        return false;
    }

    private static void ValidateDefeatArt(List<string> errors)
    {
        foreach (string path in DefeatArtPaths)
        {
            Sprite sprite = Resources.Load<Sprite>(path);
            Texture2D texture = sprite != null ? sprite.texture : Resources.Load<Texture2D>(path);
            if (texture == null) continue; // 누락 및 import 오류는 공통 검사에서 보고한다.

            float aspect = texture.height > 0 ? texture.width / (float)texture.height : 0f;
            if (texture.width < 1280 || texture.height < 720)
                errors.Add($"Resources/{path} 해상도가 {texture.width}x{texture.height}로 1280x720 미만");
            if (aspect < 1.70f || aspect > 1.85f)
                errors.Add($"Resources/{path} 화면비가 {aspect:0.00}:1로 16:9 결과 화면 범위를 벗어남");
        }
    }

    private static void ValidateEnemyTable(List<string> errors)
    {
        TextAsset asset = Resources.Load<TextAsset>("Table/Enemy");
        if (asset == null)
        {
            errors.Add("Resources/Table/Enemy.csv 누락");
            return;
        }

        List<string[]> rows = CsvReader.Parse(asset.text);
        if (rows.Count < 2)
        {
            errors.Add("Enemy.csv에 데이터 행이 없음");
            return;
        }

        int indexCol = FindColumn(rows[0], "INDEX");
        int hpCol = FindColumn(rows[0], "Health");
        int rangeCol = FindColumn(rows[0], "ATTackRange");
        int damageCol = FindColumn(rows[0], "Damage");
        int moveCol = FindColumn(rows[0], "MoveSpeed");
        int typeCol = FindColumn(rows[0], "Type");
        if (indexCol < 0 || hpCol < 0 || rangeCol < 0 || damageCol < 0 || moveCol < 0 || typeCol < 0)
        {
            errors.Add("Enemy.csv 필수 헤더(INDEX/Health/ATTackRange/Damage/MoveSpeed/Type) 누락");
            return;
        }

        var stage3Rows = new Dictionary<int, string[]>();
        for (int i = 1; i < rows.Count; i++)
            if (TryReadInt(rows[i], indexCol, out int index) && IsStage3EnemyIndex(index))
                stage3Rows[index] = rows[i];

        for (int index = 9; index <= 11; index++)
            if (!stage3Rows.ContainsKey(index))
                errors.Add($"Enemy.csv에 Stage 3 INDEX {index} 행이 없음");

        if (!stage3Rows.ContainsKey(ChronoOwlIndex))
            errors.Add($"Enemy.csv에 Stage 3 ChronoOwl(INDEX {ChronoOwlIndex}) 행이 없음");

        if (stage3Rows.TryGetValue(9, out string[] moth))
        {
            RequirePositive(moth, hpCol, "별나방 Health", errors);
            RequirePositive(moth, damageCol, "별나방 Damage", errors);
            if (!TryReadInt(moth, moveCol, out int move) || move < 2)
                errors.Add("별나방 MoveSpeed는 빠른 추격을 위해 2 이상이어야 함");
        }

        if (stage3Rows.TryGetValue(10, out string[] doppel))
        {
            RequirePositive(doppel, hpCol, "도플갱어 Health", errors);
            RequirePositive(doppel, damageCol, "도플갱어 Damage", errors);
            if (!TryReadInt(doppel, rangeCol, out int range) || range < 7)
                errors.Add("도플갱어 ATTackRange는 긴 사선 공격을 위해 7 이상이어야 함");
            RequirePositive(doppel, moveCol, "도플갱어 MoveSpeed/TeleportRange", errors);
        }

        if (stage3Rows.TryGetValue(11, out string[] archmage))
        {
            RequirePositive(archmage, hpCol, "대마법사 Health", errors);
            string type = SafeGet(archmage, typeCol);
            if (!string.Equals(type, "Boss", StringComparison.OrdinalIgnoreCase))
                errors.Add("대마법사 Type은 Boss여야 함");
        }
    }

    private static void ValidateSpawnTable(List<string> errors)
    {
        TextAsset asset = Resources.Load<TextAsset>("Table/EnemySpawn");
        if (asset == null)
        {
            errors.Add("Resources/Table/EnemySpawn.csv 누락");
            return;
        }

        List<string[]> rows = CsvReader.Parse(asset.text);
        if (rows.Count < 2)
        {
            errors.Add("EnemySpawn.csv에 데이터 행이 없음");
            return;
        }

        int stageCol = FindColumn(rows[0], "Stage");
        int roundCol = FindColumn(rows[0], "Round");
        int indexCol = FindColumn(rows[0], "MonsterINDEX");
        int countCol = FindColumn(rows[0], "Count");
        if (stageCol < 0 || roundCol < 0 || indexCol < 0 || countCol < 0)
        {
            errors.Add("EnemySpawn.csv 필수 헤더(Stage/Round/MonsterINDEX/Count) 누락");
            return;
        }

        var rounds = new HashSet<int>();
        bool map1HasMoth = false;
        bool map2HasDoppel = false;
        int bossCount = 0;
        bool bossRoundHasDoppel = false;

        for (int i = 1; i < rows.Count; i++)
        {
            string[] row = rows[i];
            if (!TryReadInt(row, stageCol, out int stage) || stage != 3) continue;
            if (!TryReadInt(row, roundCol, out int round) ||
                !TryReadInt(row, indexCol, out int index) ||
                !TryReadInt(row, countCol, out int count) || count <= 0)
            {
                errors.Add($"EnemySpawn.csv Stage 3의 {i + 1}행 수치가 올바르지 않음");
                continue;
            }

            rounds.Add(round);
            if (round == 1 && index == 9) map1HasMoth = true;
            if (round == 2 && index == 10) map2HasDoppel = true;
            if (round == 3 && index == 11) bossCount += count;
            if (round == 3 && index == 10) bossRoundHasDoppel = true;
            if (!IsStage3EnemyIndex(index))
                errors.Add($"EnemySpawn.csv Stage 3 Round {round}에 다른 스테이지 적 INDEX {index}가 포함됨");
        }

        for (int round = 1; round <= 3; round++)
            if (!rounds.Contains(round)) errors.Add($"EnemySpawn.csv Stage 3 Round {round} 편성 누락");
        if (!map1HasMoth) errors.Add("Stage 3 Round 1에 별나방(INDEX 9)이 없음");
        if (!map2HasDoppel) errors.Add("Stage 3 Round 2에 도플갱어(INDEX 10)가 없음");
        if (bossCount != 1) errors.Add($"Stage 3 Round 3 대마법사(INDEX 11)는 1명이어야 하나 현재 {bossCount}명");
        if (bossRoundHasDoppel) errors.Add("Stage 3 보스전에는 도플갱어가 포함되면 안 됨");
    }

    private static bool IsStage3EnemyIndex(int index) => index is 9 or 10 or 11 or ChronoOwlIndex;

    private static int FindColumn(string[] header, string name)
    {
        for (int i = 0; i < header.Length; i++)
            if (string.Equals(header[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private static bool TryReadInt(string[] row, int column, out int value) =>
        int.TryParse(SafeGet(row, column), out value);

    private static string SafeGet(string[] row, int column) =>
        column >= 0 && column < row.Length ? row[column].Trim() : string.Empty;

    private static void RequirePositive(string[] row, int column, string label, List<string> errors)
    {
        if (!TryReadInt(row, column, out int value) || value <= 0)
            errors.Add($"{label} 값은 1 이상이어야 함");
    }
}
