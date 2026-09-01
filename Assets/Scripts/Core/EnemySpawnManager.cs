using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적 스폰 전담 매니저.
///
/// 역할:
///   1) Resources/Table/EnemySpawn.csv 파싱 → 스테이지·라운드별 배치 데이터 제공
///   2) Inspector에서 MonsterINDEX별 프리팹 연결 (미설정 시 런타임 폴백 생성)
///   3) SpawnEnemy(index, pos) 로 단일 적 스폰
///
/// EnemySpawn.csv 헤더:
///   Stage, Round, MonsterINDEX, Count
///
/// 사용법 (StageManager에서):
///   var indices = EnemySpawnManager.Instance.GetEnemyIndices(stage, round);
///   EnemySpawnManager.Instance.SpawnEnemy(index, pos);
///
/// 프리팹 연결 (Inspector):
///   - Hierarchy에서 EnemySpawnManager 오브젝트 선택
///   - "Prefab Entries" 리스트에 INDEX와 프리팹 추가
///   - 프리팹에는 SpriteRenderer가 있어야 함 (EnemyUnit 컴포넌트는 자동 추가)
/// </summary>
public class EnemySpawnManager : MonoBehaviour
{
    public static EnemySpawnManager Instance { get; private set; }

    // ── Inspector: 프리팹 매핑 ────────────────────────────────────────────

    [Serializable]
    public class PrefabEntry
    {
        [Tooltip("Enemy.csv의 INDEX와 동일한 값")]
        public int        index;
        [Tooltip("해당 몬스터의 프리팹 (SpriteRenderer 포함)")]
        public GameObject prefab;
    }

    [Header("몬스터 프리팹 연결 (INDEX → Prefab)")]
    [SerializeField] private List<PrefabEntry> prefabEntries = new List<PrefabEntry>();

    // ── 내부 데이터 ───────────────────────────────────────────────────────

    // key: (stage, round) / value: (MonsterINDEX, Count) 목록
    private Dictionary<(int stage, int round), List<(int index, int count)>> _spawnTable;
    // Inspector 매핑 → 빠른 조회 딕셔너리
    private Dictionary<int, GameObject> _prefabMap;

    // ── 초기화 ────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        // 프리팹 맵 구성
        _prefabMap = new Dictionary<int, GameObject>();
        foreach (var e in prefabEntries)
            if (e != null && e.prefab != null)
                _prefabMap[e.index] = e.prefab;

        LoadSpawnTable();
    }

    // ── 스폰 테이블 로드 ──────────────────────────────────────────────────

    private void LoadSpawnTable()
    {
        _spawnTable = new Dictionary<(int, int), List<(int, int)>>();

        var asset = Resources.Load<TextAsset>("Table/EnemySpawn");
        if (asset == null)
        {
            Debug.LogError("[EnemySpawnManager] Resources/Table/EnemySpawn.csv 를 찾을 수 없음. " +
                           "Assets/Resources/Table/ 폴더에 EnemySpawn.csv 를 넣어주세요.");
            return;
        }

        var rows = CsvReader.Parse(asset.text);
        if (rows.Count < 2)
        {
            Debug.LogError("[EnemySpawnManager] EnemySpawn.csv 에 데이터 행이 없음");
            return;
        }

        string[] header = rows[0];
        int cStage = FindCol(header, "Stage");
        int cRound = FindCol(header, "Round");
        int cIdx   = FindCol(header, "MonsterINDEX");
        int cCount = FindCol(header, "Count");

        if (cStage < 0 || cRound < 0 || cIdx < 0)
        {
            Debug.LogError("[EnemySpawnManager] 필수 헤더(Stage, Round, MonsterINDEX)를 찾을 수 없음");
            return;
        }

        for (int r = 1; r < rows.Count; r++)
        {
            string[] row = rows[r];
            if (!int.TryParse(SafeGet(row, cStage), out int stage) || stage <= 0) continue;
            if (!int.TryParse(SafeGet(row, cRound), out int round) || round <= 0) continue;
            if (!int.TryParse(SafeGet(row, cIdx),   out int mIdx)  || mIdx  <= 0) continue;
            int count = cCount >= 0 && int.TryParse(SafeGet(row, cCount), out int c) ? c : 1;
            if (count <= 0) count = 1;

            var key = (stage, round);
            if (!_spawnTable.ContainsKey(key))
                _spawnTable[key] = new List<(int, int)>();
            _spawnTable[key].Add((mIdx, count));
        }

        Debug.Log($"[EnemySpawnManager] 스폰 테이블 로드 완료 — {_spawnTable.Count}맵 정의");
    }

    // ── 공개 API ─────────────────────────────────────────────────────────

    /// <summary>
    /// 해당 스테이지에 등장하는 고유 적 INDEX 목록 반환 (중복 없음, 라운드 순서대로).
    /// 갤러리·UI 등 비게임플레이 용도로 사용. 데이터 없어도 경고 없음.
    /// </summary>
    public List<int> GetUniqueEnemyIndices(int stage)
    {
        if (_spawnTable == null) return new List<int>();
        var seen   = new HashSet<int>();
        var result = new List<int>();
        for (int round = 1; round <= 10; round++)
        {
            if (!_spawnTable.TryGetValue((stage, round), out var entries)) continue;
            foreach (var (idx, _) in entries)
                if (seen.Add(idx)) result.Add(idx);
        }
        return result;
    }

    /// <summary>
    /// 해당 스테이지·라운드의 적 INDEX 목록 반환.
    /// Count만큼 INDEX를 펼쳐서 반환한다.
    /// ex) (MonsterINDEX=1, Count=2) → [1, 1]
    /// 데이터가 없으면 빈 리스트 반환.
    /// </summary>
    public List<int> GetEnemyIndices(int stage, int round)
    {
        if (_spawnTable == null) return new List<int>();

        var key = (stage, round);
        if (!_spawnTable.TryGetValue(key, out var entries))
        {
            Debug.LogWarning($"[EnemySpawnManager] Stage{stage} Round{round} 데이터 없음 — " +
                              "EnemySpawn.csv 에 해당 행을 추가해주세요.");
            return new List<int>();
        }

        var result = new List<int>();
        foreach (var (idx, cnt) in entries)
            for (int i = 0; i < cnt; i++)
                result.Add(idx);
        return result;
    }

    /// <summary>
    /// 단일 적을 지정 위치에 스폰한다.
    /// Inspector에 프리팹이 연결돼 있으면 Instantiate, 없으면 런타임으로 생성.
    /// </summary>
    public EnemyUnit SpawnEnemy(int enemyIndex, Vector2Int pos)
    {
        if (!EnemyDataTable.Contains(enemyIndex))
        {
            Debug.LogError($"[EnemySpawnManager] EnemyDataTable에 INDEX {enemyIndex} 없음");
            return null;
        }

        var data = EnemyDataTable.Get(enemyIndex);
        GameObject go = BuildEnemyObject(enemyIndex, data);

        // ── 로직 컴포넌트 추가 (INDEX 기반 서브클래스 선택) ──────────────
        EnemyUnit enemy = enemyIndex switch
        {
            1 => go.GetComponent<GoblinUnit>()     ?? go.AddComponent<GoblinUnit>(),     // 스피더
            3 => go.GetComponent<CentaurusUnit>()  ?? go.AddComponent<CentaurusUnit>(),  // 돌진 보스
            4 => go.GetComponent<SlimeUnit>()      ?? go.AddComponent<SlimeUnit>(),      // 분열 슬라임
            5 => go.GetComponent<SmallSlimeUnit>() ?? go.AddComponent<SmallSlimeUnit>(), // 소형 슬라임
            6 => go.GetComponent<GolemUnit>()      ?? go.AddComponent<GolemUnit>(),      // 광역 보스
            7  => go.GetComponent<EyeballUnit>()      ?? go.AddComponent<EyeballUnit>(),      // 레인저
            8  => go.GetComponent<ShadowHandUnit>()   ?? go.AddComponent<ShadowHandUnit>(),   // 스피더
            9  => go.GetComponent<StarMothUnit>()     ?? go.AddComponent<StarMothUnit>(),     // 별나방 — 빠른 근접
            10 => go.GetComponent<DoppelgangerUnit>() ?? go.AddComponent<DoppelgangerUnit>(), // 도플갱어 — 장거리+순간이동
            11 => go.GetComponent<ArchmageUnit>()     ?? go.AddComponent<ArchmageUnit>(),     // 대마법사 — 인형화 파동 보스
            _  => go.GetComponent<EnemyUnit>()        ?? go.AddComponent<EnemyUnit>()         // 기본 AI
        };

        // ── 스탯 적용 ─────────────────────────────────────────────────────
        // AddComponent 시점에 Awake()가 즉시 실행되어 currentHp = maxHp(기본값 3)으로
        // 고정되므로, maxHp를 외부에서 바꾼 뒤 currentHp도 함께 초기화해야 한다.
        enemy.maxHp        = data.HP;
        enemy.currentHp    = data.HP;   // ← Awake 타이밍 문제 보정
        enemy.attackDamage = data.Damage;
        enemy.attackRange  = data.AttackRange;
        enemy.moveSpeed    = data.MoveSpeed;
        enemy.attackType   = data.AttackType;
        enemy.SetEnemyIndex(enemyIndex);

        // ── 보조 컴포넌트 ─────────────────────────────────────────────────
        if (go.GetComponent<StatusEffectHandler>() == null)
            go.AddComponent<StatusEffectHandler>();

        var hpDisplay = go.GetComponent<EnemyHPDisplay>() ?? go.AddComponent<EnemyHPDisplay>();
        hpDisplay.Init(enemy);

        // ── EnemyManager 등록 ─────────────────────────────────────────────
        if (data.IsBoss) EnemyManager.Instance.SpawnBoss(enemy);
        else             EnemyManager.Instance.RegisterEnemy(enemy);

        enemy.PlaceOnBoard(pos);
        return enemy;
    }

    // ── 오브젝트 생성 (프리팹 우선, 없으면 런타임 폴백) ──────────────────

    private GameObject BuildEnemyObject(int enemyIndex, EnemyDataTable.EnemyData data)
    {
        // ① Inspector에 프리팹이 연결된 경우
        if (_prefabMap.TryGetValue(enemyIndex, out var prefab) && prefab != null)
        {
            var go = Instantiate(prefab);
            go.name = data.Name; // 이름은 Enemy.csv EnemyName 사용
            return go;
        }

        // ② 프리팹 미설정 — 런타임 폴백 생성
        // 이름은 Enemy.csv의 EnemyName 컬럼 값을 사용 (하드코딩 아님)
        var fallbackGo = new GameObject(data.Name);
        var sr = fallbackGo.AddComponent<SpriteRenderer>();

        // 생성한 스테이지 전용 원화를 우선 사용한다. 기존 Units 이미지는 그대로 폴백으로 보존한다.
        int currentStage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        string generatedPath = GetGeneratedSpritePath(enemyIndex, currentStage);
        Sprite sp = string.IsNullOrEmpty(generatedPath)
            ? null
            : UnitSpriteCache.LoadSprite(generatedPath);

        // 스프라이트 경로: Assets/Resources/Units/Stage{N}/{EnemyName(공백제거)}.png
        // ① CSV 이름 그대로 시도 (영어 파일명이면 바로 로드)
        // ② 없으면 INDEX 기반 GetEnglishSpriteName() 영어 폴백
        string spriteName = data.Name.Replace(" ", "");
        string spritePath = $"Units/Stage{currentStage}/{spriteName}";
        if (sp == null)
            sp = UnitSpriteCache.LoadSprite(spritePath);

        if (sp == null)
        {
            string englishName = GetEnglishSpriteName(enemyIndex);
            if (englishName != null)
            {
                spritePath = $"Units/{englishName}";
                sp = UnitSpriteCache.LoadSprite(spritePath);
            }
        }

        if (sp != null)
        {
            sr.sprite = sp;
            sr.color  = Color.white;
            // Scale 별도 지정 불필요 — UnitSpriteCache.LoadSprite가
            // ppu = 이미지 높이로 설정해 자동으로 1타일 높이가 됨.
            // 보스는 1.15배로 살짝 크게 표시
            float generatedScale = GetGeneratedSpriteScale(enemyIndex, currentStage);
            fallbackGo.transform.localScale = Vector3.one *
                (generatedScale > 0f ? generatedScale : (data.IsBoss ? 1.15f : 1f));
        }
        else
        {
            // 스프라이트 없음 → 원형 폴백 + INDEX별 고유 색상
            Debug.Log($"[EnemySpawnManager] 스프라이트 없음 (INDEX={enemyIndex}, " +
                      $"경로: Assets/Resources/{spritePath}.png) → 원형 폴백 사용");

            sr.sprite = UnitSpriteCache.CircleSprite;
            sr.color  = GetIndexColor(enemyIndex);
            fallbackGo.transform.localScale = Vector3.one * (data.IsBoss ? 0.85f : 0.65f);
        }
        sr.sortingOrder = 5;

        return fallbackGo;
    }

    /// <summary>
    /// INDEX별 기본 식별 색상.
    /// 스프라이트가 없을 때 원형 폴백에 적용된다.
    /// Enemy.csv에 새 몬스터를 추가하면 이 표에도 항목을 추가할 수 있다.
    /// </summary>
    public static Color GetEnemyFallbackColor(int index) => index switch
    {
        1 => new Color(0.35f, 0.85f, 0.35f),  // 고블린      — 초록
        2 => new Color(0.55f, 0.30f, 0.75f),  // 오크        — 보라
        3 => new Color(0.90f, 0.20f, 0.20f),  // 켄타우로스  — 진빨강 (보스)
        4 => new Color(0.25f, 0.80f, 0.95f),  // 슬라임      — 하늘
        5 => new Color(0.55f, 0.90f, 1.00f),  // 소형슬라임  — 연하늘
        6 => new Color(0.10f, 0.05f, 0.20f),  // 암흑거인    — 진보라 (보스)
        7 => new Color(0.95f, 0.60f, 0.10f),  // 아이볼      — 주황
        8 => new Color(0.20f, 0.20f, 0.30f),  // 그림자손    — 짙은 회청
        9 => new Color(0.20f, 0.85f, 1.00f),  // 별나방      — 청록
        10 => new Color(0.42f, 0.24f, 0.72f), // 도플갱어    — 보라
        11 => new Color(0.12f, 0.04f, 0.25f), // 대마법사    — 심연 보라 (보스)
        12 => new Color(0.18f, 0.12f, 0.32f), // 월식 담비   — 월식 남보라
        13 => new Color(0.18f, 0.42f, 0.20f), // 가시 사냥개 — 숲 이끼 초록
        14 => new Color(0.15f, 0.35f, 0.72f), // 시계 부엉이 — 시간 청색
        _ => new Color(1.00f, 0.45f, 0.45f),  // 기타        — 분홍
    };

    private static Color GetIndexColor(int index) => GetEnemyFallbackColor(index);

    // ── 스프라이트 이름 폴백 (INDEX → 영어 파일명) ───────────────────────
    /// <summary>
    /// CSV EnemyName이 한글이어서 영어 파일명과 불일치할 때,
    /// enemyIndex를 키로 영어 파일명을 반환한다.
    /// Resources/Units/Stage{N}/에 영어 파일명 PNG(Goblin.png 등)가 있으면 정상 로드.
    ///
    /// INDEX 9~11은 스테이지 3 전용 원화를 사용한다.
    /// GetGeneratedSpritePath와 동일한 이름을 유지해 CSV 이름이 바뀌어도
    /// 영문 Resources 경로로 안전하게 폴백할 수 있게 한다.
    /// </summary>
    public static string GetEnglishSpriteName(int enemyIndex) => enemyIndex switch
    {
        1 => "Stage1/Goblin",
        2 => "Stage1/Orc",
        3 => "Stage1/Centaurus",
        4 => "Stage2/Slime",
        5 => "Stage2/SmallSlime",
        6 => "Stage2/Golem",
        7 => "Stage2/Eyeball",
        8 => "Stage2/ShadowHand",
        9 => "Stage3/StarMoth",
        10 => "Stage3/Doppelganger",
        11 => "Stage3/Archmage",
        12 => "Stage2/EclipseMarten",
        13 => "Stage1/BriarHound",
        14 => "Stage3/ChronoOwl",
        _ => null,
    };

    /// <summary>
    /// 월드 유닛과 HUD가 같은 우선순위로 몬스터 이미지를 찾게 하는 공용 로더.
    /// 스테이지 전용 원화 → CSV 이름 → 영문 폴백 순서로 탐색한다.
    /// </summary>
    public static Sprite LoadEnemySprite(int enemyIndex, int stage)
    {
        string generatedPath = GetGeneratedSpritePath(enemyIndex, stage);
        Sprite sprite = string.IsNullOrEmpty(generatedPath)
            ? null
            : UnitSpriteCache.LoadSprite(generatedPath);

        if (sprite == null && EnemyDataTable.Contains(enemyIndex))
        {
            string dataName = EnemyDataTable.Get(enemyIndex).Name.Replace(" ", "");
            sprite = UnitSpriteCache.LoadSprite($"Units/Stage{stage}/{dataName}");
        }

        if (sprite == null)
        {
            string englishName = GetEnglishSpriteName(enemyIndex);
            if (!string.IsNullOrEmpty(englishName))
                sprite = UnitSpriteCache.LoadSprite($"Units/{englishName}");
        }

        return sprite;
    }

    private static string GetGeneratedSpritePath(int enemyIndex, int stage)
    {
        if (stage == 1)
        {
            return enemyIndex switch
            {
                1 => "Units/Stage1/Goblin_Stage1",
                2 => "Units/Stage1/Orc_Stage1",
                3 => "Units/Stage1/Centaurus_Stage1",
                13 => "Units/Stage1/BriarHound",
                _ => null,
            };
        }

        if (stage == 2)
        {
            return enemyIndex switch
            {
                4 => "Units/Stage2/Slime_Stage2",
                5 => "Units/Stage2/SmallSlime_Stage2",
                6 => "Units/Stage2/Golem_Stage2",
                7 => "Units/Stage2/Eyeball_Stage2",
                8 => "Units/Stage2/ShadowHand_Stage2",
                12 => "Units/Stage2/EclipseMarten",
                _ => null,
            };
        }

        if (stage == 3)
        {
            return enemyIndex switch
            {
                9 => "Units/Stage3/StarMoth",
                10 => "Units/Stage3/Doppelganger",
                11 => "Units/Stage3/Archmage",
                14 => "Units/Stage3/ChronoOwl",
                _ => null,
            };
        }

        return null;
    }

    private static float GetGeneratedSpriteScale(int enemyIndex, int stage)
    {
        if (stage == 1)
        {
            return enemyIndex switch
            {
                1 => 1.18f,
                2 => 1.28f,
                3 => 1.48f,
                13 => 1.12f,
                _ => 0f,
            };
        }

        if (stage == 2)
        {
            return enemyIndex switch
            {
                4 => 1.08f,
                5 => 0.98f,
                6 => 1.42f,
                7 => 1.08f,
                8 => 1.10f,
                12 => 1.08f,
                _ => 0f,
            };
        }

        if (stage == 3)
        {
            return enemyIndex switch
            {
                9 => 1.04f,
                10 => 1.14f,
                11 => 1.42f,
                14 => 1.06f,
                _ => 0f,
            };
        }

        return 0f;
    }

    // ── 헬퍼 ─────────────────────────────────────────────────────────────

    private static int FindCol(string[] header, string name)
    {
        for (int i = 0; i < header.Length; i++)
            if (string.Equals(header[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private static string SafeGet(string[] row, int col) =>
        col >= 0 && col < row.Length ? row[col].Trim() : "";
}
