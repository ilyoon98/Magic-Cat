using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 스테이지 1~3의 핵심 시각 리소스가 빌드에 포함됐는지 시작 시 한 번만 확인한다.
/// 실제 런타임에서 선택되는 A안 Portraits/Defeat/Stage 원화도 함께 검사한다.
/// </summary>
public static class ResourceAudit
{
    private static bool hasRun;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        hasRun = false;
    }

    private static readonly string[] CriticalPaths =
    {
        "Tiles/Stage1/Floor_QuietForest",
        "Tiles/Stage1/Floor_EnchantedForest",
        "Tiles/Stage2/Floor_QuietMoonstone",
        "Tiles/Stage2/Floor_MoonlitTemple",
        "Tiles/Stage3/Floor_QuietObservatory",

        "FloorObjects/Shared/HeartPickup",
        "FloorObjects/Shared/HolyGround",
        "FloorObjects/Shared/Element_Fire",
        "FloorObjects/Shared/Element_Earth",
        "FloorObjects/Shared/Element_Wood",
        "FloorObjects/Shared/Element_Water",
        "FloorObjects/Stage1/Trap_Stage1",
        "FloorObjects/Stage2/Trap_Stage2",
        "FloorObjects/Stage3/Trap_Stage3",

        "SkillIcons/Stage1/Stage1_Q",
        "SkillIcons/Stage1/Stage1_E",
        "SkillIcons/Stage2/Stage2_Q",
        "SkillIcons/Stage2/Stage2_E",
        "SkillIcons/Stage2/Stage2_Q_Empowered",
        "SkillIcons/Stage2/Stage2_E_Empowered",
        "SkillIcons/Stage3/Stage3_Q",
        "SkillIcons/Stage3/Stage3_E",

        "Units/Stage1/Player_Stage1",
        "Units/Stage2/Player_Stage2",
        "Units/Stage3/Player_Stage3A",
        "Units/Stage3/Player_Stage3A_Doll",
        "Units/Stage1/Goblin_Stage1",
        "Units/Stage1/Orc_Stage1",
        "Units/Stage1/Centaurus_Stage1",
        "Units/Stage1/BriarHound",
        "Units/Stage2/Slime_Stage2",
        "Units/Stage2/SmallSlime_Stage2",
        "Units/Stage2/Golem_Stage2",
        "Units/Stage2/Eyeball_Stage2",
        "Units/Stage2/ShadowHand_Stage2",
        "Units/Stage2/EclipseMarten",
        "Units/Stage3/StarMoth",
        "Units/Stage3/Doppelganger",
        "Units/Stage3/Archmage",
        "Units/Stage3/ChronoOwl",

        "Portraits/Stage1/Stage1_Status_HP0",
        "Portraits/Stage1/Stage1_Status_HP1",
        "Portraits/Stage1/Stage1_Status_HP2",
        "Portraits/Stage1/Stage1_Status_HP3",
        "Portraits/Stage2/Stage2_Status_HP0",
        "Portraits/Stage2/Stage2_Status_HP1",
        "Portraits/Stage2/Stage2_Status_HP2",
        "Portraits/Stage2/Stage2_Status_HP3",
        "Portraits/Stage1/Stage1B_HP0_Orc",
        "Portraits/Stage1/Stage1B_HP0_Goblin",
        "Portraits/Stage1/Stage1B_HP0_Centaur",
        "Portraits/Stage1/Stage1B_HP0_BriarHound",
        "Portraits/Stage1/Stage1B_HP0_Trap",
        "Portraits/Stage2/Stage2B_HP0_Slime",
        "Portraits/Stage2/Stage2B_HP0_Eyeball",
        "Portraits/Stage2/Stage2B_HP0_ShadowHand",
        "Portraits/Stage2/Stage2B_HP0_Golem",
        "Portraits/Stage2/Stage2B_HP0_EclipseMarten",
        "Portraits/Stage2/Stage2B_HP0_Trap",
        "Portraits/Stage3/Stage3A_HP0",
        "Portraits/Stage3/Stage3A_HP1",
        "Portraits/Stage3/Stage3A_HP2",
        "Portraits/Stage3/Stage3A_HP3",
        "Portraits/Stage3/Stage3B_HP0_ArchmageDoll",
        "Portraits/Stage3/Stage3B_HP0_Trap",
        "Portraits/Stage3/Stage3B_HP0_StarMoth",
        "Portraits/Stage3/Stage3B_HP0_Doppelganger",
        "Portraits/Stage3/Stage3B_HP0_ChronoOwl",

        "Effects/PoofExplosionDark",
        "UI/StageSelect/StageSelect_Stage1",
        "UI/StageSelect/StageSelect_Stage2",
        "UI/StageSelect/StageSelect_Stage3A",
        "Stage/Stage1/Landscape_1",
        "Stage/Stage1/Landscape_Character_1",
        "Stage/Stage1/Background_1",
        "Stage/Stage1/StageClear_Character_1",
        "Stage/Stage2/Landscape_Character_2",
        "Stage/Stage2/Background_2",
        "Stage/Stage2/StageClear_Character_2",
        "Stage/Stage3/Landscape_Character_3A",
        "Stage/Stage3/Background_3",
        "Stage/Stage3/StageClear_Character_3A",
        "Stage/Shared/AllClear",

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
    };

    public static void RunOnce()
    {
        if (hasRun) return;
        hasRun = true;

        var missing = new List<string>();
        foreach (string path in CriticalPaths)
        {
            if (Resources.Load<Object>(path) == null)
                missing.Add(path);
        }

        if (missing.Count == 0)
        {
            Debug.Log($"[ResourceAudit] 스테이지 1~3 핵심 리소스 {CriticalPaths.Length}개 확인 완료");
            return;
        }

        Debug.LogWarning(
            $"[ResourceAudit] 스테이지 1~3 핵심 리소스 {missing.Count}개가 없습니다:\n - " +
            string.Join("\n - ", missing));
    }
}
