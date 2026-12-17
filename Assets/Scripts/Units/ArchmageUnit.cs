using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 대마법사(Archmage) — INDEX 11 (스테이지 3 보스)
///
/// 전장 전체를 대상으로 하는 "인형화 파동"을 충전한다. 보스는 이동하지 않고
/// 제자리에서 캐스팅에 전념한다(고정형 캐스터).
///
/// [충전 사이클]
///   · 새 사이클 시작 시 별나방을 소환하고 위험 지역(파동 도달 범위)을 계산해 표시한다.
///   · 충전을 시작하는 적 턴부터 4턴째에 발동한다. 플레이어는 예고를 보고 3턴 동안 대응한다.
///   · 충전 중 누적 피해가 staggerThreshold(기본 3) 이상이면 주문이 취소되고
///     1턴 동안 무력화된다. TakeDamage 오버라이드로 보스 체력 차감과 동시에 집계한다.
///   · 충전이 0에 도달하면 파동을 발동한다 — 위험 지역에 있는 플레이어는
///     체력과 무관하게 즉시 "인형화" 패배 처리된다(FloorObject 함정 사망과 동일한
///     GameManager.OnPlayerDead 즉시 패배 경로 재사용).
///
/// [위험 지역 계산]
///   기둥(IsWall 타일)에 가로막혀 보스와 시야가 닿지 않는 칸은 안전 지역으로 제외한다.
///   기둥 배치는 StageManager.GetWallPositions((3,3))에서 관리한다.
/// </summary>
public class ArchmageUnit : EnemyUnit
{
    [Header("인형화 파동")]
    public int chargeTurnsMax   = 4;
    public int staggerThreshold = 3;

    [Header("별나방 소환")]
    public int mothSpawnPerCycle = 2;
    public int maxMothsOnField   = 3;
    private const int MothIndex  = 9;

    private int  chargeTurnsLeft;
    private int  staggerDamageAccum;
    private bool isCharging;
    private bool isStaggered;
    internal bool IsStaggered => isStaggered;
    internal int WaveTurnsRemaining => isCharging ? Mathf.Max(0, chargeTurnsLeft) : 0;

    public override string GetIntentSummary() => WaveTurnsRemaining > 0
        ? $"인형화 파동까지 {WaveTurnsRemaining}턴  ·  방패 칸에서 회피"
        : base.GetIntentSummary();

    private readonly List<Vector2Int> waveDangerTiles = new List<Vector2Int>();
    private readonly List<Vector2Int> waveShelterTiles = new List<Vector2Int>();

    // Each pose is four hand-keyed frames on the original 64 px grid. The larger
    // bounds leave room for the staff without changing the size of the boss.
    private enum CastPose { Idle, Charge, Imminent, Release, Stagger }
    private SpriteRenderer body, aura;
    private Sprite[] poses, circleFrames, staggerFrames;
    private CastPose pose;
    private float poseStart;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<SpriteRenderer>();
        poses = UnitSpriteCache.LoadBoardFrames("Effects/ArchmagePoses", 20, 64);
        circleFrames = UnitSpriteCache.LoadBoardFrames("Effects/ArchmageCircle", 16, 64);
        staggerFrames = UnitSpriteCache.LoadBoardFrames("Effects/ArchmageStun", 16, 64);
        if (body == null) return;
        aura = new GameObject("ArchmageAura").AddComponent<SpriteRenderer>();
        aura.transform.SetParent(transform, false);
        aura.sortingLayerID = body.sortingLayerID;
        SetPose(CastPose.Idle);
    }

    private void SetPose(CastPose next)
    {
        pose = next;
        poseStart = Time.unscaledTime;
        RefreshPose();
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (IsAlive) RefreshPose();
    }

    private void RefreshPose()
    {
        if (body == null || aura == null) return;
        float elapsed = Time.unscaledTime - poseStart;
        if (pose == CastPose.Release && elapsed >= .42f)
        {
            SetPose(CastPose.Idle);
            return;
        }

        bool idle = pose == CastPose.Idle;
        bool casting = pose == CastPose.Charge || pose == CastPose.Imminent;
        bool stagger = pose == CastPose.Stagger;
        bool reduced = CombatPresentationSettings.Density == 0;
        if (poses != null)
        {
            int frame = idle ? (reduced ? 0 : (int)(elapsed * 3f) % 4)
                : Mathf.Min(3, (int)(elapsed * (casting ? 9f : 12f)));
            body.sprite = poses[4 * (int)pose + frame];
        }

        var frames = stagger ? staggerFrames : circleFrames;
        aura.enabled = (stagger || casting) && frames != null;
        if (!aura.enabled) return;
        bool imminent = pose == CastPose.Imminent;
        int sample = (int)(elapsed * (imminent ? 16f : 10f)) % frames.Length;
        aura.sprite = frames[reduced ? 0 : sample];
        aura.sortingOrder = body.sortingOrder + (stagger ? 2 : -2);
        aura.transform.localScale = Vector3.one * (stagger ? .88f : imminent ? 1.08f : .94f);
        float opacity = pose == CastPose.Charge ? .83f : 1f;
        aura.color = new Color(1f, 1f, 1f, reduced ? opacity * .7f : opacity);
    }

    public override void ExecuteTurn(PlayerUnit player)
    {
        if (!IsAlive || player == null) return;

        // 무력화 턴 — 아무 행동도 하지 않고 소모
        if (isStaggered)
        {
            isStaggered = false;
            SetPose(CastPose.Idle);
            GetComponent<StatusEffectHandler>()?.SetStaggerMarker(false);
            AudioManager.Instance?.PlaySFX("SFX_Archmage_Stagger");
            EffectManager.Instance?.PlayBossStagger(transform.position);
            GameUI.Instance?.ShowNotify($"💫 {CombatHitSource.GetEnemyName(this)} 무력화 상태!", 1.2f);
            return;
        }

        if (!isCharging) StartChargeCycle(player);

        chargeTurnsLeft--;
        if (chargeTurnsLeft > 0)
        {
            RefreshWarning();
            GameUI.Instance?.ShowBossCountdown(
                chargeTurnsLeft, chargeTurnsMax, staggerDamageAccum, staggerThreshold);
            if (chargeTurnsLeft == 1)
            {
                AudioManager.Instance?.PlaySFX("SFX_Archmage_WaveImminent");
                SetPose(CastPose.Imminent);
                EffectManager.Instance?.PlayBossImminent(transform.position);
            }
            return;
        }

        UnleashWave(player);
    }

    // ── 충전 사이클 시작 ─────────────────────────────────────────────────
    private void StartChargeCycle(PlayerUnit player)
    {
        isCharging         = true;
        chargeTurnsLeft    = chargeTurnsMax;
        staggerDamageAccum = 0;

        SpawnMoths();
        ComputeAndShowDangerZone();
        AudioManager.Instance?.PlaySFX("SFX_Archmage_WaveStart");
        SetPose(CastPose.Charge);
        EffectManager.Instance?.PlayBossCharge(transform.position);
    }

    // ── 파동 발동 ────────────────────────────────────────────────────────
    private void UnleashWave(PlayerUnit player)
    {
        isCharging = false;
        GameUI.Instance?.HideBossCountdown();
        bool playerExposed = waveDangerTiles.Contains(player.GridPos);
        List<Vector3> exposedVisuals = new List<Vector3>();
        List<Vector3> shelteredVisuals = new List<Vector3>();
        CollectWaveVisualTiles(exposedVisuals, shelteredVisuals);
        ClearDangerZone();

        GameUI.Instance?.ShowNotify($"💥 {CombatHitSource.GetEnemyName(this)} 인형화 파동 발동!", 1.5f);
        AudioManager.Instance?.PlaySFX("SFX_Archmage_WaveUnleash");
        AccentAttackOutline(true);
        SetPose(CastPose.Release);
        EffectManager.Instance?.PlayBossBoardWave(
            transform.position, exposedVisuals, shelteredVisuals);

        if (playerExposed && player.IsAlive)
        {
            // 파동 인형화는 체력과 무관한 즉시 패배지만, HP/보드 상태는 일반 사망과 동기화한다.
            player.TakeImpact(player.currentHp, new CombatHitSource(this), instantDefeat: true);
        }
    }

    private void CollectWaveVisualTiles(List<Vector3> exposed, List<Vector3> sheltered)
    {
        if (BoardManager.Instance == null) return;
        int width = BoardManager.Instance.Width;
        int height = BoardManager.Instance.Height;
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                var pos = new Vector2Int(x, y);
                Tile tile = BoardManager.Instance.GetTile(pos);
                if (tile == null || tile.IsWall || pos == GridPos) continue;
                Vector3 world = BoardManager.Instance.GridToWorld(pos);
                if (waveDangerTiles.Contains(pos)) exposed.Add(world);
                else sheltered.Add(world);
            }
        }
    }

    // ── 피해 처리 — 보스 체력과 무력화 수치에 동시 반영 ───────────────────
    public override void TakeDamage(int amount, bool isCritical = false,
        ElementalPlayerUnit.Element? element = null, bool fromFloor = false)
    {
        base.TakeDamage(amount, isCritical, element, fromFloor);
        if (!IsAlive) return;
        if (!isCharging || isStaggered) return;

        staggerDamageAccum += amount;
        GameUI.Instance?.ShowBossCountdown(
            chargeTurnsLeft, chargeTurnsMax, staggerDamageAccum, staggerThreshold);
        if (staggerDamageAccum < staggerThreshold) return;

        isCharging         = false;
        isStaggered = true;
        SetPose(CastPose.Stagger);
        GetComponent<StatusEffectHandler>()?.SetStaggerMarker(true);
        staggerDamageAccum = 0;
        ClearDangerZone();
        GameUI.Instance?.HideBossCountdown();
        AudioManager.Instance?.PlaySFX("SFX_Archmage_WaveCancel");
        EffectManager.Instance?.PlayBossCancel(transform.position);
        GameUI.Instance?.ShowNotify($"⚡ {CombatHitSource.GetEnemyName(this)} 주문 취소! 무력화!", 1.5f);
    }

    // ── 별나방 소환 ──────────────────────────────────────────────────────
    private void SpawnMoths()
    {
        if (EnemyManager.Instance == null || EnemySpawnManager.Instance == null) return;

        int currentMoths = 0;
        foreach (var e in EnemyManager.Instance.GetActiveEnemies())
            if (e is StarMothUnit && e.IsAlive) currentMoths++;

        int toSpawn = Mathf.Min(mothSpawnPerCycle, Mathf.Max(0, maxMothsOnField - currentMoths));
        for (int i = 0; i < toSpawn; i++)
        {
            Vector2Int? pos = FindEmptySpawnTile();
            if (pos == null) continue;
            var moth = EnemySpawnManager.Instance.SpawnEnemy(MothIndex, pos.Value);
            if (moth is StarMothUnit)
                EffectManager.Instance?.PlayMothSummon(BoardManager.Instance.GridToWorld(pos.Value));
        }
    }

    private Vector2Int? FindEmptySpawnTile()
    {
        int w = BoardManager.Instance.Width;
        int h = BoardManager.Instance.Height;

        for (int attempt = 0; attempt < 24; attempt++)
        {
            var pos = new Vector2Int(Random.Range(0, w), Random.Range(0, h));
            if (pos == GridPos) continue;
            Tile tile = BoardManager.Instance.GetTile(pos);
            if (tile != null && !tile.IsWall && !tile.IsOccupied) return pos;
        }
        return null;
    }

    // ── 위험 지역(파동 도달 범위) 계산 — 기둥에 가로막힌 칸은 제외 ─────────
    private void ComputeAndShowDangerZone()
    {
        ClearDangerZone();

        int w = BoardManager.Instance.Width;
        int h = BoardManager.Instance.Height;

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                var pos = new Vector2Int(x, y);
                if (pos == GridPos) continue;

                Tile tile = BoardManager.Instance.GetTile(pos);
                if (tile == null || tile.IsWall) continue; // 기둥 자체는 위험 지역 아님
                if (!HasLineOfSight(GridPos, pos))
                {
                    tile.SetWaveShelter(true);
                    waveShelterTiles.Add(pos);
                    continue; // 기둥 뒤 — 안전 지역
                }

                waveDangerTiles.Add(pos);
            }
        }
    }

    private void ClearDangerZone()
    {
        foreach (var pos in waveDangerTiles)
        {
            Tile tile = BoardManager.Instance.GetTile(pos);
            tile?.SetDanger(this, false, specialPattern: true);
            tile?.SetWaveExposure(0);
        }
        foreach (var pos in waveShelterTiles)
            BoardManager.Instance.GetTile(pos)?.SetWaveShelter(false);
        waveDangerTiles.Clear();
        waveShelterTiles.Clear();
        HideAttackIntent();
    }

    /// <summary>격자 위 직선 근사 시야 판정 — 중간 지점에 벽(기둥)이 있으면 시야 차단.</summary>
    private static bool HasLineOfSight(Vector2Int from, Vector2Int to)
    {
        int dx = to.x - from.x;
        int dy = to.y - from.y;
        int steps = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
        if (steps == 0) return true;

        for (int i = 1; i < steps; i++)
        {
            float t  = (float)i / steps;
            int   cx = Mathf.RoundToInt(from.x + dx * t);
            int   cy = Mathf.RoundToInt(from.y + dy * t);
            Tile  tile = BoardManager.Instance.GetTile(new Vector2Int(cx, cy));
            if (tile != null && tile.IsWall) return false;
        }
        return true;
    }

    // 위험 지역은 base.RefreshWarning()의 warningTiles와 별개 목록이므로 재적용해준다.
    public override void RefreshWarning()
    {
        if (!isCharging) return;
        foreach (var pos in waveDangerTiles)
        {
            Tile tile = BoardManager.Instance.GetTile(pos);
            tile?.SetWaveExposure(chargeTurnsLeft);
            tile?.SetDanger(this, chargeTurnsLeft == 1, specialPattern: true);
        }
        foreach (var pos in waveShelterTiles)
            BoardManager.Instance.GetTile(pos)?.SetWaveShelter(true);
        if (chargeTurnsLeft == 1) ShowAttackIntent(true, true);
    }

    protected override void OnDeath()
    {
        if (aura != null) aura.enabled = false;
        ClearDangerZone();
        GameUI.Instance?.HideBossCountdown();
        base.OnDeath();
    }
}
