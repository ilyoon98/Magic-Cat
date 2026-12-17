using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 다음 적 턴에 공격이 실행되는 유닛 위에 표시되는 지속형 경고 마커.
/// 프리팹이나 외부 폰트가 없어도 런타임에서 항상 생성된다.
/// </summary>
public sealed class CombatIntentIndicator : MonoBehaviour
{
    private SpriteRenderer ringRenderer;
    private TextMesh label;
    private Color warningColor;
    private Vector3 basePosition;
    private float phase;

    public static CombatIntentIndicator Create(Transform parent, bool boss, int damage, bool instantKill)
    {
        var root = new GameObject("AttackIntentIndicator");
        root.transform.SetParent(parent, false);
        // Keep the instant-kill warning clear of the raised staff on the left.
        root.transform.localPosition = instantKill
            ? new Vector3(0.39f, 0.33f, 0f)
            : new Vector3(-0.31f, 0.23f, 0f);

        var ringObject = new GameObject("WarningRing");
        ringObject.transform.SetParent(root.transform, false);
        ringObject.transform.localScale = Vector3.one * (instantKill ? 0.55f : boss ? 0.48f : 0.40f);
        var ring = ringObject.AddComponent<SpriteRenderer>();
        ring.sprite = UnitSpriteCache.CircleSprite;
        ring.color = boss
            ? new Color(1f, 0.52f, 0.08f, 0.90f)
            : new Color(1f, 0.14f, 0.12f, 0.88f);
        ring.sortingOrder = 14;

        var centerObject = new GameObject("WarningCenter");
        centerObject.transform.SetParent(root.transform, false);
        centerObject.transform.localScale = Vector3.one * (instantKill ? 0.46f : boss ? 0.39f : 0.33f);
        var center = centerObject.AddComponent<SpriteRenderer>();
        center.sprite = UnitSpriteCache.CircleSprite;
        center.color = new Color(0.055f, 0.025f, 0.04f, 0.96f);
        center.sortingOrder = 15;

        var textObject = new GameObject("WarningLabel");
        textObject.transform.SetParent(root.transform, false);
        textObject.transform.localPosition = new Vector3(0f, -0.01f, 0f);
        var text = textObject.AddComponent<TextMesh>();
        text.text = instantKill ? "즉사" : $"−{damage}";
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.font = UITheme.BodyFont;
        text.fontSize = instantKill ? 48 : boss ? 54 : 52;
        text.characterSize = instantKill ? 0.030f : 0.032f;
        text.fontStyle = FontStyle.Bold;
        text.color = boss ? new Color(1f, 0.92f, 0.42f) : Color.white;
        var textRenderer = text.GetComponent<MeshRenderer>();
        if (text.font != null) textRenderer.sharedMaterial = text.font.material;
        textRenderer.sortingOrder = 16;

        var indicator = root.AddComponent<CombatIntentIndicator>();
        indicator.ringRenderer = ring;
        indicator.label = text;
        indicator.warningColor = ring.color;
        indicator.basePosition = root.transform.localPosition;
        indicator.phase = Random.Range(0f, Mathf.PI * 2f);
        return indicator;
    }

    private void Update()
    {
        float time = Time.unscaledTime * 5.2f + phase;
        float pulse = (Mathf.Sin(time) + 1f) * 0.5f;
        transform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.10f, pulse);
        transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(time * 0.55f) * 0.035f);

        if (ringRenderer != null)
            ringRenderer.color = new Color(
                warningColor.r, warningColor.g, warningColor.b, Mathf.Lerp(0.50f, 0.96f, pulse));
        if (label != null)
        {
            Color color = label.color;
            color.a = Mathf.Lerp(0.78f, 1f, pulse);
            label.color = color;
        }
    }
}

/// <summary>
/// 적 유닛 AI
///
/// [AI 턴 행동 우선순위] — 턴마다 1가지만 수행
///   1. 공격 준비 완료(willAttackNextTurn=true) → 공격 실행 후 턴 종료
///   2. 플레이어가 사거리 안 → 공격 준비 (이동 없음) 후 턴 종료
///   3. 플레이어가 사거리 밖 → 1칸 이동 후 턴 종료
///
/// [보스 추가 패턴]
///   3턴 주기로 충전 → 다음 턴 2배 데미지 강화 공격
///
/// 서브클래스(GoblinUnit, CentaurusUnit 등)가 protected 멤버를 재사용할 수 있도록
/// 주요 필드/메서드를 protected 또는 virtual로 선언.
/// </summary>
public class EnemyUnit : Unit
{
    /// <summary>
    /// Enemy.csv의 INDEX. 런타임 HUD가 프리팹 이름이나 컴포넌트 타입을 추측하지 않고
    /// 정확한 초상화·갤러리 키를 찾을 수 있도록 스폰 시점에 주입한다.
    /// </summary>
    public int EnemyIndex { get; private set; }
    private EnemyArchetype archetype = EnemyArchetype.Find(0);
    private IEnemyPresentationEffects presentationEffects;
    private EnemyOutline outline;
    private EnemyHitMotion hitMotion;
    private Sprite[] attackFrames;
    private Sprite[] reactionFrames;
    private Sprite[] defeatFrames;
    private Sprite[] idleFrames, readyFrames;
    private SpriteRenderer poseRenderer;
    private float intentStartedAt, idlePhase;
    protected virtual bool CanShowAmbientPose => true;

    private protected override UnitMotionProfile MotionProfile => archetype.Motion;
    private protected override bool HasPendingAttackImpact => EnemyAttackQueue.HasPendingFor(this);
    private protected override Sprite[] AttackPoseFrames => attackFrames;
    private protected override Sprite[] EnemyReactionFrames => reactionFrames;
    private protected override Sprite[] EnemyDefeatFrames => defeatFrames;
    private protected override bool BoardArtworkFacesLeft => archetype.ArtworkFacesLeft;
    internal string ImpactFramesPath => archetype.Sprites.Impact;

    [HideInInspector] public int moveSpeed  = 1;
    [HideInInspector] public EnemyDataTable.AttackType attackType = EnemyDataTable.AttackType.Strike;

    protected bool willAttackNextTurn = false;

    // ── 보스 전용 ────────────────────────────────────────────────────────
    private int  bossTurnCount = 0;
    private bool bossCharging  = false;

    internal void Initialize(EnemyDataTable.EnemyData data, EnemyArchetype definition, IEnemyPresentationEffects effects)
    {
        EnemyIndex = data.Index;
        maxHp = currentHp = data.HP;
        attackDamage = data.Damage;
        attackRange = data.AttackRange;
        moveSpeed = data.MoveSpeed;
        attackType = data.AttackType;
        archetype = definition;
        if (BoardArtworkFacesLeft && TryGetComponent<SpriteRenderer>(out var renderer))
            renderer.flipX = ShouldFlipBoardSprite(_facingDir < 0);
        // Extra pixels around posed wings and the spellbook are transparent padding.
        int ppu = definition.PoseSet != null ? 64 : 0;
        if (definition.PoseSet != null)
        {
            poseRenderer = GetComponent<SpriteRenderer>();
            idleFrames = UnitSpriteCache.LoadBoardFrames(definition.PoseSet + "Idle", 12, ppu);
            readyFrames = UnitSpriteCache.LoadBoardFrames(definition.PoseSet + "Ready", 12, ppu);
        }
        attackFrames = UnitSpriteCache.LoadBoardFrames(definition.Sprites.Attack, 3, ppu);
        reactionFrames = UnitSpriteCache.LoadBoardFrames(definition.Sprites.Reaction,
            definition.Defeat.Path == null ? 2 : 1, ppu);
        defeatFrames = UnitSpriteCache.LoadBoardFrames(definition.Defeat.Path, definition.Defeat.Frames,
            pixelsPerUnit: 64);
        presentationEffects = effects;
        outline = GetComponent<EnemyOutline>() ?? gameObject.AddComponent<EnemyOutline>();
        outline.Initialize(data.IsBoss, definition.Accent);
        hitMotion = GetComponent<EnemyHitMotion>() ?? gameObject.AddComponent<EnemyHitMotion>();
    }

    // Leave the three attack keys to the damage queue. EnemyHitMotion draws its own overlay.
    private void Update()
    {
        if (poseRenderer == null || !IsAlive || IsPlayingAttackPose || !CanShowAmbientPose) return;
        if (HasAttackIntent && readyFrames != null)
        {
            int index = Mathf.Clamp((int)((Time.time - intentStartedAt) * 20f), 0, readyFrames.Length - 1);
            poseRenderer.sprite = readyFrames[index];
        }
        else if (idleFrames is { Length: > 0 })
        {
            idlePhase = (idlePhase + Time.deltaTime * (IsInBoardMotion ? 18f : 10f)) % idleFrames.Length;
            // 전장 전환 중에도 재생 위치가 유효한 프레임을 벗어나면 첫 장부터 재개한다.
            if (!(idlePhase >= 0f && idlePhase < idleFrames.Length)) idlePhase = 0f;
            poseRenderer.sprite = idleFrames[(int)idlePhase];
        }
    }

    protected override void OnSpawnPresented(Vector3 position) =>
        presentationEffects?.PlayEnemySpawnVisual(archetype.Visual, position);

    protected override void OnMovePresented(Vector3 from, Vector3 to) =>
        presentationEffects?.PlayEnemyMoveVisual(archetype.Visual, from, to);

    protected override void OnAttackPresented(Vector3 target, bool heavy)
    {
        AccentAttackOutline(heavy);
        if (!IsSpriteAttackWindingUp)
            presentationEffects?.PlayEnemyAttackVisual(archetype.Visual, transform.position, target);
    }

    internal void PresentQueuedAttackImpact(Vector3 target)
    {
        if (ShowAttackImpactFrame())
            presentationEffects?.PlayEnemyAttackVisual(archetype.Visual, transform.position, target);
    }

    protected void AccentAttackOutline(bool heavy) =>
        outline?.Accent(MotionProfile.GetAttack(heavy).Duration);

    protected override void ResolveBasicAttack(Unit target, bool heavy) =>
        QueueAttackDamage(target, attackDamage, heavy ? 0.14f : 0.10f);

    protected void QueueAttackDamage(Unit target, int amount, float delay, Vector3? impactOrigin = null) =>
        EnemyAttackQueue.Schedule(this, target, amount, delay, impactOrigin);

    protected override void OnDisable()
    {
        EnemyAttackQueue.Cancel(this);
        base.OnDisable();
    }

    // ── 공격 예고 하이라이트 ──────────────────────────────────────────────
    protected readonly List<Vector2Int> warningTiles = new List<Vector2Int>();

    internal bool IsPreparingStrike => !IsBoss && willAttackNextTurn;

    internal bool IsPreparingStrikeAt(Vector2Int cell) =>
        IsPreparingStrike && warningTiles.Contains(cell);

    internal void CancelPreparedStrike()
    {
        willAttackNextTurn = false;
        ClearWarning();
    }

    // ── 스프라이트 방향 ──────────────────────────────────────────────────
    private int  _facingDir     = 1;    // 1 = 오른쪽, -1 = 왼쪽
    private bool _initialPlaced = false;
    private CombatIntentIndicator attackIntentIndicator;
    private static float nextIntentSoundTime;

    public bool HasAttackIntent => attackIntentIndicator != null;

    /// <summary>타일 정보창에서 사용하는 현재 행동 요약.</summary>
    protected virtual string AttackIntentName => "공격";

    public virtual string GetIntentSummary()
    {
        if (!HasAttackIntent) return "다음 행동  ·  이동 또는 공격 준비";
        if (bossCharging) return $"강화 공격 예고  ·  피해 {attackDamage * 2}";
        return $"{AttackIntentName} 예고  ·  피해 {attackDamage}";
    }

    protected override void Awake() { base.Awake(); }

    protected override void OnHpChanged()
    {
        GetComponent<EnemyHPDisplay>()?.UpdateDisplay();
        if (IsBoss) GameUI.Instance?.RefreshBossHealth(this);
    }

    private protected override void OnDamagePresented(EnemyImpact impact)
    {
        // 처치 시에는 사망 애니메이션이 갱신하는 프레임에 반동만 더한다.
        hitMotion?.Play(impact, IsAlive ? EnemyReactionFrames?[0] : null);
    }

    public virtual void ExecuteTurn(PlayerUnit player)
    {
        if (!IsAlive || player == null) return;
        if (IsBoss) ExecuteBossTurn(player);
        else        ExecuteNormalTurn(player);
    }

    // ── 일반 적 AI ────────────────────────────────────────────────────────
    protected void ExecuteNormalTurn(PlayerUnit player)
    {
        // ① 공격 준비 완료 → 공격 실행
        if (willAttackNextTurn)
        {
            ClearWarning();
            willAttackNextTurn = false;

            if (IsInAttackRange(player))
            {
                PerformAttack(player);
            }
            return;
        }

        // ② 플레이어가 사거리 안 → 공격 준비 (이동 없음)
        if (IsInAttackRange(player))
        {
            // 준비 턴에 먼저 돌아봐야 접촉 프레임에서 좌우가 갑자기 바뀌지 않는다.
            if (AttackPoseFrames != null) UpdateFacing(GridPos, player.GridPos);
            willAttackNextTurn = true;
            return;
        }

        AdvanceOneTileToward(player.GridPos);
    }

    /// <summary>
    /// AttackType에 따른 공격 실행.
    ///   Strike  : 기존 Attack(player) — 직선 단일 대상
    ///   Diamond : 맨해튼 범위 내 모든 대상에게 데미지 (현재 플레이어 1명이므로 동일)
    /// </summary>
    protected virtual void PerformAttack(PlayerUnit player)
    {
        if (attackType == EnemyDataTable.AttackType.Diamond)
        {
            // Diamond: 범위 내 대상 전체 피해 (구조 준비 — 현재 플레이어 1명)
            if (IsInDiamondRange(player))
            {
                bool heavy = attackDamage >= 2 || IsBoss;
                PresentAttack(player.transform.position, heavy);
                QueueAttackDamage(player, attackDamage, heavy ? 0.14f : 0.10f);
            }
        }
        else
        {
            // Strike: 기존 로직 유지
            Attack(player);
        }
    }

    /// <summary>맨해튼 거리 기반 Diamond 범위 체크</summary>
    protected bool IsInDiamondRange(Unit target)
    {
        int dx = Mathf.Abs(target.GridPos.x - GridPos.x);
        int dy = Mathf.Abs(target.GridPos.y - GridPos.y);
        return dx + dy <= attackRange;
    }

    // ── 보스 AI ───────────────────────────────────────────────────────────
    private void ExecuteBossTurn(PlayerUnit player)
    {
        bossTurnCount++;

        // ① 충전 완료 → 강화 공격 (2배 데미지)
        if (bossCharging)
        {
            bossCharging = false;
            ClearWarning();

            Vector3 targetPos = BoardManager.Instance.GridToWorld(player.GridPos);
            if (IsInAttackRange(player))
            {
                PresentAttack(targetPos, true);
                QueueAttackDamage(player, attackDamage * 2, 0.16f);
            }
            return;
        }

        // ② 3턴마다 충전 시작 + 1칸 이동
        if (bossTurnCount % 3 == 0)
        {
            bossCharging       = true;
            willAttackNextTurn = false;
            ClearWarning();
            GameUI.Instance?.ShowNotify($"⚡ {CombatHitSource.GetEnemyName(this)} 충전 중...", 1.5f);

            AdvanceOneTileToward(player.GridPos);
            return;
        }

        ExecuteNormalTurn(player);
    }

    protected void AdvanceOneTileToward(Vector2Int target)
    {
        Vector2Int? next = BFSNextStep(GridPos, target);
        if (!next.HasValue) return;
        var tile = BoardManager.Instance.GetTile(next.Value);
        if (tile != null && !tile.IsOccupied && !tile.IsWall) PlaceOnBoard(next.Value);
    }

    // ── 공격 예고 하이라이트 ──────────────────────────────────────────────
    public virtual void RefreshWarning()
    {
        if (!willAttackNextTurn && !bossCharging)
        {
            ClearWarning();
            return;
        }

        // 플레이어가 사선 뒤쪽으로 물러날 수 있으므로 그 칸까지 함께 예고한다.
        List<Vector2Int> forecast = GetAttackableTiles(includeTilesBeyondPlayer: true);
        foreach (var pos in warningTiles)
            if (!forecast.Contains(pos))
                BoardManager.Instance.GetTile(pos)?.SetDanger(this, false);
        foreach (var pos in forecast)
        {
            BoardManager.Instance.GetTile(pos)?.SetDanger(this, true);
        }
        warningTiles.Clear();
        warningTiles.AddRange(forecast);
        ShowAttackIntent(IsBoss || bossCharging, false,
            bossCharging ? attackDamage * 2 : attackDamage);
    }

    public virtual void ClearWarning()
    {
        // 이 적의 예고만 걷어낸다. 겹친 다른 예고와 이동 범위는 유지된다.
        // (예전처럼 SetHighlight(None)을 쓰면 이동 범위 표시까지 같이 지워졌다)
        foreach (var pos in warningTiles)
            BoardManager.Instance.GetTile(pos)?.SetDanger(this, false);
        warningTiles.Clear();
        HideAttackIntent();
    }

    protected void ShowAttackIntent(bool boss = false, bool instantKill = false, int damageOverride = -1)
    {
        if (attackIntentIndicator != null) return;
        intentStartedAt = Time.time;
        int projectedDamage = damageOverride > 0 ? damageOverride : attackDamage;
        attackIntentIndicator = CombatIntentIndicator.Create(
            transform, boss || IsBoss, projectedDamage, instantKill);

        if (Time.unscaledTime >= nextIntentSoundTime)
        {
            nextIntentSoundTime = Time.unscaledTime + 0.12f;
            AudioManager.Instance?.PlaySFX(boss || IsBoss
                ? "SFX_BossWarning"
                : "SFX_Enemy_Warning");
        }
    }

    protected void HideAttackIntent()
    {
        if (attackIntentIndicator == null) return;
        Destroy(attackIntentIndicator.gameObject);
        attackIntentIndicator = null;
    }

    // ── 스프라이트 방향 ──────────────────────────────────────────────────
    /// <summary>
    /// 이동 방향에 따라 스프라이트를 좌우 반전한다.
    /// 상하 이동 시에는 마지막 수평 방향을 유지한다.
    /// </summary>
    protected void UpdateFacing(Vector2Int from, Vector2Int to)
    {
        int dx = to.x - from.x;
        if (dx == 0) return;                    // 상하 이동 → 마지막 방향 유지
        _facingDir = dx > 0 ? 1 : -1;
        var sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.flipX = ShouldFlipBoardSprite(_facingDir < 0);
    }

    /// <summary>PlaceOnBoard 오버라이드 — 이동 후 방향 갱신</summary>
    public override void PlaceOnBoard(Vector2Int pos)
    {
        Vector2Int oldPos = GridPos;
        base.PlaceOnBoard(pos);
        if (_initialPlaced) UpdateFacing(oldPos, pos);
        else                _initialPlaced = true;
    }

    internal void PlaceSpawnedFrom(Vector2Int pos, Vector2Int origin)
    {
        UpdateFacing(origin, pos);
        base.PlaceOnBoard(pos, BoardManager.Instance.GridToWorld(origin));
        _initialPlaced = true;
    }

    // ── BFS 경로탐색 ──────────────────────────────────────────────────────
    protected Vector2Int? BFSNextStep(Vector2Int from, Vector2Int to)
    {
        if (from == to) return null;

        var queue   = new Queue<Vector2Int>();
        var visited = new Dictionary<Vector2Int, Vector2Int>();
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        queue.Enqueue(from);
        visited[from] = from;

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var dir in dirs)
            {
                var next = cur + dir;
                if (visited.ContainsKey(next)) continue;
                if (!BoardManager.Instance.IsInBounds(next)) continue;

                var tile = BoardManager.Instance.GetTile(next);
                if (tile.IsWall) continue;
                if (tile.IsOccupied && next != to) continue;

                visited[next] = cur;

                if (next == to)
                {
                    var step = next;
                    while (visited[step] != from) step = visited[step];
                    return step;
                }

                queue.Enqueue(next);
            }
        }
        return null;
    }

    /// <summary>
    /// 여러 타일을 순서대로 부드럽게 이동하는 코루틴 (서브클래스 공용).
    /// 각 타일 이동 후 바닥 오브젝트를 발동함.
    /// </summary>
    protected IEnumerator MoveAlongPath(List<Vector2Int> path)
    {
        const float stepDuration = 0.12f;
        Vector2Int prevPos = GridPos;
        int motion = BeginBoardMotion();
        foreach (var pos in path)
        {
            if (!OwnsBoardMotion(motion)) yield break;

            UpdateFacing(prevPos, pos);

            Vector3 startPos  = transform.position;
            Vector3 targetPos = BoardManager.Instance.GridToWorld(pos);

            SetBoardPosition(pos);

            float elapsed = 0f;
            while (elapsed < stepDuration)
            {
                if (!OwnsBoardMotion(motion)) yield break;
                float t = Mathf.Clamp01(elapsed / stepDuration);
                float eased = t * t * (3f - 2f * t);
                Vector3 arc = Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.06f);
                transform.position = Vector3.Lerp(startPos, targetPos, eased) + arc;
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!OwnsBoardMotion(motion)) yield break;
            transform.position = targetPos;
            prevPos = pos;

            // 바닥 오브젝트 발동
            ActivateLandingTile(pos);
        }
        CompleteBoardMotion(motion);
    }

    // ── 체인킬 훅 — 흑마법 체인 순서 제어용 ────────────────────────────
    /// <summary>흑마법 평타가 TakeDamage를 호출하기 직전에 실행 (분열 억제 등 준비)</summary>
    public virtual void PrepareForChainKill() { }
    /// <summary>ChainKillSplash 완료 후 실행 (분열 등 사후 처리)</summary>
    public virtual void OnAfterChainKill() { }
    /// <summary>TakeDamage 후 생존 시 실행 — PrepareForChainKill 상태 롤백</summary>
    public virtual void CancelChainKillPrep() { }

    protected override void OnDeath()
    {
        if (EnemyReactionFrames != null || EnemyDefeatFrames != null)
        {
            EnemyAttackQueue.Cancel(this);
        }
        ClearWarning();
        base.OnDeath();
        EnemyManager.Instance?.OnEnemyDefeated(this);
    }
}
