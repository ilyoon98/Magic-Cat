using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// 인게임 캐릭터 정보 UI
/// - 상단 바 좌측: 스테이지 · 캐릭터 이름 · HP · 상태 (GameUI의 TopPanel에 주입)
/// - 우측 대형 초상화 (HP에 따라 교체)
/// - 좌하단 스킬 바 (Q / E)
/// </summary>
public class PortraitPanel : MonoBehaviour
{
    public static PortraitPanel Instance { get; private set; }

    // ── 상단 바에 주입되는 텍스트 ─────────────────────────────────────────
    private Text stageText;
    private Text charNameText;
    private readonly Image[] hpHearts = new Image[3];
    private Text statusText;

    // ── 스킬 아이콘 시스템 ────────────────────────────────────────────────
    private Image[] skillFillRings = new Image[2];
    private Image[] skillIconImgs  = new Image[2];
    private Text[]  skillKeyTxts   = new Text[2];
    private Text[]  skillNameTxts  = new Text[2];
    private Text[]  skillCdTxts    = new Text[2];

    // ── 우측 대형 초상화 ──────────────────────────────────────────────────
    private GameObject bigPortraitFrame;
    private Image bigPortraitImage;
    private Image bigPortraitBacklight;   // 무배경(B) 초상화가 어두운 패널에 묻히지 않게 하는 공통 외곽광
    private readonly HashSet<Sprite> cutoutPortraits = new HashSet<Sprite>();

    // 2:3 초상화가 프레임 안쪽 폭(330 - 32×2)에 맞춰질 때의 표시 크기보다 약간 크게 깐다.
    private const float BacklightWidth  = 330f;
    private const float BacklightHeight = 470f;
    private const float BacklightAlpha  = 0.40f;

    // ── 흑/백 게이지 UI (2스테이지 전용) ────────────────────────────────
    private GameObject gaugeRoot;
    private Image whiteFill;          // 백마법 채움 (왼쪽 ← 중앙)
    private Image blackFill;          // 흑마법 채움 (오른쪽 → 중앙)
    private Image whiteEndGlow;       // 바 왼쪽 끝 강화 이펙트 (백 Gauge>=100)
    private Image blackEndGlow;       // 바 오른쪽 끝 강화 이펙트 (흑 Gauge<=0)
    // 강화 상태 아이콘 교체용 (없으면 null, 없는 경우 링 색상으로만 표현)
    private Sprite[] skillIconBaseSprites      = new Sprite[2]; // 평상시 아이콘
    private Sprite[] skillIconEmpoweredSprites = new Sprite[2]; // 강화시 아이콘

    // ── HP 기반 초상화 ────────────────────────────────────────────────────
    private Sprite[] currentHpSprites = new Sprite[4];
    private Sprite   goblinHp0Sprite;
    private Sprite   archmageDollHp0Sprite;
    private Sprite   trapHp0Sprite;
    private Sprite   starMothHp0Sprite;
    private Sprite   doppelgangerHp0Sprite;
    private readonly Dictionary<string, Sprite> killerHp0Sprites = new Dictionary<string, Sprite>();
    private int      lowestHpReached  = 3;
    private int      currentStage     = 1;

    private static readonly Color[] SkillRingColors =
    {
        new Color(0.95f, 0.85f, 0.25f, 0.34f), // Q — 노란색
        new Color(0.30f, 0.80f, 1.00f, 0.34f), // E — 하늘색
    };

    private Sprite circleSprite;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        circleSprite = UnitSpriteCache.CircleSprite;
    }

    // topBar = GameUI가 미리 생성해서 넘겨주는 TopPanel의 Transform
    public void Build(Transform canvasRoot, Transform topBar)
    {
        BuildBigPortrait(canvasRoot);
        BuildBottomSkillBar(canvasRoot);
        BuildGaugeBar(canvasRoot);   // 흑/백 게이지 (2스테이지 전용, 초기 비표시)
        if (topBar != null) BuildTopBarInfo(topBar);
    }

    // ── 상단 바 좌측 정보 영역 ───────────────────────────────────────────
    private void BuildTopBarInfo(Transform topBar)
    {
        // 상단 바의 0% ~ 42% 범위를 사용
        var root = new GameObject("TopBarInfo");
        root.transform.SetParent(topBar, false);
        var rrt = root.AddComponent<RectTransform>();
        rrt.anchorMin = new Vector2(0f, 0f);
        rrt.anchorMax = new Vector2(0.42f, 1f);
        rrt.offsetMin = new Vector2(14f, 0f);
        rrt.offsetMax = Vector2.zero;

        // STAGE X (왼쪽 15%)
        stageText = MakeTopText(root.transform, "Stage",
            new Vector2(0f, 0f), new Vector2(0.20f, 1f),
            "STAGE 1", 30, new Color(0.65f, 0.82f, 1f));

        // 구분선
        MakeDivider(root.transform, 0.205f);

        // 캐릭터 이름 (15~35%)
        charNameText = MakeTopText(root.transform, "CharName",
            new Vector2(0.215f, 0f), new Vector2(0.44f, 1f),
            "원소마법사", 30, Color.white);

        // 구분선
        MakeDivider(root.transform, 0.445f);

        // HP는 텍스트 문자열 대신 한눈에 읽히는 아이콘 플레이트로 표시한다.
        BuildHpDisplay(root.transform);

        // 구분선
        MakeDivider(root.transform, 0.705f);

        // 원소/모드 상태 (65~100%)
        statusText = MakeTopText(root.transform, "Status",
            new Vector2(0.715f, 0f), new Vector2(1.00f, 1f),
            "🔥 불", 28, new Color(1f, 0.65f, 0.3f));
    }

    private void MakeDivider(Transform parent, float anchorX)
    {
        var go = new GameObject("Div");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(anchorX, 0.15f);
        rt.anchorMax = new Vector2(anchorX + 0.003f, 0.85f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.AddComponent<Image>().color = new Color(0.4f, 0.5f, 0.7f, 0.45f);
    }

    private void BuildHpDisplay(Transform parent)
    {
        var plate = new GameObject("HpStrip");
        plate.transform.SetParent(parent, false);
        var plateRt = plate.AddComponent<RectTransform>();
        plateRt.anchorMin = new Vector2(0.455f, 0.13f);
        plateRt.anchorMax = new Vector2(0.70f, 0.87f);
        plateRt.offsetMin = new Vector2(7f, 0f);
        plateRt.offsetMax = new Vector2(-7f, 0f);
        MakeTopText(plate.transform, "HpLabel",
            new Vector2(0.02f, 0f), new Vector2(0.25f, 1f),
            "HP", 20, UITheme.MutedText);

        Sprite heartSprite = UnitSpriteCache.LoadSprite("FloorObjects/Shared/HeartPickup");
        for (int i = 0; i < hpHearts.Length; i++)
        {
            var heartGo = new GameObject($"Heart{i + 1}");
            heartGo.transform.SetParent(plate.transform, false);
            var heartRt = heartGo.AddComponent<RectTransform>();
            float left = 0.27f + i * 0.235f;
            heartRt.anchorMin = new Vector2(left, 0.12f);
            heartRt.anchorMax = new Vector2(left + 0.205f, 0.88f);
            heartRt.offsetMin = heartRt.offsetMax = Vector2.zero;

            var heart = heartGo.AddComponent<Image>();
            heart.sprite = heartSprite;
            heart.preserveAspect = true;
            heart.color = Color.white;
            hpHearts[i] = heart;
        }
    }

    // ── 좌하단 스킬 바 ────────────────────────────────────────────────────
    private void BuildBottomSkillBar(Transform canvasRoot)
    {
        var bar = new GameObject("SkillBar");
        bar.transform.SetParent(canvasRoot, false);
        var brt = bar.AddComponent<RectTransform>();
        brt.anchorMin        = new Vector2(0f, 0f);
        brt.anchorMax        = new Vector2(0f, 0f);
        brt.pivot            = new Vector2(0f, 0f);
        brt.anchoredPosition = new Vector2(16f, 16f);
        // 큰 아이콘 크기는 유지하되 보드의 좌하단 타일을 침범하지 않는 폭으로 제한한다.
        brt.sizeDelta        = new Vector2(388f, 220f);
        var bg = bar.AddComponent<Image>();
        bg.color = new Color(0.025f, 0.035f, 0.065f, 0.82f);

        // 테두리
        var border = new GameObject("Border");
        border.transform.SetParent(bar.transform, false);
        var bord = border.AddComponent<RectTransform>();
        bord.anchorMin = Vector2.zero; bord.anchorMax = Vector2.one;
        bord.offsetMin = new Vector2(1f, 1f); bord.offsetMax = new Vector2(-1f, -1f);
        border.AddComponent<Image>().color = new Color(0.3f, 0.45f, 0.7f, 0.14f);

        // 두 스킬을 카드 두 장으로 나누지 않고, 하나의 바 안에서 가느다란 선으로만 구분한다.
        var divider = new GameObject("SkillDivider");
        divider.transform.SetParent(bar.transform, false);
        var drt = divider.AddComponent<RectTransform>();
        drt.anchorMin = new Vector2(0.5f, 0f); drt.anchorMax = new Vector2(0.5f, 1f);
        drt.offsetMin = new Vector2(-1f, 14f); drt.offsetMax = new Vector2(1f, -14f);
        divider.AddComponent<Image>().color = new Color(0.34f, 0.53f, 0.76f, 0.28f);

        BuildSkillIconSlot(bar.transform, 0, "Q",
            new Vector2(0f, 0f), new Vector2(0.5f, 1f));
        BuildSkillIconSlot(bar.transform, 1, "E",
            new Vector2(0.5f, 0f), new Vector2(1f, 1f));
    }

    // ── 스킬 아이콘 슬롯 빌더 ────────────────────────────────────────────
    private void BuildSkillIconSlot(Transform parent, int idx, string key,
                                     Vector2 anchorMin, Vector2 anchorMax)
    {
        var slot = new GameObject($"Skill{key}Slot");
        slot.transform.SetParent(parent, false);
        var srt = slot.AddComponent<RectTransform>();
        srt.anchorMin = anchorMin; srt.anchorMax = anchorMax;
        srt.offsetMin = new Vector2(5f, 0f); srt.offsetMax = new Vector2(-5f, 0f);

        // [Q] / [E] 키 레이블 (상단)
        var keyLbl = new GameObject($"Key{key}");
        keyLbl.transform.SetParent(slot.transform, false);
        var klrt = keyLbl.AddComponent<RectTransform>();
        klrt.anchorMin = new Vector2(0f, 0.84f); klrt.anchorMax = new Vector2(1f, 1f);
        klrt.offsetMin = klrt.offsetMax = Vector2.zero;
        var kTxt = keyLbl.AddComponent<Text>();
        kTxt.text = $"[{key}]"; kTxt.fontSize = 29; kTxt.color = new Color(0.65f, 0.78f, 0.96f);
        kTxt.alignment = TextAnchor.MiddleCenter;
        kTxt.font = UITheme.BodyFont;
        UITheme.StyleText(kTxt, true);
        skillKeyTxts[idx] = kTxt;

        // 큰 스킬 문양. 중복 카드/금색 프레임 없이 아이콘 자체를 주인공으로 둔다.
        var iconRoot = new GameObject($"IconRoot{idx}");
        iconRoot.transform.SetParent(slot.transform, false);
        var irrt = iconRoot.AddComponent<RectTransform>();
        irrt.anchorMin        = new Vector2(0.5f, 0.59f);
        irrt.anchorMax        = new Vector2(0.5f, 0.59f);
        irrt.pivot            = new Vector2(0.5f, 0.5f);
        irrt.anchoredPosition = Vector2.zero;
        irrt.sizeDelta        = new Vector2(148f, 148f);

        // 쿨타임 상태 원만 낮은 명도로 남긴다.
        var ringGo = new GameObject("Ring");
        ringGo.transform.SetParent(iconRoot.transform, false);
        var rrt = ringGo.AddComponent<RectTransform>();
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one;
        rrt.offsetMin = new Vector2(9f, 9f); rrt.offsetMax = new Vector2(-9f, -9f);
        var ring = ringGo.AddComponent<Image>();
        ring.sprite     = circleSprite;
        ring.color      = SkillRingColors[idx];
        ring.type       = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        ring.fillAmount = 1f;
        skillFillRings[idx] = ring;

        // 스킬 아이콘 이미지 (강화시 스프라이트 교체로 표현)
        var iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(iconRoot.transform, false);
        var irt = iconGo.AddComponent<RectTransform>();
        irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
        irt.pivot     = new Vector2(0.5f, 0.5f);
        irt.sizeDelta = new Vector2(122f, 122f);
        var iconImg = iconGo.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.color = Color.white;
        skillIconImgs[idx] = iconImg;

        // 스킬 이름과 준비 상태
        var nameGo = new GameObject($"SkillName{idx}");
        nameGo.transform.SetParent(slot.transform, false);
        var nrt = nameGo.AddComponent<RectTransform>();
        nrt.anchorMin = new Vector2(0f, 0.00f); nrt.anchorMax = new Vector2(1f, 0.27f);
        nrt.offsetMin = new Vector2(8f, 0f); nrt.offsetMax = new Vector2(-8f, 0f);
        var nameTxt = nameGo.AddComponent<Text>();
        nameTxt.text      = "---";
        nameTxt.fontSize  = 27;
        nameTxt.color     = new Color(0.80f, 0.84f, 0.92f);
        nameTxt.alignment = TextAnchor.MiddleCenter;
        nameTxt.font      = UITheme.BodyFont;
        nameTxt.supportRichText = true;
        UITheme.StyleText(nameTxt, true);
        skillNameTxts[idx] = nameTxt;

        // 쿨타임 텍스트 (스킬 이름 아래 — 슬롯 최하단 10%)
        // 이름 텍스트 아래 공간 없으므로 이름에 합쳐서 두 줄 표시
        skillCdTxts[idx] = nameTxt; // 쿨타임 정보는 이름 텍스트에 두 번째 줄로 표시
    }

    // ── 흑/백 슬라이더 게이지 바 (2스테이지 전용) ──────────────────────
    //
    //  [⬜ 백 | ← whiteFill | CENTER | blackFill → | 흑 ⬛]
    //
    //  Gauge=50  : 양쪽 fill=0 (중앙만 보임)
    //  Gauge<50  : blackFill  grows right from center  (50-Gauge)/50
    //  Gauge>50  : whiteFill  grows left  from center  (Gauge-50)/50
    //  Gauge=0   : blackFill full  → 흑 강화 준비
    //  Gauge=100 : whiteFill full  → 백 강화 준비
    private void BuildGaugeBar(Transform canvasRoot)
    {
        // ── 루트 컨테이너 ────────────────────────────────────────────────────
        gaugeRoot = new GameObject("GaugeBar");
        gaugeRoot.transform.SetParent(canvasRoot, false);
        var grt = gaugeRoot.AddComponent<RectTransform>();
        grt.anchorMin        = new Vector2(0f, 0f);
        grt.anchorMax        = new Vector2(0f, 0f);
        grt.pivot            = new Vector2(0f, 0f);
        // 행동 횟수 텍스트 위쪽에 두고, 최대 UI 배율에서도 보드 왼쪽 경계를 넘지 않는다.
        grt.anchoredPosition = new Vector2(16f, 475f);
        grt.sizeDelta        = new Vector2(388f, 38f);
        gaugeRoot.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.10f, 0.85f);

        // ── 레이블: 백(왼쪽) + 강화 글로우 ─────────────────────────────────
        MakeGaugeLabel(gaugeRoot.transform, "LabelWhite", "⬜",
            new Vector2(0f, 0f), new Vector2(0.10f, 1f),
            new Color(0.70f, 0.85f, 1.00f));

        // 백 강화 이펙트 — 레이블과 같은 영역에 겹쳐서 표시
        whiteEndGlow = MakeEndGlow(gaugeRoot.transform, "WhiteEndGlow",
            new Vector2(0f, 0f), new Vector2(0.10f, 1f),
            new Color(0.55f, 0.88f, 1.00f, 0f));   // 초기 투명

        // ── 레이블: 흑(오른쪽) + 강화 글로우 ───────────────────────────────
        MakeGaugeLabel(gaugeRoot.transform, "LabelBlack", "⬛",
            new Vector2(0.90f, 0f), new Vector2(1f, 1f),
            new Color(0.65f, 0.30f, 1.00f));

        // 흑 강화 이펙트
        blackEndGlow = MakeEndGlow(gaugeRoot.transform, "BlackEndGlow",
            new Vector2(0.90f, 0f), new Vector2(1f, 1f),
            new Color(0.80f, 0.30f, 1.00f, 0f));   // 초기 투명

        // ── 바 본체 영역 (10% ~ 90%) ────────────────────────────────────────
        var barArea = new GameObject("BarArea");
        barArea.transform.SetParent(gaugeRoot.transform, false);
        var art = barArea.AddComponent<RectTransform>();
        art.anchorMin = new Vector2(0.10f, 0f); art.anchorMax = new Vector2(0.90f, 1f);
        art.offsetMin = new Vector2(0f, 3f);    art.offsetMax = new Vector2(0f, -3f);

        // ── 왼쪽 절반 배경 (백마법 영역) ────────────────────────────────────
        var whiteBg = MakeBarHalf(barArea.transform, "WhiteBG",
            new Vector2(0f, 0f), new Vector2(0.5f, 1f),
            new Color(0.12f, 0.18f, 0.35f)); // 어두운 파랑

        // 백 채움: 중앙에서 왼쪽으로 채움 (Origin=Right)
        whiteFill = MakeBarFill(whiteBg.transform, "WhiteFill",
            new Color(0.40f, 0.70f, 1.00f),          // 밝은 파랑
            Image.OriginHorizontal.Right);

        // ── 오른쪽 절반 배경 (흑마법 영역) ──────────────────────────────────
        var blackBg = MakeBarHalf(barArea.transform, "BlackBG",
            new Vector2(0.5f, 0f), new Vector2(1f, 1f),
            new Color(0.15f, 0.05f, 0.25f)); // 어두운 보라

        // 흑 채움: 중앙에서 오른쪽으로 채움 (Origin=Left)
        blackFill = MakeBarFill(blackBg.transform, "BlackFill",
            new Color(0.60f, 0.15f, 0.90f),          // 밝은 보라
            Image.OriginHorizontal.Left);

        // ── 중앙 마커 ────────────────────────────────────────────────────────
        var marker = new GameObject("CenterMark");
        marker.transform.SetParent(barArea.transform, false);
        var mrt = marker.AddComponent<RectTransform>();
        mrt.anchorMin = new Vector2(0.5f, 0f); mrt.anchorMax = new Vector2(0.5f, 1f);
        mrt.offsetMin = new Vector2(-1.5f, 0f); mrt.offsetMax = new Vector2(1.5f, 0f);
        marker.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.60f);

        // ── 초기 fill 0 (Gauge=50, 중앙) ────────────────────────────────────
        whiteFill.fillAmount = 0f;
        blackFill.fillAmount = 0f;

        gaugeRoot.SetActive(false); // SetStage(2) 시 활성화
    }

    private Image MakeBarHalf(Transform parent, string name,
                               Vector2 anchorMin, Vector2 anchorMax, Color bgColor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color = bgColor;
        return img;
    }

    private Image MakeBarFill(Transform parent, string name,
                               Color fillColor, Image.OriginHorizontal origin)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color      = fillColor;
        img.type       = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)origin;
        img.fillAmount = 0f;
        return img;
    }

    private void MakeGaugeLabel(Transform parent, string name, string text,
                                 Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var txt = go.AddComponent<Text>();
        txt.text      = text;
        txt.fontSize  = 22;
        txt.color     = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.font      = UITheme.BodyFont;
        UITheme.StyleText(txt);
    }

    /// <summary>바 끝 강화 이펙트용 반투명 Image (레이블 위에 겹쳐 표시)</summary>
    private Image MakeEndGlow(Transform parent, string name,
                               Vector2 anchorMin, Vector2 anchorMax, Color initColor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color = initColor;
        return img;
    }

    // ── 우측 대형 초상화 ──────────────────────────────────────────────────
    private void BuildBigPortrait(Transform canvasRoot)
    {
        var frame = new GameObject("BigPortraitFrame");
        bigPortraitFrame = frame;
        frame.transform.SetParent(canvasRoot, false);
        var frt = frame.AddComponent<RectTransform>();
        frt.anchorMin        = new Vector2(1f, 0f);
        frt.anchorMax        = new Vector2(1f, 1f);
        frt.pivot            = new Vector2(1f, 0.5f);
        frt.anchoredPosition = new Vector2(-24f, -16f);
        frt.sizeDelta        = new Vector2(330f, -108f);
        var frameImage = frame.AddComponent<Image>();
        UITheme.ApplyPanel(frameImage, new Color(0.04f, 0.05f, 0.08f, 0.92f));

        // 불투명 HP 초상화는 이 광원을 완전히 덮으므로 무배경 초상화일 때만 켠다.
        bigPortraitBacklight = new GameObject("BigPortraitBacklight").AddComponent<Image>();
        bigPortraitBacklight.transform.SetParent(frame.transform, false);
        var brt = bigPortraitBacklight.rectTransform;
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = new Vector2(BacklightWidth, BacklightHeight);
        bigPortraitBacklight.sprite = UnitSpriteCache.SoftGlowSprite;
        bigPortraitBacklight.raycastTarget = false;
        bigPortraitBacklight.gameObject.SetActive(false);

        bigPortraitImage = new GameObject("BigPortraitImage").AddComponent<Image>();
        bigPortraitImage.transform.SetParent(frame.transform, false);
        var irt = bigPortraitImage.rectTransform;
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = new Vector2(32f, 32f);
        irt.offsetMax = new Vector2(-32f, -32f);
        bigPortraitImage.color = Color.white;
        bigPortraitImage.preserveAspect = true;
        bigPortraitImage.gameObject.SetActive(false);
        bigPortraitFrame.SetActive(false);
    }

    // ── 인게임 전용 초상화 로드 ──────────────────────────────────────────
    // 우선순위: HP별 인게임 이미지 → HP별 원본 → HP3 인게임/원본 폴백.
    // 작업 중 HP0~2 파일을 잠시 빼 두어도 피격 순간 초상화가 사라지지 않게 한다.
    // (갤러리는 Portraits/ 를 독립적으로 로드)
    private void LoadPortraitsForStage(int stage)
    {
        for (int i = 0; i < 4; i++)
        {
            string[] paths =
            {
                stage == 3 ? $"Portraits/Stage3/Stage3A_HP{i}" : null,
                stage >= 1 && stage <= 2 ? $"Portraits/Stage{stage}/Stage{stage}_Status_HP{i}" : null,
                $"Characters/Stage{stage}_HP{i}",   // 인게임 전용 경로 우선
                $"Portraits/Stage{stage}/Stage{stage}_HP{i}",    // 갤러리 경로 폴백
                $"Characters/Stage{stage}_HP3",     // HP별 파일이 없을 때 풀피 이미지 유지
                $"Portraits/Stage{stage}/Stage{stage}_HP3",
            };
            Sprite sp = null;
            foreach (var path in paths)
            {
                sp = UnitSpriteCache.LoadSprite(path);
                if (sp != null) break;
            }
            currentHpSprites[i] = sp;
        }

        killerHp0Sprites.Clear();
        cutoutPortraits.Clear();
        if (stage == 1)
        {
            LoadKillerHp0("Orc", "Portraits/Stage1/Stage1B_HP0_Orc", "Portraits/Stage1/Stage1A_HP0_Orc");
            LoadKillerHp0("Goblin", "Portraits/Stage1/Stage1B_HP0_Goblin", "Portraits/Stage1/Stage1A_HP0_Goblin", "Portraits/Stage1/Stage1_HP0_Goblin");
            LoadKillerHp0("Centaur", "Portraits/Stage1/Stage1B_HP0_Centaur", "Portraits/Stage1/Stage1A_HP0_Centaur");
            LoadKillerHp0("BriarHound", "Portraits/Stage1/Stage1B_HP0_BriarHound");
            LoadKillerHp0("Trap", "Portraits/Stage1/Stage1B_HP0_Trap", "Portraits/Stage1/Stage1A_HP0_Trap");
        }
        else if (stage == 2)
        {
            LoadKillerHp0("Slime", "Portraits/Stage2/Stage2B_HP0_Slime", "Portraits/Stage2/Stage2A_HP0_Slime");
            LoadKillerHp0("Eyeball", "Portraits/Stage2/Stage2B_HP0_Eyeball", "Portraits/Stage2/Stage2A_HP0_Eyeball");
            LoadKillerHp0("ShadowHand", "Portraits/Stage2/Stage2B_HP0_ShadowHand", "Portraits/Stage2/Stage2A_HP0_ShadowHand");
            LoadKillerHp0("Golem", "Portraits/Stage2/Stage2B_HP0_Golem", "Portraits/Stage2/Stage2A_HP0_Golem");
            LoadKillerHp0("EclipseMarten", "Portraits/Stage2/Stage2B_HP0_EclipseMarten");
            LoadKillerHp0("Trap", "Portraits/Stage2/Stage2B_HP0_Trap", "Portraits/Stage2/Stage2A_HP0_Trap");
        }
        else if (stage == 3)
        {
            LoadKillerHp0("ChronoOwl", "Portraits/Stage3/Stage3B_HP0_ChronoOwl");
        }

        goblinHp0Sprite = stage == 1 && killerHp0Sprites.TryGetValue("Goblin", out Sprite goblin)
            ? goblin
            : null;
        // 대마법사 인형화는 HP0이 된 뒤 변신이 완성되는 순간에만 별도로 표시한다.
        archmageDollHp0Sprite = stage == 3
            ? LoadSprite("Portraits/Stage3/Stage3B_HP0_ArchmageDoll")
              ?? LoadSprite("Portraits/Stage3/Stage3A_HP0_ArchmageDoll")
              ?? LoadSprite("Portraits/Stage3/Stage3_HP0_ArchmageDoll")
            : null;
        trapHp0Sprite = stage == 3
            ? LoadSprite("Portraits/Stage3/Stage3B_HP0_Trap") ?? LoadSprite("Portraits/Stage3/Stage3A_HP0_Trap") ?? LoadSprite("Portraits/Stage3/Stage3_HP0_Trap")
            : null;
        starMothHp0Sprite = stage == 3
            ? LoadSprite("Portraits/Stage3/Stage3B_HP0_StarMoth") ?? LoadSprite("Portraits/Stage3/Stage3A_HP0_StarMoth") ?? LoadSprite("Portraits/Stage3/Stage3_HP0_StarMoth")
            : null;
        doppelgangerHp0Sprite = stage == 3
            ? LoadSprite("Portraits/Stage3/Stage3B_HP0_Doppelganger") ?? LoadSprite("Portraits/Stage3/Stage3A_HP0_Doppelganger") ?? LoadSprite("Portraits/Stage3/Stage3_HP0_Doppelganger")
            : null;
    }

    private void LoadKillerHp0(string killerKey, params string[] paths)
    {
        foreach (string path in paths)
        {
            Sprite sprite = LoadSprite(path);
            if (sprite == null) continue;
            killerHp0Sprites[killerKey] = sprite;
            return;
        }
    }

    // ── 스킬 아이콘 로드 ─────────────────────────────────────────────────
    private void LoadSkillIcons(int stage)
    {
        string[] keys = { "Q", "E" };
        for (int i = 0; i < 2; i++)
        {
            // 기본 아이콘
            string path = $"SkillIcons/Stage{stage}/Stage{stage}_{keys[i]}";
            Sprite sp = LoadSprite(path);
            skillIconBaseSprites[i] = sp;
            if (skillIconImgs[i] != null)
            {
                skillIconImgs[i].sprite = sp;
                skillIconImgs[i].color  = sp != null ? Color.white : new Color(0.5f, 0.55f, 0.6f);
            }

            // 강화 아이콘 (없으면 null — 링 색상으로만 표현)
            string empPath = $"SkillIcons/Stage{stage}/Stage{stage}_{keys[i]}_Empowered";
            skillIconEmpoweredSprites[i] = LoadSprite(empPath);
        }
    }

    private Sprite LoadSprite(string path)
    {
        Sprite sprite = UnitSpriteCache.LoadSprite(path);
        // `B` 접미 HP0 초상화는 실제 알파 무배경 규격이다 (Image_Production_Backlog P3-5).
        if (sprite != null && path.Contains("B_HP0_")) cutoutPortraits.Add(sprite);
        return sprite;
    }

    private void ApplyHpPortrait(int hp)
    {
        if (hp < lowestHpReached)
        {
            lowestHpReached = hp;
            ProgressManager.UnlockGallery(currentStage, hp);
            GalleryScreen.Instance?.RefreshAll();
        }
        else
        {
            lowestHpReached = Mathf.Min(lowestHpReached, hp);
        }

        int lowIdx = Mathf.Clamp(lowestHpReached, 0, 3);
        ApplyBigPortrait(currentHpSprites[lowIdx]);
    }

    private void ApplyBigPortrait(Sprite sprite)
    {
        if (bigPortraitImage == null || bigPortraitFrame == null) return;

        // 민감 이미지 숨기기: ShowSensitiveImages가 꺼져 있으면 초상화 비표시
        bool show = CheatManager.Instance == null || CheatManager.Instance.ShowSensitiveImages;
        if (!show || sprite == null)
        {
            bigPortraitFrame.SetActive(false);
            return;
        }

        bigPortraitImage.sprite = sprite;
        bigPortraitImage.gameObject.SetActive(true);
        if (bigPortraitBacklight != null)
        {
            bool cutout = cutoutPortraits.Contains(sprite);
            bigPortraitBacklight.gameObject.SetActive(cutout);
            if (cutout)
            {
                Color accent = UnitSpriteCache.GetPlayerAccent(currentStage);
                accent.a = BacklightAlpha;
                bigPortraitBacklight.color = accent;
            }
        }
        bigPortraitFrame.SetActive(true);
    }

    public void SetPortraitSprite(Sprite sprite) => ApplyBigPortrait(sprite);

    /// <summary>
    /// 패배 연출이 보드 표시말을 교체하는 순간 호출한다. HP0이 아니거나 전용 이미지가
    /// 준비되지 않은 경우 현재 HP 초상화를 그대로 유지한다.
    /// </summary>
    public void ShowDefeatPortrait(Unit.PlayerDefeatPresentation presentation, int currentHp)
    {
        if (currentHp > 0) return;
        Sprite defeatSprite = presentation switch
        {
            Unit.PlayerDefeatPresentation.GoblinCarry when currentStage == 1 => goblinHp0Sprite,
            Unit.PlayerDefeatPresentation.ArchmageDoll => archmageDollHp0Sprite,
            Unit.PlayerDefeatPresentation.TrapBinding => trapHp0Sprite,
            Unit.PlayerDefeatPresentation.StarMothHypnosis => starMothHp0Sprite,
            Unit.PlayerDefeatPresentation.DoppelgangerReplacement => doppelgangerHp0Sprite,
            _ => null
        };
        if (defeatSprite != null) ApplyBigPortrait(defeatSprite);
    }

    /// <summary>
    /// 일반 몬스터의 경량 보드 연출이 끝난 뒤 사망 원인별 HP0 전신 초상화를 표시한다.
    /// </summary>
    public void ShowKillerDefeatPortrait(int stage, string killerName, int currentHp)
    {
        if (currentHp > 0 || stage != currentStage) return;
        string key = Unit.NormalizePlayerKillerKey(killerName);
        if (killerHp0Sprites.TryGetValue(key, out Sprite sprite) && sprite != null)
            ApplyBigPortrait(sprite);
    }

    // ── Refresh ───────────────────────────────────────────────────────────
    public void Refresh(PlayerUnit player)
    {
        if (player == null) return;

        if (stageText != null)
            stageText.text = $"STAGE {currentStage}";

        // HP 아이콘: 잃은 체력은 낮은 명도와 투명도로 남겨 최대 체력도 함께 보인다.
        for (int i = 0; i < hpHearts.Length; i++)
        {
            if (hpHearts[i] == null) continue;
            bool withinMax = i < player.maxHp;
            bool filled = i < player.currentHp;
            hpHearts[i].gameObject.SetActive(withinMax);
            if (!withinMax) continue;

            hpHearts[i].color = filled
                ? (player.currentHp <= 1 ? new Color(1f, 0.58f, 0.58f, 1f) : Color.white)
                : new Color(0.18f, 0.26f, 0.28f, 0.48f);
        }

        ApplyHpPortrait(player.currentHp);

        // 캐릭터별 상태
        if (statusText != null)
        {
            if (player is ElementalPlayerUnit ep)
            {
                statusText.gameObject.SetActive(true);
                (string label, Color col) = ep.CurrentElement switch
                {
                    ElementalPlayerUnit.Element.Fire  => ("🔥 불",  new Color(1f, 0.5f, 0.2f)),
                    ElementalPlayerUnit.Element.Earth => ("⬡ 땅",  new Color(0.9f, 0.8f, 0.2f)),
                    ElementalPlayerUnit.Element.Wood  => ("✿ 나무", new Color(0.3f, 0.9f, 0.3f)),
                    ElementalPlayerUnit.Element.Water => ("◈ 물",  new Color(0.3f, 0.7f, 1f)),
                    _                                 => ("?", Color.white)
                };
                statusText.text  = label;
                statusText.color = col;
            }
            else if (player is BlackWhitePlayerUnit bw)
            {
                statusText.gameObject.SetActive(true);
                if (bw.CurrentMode == BlackWhitePlayerUnit.Mode.Black)
                { statusText.text = "⬛ 흑"; statusText.color = new Color(0.65f, 0.3f, 1f); }
                else
                { statusText.text = "⬜ 백"; statusText.color = new Color(0.9f, 0.9f, 1f); }
            }
            else if (player is ArcanePlayerUnit arcane)
            {
                statusText.gameObject.SetActive(true);
                var tp = player.GetSkill(1) as Skill_Teleport;
                int charges = tp != null ? tp.Charges    : 0;
                int maxCh   = tp != null ? tp.maxCharges : 2;
                statusText.text  = arcane.HasSpatialEcho
                    ? $"⚡×{charges}/{maxCh} · 잔상"
                    : $"⚡×{charges}/{maxCh}";
                statusText.color = new Color(0.9f, 0.85f, 0.3f);
            }
            else
            {
                statusText.gameObject.SetActive(false);
            }
        }

        // 스킬 아이콘
        RefreshSkillIcon(0, player.GetSkill(1), "Q", player);
        RefreshSkillIcon(1, player.GetSkill(2), "E", player);

        // 흑/백 슬라이더 게이지 + 강화 이펙트 (2스테이지 전용)
        if (player is BlackWhitePlayerUnit bwGauge)
        {
            float g = bwGauge.Gauge; // 0~100, 초기 50

            // 백 채움: Gauge > 50 → (Gauge-50)/50 (중앙→왼쪽)
            if (whiteFill != null)
                whiteFill.fillAmount = g > 50f ? (g - 50f) / 50f : 0f;

            // 흑 채움: Gauge < 50 → (50-Gauge)/50 (중앙→오른쪽)
            if (blackFill != null)
                blackFill.fillAmount = g < 50f ? (50f - g) / 50f : 0f;

            // ── 바 끝 강화 이펙트 ─────────────────────────────────────────────
            // 흑 강화(Gauge<=0) → 오른쪽 끝 보라 빛남
            if (blackEndGlow != null)
                blackEndGlow.color = bwGauge.BlackEmpowered
                    ? new Color(0.80f, 0.30f, 1.00f, 0.80f)
                    : Color.clear;

            // 백 강화(Gauge>=100) → 왼쪽 끝 하늘 빛남
            if (whiteEndGlow != null)
                whiteEndGlow.color = bwGauge.WhiteEmpowered
                    ? new Color(0.55f, 0.88f, 1.00f, 0.80f)
                    : Color.clear;

            // ── 스킬 아이콘 강화 표현 (링 색상 + 아이콘 교체 + 이름 텍스트) ───
            // [0]=Q=흑마법
            ApplyEmpoweredSkillVisual(0, player.GetSkill(1), bwGauge.BlackEmpowered,
                new Color(0.85f, 0.25f, 1.00f), // 강화 링 색상: 밝은 보라
                "<color=#CC44FF>⚡ 강화!</color>");

            // [1]=E=백마법
            ApplyEmpoweredSkillVisual(1, player.GetSkill(2), bwGauge.WhiteEmpowered,
                new Color(0.45f, 0.92f, 1.00f), // 강화 링 색상: 밝은 하늘
                "<color=#44CCFF>⚡ 강화!</color>");
        }
    }

    /// <summary>
    /// 강화 상태일 때 스킬 슬롯 시각 효과를 적용한다.
    ///   · empowered=true  → 링 색상 변경 + 아이콘 스프라이트 교체 + 이름 "강화!" 표시
    ///   · empowered=false → 기본 아이콘으로 복원 (링/이름은 RefreshSkillIcon이 담당)
    /// </summary>
    private void ApplyEmpoweredSkillVisual(int idx, SkillBase skill, bool empowered,
                                            Color empoweredRingColor, string empoweredLabel)
    {
        if (empowered)
        {
            int cd = skill?.DisplayCooldown ?? 1;

            // 링: 쿨타임 없을 때만 강화 색상으로 덮어쓰기
            if (skillFillRings[idx] != null && cd <= 0)
                skillFillRings[idx].color = empoweredRingColor;

            // 아이콘: 강화 스프라이트가 있으면 교체
            if (skillIconImgs[idx] != null)
            {
                if (skillIconEmpoweredSprites[idx] != null)
                    skillIconImgs[idx].sprite = skillIconEmpoweredSprites[idx];
                if (cd <= 0) skillIconImgs[idx].color = Color.white;
            }

            // 이름 텍스트: 쿨타임 없을 때만 강화 레이블 표시
            if (skillNameTxts[idx] != null && cd <= 0)
                skillNameTxts[idx].text = $"{skill?.skillName}\n{empoweredLabel}";
        }
        else
        {
            // 강화 해제 → 기본 아이콘으로 복원 (링/이름은 이미 RefreshSkillIcon이 설정)
            if (skillIconImgs[idx] != null && skillIconBaseSprites[idx] != null)
                skillIconImgs[idx].sprite = skillIconBaseSprites[idx];
        }
    }

    private void RefreshSkillIcon(int idx, SkillBase skill, string key, PlayerUnit player)
    {
        if (skill == null)
        {
            if (skillNameTxts[idx] != null) skillNameTxts[idx].text = "---";
            if (skillFillRings[idx] != null) skillFillRings[idx].fillAmount = 0f;
            SetSkillAvailabilityVisual(idx, false);
            return;
        }

        // 충전형 스킬 (Skill_Teleport)
        if (skill is Skill_Teleport tp)
        {
            float fill = tp.maxCharges > 0 ? (float)tp.Charges / tp.maxCharges : 1f;
            if (skillFillRings[idx] != null)
            {
                skillFillRings[idx].fillAmount = fill;
                skillFillRings[idx].color = tp.Charges > 0
                    ? SkillRingColors[idx] : new Color(0.35f, 0.35f, 0.4f, 0.28f);
            }
            if (skillNameTxts[idx] != null)
                skillNameTxts[idx].text = tp.Charges > 0
                    ? $"{skill.skillName}\n⚡×{tp.Charges}"
                    : $"{skill.skillName}\n충전중";
            SetSkillAvailabilityVisual(idx,
                tp.Charges > 0 && player.CanUseActionForSkill(tp));
            return;
        }

        // 일반 쿨타임 스킬 (원소별 개별 쿨타임 스킬은 DisplayCooldown이 현재 원소 기준으로 오버라이드됨)
        int cd    = skill.DisplayCooldown;
        int maxCd = skill.maxCooldown;
        float fillAmt = maxCd <= 0 ? 1f : 1f - (cd / (float)maxCd);

        if (skillFillRings[idx] != null)
        {
            skillFillRings[idx].fillAmount = fillAmt;
            skillFillRings[idx].color = cd <= 0
                ? SkillRingColors[idx] : new Color(0.35f, 0.35f, 0.4f, 0.28f);
        }

        if (skillNameTxts[idx] != null)
        {
            skillNameTxts[idx].text = cd <= 0
                ? $"{skill.skillName}\n<color=#88EE88>준비됨</color>"
                : $"{skill.skillName}\n<color=#CC8866>⏳{cd}턴</color>";
        }
        SetSkillAvailabilityVisual(idx,
            cd <= 0 && player.CanUseActionForSkill(skill));
    }

    private void SetSkillAvailabilityVisual(int idx, bool usable)
    {
        if (idx < 0 || idx >= skillIconImgs.Length) return;

        if (skillIconImgs[idx] != null)
            skillIconImgs[idx].color = usable
                ? Color.white
                : new Color(0.48f, 0.52f, 0.58f, 0.46f);

        if (skillKeyTxts[idx] != null)
            skillKeyTxts[idx].color = usable
                ? new Color(0.72f, 0.88f, 1f, 1f)
                : new Color(0.42f, 0.48f, 0.58f, 0.72f);
    }

    public void SetStage(int stage)
    {
        currentStage    = stage;
        lowestHpReached = 3;
        if (stageText != null) stageText.text = $"STAGE {stage}";
        LoadPortraitsForStage(stage);
        LoadSkillIcons(stage);

        // 흑/백 슬라이더 게이지는 2스테이지에서만 표시
        if (gaugeRoot != null)
        {
            gaugeRoot.SetActive(stage == 2);
            // 초기 Gauge=50 → 양쪽 fill 모두 0 (중앙 상태)
            if (stage == 2)
            {
                if (whiteFill != null) whiteFill.fillAmount = 0f;
                if (blackFill != null) blackFill.fillAmount = 0f;
            }
        }
    }

    public void SetCharacterInfo(string charName, string portrait)
    {
        if (charNameText != null) charNameText.text = charName;
    }

    // ── 헬퍼 ─────────────────────────────────────────────────────────────
    private Text MakeTopText(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax,
        string content, int fontSize, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var txt = go.AddComponent<Text>();
        txt.text      = content;
        txt.fontSize  = fontSize;
        txt.color     = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.font      = UITheme.BodyFont;
        txt.supportRichText = true;
        UITheme.StyleText(txt);
        return txt;
    }

}
