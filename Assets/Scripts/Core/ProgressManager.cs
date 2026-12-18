using UnityEngine;

/// <summary>
/// PlayerPrefs 기반 진행 상황 저장
/// - 스테이지 잠금/해금
/// - 갤러리 이미지 잠금/해금
/// </summary>
public static class ProgressManager
{
    // ── 스테이지 잠금 ──────────────────────────────────────────────────────
    public static bool IsStageUnlocked(int stage)
    {
        if (stage <= 1) return true;
        return PlayerPrefs.GetInt($"Stage{stage}Unlocked", 0) == 1;
    }

    public static void UnlockStage(int stage)
    {
        if (stage <= 1 || stage > 3) return;
        PlayerPrefs.SetInt($"Stage{stage}Unlocked", 1);
        PlayerPrefs.Save();
        Debug.Log($"[Progress] Stage {stage} 해금!");
    }

    // ── 갤러리 이미지 잠금 ─────────────────────────────────────────────────
    /// <summary>
    /// 스테이지가 열리면 기본 초상화를 볼 수 있다. 나머지는 해당 체력에 도달하거나
    /// 스테이지를 클리어하면 열린다. 기존 저장도 클리어 기록을 그대로 사용한다.
    /// </summary>
    public static bool IsGalleryUnlocked(int stage, int hp)
    {
        if (hp >= 3 || IsClearUnlocked(stage)) return true;
        return PlayerPrefs.GetInt($"Gallery_S{stage}_HP{hp}", 0) == 1;
    }

    public static void UnlockGallery(int stage, int hp)
    {
        if (IsGalleryUnlocked(stage, hp)) return;
        string key = $"Gallery_S{stage}_HP{hp}";
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        Debug.Log($"[Gallery] Stage{stage}_HP{hp} 이미지 해금!");
    }

    // ── 맵별 클리어 ───────────────────────────────────────────────────────
    /// <summary>
    /// map=1,2 → 일반 맵. map=3 → 보스(=IsClearUnlocked 재사용).
    /// </summary>
    public static bool IsMapCleared(int stage, int map)
    {
        if (map >= 3) return IsClearUnlocked(stage);
        return PlayerPrefs.GetInt($"MapClear_S{stage}_M{map}", 0) == 1;
    }

    public static void UnlockMapClear(int stage, int map)
    {
        if (map >= 3) { UnlockClear(stage); return; } // 보스는 IsClearUnlocked로 통합
        string key = $"MapClear_S{stage}_M{map}";
        if (PlayerPrefs.GetInt(key, 0) == 1) return;
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        Debug.Log($"[Progress] Stage{stage} Map{map} 클리어 기록!");
    }

    public readonly struct MapClearRecord
    {
        public int Turns { get; }
        public int PreviousBest { get; }
        public bool IsFirstClear { get; }
        public bool IsNewBest => Turns > 0 && (PreviousBest == 0 || Turns < PreviousBest);
        public int BestTurns => IsNewBest ? Turns : PreviousBest;

        public MapClearRecord(int turns, int previousBest, bool isFirstClear = false)
        {
            Turns = turns;
            PreviousBest = previousBest;
            IsFirstClear = isFirstClear;
        }
    }

    public static int GetBestMapTurns(int stage, int map) =>
        Mathf.Max(0, PlayerPrefs.GetInt(BestMapTurnsKey(stage, map), 0));

    public static MapClearRecord RecordMapClear(int stage, int map, int turns)
    {
        bool wasCleared = IsMapCleared(stage, map);
        var record = new MapClearRecord(turns, GetBestMapTurns(stage, map), !wasCleared);
        if (record.IsNewBest) PlayerPrefs.SetInt(BestMapTurnsKey(stage, map), turns);
        UnlockMapClear(stage, map);
        // 최초 해금은 UnlockMapClear가 함께 저장한다.
        if (wasCleared && record.IsNewBest) PlayerPrefs.Save();
        return record;
    }

    private static string BestMapTurnsKey(int stage, int map) => $"BestTurns_S{stage}_M{map}";

    // ── 치트 / 디버그 ─────────────────────────────────────────────────────
    public static void UnlockAll()
    {
        for (int s = 2; s <= 3; s++) UnlockStage(s);
        for (int s = 1; s <= 3; s++)
        {
            for (int h = 0; h <= 2; h++) UnlockGallery(s, h);
            for (int m = 1; m <= 3; m++) UnlockMapClear(s, m);
            UnlockClear(s);
            UnlockBackground(s);

            var enemyIndices = EnemySpawnManager.Instance?.GetUniqueEnemyIndices(s);
            if (enemyIndices != null)
            {
                foreach (int index in enemyIndices)
                {
                    if (!EnemyDataTable.Contains(index)) continue;
                    UnlockDefeat(s, Unit.NormalizePlayerKillerKey(
                        EnemyDataTable.Get(index).Name));
                }
            }

            UnlockDefeat(s, "Trap");
        }
        Debug.Log("[Progress] 전체 해금 완료");
    }

    // ── 몬스터별 패배 이미지 ──────────────────────────────────────────────
    /// <summary>클리어 전에도 실제로 본 패배 그림은 바로 열린다.</summary>
    public static bool IsDefeatUnlocked(int stage, string killerKey)
        => !string.IsNullOrEmpty(killerKey) && (IsClearUnlocked(stage)
            || PlayerPrefs.GetInt($"Defeat_S{stage}_{killerKey}", 0) == 1);

    public static void UnlockDefeat(int stage, string killerKey)
    {
        if (string.IsNullOrEmpty(killerKey) || IsDefeatUnlocked(stage, killerKey)) return;
        string key = $"Defeat_S{stage}_{killerKey}";
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        Debug.Log($"[Gallery] Defeat S{stage} by {killerKey} 해금!");
        GameUI.Instance?.RefreshEnemyTracker();
    }

    // ── 스테이지 클리어 이미지 ────────────────────────────────────────────
    /// <summary>해당 스테이지 보스 클리어 시 해금</summary>
    public static bool IsClearUnlocked(int stage)
        => PlayerPrefs.GetInt($"Clear_S{stage}", 0) == 1;

    public static void UnlockClear(int stage)
    {
        string key = $"Clear_S{stage}";
        if (PlayerPrefs.GetInt(key, 0) == 1) return;
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        Debug.Log($"[Gallery] Clear S{stage} 해금!");
    }

    // ── 스테이지 배경 이미지 ──────────────────────────────────────────────
    /// <summary>해당 스테이지에 처음 진입 시 해금</summary>
    public static bool IsBackgroundUnlocked(int stage)
        => IsClearUnlocked(stage) || PlayerPrefs.GetInt($"BG_S{stage}", 0) == 1;

    public static void UnlockBackground(int stage)
    {
        string key = $"BG_S{stage}";
        if (PlayerPrefs.GetInt(key, 0) == 1) return;
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        Debug.Log($"[Gallery] Background S{stage} 해금!");
    }

    public static void ResetAll()
    {
        // 진행 초기화가 오디오·화면 모드·UI 배율 설정까지 지우지 않도록
        // ProgressManager가 소유한 키만 명시적으로 제거한다.
        for (int stage = 1; stage <= 3; stage++)
        {
            PlayerPrefs.DeleteKey($"Stage{stage}Unlocked");
            PlayerPrefs.DeleteKey($"Clear_S{stage}");
            PlayerPrefs.DeleteKey($"BG_S{stage}");

            for (int hp = 0; hp <= 2; hp++)
                PlayerPrefs.DeleteKey($"Gallery_S{stage}_HP{hp}");

            for (int map = 1; map <= 2; map++)
                PlayerPrefs.DeleteKey($"MapClear_S{stage}_M{map}");
            for (int map = 1; map <= 3; map++)
                PlayerPrefs.DeleteKey(BestMapTurnsKey(stage, map));

            foreach (var enemy in EnemyDataTable.All)
                PlayerPrefs.DeleteKey($"Defeat_S{stage}_{enemy.Name.Replace(" ", "")}");

            PlayerPrefs.DeleteKey($"Defeat_S{stage}_Trap");
            PlayerPrefs.DeleteKey($"Defeat_S{stage}_WallLaunch");
        }

        PlayerPrefs.Save();
        Debug.Log("[Progress] 진행 데이터 초기화");
    }
}
