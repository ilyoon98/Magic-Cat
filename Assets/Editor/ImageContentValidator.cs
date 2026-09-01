using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// HP 전신 초상화와 패배 결과 화면의 누락·해상도·화면비를 일괄 검증한다.
/// 시각적 크롭 여부는 플레이 QA 대상이며, 이 검사는 임포트 전에 잡을 수 있는
/// 기계적인 이미지 오류를 담당한다.
/// </summary>
public static class ImageContentValidator
{
    private readonly struct ImageRule
    {
        public readonly string Path;
        public readonly int MinWidth;
        public readonly int MinHeight;
        public readonly float Aspect;
        public readonly float Tolerance;

        public ImageRule(string path, int minWidth, int minHeight, float aspect, float tolerance)
        {
            Path = path;
            MinWidth = minWidth;
            MinHeight = minHeight;
            Aspect = aspect;
            Tolerance = tolerance;
        }
    }

    private static readonly ImageRule[] Rules = BuildRules();

    [MenuItem("QA/Validate Image Content", false, 51)]
    public static void ValidateFromMenu()
    {
        bool valid = Validate(out string report);
        Debug.Log(report);
        EditorUtility.DisplayDialog(valid ? "이미지 검증 통과" : "이미지 검증 실패", report, "확인");
    }

    /// <summary>Unity -batchmode -executeMethod ImageContentValidator.ValidateBatch 진입점.</summary>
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
        var errors = new List<string>();
        foreach (ImageRule rule in Rules)
        {
            Sprite sprite = Resources.Load<Sprite>(rule.Path);
            Texture2D texture = sprite != null ? sprite.texture : Resources.Load<Texture2D>(rule.Path);
            if (texture == null)
            {
                errors.Add($"누락: Resources/{rule.Path}");
                continue;
            }

            if (texture.width < rule.MinWidth || texture.height < rule.MinHeight)
                errors.Add($"해상도: Resources/{rule.Path} · {texture.width}x{texture.height}");

            float aspect = texture.height > 0 ? texture.width / (float)texture.height : 0f;
            if (Mathf.Abs(aspect - rule.Aspect) > rule.Tolerance)
                errors.Add($"화면비: Resources/{rule.Path} · {aspect:0.000}:1");
        }

        if (errors.Count == 0)
        {
            report = $"[ImageContentValidator] 이미지 {Rules.Length}개 규격 검증 통과";
            return true;
        }

        report = $"[ImageContentValidator] 이미지 검증 실패 {errors.Count}건\n - " +
                 string.Join("\n - ", errors);
        return false;
    }

    private static ImageRule[] BuildRules()
    {
        var rules = new List<ImageRule>();

        AddPortraitSet(rules, "Portraits/Stage1/Stage1_Status", new[] { 0, 1, 2, 3 });
        AddPortraitSet(rules, "Portraits/Stage2/Stage2_Status", new[] { 0, 1, 2, 3 });
        AddPortraitSet(rules, "Portraits/Stage3/Stage3A", new[] { 0, 1, 2, 3 });

        string[] specialPortraits =
        {
            "Portraits/Stage1/Stage1A_HP0_Orc",
            "Portraits/Stage1/Stage1B_HP0_Orc",
            "Portraits/Stage1/Stage1A_HP0_Goblin",
            "Portraits/Stage1/Stage1B_HP0_Goblin",
            "Portraits/Stage1/Stage1A_HP0_Centaur",
            "Portraits/Stage1/Stage1B_HP0_Centaur",
            "Portraits/Stage1/Stage1B_HP0_BriarHound",
            "Portraits/Stage1/Stage1A_HP0_Trap",
            "Portraits/Stage1/Stage1B_HP0_Trap",
            "Portraits/Stage2/Stage2A_HP0_Slime",
            "Portraits/Stage2/Stage2B_HP0_Slime",
            "Portraits/Stage2/Stage2A_HP0_Eyeball",
            "Portraits/Stage2/Stage2B_HP0_Eyeball",
            "Portraits/Stage2/Stage2A_HP0_ShadowHand",
            "Portraits/Stage2/Stage2B_HP0_ShadowHand",
            "Portraits/Stage2/Stage2A_HP0_Golem",
            "Portraits/Stage2/Stage2B_HP0_Golem",
            "Portraits/Stage2/Stage2B_HP0_EclipseMarten",
            "Portraits/Stage2/Stage2A_HP0_Trap",
            "Portraits/Stage2/Stage2B_HP0_Trap",
            "Portraits/Stage3/Stage3A_HP0_ArchmageDoll",
            "Portraits/Stage3/Stage3B_HP0_ArchmageDoll",
            "Portraits/Stage3/Stage3A_HP0_Trap",
            "Portraits/Stage3/Stage3B_HP0_Trap",
            "Portraits/Stage3/Stage3A_HP0_StarMoth",
            "Portraits/Stage3/Stage3B_HP0_StarMoth",
            "Portraits/Stage3/Stage3A_HP0_Doppelganger",
            "Portraits/Stage3/Stage3B_HP0_Doppelganger",
            "Portraits/Stage3/Stage3B_HP0_ChronoOwl",
        };
        foreach (string path in specialPortraits)
            rules.Add(Portrait(path));

        string[] defeatScreens =
        {
            "Defeat/Stage1/GameOver_Stage1A_Orc",
            "Defeat/Stage1/GameOver_Stage1A_Goblin",
            "Defeat/Stage1/GameOver_Stage1A_Centaur",
            "Defeat/Stage1/GameOver_Stage1A_BriarHound",
            "Defeat/Stage1/GameOver_Stage1A_Trap",
            "Defeat/Stage2/GameOver_Stage2A_Slime",
            "Defeat/Stage2/GameOver_Stage2A_Eyeball",
            "Defeat/Stage2/GameOver_Stage2A_ShadowHand",
            "Defeat/Stage2/GameOver_Stage2A_Golem",
            "Defeat/Stage2/GameOver_Stage2A_EclipseMarten",
            "Defeat/Stage2/GameOver_Stage2A_Trap",
            "Defeat/Stage3/GameOver_Stage3A_StarMoth",
            "Defeat/Stage3/GameOver_Stage3A_Doppelganger",
            "Defeat/Stage3/GameOver_Stage3A_Archmage",
            "Defeat/Stage3/GameOver_Stage3A_ChronoOwl",
            "Defeat/Stage3/GameOver_Stage3A_Trap",
            "Stage/Stage3/Landscape_Character_3A",
            "Stage/Stage3/StageClear_Character_3A",
        };
        foreach (string path in defeatScreens)
            rules.Add(Widescreen(path));

        return rules.ToArray();
    }

    private static void AddPortraitSet(List<ImageRule> rules, string prefix, int[] hpValues)
    {
        foreach (int hp in hpValues)
            rules.Add(Portrait($"{prefix}_HP{hp}"));
    }

    private static ImageRule Portrait(string path) =>
        new ImageRule(path, 1000, 1500, 2f / 3f, 0.02f);

    private static ImageRule Widescreen(string path) =>
        new ImageRule(path, 1600, 900, 16f / 9f, 0.03f);
}
