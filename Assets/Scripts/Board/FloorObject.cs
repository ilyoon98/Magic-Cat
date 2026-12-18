using UnityEngine;

/// <summary>
/// 타일 위에 배치되는 바닥 오브젝트
///
/// [Heart]   — 플레이어가 밟으면 HP +1 회복 후 사라짐
/// [Trap]    — 밟으면 1 데미지, 발동 후 쿨다운
/// [Element] — 원소포설 스킬로 생성. 원소별 효과:
///   불  → 화상 (DoT 1데미지 × 1턴), 밟는 순간 1회 발동 후 사라짐
///         전도 상태면 2데미지 × 1턴
///   땅  → 벽 생성 (영구 벽 타일, 이동 불가). 밟혀도 사라지지 않음
///   나무 → 전도 (다음 원소 효과 2배 1회), 밟는 순간 1회 발동 후 사라짐
///   물  → 밀쳐내기 (플레이어 반대 방향으로 벽/맵 끝까지), 1회 발동 후 사라짐
///         충돌 시 데미지 2. 전도 상태면 충돌 데미지 2배(4).
///         충돌 대상이 땅 원소 벽이면 추가로 2배. 부드럽게 슬라이드 이동.
/// </summary>
public class FloorObject : MonoBehaviour
{
    public enum ObjectType  { Heart, Trap, Element, HolyGround }
    public enum ElementType { Fire, Earth, Wood, Water }

    public ObjectType  Type    { get; private set; }
    public ElementType Element { get; private set; }
    public Vector2Int  GridPos { get; private set; }
    internal bool IsFireFloor => Type == ObjectType.Element && Element == ElementType.Fire;
    internal bool FireFocused { get; set; }
    // Two matched two-second loops, idle then focused. Keep the phase on hover.
    private const int FireLoopFrames = 30;
    private Sprite[] fireFrames;
    private Tile fireTile;

    internal static int FireDamage(bool conductive) => conductive ? 2 : 1;

    // Trap 쿨다운
    private int  cooldownTurns = 0;
    public  bool IsActive => cooldownTurns == 0;
    private const int TrapCooldownTurns = 2;
    private const int TrapTriggerFrame = 1;
    // Cycle layout: idle, variable-length trigger, cooldown, three rearm frames.
    // The foreground has one extra frame for the last turn of cooldown.
    private const int TrapFrameCount = 10;
    private const int SealFrameCount = 19;
    private const int TrapRearmFrames = 3;
    private const int TrapCellPixels = 72;
    private const float TrapFramesPerSecond = 20f;
    private enum TrapMotion { None, Trigger, Rearm }
    private TrapMotion trapMotion;
    private Sprite[] trapFrames;
    private Sprite[] trapOverlayFrames;
    private SpriteRenderer trapOverlay;
    private float trapMotionStarted;
    internal bool IsPlayingTrapTrigger => trapFrames != null && trapMotion == TrapMotion.Trigger;
    internal bool HasTrapAttackEffect => trapOverlay != null && IsPlayingTrapTrigger;

    public string InfoTitle => Type switch
    {
        ObjectType.Heart => "체력 회복",
        ObjectType.Trap => IsActive ? "함정" : "쉬는 중인 함정",
        ObjectType.HolyGround => "신성 지역",
        ObjectType.Element => $"{GetElementName()} 원소 바닥",
        _ => "바닥 오브젝트"
    };

    public string InfoDescription
    {
        get
        {
            if (Type == ObjectType.Heart) return "플레이어가 밟으면 체력 +1";
            if (Type == ObjectType.Trap)
                return IsActive ? "밟으면 피해 1 · 발동 후 잠시 비활성" : $"{cooldownTurns}턴 뒤 다시 활성";
            if (Type == ObjectType.HolyGround) return "플레이어 회복 +1 · 적에게 피해 1";
            if (Type != ObjectType.Element) return "";
            return Element switch
            {
                ElementType.Fire => "화상 부여 · 전도 시 효과 2배",
                ElementType.Earth => "이동과 공격 경로를 막는 영구 벽",
                ElementType.Wood => "다음 원소 효과를 2배로 만드는 전도",
                ElementType.Water => "적을 벽까지 밀치고 충돌 피해",
                _ => ""
            };
        }
    }

    // 땅 원소 벽 지속 턴 (-1 = 영구)
    private int earthWallTurnsLeft = -1;

    private SpriteRenderer sr;
    private Vector3 visualBaseScale = Vector3.one;
    private float visualPhase;

    // 절차적 폴백 스프라이트는 모든 바닥 오브젝트가 공유한다.
    // UpdateVisual 호출마다 Texture2D/Sprite를 다시 만들면 장기 플레이에서
    // 네이티브 메모리와 GC 부담이 불필요하게 늘어난다.
    private static Sprite diamondSprite;
    private static Sprite squareSprite;
    private static Sprite recoverySprite;
    private static Sprite trapSprite;

    private void Awake()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 3;
        visualPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    private bool coveredByWall;
    private Vector3 uncoveredPosition;

    // A sliding wall blocks the tile without consuming its trap, heart or seal.
    internal void SetCoveredByWall(bool covered)
    {
        if (Type == ObjectType.Element || coveredByWall == covered) return;
        if (covered) uncoveredPosition = transform.position;
        coveredByWall = covered;
        transform.position = covered ? uncoveredPosition + new Vector3(-.25f, .25f, 0) : uncoveredPosition;
        sr.sortingOrder = covered ? 4 : 3;
        transform.localScale = FloorScale;
    }

    private Vector3 FloorScale => coveredByWall ? visualBaseScale * .45f : visualBaseScale;

    private void LateUpdate()
    {
        if (sr == null || sr.sprite == null) return;

        if (fireFrames != null)
        {
            int frame = Mathf.FloorToInt(Time.time * 15f) % FireLoopFrames;
            Sprite next = fireFrames[frame + (FireFocused ? FireLoopFrames : 0)];
            if (sr.sprite != next) sr.sprite = next;
            // Leave the outer lane visible for enemy warnings and targeting paths.
            bool shared = fireTile != null && (fireTile.IsDanger ||
                (fireTile.CurrentHighlight != Tile.HighlightType.None && fireTile.CurrentHighlight != Tile.HighlightType.Move));
            transform.localScale = Vector3.one * (shared ? .68f : .975f);
            return;
        }

        if (Type == ObjectType.Trap && trapFrames != null)
        {
            transform.localScale = FloorScale;
            if (trapMotion != TrapMotion.None) UpdateTrapFrame();
            if (trapFrames.Length == SealFrameCount && !IsActive && trapMotion == TrapMotion.None)
                PositionSealTimer();
            return;
        }

        float speed = Type == ObjectType.Heart ? 3.2f : 2.1f;
        float amount = Type == ObjectType.Heart ? 0.055f : (Type == ObjectType.Trap && IsActive ? 0.025f : 0f);
        float pulse = 1f + Mathf.Sin(Time.time * speed + visualPhase) * amount;
        transform.localScale = FloorScale * pulse;

    }

    // ── 초기화 ────────────────────────────────────────────────────────────
    public void Init(ObjectType type, Vector2Int pos)
    {
        Type    = type;
        GridPos = pos;
        if (type == ObjectType.HolyGround) InitHolyGround(pos);
        else UpdateVisual();
    }

    /// <summary>신성 지역 초기화 — 밟은 유닛 종류에 따라 회복/데미지 후 소멸</summary>
    public void InitHolyGround(Vector2Int pos)
    {
        Type    = ObjectType.HolyGround;
        GridPos = pos;
        UpdateVisual(); // Init()에서 HolyGround 분기로 호출됨
    }

    public void InitElement(ElementType element, Vector2Int pos)
    {
        Type    = ObjectType.Element;
        Element = element;
        GridPos = pos;

        if (element == ElementType.Earth)
        {
            // 즉시 벽 타일로 변환 (영구)
            earthWallTurnsLeft = -1;
            BoardManager.Instance.GetTile(pos)?.SetWall(true);
        }

        UpdateVisual();
    }

    // ── 유닛 착지 시 호출 ─────────────────────────────────────────────────
    public bool TryActivate(Unit unit)
    {
        switch (Type)
        {
            case ObjectType.Heart:      return ActivateHeart(unit);
            case ObjectType.Trap:       return ActivateTrap(unit);
            case ObjectType.Element:    return ActivateElement(unit);
            case ObjectType.HolyGround: return ActivateHolyGround(unit);
        }
        return false;
    }

    private bool ActivateHeart(Unit unit)
    {
        if (!(unit is PlayerUnit)) return false;

        if (unit.Heal(1) <= 0)
        {
            GameUI.Instance?.ShowNotify("체력이 가득 차 있어 회복 아이템을 남겨둡니다.", 1.1f);
            return false;
        }

        EffectManager.Instance?.PlayHeartPickup(unit.transform.position);
        GameUI.Instance?.ShowNotify("회복 아이템 획득  ♥ +1", 0.9f);
        FloorObjectManager.Instance?.Remove(this);
        return true;
    }

    private bool ActivateTrap(Unit unit)
    {
        if (!IsActive) return false;
        StartCooldown();
        if (unit is PlayerUnit)
            unit.TakeImpact(1, new CombatHitSource(null, "Trap", transform.position));
        else
        {
            unit.TakeDamage(1);
            EffectManager.Instance?.PlayTrap(transform.position);
            AudioManager.Instance?.PlaySFX("SFX_Impact_Trap");
        }
        return true;
    }

    private bool ActivateHolyGround(Unit unit)
    {
        if (unit is PlayerUnit)
        {
            // 플레이어 → HP +1 회복 + 소멸
            int healed = unit.Heal(1);
            EffectManager.Instance?.PlayHolyGroundTrigger(transform.position, player: true, restored: healed > 0);
            if (healed > 0)
            {
                GameUI.Instance?.ShowNotify("✨ 신성 지역 — HP 회복!", 1.0f);
            }
            else
            {
                GameUI.Instance?.ShowNotify("✨ 신성 지역 — 체력이 이미 가득 찼습니다.", 1.0f);
            }
        }
        else if (unit is EnemyUnit)
        {
            // 적 → 데미지 1 + 소멸
            EffectManager.Instance?.PlayHolyGroundTrigger(transform.position, player: false);
            unit.TakeDamage(1);
            GameUI.Instance?.ShowNotify("✨ 신성 지역 — 적 데미지!", 1.0f);
        }
        FloorObjectManager.Instance?.Remove(this);
        return true;
    }

    private bool ActivateElement(Unit unit)
    {
        // 땅 원소(벽)는 이동 불가이므로 발동 불가
        if (Element == ElementType.Earth) return false;

        var seh = unit.GetComponent<StatusEffectHandler>();
        if (seh == null) return false;

        // 전도 소비 → 효과 2배 여부
        bool doubled = seh.ConsumeConductive();

        switch (Element)
        {
            case ElementType.Fire:
                // 화상: 1데미지 × 1턴 (전도 시 2데미지 × 1턴)
                int damage = FireDamage(doubled);
                seh.ApplyBurn(damage, 1);
                EffectManager.Instance?.PlayFloorTrigger(Element, unit, doubled);
                Debug.Log($"[원소바닥] 불 — {unit.name} 화상 {damage}×1턴" + (doubled ? " (전도!)" : ""));
                break;

            case ElementType.Wood:
                // 전도: 다음 원소 효과 2배 (전도 상태이면 갱신)
                seh.ApplyConductive();
                EffectManager.Instance?.PlayFloorTrigger(Element, unit);
                Debug.Log($"[원소바닥] 나무 — {unit.name} 전도 적용" + (doubled ? " (전도 갱신!)" : ""));
                break;

            case ElementType.Water:
                // 물: 적에게만 밀쳐내기 적용
                if (unit is EnemyUnit)
                {
                    ApplyKnockback(unit, doubled);
                    Debug.Log($"[원소바닥] 물 — {unit.name} 밀쳐내기" + (doubled ? " (전도! 충돌 데미지 2배)" : ""));
                }
                break;
        }

        FloorObjectManager.Instance?.Remove(this);
        return true;
    }

    // ── 밀쳐내기 ─────────────────────────────────────────────────────────
    private void ApplyKnockback(Unit unit, bool doubled)
    {
        var player = TurnManager.Instance?.GetPlayer();
        if (player == null) return;

        // 플레이어 반대 방향 계산
        Vector2Int pushDir;
        if (player.GridPos == unit.GridPos)
            pushDir = Vector2Int.up;
        else
            pushDir = GridUtil.SnapToCardinal(unit.GridPos - player.GridPos);

        // 충돌 데미지: 기본 2, 전도 시 2배(4)
        int collisionDmg = doubled ? 4 : 2;

        // ── 경로 계산 (벽/맵 끝까지) ───────────────────────────────────
        var    movePath   = new System.Collections.Generic.List<Vector2Int>();
        int    pendingDmg = 0;
        string wallTag    = "";
        bool hitEarthWall = false;

        Vector2Int cur = unit.GridPos;
        const int  maxSearch = 32; // 맵 최대 크기보다 충분히 큰 값

        for (int i = 0; i < maxSearch; i++)
        {
            Vector2Int next     = cur + pushDir;
            Tile       nextTile = BoardManager.Instance.GetTile(next);

            // ① 맵 외곽
            if (nextTile == null)
            {
                pendingDmg = collisionDmg;
                wallTag    = "맵 끝";
                break;
            }

            // ② 벽/점유 타일 — 땅 원소 벽이면 추가 2배
            if (nextTile.IsWall || nextTile.IsOccupied)
            {
                bool isEarthWall = nextTile.IsWall && IsEarthWallAt(next);
                hitEarthWall = isEarthWall;
                pendingDmg = isEarthWall ? collisionDmg * 2 : collisionDmg;
                wallTag    = isEarthWall ? "땅벽" : "벽";
                break;
            }

            // ③ 이동 가능 타일
            movePath.Add(next);
            cur = next;
        }

        // ── 부드러운 이동 애니메이션 후 충돌 데미지 처리 ───────────────
        int    finalDmg  = pendingDmg;
        string finalTag  = wallTag;
        bool   willHit   = pendingDmg > 0;
        string unitName  = unit is EnemyUnit foe ? CombatHitSource.GetEnemyName(foe) : unit.name;

        EffectManager.Instance?.PlayFloorTrigger(ElementType.Water, unit, doubled, pushDir, cur);
        unit.StartSmoothKnockback(movePath, () =>
        {
            if (!willHit) return;
            if (unit == null || !unit.IsAlive) return;
            if (unit is PlayerUnit)
                unit.TakeImpact(finalDmg, new CombatHitSource(null, "WallLaunch", transform.position));
            else
            {
                if (hitEarthWall)
                    EffectManager.Instance?.PlayEarthCollision(unit.transform.position, pushDir);
                unit.TakeDamage(finalDmg, element: ElementalPlayerUnit.Element.Water, fromFloor: true);
            }
            string extraTag = doubled && finalTag == "땅벽" ? " (전도+땅벽!)" :
                              doubled                        ? " (전도!)"     :
                              finalTag == "땅벽"             ? " (땅벽 2배!)" : "";
            GameUI.Instance?.ShowNotify($"💥 {unitName} {finalTag} 충돌! -{finalDmg}{extraTag}", 1.0f);
            Debug.Log($"[넉백] {unitName} {finalTag} 충돌 {finalDmg} 데미지{extraTag}");
        });

        Debug.Log($"[넉백] {unitName} 경로 {movePath.Count}칸" + (willHit ? $" → {wallTag} 충돌 예정" : " (충돌 없음)"));
    }

    private static bool IsEarthWallAt(Vector2Int pos)
    {
        var obj = FloorObjectManager.Instance?.GetAt(pos);
        return obj != null
            && obj.Type    == ObjectType.Element
            && obj.Element == ElementType.Earth;
    }

    // ── 턴 시작 호출 ──────────────────────────────────────────────────────
    public void OnTurnStart()
    {
        // Trap 쿨다운
        if (Type == ObjectType.Trap)
        {
            if (cooldownTurns > 0)
            {
                cooldownTurns--;
                if (IsActive) StartTrapMotion(TrapMotion.Rearm);
                UpdateVisual();
                if (IsActive)
                {
                    var tile = BoardManager.Instance.GetTile(GridPos);
                    if (tile != null && tile.IsOccupied && tile.OccupiedUnit != null)
                        StartCoroutine(DelayedActivate(tile.OccupiedUnit));
                }
            }
            return;
        }

        // 땅 원소 벽 지속 시간 관리 (earthWallTurnsLeft == -1 이면 영구)
        if (Type == ObjectType.Element && Element == ElementType.Earth
            && earthWallTurnsLeft > 0)
        {
            earthWallTurnsLeft--;
            if (earthWallTurnsLeft <= 0)
            {
                Debug.Log($"[땅벽] {GridPos} 벽 소멸");
                FloorObjectManager.Instance?.Remove(this);
            }
        }
    }

    private System.Collections.IEnumerator DelayedActivate(Unit unit)
    {
        yield return new WaitForSeconds(0.15f);
        if (unit != null && unit.IsAlive && unit.GridPos == GridPos && IsActive)
            TryActivate(unit);
    }

    private void StartCooldown()
    {
        cooldownTurns = TrapCooldownTurns;
        StartTrapMotion(TrapMotion.Trigger);
        UpdateVisual();
    }

    private void StartTrapMotion(TrapMotion motion)
    {
        trapMotion = motion;
        trapMotionStarted = Time.time;
    }

    private void PositionSealTimer()
    {
        if (trapOverlay == null) return;
        // Move the hourglass clear of the HP bar and player marker while the tile is occupied.
        bool covered = BoardManager.Instance?.GetTile(GridPos)?.IsOccupied == true;
        Vector3 target = covered ? new Vector3(-0.28f, 0.18f, 0f) : Vector3.zero;
        if (trapOverlay.transform.localPosition != target)
            trapOverlay.transform.localPosition = target;
    }

    private void UpdateTrapFrame()
    {
        int frameCount = trapFrames.Length;
        int rearmFrame = frameCount - TrapRearmFrames;
        int cooldownFrame = rearmFrame - 1;
        int frame = IsActive ? 0 : cooldownFrame;
        if (trapMotion != TrapMotion.None)
        {
            int start = trapMotion == TrapMotion.Trigger ? TrapTriggerFrame : rearmFrame;
            int end = trapMotion == TrapMotion.Trigger ? cooldownFrame : frameCount;
            int current = start + Mathf.FloorToInt((Time.time - trapMotionStarted) * TrapFramesPerSecond);
            if (current < end) frame = current;
            else trapMotion = TrapMotion.None;
        }
        if (sr.sprite != trapFrames[frame]) sr.sprite = trapFrames[frame];

        if (trapOverlay == null) return;
        int foregroundFrame = frame == cooldownFrame && cooldownTurns == 1 ? frameCount : frame;
        if (trapOverlay.sprite != trapOverlayFrames[foregroundFrame])
            trapOverlay.sprite = trapOverlayFrames[foregroundFrame];
        trapOverlay.enabled = frame != 0;
        if (frame != cooldownFrame) trapOverlay.transform.localPosition = Vector3.zero;
        float opacity = frame >= TrapTriggerFrame && frame < cooldownFrame && !CombatPresentationSettings.FlashEnabled
            ? CombatPresentationSettings.FlashScale : 1f;
        trapOverlay.color = new Color(1f, 1f, 1f, opacity);
    }

    private void BuildTrapOverlay(string trapPath)
    {
        if (trapOverlay != null) return;
        trapOverlayFrames = UnitSpriteCache.LoadBoardFrames(trapPath + "_Foreground", trapFrames.Length + 1,
            pixelsPerUnit: TrapCellPixels);
        if (trapOverlayFrames == null) return;

        trapOverlay = new GameObject("TrapForeground").AddComponent<SpriteRenderer>();
        trapOverlay.transform.SetParent(transform, false);
        trapOverlay.sortingLayerID = sr.sortingLayerID;
        trapOverlay.sortingOrder = sr.sortingOrder + 5;
        trapOverlay.enabled = false;
    }

    // ── 비주얼 ───────────────────────────────────────────────────────────
    private void UpdateVisual()
    {
        if (sr == null) return;

        switch (Type)
        {
            case ObjectType.Heart:
                sr.sprite = BattlePixelStyle.LoadSprite("Heart") ?? MakeRecoverySprite();
                sr.color  = BattlePixelStyle.Ready;
                SetVisualScale(0.61f);
                break;

            case ObjectType.Trap:
            {
                // 새 바닥 오브젝트 전용 이미지 우선, 예전 Units 이미지는 호환 폴백으로 유지한다.
                int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
                string trapPath = $"FloorObjects/Stage{stage}/Trap_Stage{stage}";
                if (stage == 3)
                {
                    // Keep the mark at the same board scale, including the extra margin for crystals.
                    trapPath += "_Seal";
                    trapFrames ??= UnitSpriteCache.LoadBoardFrames(trapPath + "_Cycle", SealFrameCount, TrapCellPixels);
                }
                else
                    trapFrames ??= UnitSpriteCache.LoadBoardFrames(trapPath + "_Cycle", TrapFrameCount);
                if (trapFrames != null)
                {
                    BuildTrapOverlay(trapPath);
                    sr.color = Color.white;
                    SetVisualScale(0.94f);
                    UpdateTrapFrame();
                    break;
                }

                Sprite trapSp = UnitSpriteCache.LoadSprite(trapPath)
                    ?? UnitSpriteCache.LoadSprite($"Units/Stage{stage}/Stage{stage}_Trap");
                if (trapSp != null)
                {
                    sr.sprite = trapSp;
                    SetVisualScale(0.94f);
                    sr.color  = IsActive
                        ? Color.white
                        : new Color(1f, 1f, 1f, 0.35f); // 쿨다운 중: 반투명
                }
                else
                {
                    // 이미지 없음 → 절차적 X 폴백
                    sr.sprite = MakeTrapSprite();
                    SetVisualScale(1f);
                    sr.color  = IsActive
                        ? new Color(1f, 0.3f, 0.3f, 0.9f)
                        : new Color(1f, 0.3f, 0.3f, 0.35f);
                }
                break;
            }

            case ObjectType.HolyGround:
                sr.sprite = UnitSpriteCache.LoadSprite("FloorObjects/Shared/HolyGround")
                    ?? MakeDiamondSprite();
                sr.color = sr.sprite == diamondSprite
                    ? new Color(1.00f, 0.95f, 0.40f, 0.88f)
                    : Color.white;
                SetVisualScale(sr.sprite == diamondSprite ? 1f : 0.88f);
                break;

            case ObjectType.Element:
            {
                if (IsFireFloor)
                {
                    fireFrames = UnitSpriteCache.LoadBoardFrames("FloorObjects/Shared/Element_Fire_Cycle", FireLoopFrames * 2);
                    if (fireFrames != null)
                    {
                        fireTile = BoardManager.Instance?.GetTile(GridPos);
                        sr.sprite = fireFrames[0];
                        sr.color = Color.white;
                        SetVisualScale(.975f);
                        break;
                    }
                }
                Sprite elementSprite = UnitSpriteCache.LoadSprite(
                    $"FloorObjects/Shared/Element_{Element}");
                if (elementSprite != null)
                {
                    sr.sprite = elementSprite;
                    sr.color = Color.white;
                    SetVisualScale(Element == ElementType.Earth ? 0.94f : 0.86f);
                }
                else if (Element == ElementType.Earth)
                {
                    // 전용 이미지가 없으면 기존 절차적 도형으로 안전하게 폴백한다.
                    sr.sprite = MakeSquareSprite();
                    sr.color  = new Color(0.55f, 0.40f, 0.20f, 0.90f);
                    SetVisualScale(1f);
                }
                else
                {
                    sr.sprite = MakeDiamondSprite();
                    sr.color  = GetElementColor();
                    SetVisualScale(1f);
                }
                break;
            }
        }
    }

    private void SetVisualScale(float scale)
    {
        visualBaseScale = Vector3.one * scale;
        transform.localScale = FloorScale;
    }

    private Color GetElementColor()
    {
        return Element switch
        {
            ElementType.Fire  => new Color(1f,    0.40f, 0.10f, 0.85f),
            ElementType.Earth => new Color(0.55f, 0.40f, 0.20f, 0.85f),
            ElementType.Wood  => new Color(0.20f, 0.85f, 0.20f, 0.85f),
            ElementType.Water => new Color(0.20f, 0.60f, 1.00f, 0.85f),
            _                 => Color.white
        };
    }

    // ── 스프라이트 생성 ───────────────────────────────────────────────────
    private static Sprite MakeDiamondSprite()
    {
        if (diamondSprite != null) return diamondSprite;

        int size = 32;
        var tex    = new Texture2D(size, size) { filterMode = FilterMode.Point };
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        int cx = size / 2, cy = size / 2, r = 12;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            if (Mathf.Abs(x - cx) + Mathf.Abs(y - cy) <= r)
                pixels[y * size + x] = Color.white;

        tex.SetPixels(pixels);
        tex.Apply();
        diamondSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return diamondSprite;
    }

    private string GetElementName()
    {
        return Element switch
        {
            ElementType.Fire => "불",
            ElementType.Earth => "땅",
            ElementType.Wood => "나무",
            ElementType.Water => "물",
            _ => "미지"
        };
    }

    private static Sprite MakeSquareSprite()
    {
        if (squareSprite != null) return squareSprite;

        int size = 32;
        var tex    = new Texture2D(size, size) { filterMode = FilterMode.Point };
        var pixels = new Color[size * size];
        int margin = 2;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            pixels[y * size + x] = (x >= margin && x < size - margin
                                 && y >= margin && y < size - margin)
                ? Color.white : Color.clear;
        tex.SetPixels(pixels);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return squareSprite;
    }

    private static Sprite MakeRecoverySprite()
    {
        if (recoverySprite != null) return recoverySprite;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "RecoveryCross",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[size * size];
        var edge = new Color(0.36f, 0.90f, 0.73f);
        var baseColor = new Color(0.025f, 0.24f, 0.20f);
        var cross = new Color(0.87f, 1f, 0.92f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / size * 2f - Vector2.one;
            float a = Mathf.Abs(p.x);
            float b = Mathf.Abs(p.y);
            float radius = p.magnitude;
            float crossEdge = Mathf.Min(Mathf.Max(a - 0.11f, b - 0.37f),
                Mathf.Max(a - 0.37f, b - 0.11f));
            Color color = Color.Lerp(baseColor, edge, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.53f, 0.64f, radius)));
            color = Color.Lerp(color, cross, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.015f, 0.018f, crossEdge)));
            color.a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.69f, 0.73f, radius));
            pixels[y * size + x] = color;
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        recoverySprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return recoverySprite;
    }

    private static Sprite MakeTrapSprite()
    {
        if (trapSprite != null) return trapSprite;

        int size = 32;
        var tex    = new Texture2D(size, size) { filterMode = FilterMode.Point };
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        int thick = 4;
        for (int i = 0; i < size; i++)
        for (int t = -thick / 2; t <= thick / 2; t++)
        {
            int x1 = Mathf.Clamp(i + t, 0, size - 1);
            if (i >= 0 && i < size) pixels[i * size + x1] = Color.white;
            int x2 = Mathf.Clamp(size - 1 - i + t, 0, size - 1);
            if (i >= 0 && i < size) pixels[i * size + x2] = Color.white;
        }

        tex.SetPixels(pixels); tex.Apply();
        trapSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return trapSprite;
    }
}
