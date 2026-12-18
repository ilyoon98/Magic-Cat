using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 스테이지/맵 진행 관리
/// 구조: Stage 1(원소마법사) → Stage 2(흑백마법사) → Stage 3(비전마법사)
///       각 스테이지: Map1(일반) → Map2(일반) → Map3(보스)
/// </summary>
public class StageManager : MonoBehaviour
{
    public static StageManager Instance { get; private set; }

    public int CurrentStage { get; private set; } = 1;
    public int CurrentMap   { get; private set; } = 1; // 1, 2 = 일반 / 3 = 보스

    public bool IsBossMap => CurrentMap == 3;
    public string MapLabel => IsBossMap ? "BOSS" : $"MAP {CurrentMap}";

    private int turnsBeforeMap;
    public int CurrentMapTurns => Mathf.Max(0, (TurnManager.Instance?.TurnCount ?? 0) - turnsBeforeMap);

    // 스테이지별 캐릭터 정보
    private static readonly (string character, string battlefield, System.Func<GameObject, PlayerUnit> create)[] Stages =
    {
        ("루미", "룬의 숲", owner => owner.AddComponent<ElementalPlayerUnit>()),
        ("녹스", "월식 회랑", owner => owner.AddComponent<BlackWhitePlayerUnit>()),
        ("아스터", "별빛 성채", owner => owner.AddComponent<ArcanePlayerUnit>()),
    };

    private static int StageIndex(int stage) => Mathf.Clamp(stage, 1, Stages.Length) - 1;

    internal static string GetCharacterName(int stage) => Stages[StageIndex(stage)].character;
    internal static string GetBattlefieldName(int stage) => Stages[StageIndex(stage)].battlefield;

    internal static PlayerUnit CreatePlayer(int stage)
    {
        int index = StageIndex(stage);
        var owner = new GameObject("Player");
        owner.AddComponent<SpriteRenderer>().sortingOrder = 5;
        var player = Stages[index].create(owner);
        player.SetVisualStage(index + 1);
        owner.AddComponent<StatusEffectHandler>();
        owner.AddComponent<PlayerInputController>().Init(player);
        return player;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private sealed class MapLayout
    {
        public Vector2Int PlayerPosition;
        public List<Vector2Int> Walls;
        public readonly List<(int Type, Vector2Int Position)> Enemies = new();
        public readonly List<(FloorObject.ObjectType Type, Vector2Int Position)> FloorObjects = new();
    }

    private sealed class MapCheckpoint
    {
        public int Stage;
        public int Map;
        public int TurnsBeforeMap;
        public MapLayout Layout;
        public PlayerUnit.MapEntryResources Resources;
    }

    private MapCheckpoint checkpoint;
    public bool CanRetryCurrentMap => checkpoint != null && checkpoint.Stage == CurrentStage
        && checkpoint.Map == CurrentMap;

    /// <param name="keepPlayerPosition">같은 스테이지의 다음 맵으로 이동할 때 현재 위치 유지.</param>
    public void SpawnCurrentMap(bool keepPlayerPosition = false)
    {
        var turnManager = TurnManager.Instance;
        turnsBeforeMap = turnManager.TurnCount;
        PrepareBoardForMap();

        var player = turnManager.GetPlayer();
        MapLayout layout = CreateMapLayout(keepPlayerPosition ? player?.GridPos : null);
        PopulateMap(layout, player);

        if (player is ArcanePlayerUnit arcane) arcane.RefillTeleportForNewMap();
        checkpoint = player != null ? new MapCheckpoint
        {
            Stage = CurrentStage,
            Map = CurrentMap,
            TurnsBeforeMap = turnsBeforeMap,
            Layout = layout,
            Resources = player.CaptureMapEntryResources()
        } : null;

        PresentMap();
    }

    internal bool RetryCurrentMap()
    {
        if (!CanRetryCurrentMap) return false;

        MapCheckpoint saved = checkpoint;
        TurnManager.Instance.Reset(saved.TurnsBeforeMap);
        turnsBeforeMap = saved.TurnsBeforeMap;
        PrepareBoardForMap();
        SwitchPlayerForStage(CurrentStage);

        var player = TurnManager.Instance.GetPlayer();
        PopulateMap(saved.Layout, player);
        player.RestoreMapEntryResources(saved.Resources);
        PresentMap(retry: true);
        return true;
    }

    internal void ForgetCurrentMap() => checkpoint = null;

    private void PrepareBoardForMap()
    {
        GameUI.Instance?.HideBossWarning();
        EffectManager.Instance?.ClearBattleEffects();
        BoardManager.Instance?.ApplyStageVisual(CurrentStage);
        mapClearing = false;
        FloorObjectManager.Instance?.ClearAll();
        WallManager.Instance?.ClearAll();
        EnemyManager.Instance.Reset();
        BoardManager.Instance?.ClearAllHighlights();
        GameUI.Instance?.HideBossCountdown();
        GameUI.Instance?.ClearCombatNotifications();
    }

    private MapLayout CreateMapLayout(Vector2Int? savedPosition)
    {
        var enemyTypes = EnemySpawnManager.Instance?.GetEnemyIndices(CurrentStage, CurrentMap);
        if (enemyTypes != null)
        {
            int invalidCount = enemyTypes.RemoveAll(index => !EnemyDataTable.Contains(index));
            if (invalidCount > 0)
                Debug.LogWarning($"[StageManager] 등록되지 않은 적 INDEX {invalidCount}개를 스폰 편성에서 제외했습니다.");
        }

        if (enemyTypes == null || enemyTypes.Count == 0)
        {
            Debug.LogWarning($"[StageManager] Stage{CurrentStage} Map{CurrentMap} 스폰 데이터 없음 → 기본 편성 사용");
            enemyTypes = GetEnemyTypesFallback(CurrentStage, CurrentMap);
        }

        const int boardSize = 8;
        const int enemyMinDist = 4;
        var walls = GetWallPositions(CurrentStage, CurrentMap);
        if (CurrentStage == 1 && CurrentMap == 1 && !ProgressManager.IsMapCleared(1, 1)
            && enemyTypes.Contains(1) && enemyTypes.Contains(2))
            return CreateOpeningLayout(enemyTypes, walls, boardSize, enemyMinDist);

        var occupied = new HashSet<Vector2Int>(walls);
        Vector2Int playerPos = savedPosition.HasValue && IsInsideBoard(savedPosition.Value, boardSize)
            && !occupied.Contains(savedPosition.Value)
            ? savedPosition.Value
            : PickSecondRingPosition(occupied, boardSize);
        occupied.Add(playerPos);

        var floorTypes = GetFloorObjectTypes(CurrentStage, CurrentMap);
        const int golemId = 6, archmageId = 11;
        int bossIndex = (CurrentStage, CurrentMap) switch
        {
            (2, 3) => enemyTypes.IndexOf(golemId),
            (3, 3) => enemyTypes.IndexOf(archmageId),
            _ => -1
        };
        var enemyPositions = PickEnemyPositions(enemyTypes.Count, playerPos, occupied, enemyMinDist, boardSize,
            bossIndex, CurrentStage);
        int openingRange = (CurrentStage, CurrentMap) switch
        {
            (1, 3) => 1,
            (3, 2) => Skill_Teleport.DefaultRange,
            _ => 0
        };
        var floorPositions = CurrentStage == 3 && CurrentMap == 3 &&
                             bossIndex >= 0 && bossIndex < enemyPositions.Count
            ? PickArchmageFloors(floorTypes, playerPos, enemyPositions[bossIndex], walls, occupied, boardSize)
            : PickFloorPositions(floorTypes, playerPos, occupied, boardSize, enemyPositions, openingRange);
        var layout = new MapLayout { PlayerPosition = playerPos, Walls = walls };
        for (int i = 0; i < Mathf.Min(enemyTypes.Count, enemyPositions.Count); i++)
            layout.Enemies.Add((enemyTypes[i], enemyPositions[i]));
        for (int i = 0; i < Mathf.Min(floorTypes.Count, floorPositions.Count); i++)
            layout.FloorObjects.Add((floorTypes[i], floorPositions[i]));
        return layout;
    }

    private MapLayout CreateOpeningLayout(List<int> enemyTypes, List<Vector2Int> walls, int boardSize, int distance)
    {
        int orientation = Random.Range(0, 4);
        Vector2Int Mirror(int x, int y) => new Vector2Int(
            (orientation & 1) == 0 ? x : boardSize - 1 - x,
            (orientation & 2) == 0 ? y : boardSize - 1 - y);

        var layout = new MapLayout { PlayerPosition = Mirror(1, 2), Walls = walls };
        // 고블린은 바로 맞힐 수 있고, 오크는 다른 축에서 접근한다.
        layout.Enemies.Add((1, Mirror(5, 2)));
        layout.Enemies.Add((2, Mirror(3, 6)));
        var remaining = new List<int>(enemyTypes);
        remaining.Remove(1);
        remaining.Remove(2);

        var occupied = new HashSet<Vector2Int>(walls) { layout.PlayerPosition };
        foreach (var enemy in layout.Enemies) occupied.Add(enemy.Position);
        foreach (var adjacent in BoardManager.Instance.GetAdjacentTiles(layout.PlayerPosition))
            occupied.Add(adjacent.GridPos);

        var additional = PickEnemyPositions(remaining.Count, layout.PlayerPosition, occupied, distance, boardSize);
        for (int i = 0; i < additional.Count; i++)
            layout.Enemies.Add((remaining[i], additional[i]));

        var floorTypes = GetFloorObjectTypes(CurrentStage, CurrentMap);
        var floorPositions = PickRandomPositions(floorTypes.Count, occupied, boardSize);
        for (int i = 0; i < floorPositions.Count; i++)
            layout.FloorObjects.Add((floorTypes[i], floorPositions[i]));
        return layout;
    }

    private static void PopulateMap(MapLayout layout, PlayerUnit player)
    {
        foreach (Vector2Int wall in layout.Walls)
            WallManager.Instance?.PlaceWall(wall);
        player?.PlaceOnBoard(layout.PlayerPosition);
        foreach (var enemy in layout.Enemies)
            SpawnEnemy(enemy.Type, enemy.Position);
        foreach (var floor in layout.FloorObjects)
            FloorObjectManager.Instance?.Spawn(floor.Type, floor.Position);
    }

    private void PresentMap(bool retry = false)
    {
        BoardBackground.Instance?.SetStage(CurrentStage);
        AudioManager.Instance?.StartBattleAmbience(CurrentStage);
        ProgressManager.UnlockBackground(CurrentStage);

        string bgmName = IsBossMap ? $"BGM_Stage{CurrentStage}_Boss" : $"BGM_Stage{CurrentStage}";
        AudioManager.Instance?.CrossfadeBGM(bgmName, IsBossMap ? 1.1f : 0.7f);
        if (IsBossMap) GameUI.Instance?.ShowBossWarning(retry);

        PortraitPanel.Instance?.SetStage(CurrentStage);
        GameUI.Instance?.Refresh();
    }

    // 3-3은 대마법사가 이동하지 않는다. 고정된 공격 축에 포획진이 재장전되지 않게
    // 하고, 첫 이동으로 하트를 먹으며 바로 사격할 수 있는 자리를 우선한다.
    private static List<Vector2Int> PickArchmageFloors(List<FloorObject.ObjectType> types,
        Vector2Int player, Vector2Int boss, List<Vector2Int> walls, HashSet<Vector2Int> occupied, int boardSize)
    {
        var cells = ShuffledFreeCells(occupied, boardSize);
        int count = Mathf.Min(types.Count, cells.Count);
        bool OnAxis(Vector2Int p) => p.x == boss.x || p.y == boss.y;
        int Distance(Vector2Int a, Vector2Int b) =>
            Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        bool CanShoot(Vector2Int p)
        {
            if (!OnAxis(p)) return false;
            var step = GridUtil.SnapToCardinal(boss - p);
            for (var at = p + step; at != boss; at += step)
                if (walls.Contains(at)) return false;
            return true;
        }

        // 같은 셔플의 미사용 칸 안에서만 교환해 중복과 추가 난수 소비를 막는다.
        for (int i = 0; i < count; i++)
        {
            int pick;
            if (types[i] == FloorObject.ObjectType.Heart)
            {
                // 즉시 사격할 수 없으면 사격선까지 가장 적게 이동하는 하트 칸을 고른다.
                var firingCells = cells.FindAll(CanShoot);
                int bestDistance = int.MaxValue;
                pick = -1;
                for (int j = i; j < cells.Count && bestDistance > 0; j++)
                {
                    var cell = cells[j];
                    if (Distance(player, cell) > Skill_Teleport.DefaultRange) continue;
                    int gap = boardSize * 2;
                    foreach (var shot in firingCells)
                        gap = Mathf.Min(gap, Distance(cell, shot));
                    if (gap >= bestDistance) continue;
                    bestDistance = gap;
                    pick = j;
                }
            }
            else if (types[i] == FloorObject.ObjectType.Trap)
                pick = cells.FindIndex(i, p => !OnAxis(p) && (p - player).sqrMagnitude > 1);
            else continue;

            if (pick >= 0) (cells[i], cells[pick]) = (cells[pick], cells[i]);
        }
        return cells.GetRange(0, count);
    }

    // 맵 전환 시 이전 위치와 체력을 이어받는다. 함정 때문에 퇴로가 하나로
    // 줄어들면 해당 함정만 같은 셔플의 남은 칸으로 옮긴다. 하트는 통행 가능하다.
    private static List<Vector2Int> PickFloorPositions(List<FloorObject.ObjectType> types,
        Vector2Int playerPos, HashSet<Vector2Int> occupied, int boardSize,
        List<Vector2Int> openingTargets, int openingRange)
    {
        var candidates = ShuffledFreeCells(occupied, boardSize);
        int count = Mathf.Min(types.Count, candidates.Count);
        bool Adjacent(Vector2Int p) => (p - playerPos).sqrMagnitude == 1;
        const int minimumSafeExits = 2;
        int safeExits = 0;
        foreach (var cell in candidates)
            if (Adjacent(cell)) safeExits++;

        int spare = count;
        for (int i = 0; i < count; i++)
        {
            if (types[i] != FloorObject.ObjectType.Trap || !Adjacent(candidates[i])) continue;
            if (safeExits > minimumSafeExits)
            {
                safeExits--;
                continue;
            }

            while (spare < candidates.Count && Adjacent(candidates[spare])) spare++;
            if (spare == candidates.Count) break;
            // 함정을 옮겨 비운 칸도 하트 후보로 남겨 둔다.
            (candidates[i], candidates[spare]) = (candidates[spare], candidates[i]);
            spare++;
        }
        // 1-3은 한 걸음, 3-2는 첫 순간이동으로 회복하고 같은 턴에 공격할 수 있는 칸을 우선한다.
        // 두 전장에는 벽이 없어 같은 행이나 열이면 사격할 수 있다.
        if (openingRange > 0)
        {
            int heart = types.IndexOf(FloorObject.ObjectType.Heart);
            if (heart >= 0 && heart < count)
            {
                bool InReach(Vector2Int cell) =>
                    Mathf.Abs(cell.x - playerPos.x) + Mathf.Abs(cell.y - playerPos.y) <= openingRange;
                bool CanShoot(Vector2Int cell) =>
                    openingTargets.Exists(e => e.x == cell.x || e.y == cell.y);
                if (!InReach(candidates[heart]) || !CanShoot(candidates[heart]))
                {
                    int pick = candidates.FindIndex(count, cell => InReach(cell) && CanShoot(cell));
                    if (pick < 0 && !InReach(candidates[heart]))
                        pick = candidates.FindIndex(count, InReach);
                    if (pick >= 0) candidates[heart] = candidates[pick];
                }
            }
        }
        return candidates.GetRange(0, count);
    }

    // ── 랜덤 위치 생성 헬퍼 ──────────────────────────────────────────────

    /// <summary>점유되지 않은 칸을 중복 없이 섞어 반환한다.</summary>
    private static List<Vector2Int> ShuffledFreeCells(HashSet<Vector2Int> occupied, int boardSize)
    {
        // 무작위 재시도 방식은 보드가 거의 찼을 때 빈칸을 놓치거나 안전 횟수를
        // 소진할 수 있다. 가능한 칸을 한 번 수집한 뒤 섞어서 필요한 만큼 꺼낸다.
        var candidates = new List<Vector2Int>();
        for (int x = 0; x < boardSize; x++)
        for (int y = 0; y < boardSize; y++)
        {
            var pos = new Vector2Int(x, y);
            if (!occupied.Contains(pos)) candidates.Add(pos);
        }

        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        return candidates;
    }

    private static List<Vector2Int> PickRandomPositions(int count, HashSet<Vector2Int> occupied, int boardSize)
    {
        var candidates = ShuffledFreeCells(occupied, boardSize);
        var result = new List<Vector2Int>();
        int takeCount = Mathf.Min(count, candidates.Count);
        for (int i = 0; i < takeCount; i++)
        {
            occupied.Add(candidates[i]);
            result.Add(candidates[i]);
        }

        if (takeCount < count)
            Debug.LogWarning($"[StageManager] 빈 타일 부족 — 요청 {count}, 배치 {takeCount}");

        return result;
    }

    private static bool IsInsideBoard(Vector2Int pos, int boardSize) =>
        pos.x >= 0 && pos.x < boardSize && pos.y >= 0 && pos.y < boardSize;

    /// <summary>
    /// 바깥에서 2번째 링(second ring) 위에서 빈 칸 1개 랜덤 선택
    /// 8×8 기준: x 또는 y가 1 또는 6인 테두리 링
    /// </summary>
    private static Vector2Int PickSecondRingPosition(HashSet<Vector2Int> occupied, int boardSize = 8)
    {
        int inner = 1;                // 안쪽 인덱스
        int outer = boardSize - 2;   // 바깥쪽 인덱스 (8×8이면 6)

        var candidates = new List<Vector2Int>();
        for (int x = inner; x <= outer; x++)
        for (int y = inner; y <= outer; y++)
        {
            // 두 번째 링: 네 변 중 하나에 해당 (distFromEdge == 1)
            bool onRing = x == inner || x == outer || y == inner || y == outer;
            if (onRing && !occupied.Contains(new Vector2Int(x, y)))
                candidates.Add(new Vector2Int(x, y));
        }

        if (candidates.Count == 0)
        {
            // 두 번째 링이 모두 찼으면 전체 보드의 실제 빈 칸을 사용한다.
            for (int x = 0; x < boardSize; x++)
            for (int y = 0; y < boardSize; y++)
            {
                var pos = new Vector2Int(x, y);
                if (!occupied.Contains(pos)) return pos;
            }

            Debug.LogError("[StageManager] 플레이어를 배치할 빈 타일이 없습니다.");
            return Vector2Int.zero;
        }

        return candidates[Random.Range(0, candidates.Count)];
    }

    /// <summary>
    /// 플레이어로부터 최소 minDist 이상 떨어진 빈 칸 count개 선택.
    /// 충분한 자리가 없으면 거리 조건 완화.
    /// </summary>
    private static List<Vector2Int> PickEnemyPositions(
        int count, Vector2Int playerPos, HashSet<Vector2Int> occupied,
        int minDist, int boardSize, int bossIndex = -1, int stage = 0)
    {
        var result = new List<Vector2Int>();

        // 1차 시도: minDist 이상인 칸 수집 후 셔플
        var farCandidates = new List<Vector2Int>();
        for (int x = 0; x < boardSize; x++)
        for (int y = 0; y < boardSize; y++)
        {
            var p = new Vector2Int(x, y);
            int dist = Mathf.Abs(p.x - playerPos.x) + Mathf.Abs(p.y - playerPos.y);
            if (dist >= minDist && !occupied.Contains(p))
                farCandidates.Add(p);
        }

        // 셔플 (Fisher-Yates)
        for (int i = farCandidates.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (farCandidates[i], farCandidates[j]) = (farCandidates[j], farCandidates[i]);
        }

        // 기존 셔플 순서를 유지하고, 보스가 불리한 위치에 배정될 때만 한 번 교환한다.
        if (bossIndex >= 0 && bossIndex < farCandidates.Count)
        {
            // 골렘은 세 턴에 한 칸만 이동한다. 한 변의 끝에서 끝보다 먼 경우에만
            // 최대 거리 안쪽 두 줄에서 다시 골라, 첫 강타가 코앞에 떨어지지 않게 한다.
            int Distance(Vector2Int p)
            {
                var offset = p - playerPos;
                return Mathf.Abs(offset.x) + Mathf.Abs(offset.y);
            }

            // 대마법사가 기둥과 보드 끝 사이에 끼면 한 축의 공격이 완전히 막힌다.
            bool Open(Vector2Int p) => IsInsideBoard(p, boardSize) && !occupied.Contains(p);
            bool BothAxes(Vector2Int p) =>
                (Open(p + Vector2Int.left) || Open(p + Vector2Int.right)) &&
                (Open(p + Vector2Int.up) || Open(p + Vector2Int.down));

            int replacement = -1;
            var bossPos = farCandidates[bossIndex];
            if (stage == 2 && Distance(bossPos) > boardSize - 1)
            {
                replacement = farCandidates.FindIndex(p =>
                    Distance(p) >= boardSize - 2 && Distance(p) <= boardSize - 1);
            }
            else if (stage == 3 && !BothAxes(bossPos) && count < farCandidates.Count)
                replacement = farCandidates.FindIndex(count, BothAxes);

            if (replacement >= 0)
                (farCandidates[bossIndex], farCandidates[replacement]) =
                    (farCandidates[replacement], farCandidates[bossIndex]);
        }

        foreach (var p in farCandidates)
        {
            if (result.Count >= count) break;
            if (occupied.Add(p)) result.Add(p);
        }

        // 부족하면 거리 무관 폴백
        if (result.Count < count)
            result.AddRange(PickRandomPositions(count - result.Count, occupied, boardSize));

        return result;
    }

    // ── 특정 스테이지부터 초기화 (StageSelect에서 호출) ──────────────────
    public void InitStage(int stage)
    {
        int clampedStage = StageIndex(stage) + 1;
        if (clampedStage != stage)
            Debug.LogWarning($"[StageManager] 잘못된 시작 스테이지 {stage} → {clampedStage}으로 보정");

        CurrentStage = clampedStage;
        CurrentMap   = 1;
        SwitchPlayerForStage(CurrentStage);    // 항상 교체 (같은 스테이지여도 새로 생성)
        SpawnCurrentMap();
    }

    // ── 맵 클리어 처리 ────────────────────────────────────────────────────
    public void OnMapCleared()
    {
        // 게임오버·타이틀 이탈 뒤 늦게 도착한 적 사망 콜백은 결과 화면을 덮어쓰면 안 된다.
        var gameState = GameManager.Instance?.CurrentState;
        if (gameState != GameManager.GameState.PlayerTurn
            && gameState != GameManager.GameState.EnemyTurn)
            return;

        // 중복 진입 방지 — 같은 프레임에 여러 적이 죽거나 재호출되면
        // UnlockMapClear와 씬 전환이 두 번 실행된다.
        if (mapClearing) return;
        mapClearing = true;
        StartCoroutine(MapClearSequence());
    }

    private bool mapClearing = false;

    /// <summary>
    /// 타이틀/스테이지 선택으로 이탈할 때 진행 중인 클리어 연출을 취소한다.
    /// 그렇지 않으면 대기 중이던 결과 화면이 Idle 상태 위에 뒤늦게 나타날 수 있다.
    /// </summary>
    public void CancelPendingTransition()
    {
        StopAllCoroutines();
        GameUI.Instance?.HideBossWarning();
        mapClearing = false;
    }

    private IEnumerator MapClearSequence()
    {
        // 즉시 입력 차단 (클리어 후 플레이어가 계속 행동하는 버그 방지)
        GameManager.Instance?.ChangeState(GameManager.GameState.MapClear);
        var winner = TurnManager.Instance?.GetPlayer();
        if (winner is BlackWhitePlayerUnit nox)
            EffectManager.Instance?.PlayEclipseVictory(nox.transform.position);
        else if (winner is ElementalPlayerUnit lumi)
            EffectManager.Instance?.PlayRuneVictory(lumi);

        // 모든 맵(일반/보스) 클리어 기록 저장
        var record = ProgressManager.RecordMapClear(CurrentStage, CurrentMap, Mathf.Max(1, CurrentMapTurns));

        yield return new UnityEngine.WaitForSeconds(0.4f);

        bool isBoss = IsBossMap;
        bool isLast = CurrentStage >= 3 && isBoss;

        if (isLast)
        {
            // 전체 클리어 — SpecialScene
            ProgressManager.UnlockClear(CurrentStage);
            SpecialSceneController.Instance?.ShowAllClear(record);
        }
        else if (isBoss)
        {
            // 스테이지 클리어 — 다음 스테이지 해금 후 SpecialScene
            ProgressManager.UnlockClear(CurrentStage);
            ProgressManager.UnlockStage(CurrentStage + 1);
            SpecialSceneController.Instance?.ShowStageClear(CurrentStage, record);
        }
        else
        {
            // 일반 맵 클리어 — ResultScreen
            ResultScreen.Instance?.Show(ResultScreen.ResultType.MapClear, record);
        }
    }

    // ── 다음 맵으로 진행 (ResultScreen 버튼에서 호출) ────────────────────
    public void AdvanceMap()
    {
        int prevStage = CurrentStage;

        if (CurrentMap < 3)
        {
            CurrentMap++;
        }
        else
        {
            CurrentStage++;
            CurrentMap = 1;

            if (CurrentStage > 3) return; // AllClear — 더 이상 진행 없음
        }

        // 스테이지가 바뀌면 플레이어 캐릭터 교체
        bool stageChanged = (CurrentStage != prevStage);
        if (stageChanged)
            SwitchPlayerForStage(CurrentStage);

        // 같은 스테이지 내 맵 이동 시 플레이어 위치 유지
        SpawnCurrentMap(keepPlayerPosition: !stageChanged);
        GameManager.Instance.ChangeState(GameManager.GameState.PlayerTurn);
    }

    // ── 플레이어 캐릭터 교체 ─────────────────────────────────────────────
    private void SwitchPlayerForStage(int stage)
    {
        var oldPlayer = TurnManager.Instance.GetPlayer();

        // 기존 플레이어 타일 해제 후 제거
        if (oldPlayer != null)
        {
            Tile oldTile = BoardManager.Instance.GetTile(oldPlayer.GridPos);
            if (oldTile?.OccupiedUnit == oldPlayer) oldTile.ClearUnit();
            oldPlayer.gameObject.SetActive(false);
            Destroy(oldPlayer.gameObject);
        }

        PlayerUnit newPlayer = CreatePlayer(stage);
        TurnManager.Instance.SetPlayer(newPlayer);
        // SpawnCurrentMap이 이전 맵 오브젝트를 모두 정리한 뒤 실제 위치에 처음 배치한다.
        // 여기서 (0,0)에 임시 배치하면 이전 맵 함정이 새 캐릭터에게 발동할 수 있다.

        Debug.Log($"[StageManager] 플레이어 교체 → {GetCharacterName(stage)}");
    }

    // ── 스테이지/맵별 적 종류 정의 — EnemySpawnManager 미로드 시 폴백 ─────
    private static List<int> GetEnemyTypesFallback(int stage, int map) => (stage, map) switch
    {
        // Stage 1: Goblin(1) / Orc(2) / Centaurus(3) / BriarHound(13)
        (1, 1) => new List<int> { 1, 2, 13 },          // 고블린 1 + 오크 1 + 가시 사냥개 1
        (1, 2) => new List<int> { 1, 1, 2, 13 },       // 고블린 2 + 오크 1 + 가시 사냥개 1
        (1, 3) => new List<int> { 3, 2, 1 },          // 켄타우로스 + 오크 + 고블린
        // Stage 2: Slime(4) / Golem(6) / Eyeball(7) / ShadowHand(8) / EclipseMarten(12)
        (2, 1) => new List<int> { 4, 4, 8, 12 },
        (2, 2) => new List<int> { 4, 4, 7, 7, 8, 12 },
        (2, 3) => new List<int> { 6, 4, 4, 4, 4, 7, 7 }, // 골렘 보스
        // Stage 3: StarMoth(9) / Doppelganger(10) / Archmage(11) / ChronoOwl(14)
        // 보스 맵(3,3)은 도플갱어를 제외한다 — 보스전 정보량 과다 방지(기획 문서 4절)
        (3, 1) => new List<int> { 9, 9, 14 },
        (3, 2) => new List<int> { 9, 9, 10, 10, 14 },
        (3, 3) => new List<int> { 11 }, // 대마법사 (보스) — 별나방은 충전 사이클마다 동적 소환
        _      => new List<int> { 4 }
    };

    // ── 스테이지/맵별 벽 위치 정의 ──────────────────────────────────────────
    /// <summary>Stage 2 맵의 밀 수 있는 벽, Stage 3 보스 맵의 고정 기둥 좌표 목록</summary>
    private static List<Vector2Int> GetWallPositions(int stage, int map) => (stage, map) switch
    {
        (2, 1) => new List<Vector2Int> { new Vector2Int(2, 3), new Vector2Int(5, 4) },
        (2, 2) => new List<Vector2Int> { new Vector2Int(2, 2), new Vector2Int(5, 5), new Vector2Int(3, 5) },
        (2, 3) => new List<Vector2Int> { new Vector2Int(2, 2), new Vector2Int(2, 5), new Vector2Int(5, 2), new Vector2Int(5, 5) },
        // Stage 3 보스 맵 — 대마법사 인형화 파동을 피해 숨을 수 있는 기둥 4개
        (3, 3) => new List<Vector2Int> { new Vector2Int(1, 1), new Vector2Int(1, 6), new Vector2Int(6, 1), new Vector2Int(6, 6) },
        _      => new List<Vector2Int>()
    };

    // ── 스테이지/맵별 바닥 오브젝트 종류 정의 (위치는 SpawnCurrentMap에서 랜덤 배정) ──
    private static List<FloorObject.ObjectType> GetFloorObjectTypes(int stage, int map)
    {
        var H = FloorObject.ObjectType.Heart;
        var T = FloorObject.ObjectType.Trap;

        return (stage, map) switch
        {
            (1, 1) => new List<FloorObject.ObjectType> { T, T, H },
            (1, 2) => new List<FloorObject.ObjectType> { T, T, H },
            (1, 3) => new List<FloorObject.ObjectType> { T, T, T, T, H },
            (2, 1) => new List<FloorObject.ObjectType> { T, T, H },
            (2, 2) => new List<FloorObject.ObjectType> { T, T, T, H },
            (2, 3) => new List<FloorObject.ObjectType> { T, T, T, T, H },
            // Stage 3 — 기획 문서 5절: "표본 포획진"은 맵마다 1~2개만 배치
            (3, 1) => new List<FloorObject.ObjectType> { T, T, H },
            (3, 2) => new List<FloorObject.ObjectType> { T, T, H },
            (3, 3) => new List<FloorObject.ObjectType> { T, T, H },
            _      => new List<FloorObject.ObjectType>()
        };
    }

    // ── 적 스폰 — EnemySpawnManager에 위임 ───────────────────────────────
    private static void SpawnEnemy(int enemyIndex, Vector2Int pos)
    {
        if (EnemySpawnManager.Instance != null)
            EnemySpawnManager.Instance.SpawnEnemy(enemyIndex, pos);
        else
            Debug.LogError("[StageManager] EnemySpawnManager 인스턴스 없음 — " +
                           "SceneBootstrapper에서 EnemySpawnManager를 추가했는지 확인해주세요.");
    }
}
