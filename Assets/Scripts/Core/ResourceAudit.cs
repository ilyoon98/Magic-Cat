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

        "FloorObjects/Generated/HeartPickup",
        "FloorObjects/Generated/Trap_Stage1",
        "FloorObjects/Generated/Trap_Stage2",
        "FloorObjects/Generated/Trap_Stage3",
        "FloorObjects/Generated/Element_Fire",
        "FloorObjects/Generated/Element_Earth",
        "FloorObjects/Generated/Element_Wood",
        "FloorObjects/Generated/Element_Water",
        "FloorObjects/Generated/HolyGround",

        "SkillIcons/Stage1_Q",
        "SkillIcons/Stage1_E",
        "SkillIcons/Stage2_Q",
        "SkillIcons/Stage2_E",
        "SkillIcons/Stage2_Q_Empowered",
        "SkillIcons/Stage2_E_Empowered",
        "SkillIcons/Stage3_Q",
        "SkillIcons/Stage3_E",

        "Units/Player_Stage1",
        "Units/Player_Stage2",
        "Units/Player_Stage3A",
        "Units/Player_Stage3A_Doll",
        "Portraits/Stage1_Status_HP0",
        "Portraits/Stage1_Status_HP1",
        "Portraits/Stage1_Status_HP2",
        "Portraits/Stage1_Status_HP3",
        "Portraits/Stage2_Status_HP0",
        "Portraits/Stage2_Status_HP1",
        "Portraits/Stage2_Status_HP2",
        "Portraits/Stage2_Status_HP3",
        "Portraits/Stage1A_HP0_Orc",
        "Portraits/Stage1B_HP0_Orc",
        "Portraits/Stage1A_HP0_Goblin",
        "Portraits/Stage1B_HP0_Goblin",
        "Portraits/Stage1A_HP0_Centaur",
        "Portraits/Stage1B_HP0_Centaur",
        "Portraits/Stage1A_HP0_Trap",
        "Portraits/Stage1B_HP0_Trap",
        "Portraits/Stage2A_HP0_Slime",
        "Portraits/Stage2B_HP0_Slime",
        "Portraits/Stage2A_HP0_Eyeball",
        "Portraits/Stage2B_HP0_Eyeball",
        "Portraits/Stage2A_HP0_ShadowHand",
        "Portraits/Stage2B_HP0_ShadowHand",
        "Portraits/Stage2A_HP0_Golem",
        "Portraits/Stage2B_HP0_Golem",
        "Portraits/Stage2A_HP0_Trap",
        "Portraits/Stage2B_HP0_Trap",
        "Portraits/Stage3A_HP0",
        "Portraits/Stage3A_HP1",
        "Portraits/Stage3A_HP2",
        "Portraits/Stage3A_HP3",
        "Portraits/Stage3A_HP0_ArchmageDoll",
        "Portraits/Stage3B_HP0_ArchmageDoll",
        "Portraits/Stage3A_HP0_Trap",
        "Portraits/Stage3B_HP0_Trap",
        "Portraits/Stage3A_HP0_StarMoth",
        "Portraits/Stage3B_HP0_StarMoth",
        "Portraits/Stage3A_HP0_Doppelganger",
        "Portraits/Stage3B_HP0_Doppelganger",
        "Effects/PoofExplosionDark",
        "UI/Generated/StageSelect_Stage1",
        "UI/Generated/StageSelect_Stage2",
        "UI/Generated/StageSelect_Stage3A",

        "Stage/Landscape_1",
        "Stage/Landscape_Character_1",
        "Stage/Landscape_Character_2",
        "Stage/Landscape_Character_3A",
        "Stage/Background_1",
        "Stage/StageClear_1",
        "Stage/StageClear_Character_1",
        "Stage/Background_2",
        "Stage/StageClear_2",
        "Stage/StageClear_Character_2",
        "Stage/Background_3",
        "Stage/StageClear_Character_3A",
        "Stage/AllClear",

        "Defeat/GameOver_Stage1A_Orc",
        "Defeat/GameOver_Stage1A_Goblin",
        "Defeat/GameOver_Stage1A_Centaur",
        "Defeat/GameOver_Stage1A_Trap",
        "Defeat/GameOver_Stage2A_Slime",
        "Defeat/GameOver_Stage2A_Eyeball",
        "Defeat/GameOver_Stage2A_ShadowHand",
        "Defeat/GameOver_Stage2A_Golem",
        "Defeat/GameOver_Stage2A_Trap",
        "Defeat/GameOver_Stage3A_StarMoth",
        "Defeat/GameOver_Stage3A_Doppelganger",
        "Defeat/GameOver_Stage3A_Archmage",
        "Defeat/GameOver_Stage3A_Trap",

        "Units/Generated/Goblin_Stage1",
        "Units/Generated/Orc_Stage1",
        "Units/Generated/Centaurus_Stage1",
        "Units/Generated/Slime_Stage2",
        "Units/Generated/SmallSlime_Stage2",
        "Units/Generated/Golem_Stage2",
        "Units/Generated/Eyeball_Stage2",
        "Units/Generated/ShadowHand_Stage2",
        "Units/Stage3/StarMoth",
        "Units/Stage3/Doppelganger",
        "Units/Stage3/Archmage",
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
