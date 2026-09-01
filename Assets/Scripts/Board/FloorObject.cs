using UnityEngine;

/// <summary>
/// 타일 위에 배치되는 바닥 오브젝트
///
/// [Heart]   — 플레이어가 밟으면 HP +1 회복 후 사라짐
/// [Trap]    — 밟으면 1 데미지, 발동 후 1턴 쿨다운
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

    // Trap 쿨다운
    private int  cooldownTurns = 0;
    public  bool IsActive => cooldownTurns == 0;

    public string InfoTitle => Type switch
    {
        ObjectType.Heart => "회복 결정",
        ObjectType.Trap => IsActive ? "활성 함정" : "재정비 중인 함정",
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
    private static Sprite heartSprite;
    private static Sprite trapSprite;

    private void Awake()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 3;
        visualPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void LateUpdate()
    {
        if (sr == null || sr.sprite == null) return;

        float speed = Type == ObjectType.Heart ? 3.2f : 2.1f;
        float amount = Type == ObjectType.Heart ? 0.055f : (Type == ObjectType.Trap && IsActive ? 0.025f : 0f);
        float pulse = 1f + Mathf.Sin(Time.time * speed + visualPhase) * amount;
        transform.localScale = visualBaseScale * pulse;

        if (Type == ObjectType.Heart)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.8f + visualPhase) * 2.5f);
    }

    private void OnDestroy()
    {
        // 땅 원소 벽 제거 시 타일 IsWall 해제
        if (Type == ObjectType.Element && Element == ElementType.Earth
            && BoardManager.Instance != null)
        {
            BoardManager.Instance.GetTile(GridPos)?.SetWall(false);
        }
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

        GameUI.Instance?.ShowNotify("회복 아이템 획득  ♥ +1", 0.9f);
        FloorObjectManager.Instance?.Remove(this);
        return true;
    }

    private bool ActivateTrap(Unit unit)
    {
        if (!IsActive) return false;
        // 사망 코루틴이 즉시 시작되므로 원인을 피해 적용보다 먼저 기록해야 한다.
        if (unit is PlayerUnit)
        {
            GameManager.LastKillerName = "Trap";
            GameManager.LastKillerUnit = null;
        }
        unit.TakeDamage(1);
        EffectManager.Instance?.PlayTrap(unit.transform.position);
        if (!unit.IsAlive && unit is PlayerUnit)
        {
            GameManager.Instance?.OnPlayerDead();
        }
        GameUI.Instance?.ShowNotify("함정 발동!  ♥ -1", 0.9f);
        StartCooldown();
        return true;
    }

    private bool ActivateHolyGround(Unit unit)
    {
        if (unit is PlayerUnit)
        {
            // 플레이어 → HP +1 회복 + 소멸
            int healed = unit.Heal(1);
            if (healed > 0)
            {
                EffectManager.Instance?.PlayWoodHit(unit.transform.position);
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
            unit.TakeDamage(1);
            EffectManager.Instance?.PlayExplosion(unit.transform.position);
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
        int  mult    = doubled ? 2 : 1;

        switch (Element)
        {
            case ElementType.Fire:
                // 화상: 1데미지 × 1턴 (전도 시 2데미지 × 1턴)
                seh.ApplyBurn(1 * mult, 1);
                EffectManager.Instance?.PlayFireHit(unit.transform.position);
                Debug.Log($"[원소바닥] 불 — {unit.name} 화상 {1 * mult}×1턴" + (doubled ? " (전도!)" : ""));
                break;

            case ElementType.Wood:
                // 전도: 다음 원소 효과 2배 (전도 상태이면 갱신)
                seh.ApplyConductive();
                EffectManager.Instance?.PlayWoodHit(unit.transform.position);
                Debug.Log($"[원소바닥] 나무 — {unit.name} 전도 적용" + (doubled ? " (전도 갱신!)" : ""));
                break;

            case ElementType.Water:
                // 물: 적에게만 밀쳐내기 적용
                if (unit is EnemyUnit)
                {
                    EffectManager.Instance?.PlayWaterHit(unit.transform.position);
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
        string unitName  = unit.name;

        unit.StartSmoothKnockback(movePath, () =>
        {
            if (!willHit) return;
            if (unit == null || !unit.IsAlive) return;
            unit.TakeDamage(finalDmg);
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
                UpdateVisual();
                if (cooldownTurns == 0)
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
                FloorObjectManager.Instance?.Remove(this); // OnDestroy가 SetWall(false) 호출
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
        cooldownTurns = 2;
        UpdateVisual();
    }

    // ── 비주얼 ───────────────────────────────────────────────────────────
    private void UpdateVisual()
    {
        if (sr == null) return;

        switch (Type)
        {
            case ObjectType.Heart:
                sr.sprite = UnitSpriteCache.LoadSprite("FloorObjects/Shared/HeartPickup")
                    ?? MakeHeartSprite();
                sr.color  = Color.white;
                SetVisualScale(0.92f);
                break;

            case ObjectType.Trap:
            {
                // 새 바닥 오브젝트 전용 이미지 우선, 예전 Units 이미지는 호환 폴백으로 유지한다.
                int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
                Sprite trapSp = UnitSpriteCache.LoadSprite($"FloorObjects/Stage{stage}/Trap_Stage{stage}")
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
        transform.localScale = visualBaseScale;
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

    private static Sprite MakeHeartSprite()
    {
        if (heartSprite != null) return heartSprite;

        int size = 32;
        var tex    = new Texture2D(size, size) { filterMode = FilterMode.Point };
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        Color c = new Color(0.2f, 1f, 0.4f);
        DrawCircle(pixels, size, 9,  21, 6, c);
        DrawCircle(pixels, size, 23, 21, 6, c);
        for (int y = 5; y < 21; y++)
        {
            int hw = y - 4, cx2 = 16;
            for (int x = cx2 - hw; x <= cx2 + hw; x++)
                if (x >= 0 && x < size) pixels[y * size + x] = c;
        }

        tex.SetPixels(pixels); tex.Apply();
        heartSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return heartSprite;
    }

    private static void DrawCircle(Color[] p, int ts, int cx, int cy, int r, Color c)
    {
        for (int y = 0; y < ts; y++)
        for (int x = 0; x < ts; x++)
        {
            int dx = x - cx, dy = y - cy;
            if (dx * dx + dy * dy <= r * r) p[y * ts + x] = c;
        }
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
