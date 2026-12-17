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
    private Text elementNameText;
    private float attuneSpinAt = -1f;
    private readonly Image[] hpHearts = new Image[3];
    private readonly Image[] heartLossGlows = new Image[3];
    private readonly Image[] lostHeartImages = new Image[3];
    private readonly float[] heartLossStarted = { -1f, -1f, -1f };
    private static readonly Color EmptyHeart = new Color(0.31f, 0.37f, 0.46f, 0.84f);
    private const float HeartLossDuration = 0.48f;
    private int displayedHp;
    private Image elementHalo;
    private Image currentElementImage;
    private Image sunIcon, moonIcon, echoIcon;
    private readonly Image[] chargeIcons = new Image[2];
    private float elementChangedAt = -1f;

    // ── 스킬 아이콘 시스템 ────────────────────────────────────────────────
    private Image[] skillFillRings = new Image[2];
    private Image[] skillIconImgs  = new Image[2];
    private Text[]  skillKeyTxts   = new Text[2];
    private Text[]  skillNameTxts  = new Text[2];
    private readonly SkillSlotMotion[] skillMotion = new SkillSlotMotion[2];

    // ── 우측 대형 초상화 ──────────────────────────────────────────────────
    private const float PortraitArtPadding = 16f;
    private const float StandingPortraitFill = 0.86f;
    private RectTransform portraitCanvasRect;
    private GameObject bigPortraitFrame;
    private RectTransform bigPortraitRect;
    private Image bigPortraitBacklight;
    private Image bigPortraitImage;
    private Image portraitRing;
    private RuneTurn ringTurn;
    private Sprite healthyRing;
    private static readonly Color HealthyRingTint = new Color(.42f, .78f, .93f, .24f);
    private Image previousPortraitImage;
    private readonly HashSet<Sprite> cutoutPortraits = new HashSet<Sprite>();
    private Sprite defeatPortrait;
    private float defeatPortraitUntil;
    private BattlePortraitAnimation battlePortraitAnimation;
    private bool pixelPortraitFraming;
    private int idlePortraitHp = -1;
    private float idlePortraitStartedAt;
    private int hitPortraitTargetHp = -1;
    private float hitPortraitStartedAt;
    private float portraitFadeRemaining;
    private const float PortraitFadeDuration = 0.17f;
    private const float BacklightAlpha = 0.40f;

    internal bool IsPlayingDefeatPortrait => isActiveAndEnabled
        && bigPortraitImage != null && bigPortraitImage.isActiveAndEnabled
        && bigPortraitRect.rect.height > 0f
        && (Time.unscaledTime < defeatPortraitUntil || hitPortraitTargetHp == 0 || (idlePortraitHp == 0
            && Time.unscaledTime - idlePortraitStartedAt < battlePortraitAnimation.GetDurationSeconds(0)));

    // ── 흑/백 게이지 UI (2스테이지 전용) ────────────────────────────────
    private GameObject gaugeRoot;
    private Image whiteFill;          // 백마법 채움 (오른쪽 ← 중앙)
    private Image blackFill;          // 흑마법 채움 (왼쪽 → 중앙)
    private Image whiteEndGlow;       // 바 오른쪽 끝 강화 이펙트 (백 Gauge>=100)
    private Image blackEndGlow;       // 바 왼쪽 끝 강화 이펙트 (흑 Gauge<=0)
    private Text gaugeStateText;      // 현재 기울기와 강화까지 남은 행동을 설명
    private RectTransform gaugeCursor; // 실제 게이지 값과 함께 좌우로 이동하는 마력 마커
    private Image gaugeCursorImage;
    private float displayedGauge = 50f;
    private float targetGauge = 50f;
    private float gaugeMoveVelocity;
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
    private int      lastGalleryHp    = 3;
    private int      currentStage     = 1;

    private static readonly Color[] SkillRingColors =
    {
        new Color(0.96f, 0.75f, 0.36f, 0.96f),
        new Color(0.47f, 0.89f, 0.71f, 0.94f)
    };

    private Sprite circleSprite;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        circleSprite = UnitSpriteCache.CircleSprite;
    }

    private void OnDestroy()
    {
        battlePortraitAnimation?.Dispose();
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        RefreshSelection();
        UpdateHealthFeedback();
        UpdateBattlePortrait();
        if (attuneSpinAt >= 0f && skillIconImgs[1] != null)
        {
            float turn = Mathf.Clamp01((Time.unscaledTime - attuneSpinAt) / 0.6f);
            skillIconImgs[1].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -30f * Mathf.Floor(turn * 12f));
            if (turn >= 1f) attuneSpinAt = -1f;
        }
        if (currentElementImage != null && currentElementImage.enabled && elementChangedAt >= 0f)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - elementChangedAt) / 0.24f);
            float pop = Mathf.Sin(Mathf.PI * t) * (1f - t) * CombatPresentationSettings.MotionScale;
            currentElementImage.rectTransform.localScale = Vector3.one * (1f + 0.36f * pop);
            if (t >= 1f) elementChangedAt = -1f;
        }
        if (gaugeRoot == null || !gaugeRoot.activeSelf || whiteFill == null || blackFill == null)
            return;

        // 값이 바뀐 프레임에 즉시 점프하지 않고 짧게 따라가게 해 스킬이 어느 방향의
        // 마력을 밀었는지 보이게 한다. 연출 밀도가 낮으면 더 짧게 끝내 멀미 부담을 줄인다.
        float smoothTime = 0.22f * CombatPresentationSettings.MotionScale;
        displayedGauge = Mathf.SmoothDamp(
            displayedGauge, targetGauge, ref gaugeMoveVelocity,
            Mathf.Max(0.08f, smoothTime), Mathf.Infinity, Time.unscaledDeltaTime);

        if (Mathf.Abs(displayedGauge - targetGauge) < 0.04f)
        {
            displayedGauge = targetGauge;
            gaugeMoveVelocity = 0f;
        }

        ApplyAnimatedGaugeVisual(displayedGauge);
    }

    // topBar = GameUI가 미리 생성해서 넘겨주는 TopPanel의 Transform
    private Text heroName, hpValue, resourceLabel;
    private readonly Image[] slots = new Image[2];
    private readonly float[] selection = new float[2];
    private void RefreshSelection()
    {
        int selected = PlayerInputController.SelectedSkill;
        for (int i=0;i<2;i++)
        {
            if (slots[i] == null) continue;
            float target = selected == i+1 ? 1 : 0;
            if (selection[i] == target) continue;
            if (target > 0 && selection[i] == 0)
                GameUI.Instance?.particles?.Accent(skillIconImgs[i].rectTransform,StarLayout.Mint,22,72);
            float f = selection[i] = Mathf.MoveTowards(selection[i],target,Time.unscaledDeltaTime*8);
            slots[i].color = Color.Lerp(Color.clear,new Color(.13f,.27f,.34f,1),f);
            slots[i].rectTransform.anchoredPosition = new Vector2(6*f,-218-115*i);
        }
    }

    public void Build(Transform canvasRoot, Transform topBar, Transform actions)
    {
        portraitCanvasRect = canvasRoot as RectTransform;
        var side = BattlePixelStyle.Plate(canvasRoot,"HeroPanel",new Vector2(1,.5f),new Vector2(-247,-38),
            new Vector2(422,816),new Color(.04f,.08f,.15f,.72f)).rectTransform;
        portraitRing = StarLayout.Icon(side, AtlasUI.Shape.Ring, 0, 55, 388, HealthyRingTint);
        healthyRing = portraitRing.sprite;
        ringTurn = portraitRing.GetComponent<RuneTurn>();
        BuildBigPortrait(side);
        BuildLeftSkillBar(actions);
        BuildGaugeBar(side);
        BuildTopBarInfo(topBar,side);
        RefreshPortraitLayout();
    }

    private void OnRectTransformDimensionsChange() => RefreshPortraitLayout();

    private void BuildTopBarInfo(Transform topBar,RectTransform side)
    {
        stageText = BattlePixelStyle.Label(topBar,"Stage",Vector2.up,new Vector2(290,-50),
            new Vector2(476,64),"",36,BattlePixelStyle.Paper,TextAnchor.MiddleLeft);
        charNameText = StarLayout.TextAt(side,"Class",0,373,382,46,"",25,StarLayout.Mint);
        heroName = StarLayout.TextAt(side,"Hero",0,313,382,74,"",52,BattlePixelStyle.Paper);
        StarLayout.TextAt(side,"HealthLabel",-130,-221,65,52,"HP",28,BattlePixelStyle.Muted);
        hpValue = StarLayout.TextAt(side,"Health",128,-221,100,55,"",31,BattlePixelStyle.Paper);
        var hp = StarLayout.Box(side,"HealthRow",0,-221,167,51,Color.clear);
        BuildHpDisplay(hp.transform);
        BattlePixelStyle.Rule(side,682,20);
        var strip = StarLayout.Box(side,"Resource",0,-338,374,88,Color.clear).rectTransform;
        resourceLabel = StarLayout.TextAt(strip,"ResourceLabel",-33,0,304,60,"",26,BattlePixelStyle.Paper,TextAnchor.MiddleLeft);
        elementHalo = MakeIcon(strip,"ElementHalo",new Vector2(.76f,.5f),52);
        elementHalo.sprite = AtlasUI.Get(AtlasUI.Shape.Seal);
        currentElementImage = MakeIcon(strip,"CurrentElement",new Vector2(.76f,.5f),49);
        elementNameText = StarLayout.TextAt(strip,"ElementName",153,0,57,54,"",31,StarLayout.Gold);
        sunIcon = MakeAtlasIcon(side,"WhiteMagicSun",.89f,38,AtlasUI.Shape.Sun);
        moonIcon = MakeAtlasIcon(side,"BlackMagicMoon",.11f,38,AtlasUI.Shape.Moon);
        sunIcon.rectTransform.anchoredPosition = moonIcon.rectTransform.anchoredPosition = new Vector2(0,310);
        for(int i=0;i<chargeIcons.Length;i++)
            chargeIcons[i] = MakeAtlasIcon(strip,"Charge"+i,.76f+i*.15f,43,AtlasUI.Shape.Portal);
        echoIcon = MakeAtlasIcon(strip,"EchoRune",.61f,35,AtlasUI.Shape.Spell);
        echoIcon.color = StarLayout.Mint;
    }
    private static Image MakeAtlasIcon(Transform parent, string name, float x, float size, AtlasUI.Shape shape)
    {
        Image icon = MakeIcon(parent, name, new Vector2(x, 0.5f), size);
        AtlasUI.Surface(icon, shape, Color.white);
        return icon;
    }

    private static Image MakeIcon(Transform parent, string objectName, Vector2 anchor, float size)
    {
        var icon = new GameObject(objectName).AddComponent<Image>();
        var rt = icon.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(size, size);
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        icon.enabled = false;
        return icon;
    }

    private void MakeDivider(Transform parent, float anchorX)
    {
        var go = new GameObject("Div");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(anchorX, 0.15f);
        rt.anchorMax = new Vector2(anchorX + 0.003f, 0.85f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var rule = go.AddComponent<Image>();
        rule.color = BattlePixelStyle.Line;
        rule.raycastTarget = false;
    }

    private void BuildHpDisplay(Transform parent)
    {
        var plate = new GameObject("HpStrip");
        plate.transform.SetParent(parent, false);
        var plateRt = plate.AddComponent<RectTransform>();
        plateRt.anchorMin = Vector2.zero;
        plateRt.anchorMax = Vector2.one;
        plateRt.offsetMin = plateRt.offsetMax = Vector2.zero;
        Sprite heartSprite = BattlePixelStyle.LoadSprite("Heart") ?? MakeHealthHeart();
        for (int i = 0; i < hpHearts.Length; i++)
        {
            var heartGo = new GameObject($"Heart{i + 1}");
            heartGo.transform.SetParent(plate.transform, false);
            var heartRt = heartGo.AddComponent<RectTransform>();
            float left = 0.02f + i * 0.33f;
            heartRt.anchorMin = new Vector2(left, 0.04f);
            heartRt.anchorMax = new Vector2(left + 0.29f, 0.96f);
            heartRt.offsetMin = heartRt.offsetMax = Vector2.zero;

            var heart = heartGo.AddComponent<Image>();
            heart.sprite = heartSprite;
            heart.preserveAspect = true;
            heart.color = EmptyHeart;
            heart.raycastTarget = false;
            hpHearts[i] = heart;

            var glow = new GameObject($"HeartLoss{i + 1}").AddComponent<Image>();
            glow.transform.SetParent(plate.transform, false);
            glow.transform.SetSiblingIndex(heartRt.GetSiblingIndex());
            glow.rectTransform.anchorMin = heartRt.anchorMin;
            glow.rectTransform.anchorMax = heartRt.anchorMax;
            glow.rectTransform.offsetMin = glow.rectTransform.offsetMax = Vector2.zero;
            glow.sprite = circleSprite;
            glow.preserveAspect = true;
            glow.raycastTarget = false;
            glow.enabled = false;
            heartLossGlows[i] = glow;

            var lost = new GameObject($"LostHeart{i + 1}").AddComponent<Image>();
            lost.transform.SetParent(plate.transform, false);
            lost.rectTransform.anchorMin = heartRt.anchorMin;
            lost.rectTransform.anchorMax = heartRt.anchorMax;
            lost.rectTransform.offsetMin = lost.rectTransform.offsetMax = Vector2.zero;
            lost.sprite = heartSprite;
            lost.preserveAspect = true;
            lost.raycastTarget = false;
            lost.enabled = false;
            lostHeartImages[i] = lost;
        }
    }

    private static Sprite MakeHealthHeart()
    {
        const int size = 64;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float height = (y + 0.5f) / size;
            float px = (x + 0.5f - size * 0.5f) / (size * 0.41f);
            float py = (height - 0.45f) * 2.5f;
            float q = px * px + py * py - 1f;
            float edge = q * q * q - px * px * py * py * py;
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.012f, 0.008f, edge));
            byte shade = (byte)Mathf.Lerp(158f, 255f, Mathf.SmoothStep(0f, 1f, height));
            pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(255f * alpha));
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "HudHealthHeart",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // ── 좌하단 스킬 바 ────────────────────────────────────────────────────
    private void BuildLeftSkillBar(Transform actions)
    {
        BuildSkillIconSlot(actions,0,"Q",162);
        BuildSkillIconSlot(actions,1,"E",277);
    }

    private void BuildSkillIconSlot(Transform parent, int idx, string key, float top)
    {
        var slot = BattlePixelStyle.Plate(parent, $"Skill{key}Slot", new Vector2(0.5f, 1f),
            new Vector2(0f, -top - 56f), new Vector2(375f, 112f), Color.clear);
        slots[idx] = slot;
        var button = slot.gameObject.AddComponent<Button>();
        slot.raycastTarget = true;
        button.targetGraphic = slot;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => PlayerInputController.SelectFromHud(idx+1));
        slot.gameObject.AddComponent<UIButtonFeedback>();
        BattlePixelStyle.Rule(slot.rectTransform,0,0);
        var keyPlate = BattlePixelStyle.Plate(slot.transform, "KeyOutline", Vector2.up,
            new Vector2(42f, -65f), new Vector2(61f, 61f), BattlePixelStyle.Line);
        BattlePixelStyle.Plate(keyPlate.transform, "KeyFill", Vector2.one * 0.5f,
            Vector2.zero, new Vector2(55f, 55f), BattlePixelStyle.Ink);
        skillKeyTxts[idx] = BattlePixelStyle.Label(keyPlate.transform, "Key", Vector2.one * 0.5f,
            Vector2.zero, new Vector2(51f, 51f), key, 34, BattlePixelStyle.Paper, TextAnchor.MiddleCenter);

        var root = new GameObject($"IconRoot{idx}", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(slot.transform, false);
        root.anchorMin = root.anchorMax = Vector2.up;
        root.anchoredPosition = new Vector2(124f, -64f);
        root.sizeDelta = new Vector2(78f, 78f);
        var ring = BattlePixelStyle.Plate(root, "CooldownRing", Vector2.one * 0.5f,
            Vector2.zero, new Vector2(78f, 78f), BattlePixelStyle.Line);
        ring.sprite = AtlasUI.Get(AtlasUI.Shape.Ring);
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        skillFillRings[idx] = ring;
        var icon = BattlePixelStyle.Plate(root, "Icon", Vector2.one * 0.5f,
            Vector2.zero, new Vector2(75f, 75f), Color.white);
        icon.preserveAspect = true;
        skillIconImgs[idx] = icon;
        skillMotion[idx] = root.gameObject.AddComponent<SkillSlotMotion>();
        skillMotion[idx].Build(root, ring);

        skillNameTxts[idx] = BattlePixelStyle.Label(slot.transform, "SkillName", Vector2.up,
            new Vector2(277f, -62f), new Vector2(206f, 106f), "---", 28, BattlePixelStyle.Paper, TextAnchor.MiddleLeft);
        skillNameTxts[idx].supportRichText = true;
    }

    // ── 흑/백 슬라이더 게이지 바 (2스테이지 전용) ──────────────────────
    //
    //  [⬜ 백 | ← whiteFill | CENTER | blackFill → | 흑 ⬛]
    //
    //  Gauge=50  : 양쪽 fill=0 (중앙만 보임)
    //  Gauge<50  : blackFill  grows left from center  (50-Gauge)/50
    //  Gauge>50  : whiteFill  grows right  from center  (Gauge-50)/50
    //  Gauge=0   : blackFill full  → 흑 강화 준비
    //  Gauge=100 : whiteFill full  → 백 강화 준비
    private void BuildGaugeBar(Transform canvasRoot)
    {
        // 말과 이동 칸이 있는 중앙에서 오른쪽 아래로 분리한다.
        gaugeRoot = new GameObject("MagicBalanceGauge");
        gaugeRoot.transform.SetParent(canvasRoot, false);
        var grt = gaugeRoot.AddComponent<RectTransform>();
        grt.anchorMin = grt.anchorMax = new Vector2(.5f,0);
        grt.pivot = new Vector2(.5f,0);
        grt.anchoredPosition = new Vector2(0,17);
        grt.sizeDelta = new Vector2(398,101);
        var gaugeBackground = gaugeRoot.AddComponent<Image>();
        UITheme.ApplyPanel(gaugeBackground, new Color(0.025f, 0.04f, 0.075f, 0.96f));
        gaugeBackground.raycastTarget = false;

        var titleGo = new GameObject("BalanceTitle");
        titleGo.transform.SetParent(gaugeRoot.transform, false);
        var titleRt = titleGo.AddComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.04f, 0.52f);
        titleRt.anchorMax = new Vector2(0.36f, 1f);
        titleRt.offsetMin = titleRt.offsetMax = Vector2.zero;
        var title = titleGo.AddComponent<Text>();
        title.text = "마력 균형";
        title.fontSize = 22;
        title.color = UITheme.FrostText;
        title.alignment = TextAnchor.MiddleLeft;
        title.font = UITheme.StrongFont;
        UITheme.StyleText(title, true);
        title.raycastTarget = false;

        var stateGo = new GameObject("BalanceState");
        stateGo.transform.SetParent(gaugeRoot.transform, false);
        var stateRt = stateGo.AddComponent<RectTransform>();
        stateRt.anchorMin = new Vector2(0.36f, 0.52f);
        stateRt.anchorMax = new Vector2(0.96f, 1f);
        stateRt.offsetMin = stateRt.offsetMax = Vector2.zero;
        gaugeStateText = stateGo.AddComponent<Text>();
        gaugeStateText.text = "중립 · 강화까지 2회";
        gaugeStateText.fontSize = 22;
        gaugeStateText.color = UITheme.MutedText;
        gaugeStateText.alignment = TextAnchor.MiddleRight;
        gaugeStateText.font = UITheme.BodyFont;
        UITheme.StyleText(gaugeStateText);
        gaugeStateText.raycastTarget = false;

        // ── 레이블: 백(왼쪽) + 강화 글로우 ─────────────────────────────────
        MakeGaugeLabel(gaugeRoot.transform, "LabelWhite", "백",
            new Vector2(0.91f, 0f), new Vector2(0.99f, 0.52f),
            new Color(0.70f, 0.85f, 1.00f));

        // 백 강화 이펙트 — 레이블과 같은 영역에 겹쳐서 표시
        whiteEndGlow = MakeEndGlow(gaugeRoot.transform, "WhiteEndGlow",
            new Vector2(0.91f, 0.04f), new Vector2(0.99f, 0.48f),
            new Color(0.55f, 0.88f, 1.00f, 0f));   // 초기 투명

        // ── 레이블: 흑(왼쪽) + 강화 글로우 ───────────────────────────────
        MakeGaugeLabel(gaugeRoot.transform, "LabelBlack", "흑",
            new Vector2(0.01f, 0f), new Vector2(0.09f, 0.52f),
            new Color(0.78f, 0.48f, 1.00f));

        // 흑 강화 이펙트
        blackEndGlow = MakeEndGlow(gaugeRoot.transform, "BlackEndGlow",
            new Vector2(0.01f, 0.04f), new Vector2(0.09f, 0.48f),
            new Color(0.80f, 0.30f, 1.00f, 0f));   // 초기 투명

        // ── 바 본체 영역 (10% ~ 90%) ────────────────────────────────────────
        var barArea = new GameObject("BarArea");
        barArea.transform.SetParent(gaugeRoot.transform, false);
        var art = barArea.AddComponent<RectTransform>();
        art.anchorMin = new Vector2(0.09f, 0.10f); art.anchorMax = new Vector2(0.91f, 0.42f);
        art.offsetMin = new Vector2(0f, 0f);       art.offsetMax = new Vector2(0f, 0f);

        // ── 오른쪽 절반 배경 (백마법 영역) ────────────────────────────────────
        var whiteBg = MakeBarHalf(barArea.transform, "WhiteBG",
            new Vector2(.5f, 0f), new Vector2(1f, 1f),
            new Color(0.12f, 0.18f, 0.35f)); // 어두운 파랑

        // 백 채움: 중앙에서 오른쪽으로 채움 (Origin=Left)
        whiteFill = MakeBarFill(whiteBg.transform, "WhiteFill",
            new Color(0.40f, 0.70f, 1.00f),          // 밝은 파랑
            Image.OriginHorizontal.Left);

        // ── 왼쪽 절반 배경 (흑마법 영역) ──────────────────────────────────
        var blackBg = MakeBarHalf(barArea.transform, "BlackBG",
            new Vector2(0f, 0f), new Vector2(.5f, 1f),
            new Color(0.15f, 0.05f, 0.25f)); // 어두운 보라

        // 흑 채움: 중앙에서 왼쪽으로 채움 (Origin=Right)
        blackFill = MakeBarFill(blackBg.transform, "BlackFill",
            new Color(0.60f, 0.15f, 0.90f),          // 밝은 보라
            Image.OriginHorizontal.Right);

        // ── 중앙 마커 ────────────────────────────────────────────────────────
        // 두 번의 마법 사용으로 끝에 닿는 규칙을 눈금만으로 이해할 수 있게 한다.
        for (int i = 1; i < 4; i++)
        {
            var tick = new GameObject($"BalanceTick{i}");
            tick.transform.SetParent(barArea.transform, false);
            var tickRt = tick.AddComponent<RectTransform>();
            float x = i * 0.25f;
            tickRt.anchorMin = new Vector2(x, 0.18f);
            tickRt.anchorMax = new Vector2(x, 0.82f);
            tickRt.offsetMin = new Vector2(-1f, 0f);
            tickRt.offsetMax = new Vector2(1f, 0f);
            var tickImage = tick.AddComponent<Image>();
            tickImage.color = new Color(0.88f, 0.94f, 1f, i == 2 ? 0.62f : 0.30f);
            tickImage.raycastTarget = false;
        }

        var marker = new GameObject("NeutralDiamond");
        marker.transform.SetParent(barArea.transform, false);
        var mrt = marker.AddComponent<RectTransform>();
        mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0.5f);
        mrt.sizeDelta = new Vector2(13f, 13f);
        mrt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        var markerImage = marker.AddComponent<Image>();
        markerImage.color = new Color(0.92f, 0.96f, 1f, 0.94f);
        markerImage.raycastTarget = false;

        // 움직이는 마커가 흑/백 스킬의 힘이 어느 쪽으로 이동했는지 직접 보여준다.
        var cursor = new GameObject("BalanceCursor");
        cursor.transform.SetParent(barArea.transform, false);
        gaugeCursor = cursor.AddComponent<RectTransform>();
        gaugeCursor.anchorMin = gaugeCursor.anchorMax = new Vector2(0.5f, 0.5f);
        gaugeCursor.sizeDelta = new Vector2(17f, 17f);
        gaugeCursor.localRotation = Quaternion.Euler(0f, 0f, 45f);
        gaugeCursorImage = cursor.AddComponent<Image>();
        gaugeCursorImage.color = UITheme.FrostText;
        gaugeCursorImage.raycastTarget = false;

        // ── 초기 fill 0 (Gauge=50, 중앙) ────────────────────────────────────
        whiteFill.fillAmount = 0f;
        blackFill.fillAmount = 0f;

        gaugeRoot.SetActive(false); // SetStage(2) 시 활성화
    }

    private void ApplyAnimatedGaugeVisual(float gauge)
    {
        float clamped = Mathf.Clamp(gauge, 0f, 100f);
        whiteFill.fillAmount = clamped > 50f ? (clamped - 50f) / 50f : 0f;
        blackFill.fillAmount = clamped < 50f ? (50f - clamped) / 50f : 0f;

        if (gaugeCursor != null)
        {
            float cursorX = Mathf.Lerp(0.015f, 0.985f, clamped / 100f);
            gaugeCursor.anchorMin = gaugeCursor.anchorMax = new Vector2(cursorX, 0.5f);
            gaugeCursor.anchoredPosition = Vector2.zero;

            bool moving = Mathf.Abs(targetGauge - displayedGauge) > 0.12f;
            float pulse = moving
                ? 1f + (Mathf.Sin(Time.unscaledTime * 20f) * 0.5f + 0.5f)
                    * 0.08f * CombatPresentationSettings.MotionScale
                : 1f;
            gaugeCursor.localScale = Vector3.one * pulse;
        }

        float whiteStrength = Mathf.InverseLerp(50f, 100f, clamped);
        float blackStrength = Mathf.InverseLerp(50f, 0f, clamped);
        if (gaugeCursorImage != null)
        {
            Color neutral = new Color(0.92f, 0.96f, 1f, 1f);
            gaugeCursorImage.color = clamped >= 50f
                ? Color.Lerp(neutral, new Color(0.48f, 0.86f, 1f, 1f), whiteStrength)
                : Color.Lerp(neutral, new Color(0.86f, 0.38f, 1f, 1f), blackStrength);
        }

        if (whiteEndGlow != null)
        {
            float alpha = Mathf.InverseLerp(92f, 100f, clamped) * 0.80f;
            whiteEndGlow.color = new Color(0.55f, 0.88f, 1f, alpha);
        }
        if (blackEndGlow != null)
        {
            float alpha = Mathf.InverseLerp(8f, 0f, clamped) * 0.80f;
            blackEndGlow.color = new Color(0.80f, 0.30f, 1f, alpha);
        }
    }

    private void SetGaugeVisualImmediate(float gauge)
    {
        displayedGauge = targetGauge = Mathf.Clamp(gauge, 0f, 100f);
        gaugeMoveVelocity = 0f;
        ApplyAnimatedGaugeVisual(displayedGauge);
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
        img.raycastTarget = false;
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
        img.raycastTarget = false;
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
        txt.raycastTarget = false;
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
        img.raycastTarget = false;
        return img;
    }

    // ── 우측 대형 초상화 ──────────────────────────────────────────────────
    private void BuildBigPortrait(Transform canvasRoot)
    {
        var frame = new GameObject("BigPortraitFrame");
        bigPortraitFrame = frame;
        frame.transform.SetParent(canvasRoot, false);
        var frt = frame.AddComponent<RectTransform>();
        bigPortraitRect = frt;
        frt.anchorMin = frt.anchorMax = frt.pivot = Vector2.one * .5f;
        frt.anchoredPosition = new Vector2(0,47);
        frame.AddComponent<RectMask2D>();

        bigPortraitBacklight = new GameObject("BigPortraitBacklight").AddComponent<Image>();
        bigPortraitBacklight.transform.SetParent(frame.transform, false);
        var backlightRect = bigPortraitBacklight.rectTransform;
        backlightRect.anchorMin = backlightRect.anchorMax = new Vector2(0.5f, 0.5f);
        bigPortraitBacklight.sprite = UnitSpriteCache.SoftGlowSprite;
        bigPortraitBacklight.raycastTarget = false;
        bigPortraitBacklight.gameObject.SetActive(false);

        previousPortraitImage = BuildPortraitLayer(frame.transform, "PreviousPortraitImage");
        bigPortraitImage = BuildPortraitLayer(frame.transform, "BigPortraitImage");
        bigPortraitFrame.SetActive(false);
    }

    internal void RefreshPortraitLayout()
    {
        if (portraitCanvasRect == null || bigPortraitImage == null) return;

        Vector2 size = new Vector2(410,492);
        bigPortraitRect.sizeDelta = size;
        bigPortraitBacklight.rectTransform.sizeDelta = new Vector2(size.x, size.y * 0.68f);

        var framing = pixelPortraitFraming && battlePortraitAnimation != null ? battlePortraitAnimation.Framing : default;
        LayoutPortraitLayer(bigPortraitImage.rectTransform, size, framing);
        LayoutPortraitLayer(previousPortraitImage.rectTransform, size, framing);
    }


    private static void LayoutPortraitLayer(RectTransform layer, Vector2 panelSize,
        (Vector2 FrameSize, Rect Content, float StandingHeight) framing)
    {
        if (framing.StandingHeight <= 0f)
        {
            float inset = Mathf.Min(PortraitArtPadding, Mathf.Min(panelSize.x, panelSize.y) * 0.5f);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = Vector2.one * inset;
            layer.offsetMax = -layer.offsetMin;
            return;
        }

        float scale = panelSize.y * StandingPortraitFill / framing.StandingHeight;
        scale = Mathf.Min(scale, Mathf.Max(0f, panelSize.x - 2f * PortraitArtPadding) / framing.Content.width);
        // The atlas uses a top-left origin. Center the standing silhouette and keep its foot line for every frame.
        float standingCenterY = framing.Content.yMax - framing.StandingHeight * 0.5f;
        layer.anchorMin = layer.anchorMax = new Vector2(0.5f, 0.5f);
        layer.sizeDelta = framing.FrameSize * scale;
        layer.anchoredPosition = new Vector2(
            framing.FrameSize.x * 0.5f - framing.Content.center.x,
            standingCenterY - framing.FrameSize.y * 0.5f) * scale;
    }

    private static Image BuildPortraitLayer(Transform parent, string layerName)
    {
        var image = new GameObject(layerName).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = Color.white;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.gameObject.SetActive(false);
        return image;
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
                $"Units/Stage{stage}/Player_Stage{stage}",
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
            Sprite sp = stage == 1 ? BattlePixelStyle.LoadSprite("Element" + keys[i]) ?? LoadSprite(path) : LoadSprite(path);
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
        // B 버전 HP0 초상화는 투명 배경을 사용하는 적용본이다.
        if (sprite != null && path.Contains("B_HP0_")) cutoutPortraits.Add(sprite);
        return sprite;
    }

    // 피격 프레임이 끝나는 순간에만 배경을 교체한다. 캐릭터의 아틀라스와 피벗은 유지한다.
    private void RefreshPortraitRing(int hp)
    {
        if (portraitRing == null) return;
        portraitRing.enabled = hp > 0;
        bool damaged = hp is 1 or 2 && currentStage is >= 1 and <= 3;
        Sprite[] seals = damaged ? UnitSpriteCache.LoadBoardFrames("Effects/PortraitSeals", 6) : null;
        if (ringTurn != null) ringTurn.enabled = seals == null && hp > 0;
        if (seals != null)
        {
            portraitRing.rectTransform.localRotation = Quaternion.identity;
            portraitRing.sprite = seals[(currentStage - 1) * 2 + 2 - hp];
            portraitRing.color = new Color(1f, 1f, 1f, .60f);
        }
        else
        {
            portraitRing.sprite = healthyRing;
            portraitRing.color = HealthyRingTint;
        }
    }

    private void ApplyHpPortrait(int hp)
    {
        // 피해로 건너뛴 체력도 회복으로 처음 도달하면 수집할 수 있다.
        if (hp != lastGalleryHp)
        {
            lastGalleryHp = hp;
            if (hp >= 0 && hp < 3 && !ProgressManager.IsGalleryUnlocked(currentStage, hp))
            {
                ProgressManager.UnlockGallery(currentStage, hp);
                GalleryScreen.Instance?.RefreshAll();
            }
        }

        // Refreshes after a hit already see the new HP. Keep the one-shot until it finishes.
        if (hitPortraitTargetHp >= 0 && hitPortraitTargetHp == hp) return;
        hitPortraitTargetHp = -1;

        int portraitIndex = Mathf.Clamp(hp, 0, currentHpSprites.Length - 1);
        Sprite specialDefeat = hp == 0 ? defeatPortrait : null;
        // The board signals the reveal. Stop sampling the generic idle only when
        // the dedicated portrait can actually be shown, and keep it on refresh.
        if (specialDefeat != null && (CheatManager.Instance == null || CheatManager.Instance.ShowSensitiveImages))
        {
            if (idlePortraitHp < 0 && bigPortraitImage.sprite == specialDefeat) return;
            RefreshPortraitRing(0);
            SetPortraitSprite(specialDefeat);
            defeatPortraitUntil = Time.unscaledTime + .72f;
            return;
        }
        defeatPortraitUntil = 0f;
        if (battlePortraitAnimation != null)
        {
            if (idlePortraitHp != portraitIndex)
            {
                RefreshPortraitRing(portraitIndex);
                idlePortraitHp = portraitIndex;
                idlePortraitStartedAt = Time.unscaledTime;
            }

            Sprite frame = battlePortraitAnimation.Sample(idlePortraitHp, Time.unscaledTime - idlePortraitStartedAt);
            ApplyBigPortrait(frame, crossfade: false);
            return;
        }

        RefreshPortraitRing(portraitIndex);
        SetPortraitSprite(specialDefeat ?? currentHpSprites[portraitIndex]);
    }

    private void UpdateBattlePortrait()
    {
        float now = Time.unscaledTime;
        if (hitPortraitTargetHp >= 0)
        {
            float elapsed = (now - hitPortraitStartedAt) / CombatPresentationSettings.MotionScale;
            if (elapsed >= battlePortraitAnimation.HitDurationSeconds)
            {
                int hp = hitPortraitTargetHp;
                hitPortraitTargetHp = -1;
                ApplyHpPortrait(hp);
            }
            else if (bigPortraitImage.gameObject.activeInHierarchy)
            {
                Sprite frame = battlePortraitAnimation.SampleHit(elapsed);
                if (bigPortraitImage.sprite != frame) bigPortraitImage.sprite = frame;
            }
            return;
        }

        if (idlePortraitHp >= 0 && bigPortraitImage != null && bigPortraitImage.gameObject.activeInHierarchy)
        {
            Sprite frame = battlePortraitAnimation.Sample(idlePortraitHp, now - idlePortraitStartedAt);
            if (bigPortraitImage.sprite != frame) bigPortraitImage.sprite = frame;
        }
    }

    private void ApplyBigPortrait(Sprite sprite, bool crossfade = true)
    {
        if (bigPortraitImage == null || bigPortraitFrame == null) return;

        // 픽셀 아이들은 이미지 보기 설정과 관계없이 표시한다.
        bool pixelPortrait = idlePortraitHp >= 0 || hitPortraitTargetHp >= 0;
        bool show = pixelPortrait || CheatManager.Instance == null || CheatManager.Instance.ShowSensitiveImages;
        if (!show || sprite == null)
        {
            bigPortraitFrame.SetActive(false);
            return;
        }

        if (pixelPortraitFraming != pixelPortrait)
        {
            pixelPortraitFraming = pixelPortrait;
            RefreshPortraitLayout();
            crossfade = false;
        }

        if (!crossfade)
        {
            portraitFadeRemaining = 0f;
            previousPortraitImage.gameObject.SetActive(false);
            bigPortraitImage.color = Color.white;
        }
        else if (bigPortraitImage.sprite != sprite && bigPortraitImage.gameObject.activeInHierarchy)
        {
            previousPortraitImage.sprite = portraitFadeRemaining > PortraitFadeDuration * 0.5f
                ? previousPortraitImage.sprite : bigPortraitImage.sprite;
            previousPortraitImage.gameObject.SetActive(previousPortraitImage.sprite != null);
            portraitFadeRemaining = PortraitFadeDuration;
            bigPortraitImage.color = new Color(1f, 1f, 1f, 0f);
        }
        if (bigPortraitImage.sprite != sprite) bigPortraitImage.sprite = sprite;
        bigPortraitImage.gameObject.SetActive(true);
        UpdatePortraitBacklight();
        bigPortraitFrame.SetActive(true);
    }

    private void UpdatePortraitBacklight()
    {
        bool currentCutout = cutoutPortraits.Contains(bigPortraitImage.sprite);
        bool previousCutout = portraitFadeRemaining > 0f && cutoutPortraits.Contains(previousPortraitImage.sprite);
        float alpha = Mathf.Lerp(previousCutout ? BacklightAlpha : 0f,
            currentCutout ? BacklightAlpha : 0f, bigPortraitImage.color.a);
        bigPortraitBacklight.gameObject.SetActive(alpha > 0f);
        if (alpha <= 0f) return;

        Color tint = UnitSpriteCache.GetPlayerAccent(currentStage);
        tint.a = alpha;
        bigPortraitBacklight.color = tint;
    }

    public void SetPortraitSprite(Sprite sprite)
    {
        hitPortraitTargetHp = -1;
        idlePortraitHp = -1;
        ApplyBigPortrait(sprite);
    }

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
        if (defeatSprite != null)
        {
            defeatPortrait = defeatSprite;
            ApplyHpPortrait(currentHp);
        }
    }

    /// <summary>
    /// 일반 몬스터의 경량 보드 연출이 끝난 뒤 사망 원인별 HP0 전신 초상화를 표시한다.
    /// </summary>
    public void ShowKillerDefeatPortrait(int stage, string killerName, int currentHp)
    {
        if (currentHp > 0 || stage != currentStage) return;
        string key = Unit.NormalizePlayerKillerKey(killerName);
        if (killerHp0Sprites.TryGetValue(key, out Sprite sprite) && sprite != null)
        {
            defeatPortrait = sprite;
            ApplyHpPortrait(currentHp);
        }
    }

    public void PlayHealthLoss(int previousHp, int currentHp)
    {
        float now = Time.unscaledTime;
        displayedHp = currentHp;
        for (int i = Mathf.Clamp(currentHp, 0, hpHearts.Length);
            i < Mathf.Min(previousHp, hpHearts.Length); i++)
        {
            if (hpHearts[i] == null) continue;
            heartLossStarted[i] = now;
            hpHearts[i].color = EmptyHeart;
        }

        if (currentHp >= previousHp || bigPortraitImage == null) return;
        Sprite hit = battlePortraitAnimation?.SampleHit(0f);
        if (hit == null) return;

        idlePortraitHp = -1;
        hitPortraitTargetHp = currentHp;
        hitPortraitStartedAt = now;
        ApplyBigPortrait(hit, crossfade: false);
    }

    private void UpdateHealthFeedback()
    {
        float clock = Time.unscaledTime;
        float motion = CombatPresentationSettings.MotionScale;
        for (int i = 0; i < hpHearts.Length; i++)
        {
            var heart = hpHearts[i];
            if (heart == null || !heart.gameObject.activeInHierarchy) continue;
            float beat = i < displayedHp ? GetHeartBeat(clock, i) * motion : 0f;
            heart.rectTransform.localScale = new Vector3(1f + beat * 0.7f, 1f + beat, 1f);
            heart.rectTransform.anchoredPosition = new Vector2(0f, 6f * beat);
            if (heartLossStarted[i] < 0f) continue;

            float t = Mathf.Clamp01((clock - heartLossStarted[i]) / HeartLossDuration);
            float decay = 1f - t;
            Image lost = lostHeartImages[i];
            lost.enabled = t < 1f;
            lost.color = new Color(1f, 0.45f, 0.34f, decay * decay);
            float pop = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f));
            lost.rectTransform.localScale = Vector3.one * (1f + (0.38f * pop - 0.45f * t) * motion);
            lost.rectTransform.anchoredPosition = new Vector2(0f, (23f * pop - 46f * t * t) * motion);
            lost.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? -22f : 22f) * t * motion);

            Image glow = heartLossGlows[i];
            glow.enabled = t < 0.48f && CombatPresentationSettings.FlashEnabled;
            glow.color = new Color(1f, 0.42f, 0.31f, 0.44f * decay * decay);
            glow.rectTransform.localScale = Vector3.one * (1f + 0.58f * t * motion);
            if (t >= 1f) heartLossStarted[i] = -1f;
        }

        if (portraitFadeRemaining <= 0f) return;
        portraitFadeRemaining = Mathf.Max(0f, portraitFadeRemaining - Time.unscaledDeltaTime);
        float alpha = 1f - portraitFadeRemaining / PortraitFadeDuration;
        bigPortraitImage.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, alpha));
        if (portraitFadeRemaining <= 0f) previousPortraitImage.gameObject.SetActive(false);
        UpdatePortraitBacklight();
    }

    private float GetHeartBeat(float clock, int index)
    {
        if (displayedHp >= 3)
            return 0.035f * (1f + Mathf.Sin((clock - index * 0.10f) * 2.7f));

        float phase = Mathf.Repeat((clock - index * 0.06f) / (displayedHp == 1 ? 0.75f : 1.32f), 1f);
        float first = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / 0.23f));
        float second = Mathf.Sin(Mathf.PI * Mathf.Clamp01((phase - 0.22f) / 0.22f));
        return (first + 0.58f * second) * (displayedHp == 1 ? 0.25f : 0.13f);
    }

    private void ResetLostHeart(int slot)
    {
        heartLossStarted[slot] = -1f;
        if (lostHeartImages[slot] != null) lostHeartImages[slot].enabled = false;
        if (heartLossGlows[slot] != null) heartLossGlows[slot].enabled = false;
    }

    // ── Refresh ───────────────────────────────────────────────────────────
    public void Refresh(PlayerUnit player)
    {
        if (player == null) return;

        int index = Mathf.Clamp(currentStage-1,0,2);
        int map = StageManager.Instance?.CurrentMap ?? 1;
        stageText.text = $"{index+1} - {map}    {StarLayout.Places[index]}";
        heroName.text = StarLayout.Heroes[index];
        charNameText.text = StarLayout.Roles[index];
        charNameText.color = StarLayout.Tints[index];
        hpValue.text = $"{player.currentHp}/{player.maxHp}";
        resourceLabel.text = player is ElementalPlayerUnit ? "현재 원소"
            : player.GetSkill(1) is Skill_Teleport blink ? $"충전   {blink.Charges} / {blink.maxCharges}" : "";


        displayedHp = player.currentHp;
        Color filledHeart = displayedHp <= 1 ? new Color(1f, 0.36f, 0.40f)
            : displayedHp == 2 ? new Color(1f, 0.58f, 0.45f) : new Color(1f,.54f,.54f);
        for (int i = 0; i < hpHearts.Length; i++)
        {
            if (hpHearts[i] == null) continue;
            bool withinMax = i < player.maxHp;
            bool filled = i < player.currentHp;
            hpHearts[i].gameObject.SetActive(withinMax);
            if (filled || !withinMax) ResetLostHeart(i);
            hpHearts[i].color = filled ? filledHeart : EmptyHeart;
        }

        ApplyHpPortrait(player.currentHp);

        RefreshElementIcons(player as ElementalPlayerUnit);
        RefreshClassSymbols(player);

        // 스킬 아이콘
        RefreshSkillIcon(0, player.GetSkill(1), player);
        RefreshSkillIcon(1, player.GetSkill(2), player);

        // 흑/백 슬라이더 게이지 + 강화 이펙트 (2스테이지 전용)
        if (player is BlackWhitePlayerUnit bwGauge)
        {
            float g = bwGauge.Gauge; // 0~100, 초기 50
            targetGauge = Mathf.Clamp(g, 0f, 100f);

            if (gaugeStateText != null)
            {
                if (bwGauge.WhiteEmpowered)
                {
                    gaugeStateText.text = "백마법 강화 준비";
                    gaugeStateText.color = new Color(0.62f, 0.90f, 1f);
                }
                else if (bwGauge.BlackEmpowered)
                {
                    gaugeStateText.text = "흑마법 강화 준비";
                    gaugeStateText.color = new Color(0.90f, 0.56f, 1f);
                }
                else if (Mathf.Approximately(g, 50f))
                {
                    // 마력 균형이 중앙으로 돌아와도 마지막으로 사용한 모드는 유지된다.
                    (gaugeStateText.text, gaugeStateText.color) = bwGauge.CurrentMode switch
                    {
                        BlackWhitePlayerUnit.Mode.Black => ("흑 · 강화까지 2회", new Color(.90f, .56f, 1f)),
                        BlackWhitePlayerUnit.Mode.White => ("백 · 강화까지 2회", new Color(.62f, .90f, 1f)),
                        _ => ("중립 · 강화까지 2회", UITheme.MutedText)
                    };
                }
                else
                {
                    bool leaningWhite = g > 50f;
                    int usesLeft = Mathf.CeilToInt(
                        (leaningWhite ? 100f - g : g) / BlackWhitePlayerUnit.GaugeStep);
                    gaugeStateText.text = $"{(leaningWhite ? "백" : "흑")} 강화까지 {usesLeft}회";
                    gaugeStateText.color = leaningWhite
                        ? new Color(0.62f, 0.84f, 1f)
                        : new Color(0.82f, 0.54f, 1f);
                }
            }

            // ── 스킬 아이콘 강화 표현 (링 색상 + 아이콘 교체 + 이름 텍스트) ───
            // [0]=Q=흑마법
            ApplyEmpoweredSkillVisual(0, player.GetSkill(1), bwGauge.BlackEmpowered,
                new Color(0.85f, 0.25f, 1.00f), // 강화 링 색상: 밝은 보라
                "<color=#CC44FF>✦</color>");

            // [1]=E=백마법
            ApplyEmpoweredSkillVisual(1, player.GetSkill(2), bwGauge.WhiteEmpowered,
                new Color(0.45f, 0.92f, 1.00f), // 강화 링 색상: 밝은 하늘
                "<color=#44CCFF>✦</color>");
        }
    }

    private void RefreshClassSymbols(PlayerUnit player)
    {
        if (sunIcon == null) return;
        var balance = player as BlackWhitePlayerUnit;
        var pale = new Color(1f, 0.94f, 0.74f);
        var violet = new Color(0.76f, 0.52f, 0.97f);
        var dim = new Color(0.40f, 0.37f, 0.32f);
        sunIcon.enabled = moonIcon.enabled = balance != null;
        if (balance != null)
        {
            sunIcon.color = balance.CurrentMode == BlackWhitePlayerUnit.Mode.White ? pale : dim;
            moonIcon.color = balance.CurrentMode == BlackWhitePlayerUnit.Mode.Black ? violet : dim;
        }

        var arcane = player as ArcanePlayerUnit;
        var teleport = arcane?.GetSkill(1) as Skill_Teleport;
        for (int i = 0; i < chargeIcons.Length; i++)
        {
            chargeIcons[i].enabled = teleport != null && i < teleport.maxCharges;
            if (teleport != null) chargeIcons[i].color = i < teleport.Charges ? UITheme.SpellGold : dim;
        }
        echoIcon.enabled = arcane != null && arcane.HasSpatialEcho;
    }

    private void RefreshElementIcons(ElementalPlayerUnit player)
    {
        if (currentElementImage == null) return;
        if (player == null)
        {
            currentElementImage.enabled = elementHalo.enabled = elementNameText.enabled = false;
            elementChangedAt = -1f;
            currentElementImage.rectTransform.localScale = Vector3.one;
            return;
        }

        Sprite current = LoadSprite($"FloorObjects/Shared/Element_{player.CurrentElement}");
        if (currentElementImage.enabled && currentElementImage.sprite != current)
        {
            GameUI.Instance?.particles?.Accent(currentElementImage.rectTransform, StarLayout.Gold,20);
            elementChangedAt = Time.unscaledTime;
            if (CombatPresentationSettings.Density > 0) attuneSpinAt = elementChangedAt;
        }
        elementNameText.enabled = true;
        elementNameText.text = player.CurrentElement switch
        {
            ElementalPlayerUnit.Element.Fire => "불",
            ElementalPlayerUnit.Element.Earth => "땅",
            ElementalPlayerUnit.Element.Wood => "나무",
            _ => "물"
        };
        currentElementImage.sprite = current;
        currentElementImage.enabled = current != null;
        Color color = player.CurrentElement switch
        {
            ElementalPlayerUnit.Element.Fire => new Color(1f, 0.43f, 0.18f),
            ElementalPlayerUnit.Element.Earth => new Color(0.96f, 0.74f, 0.36f),
            ElementalPlayerUnit.Element.Wood => new Color(0.40f, 0.96f, 0.44f),
            _ => new Color(0.37f, 0.70f, 1f)
        };
        elementHalo.color = new Color(color.r, color.g, color.b, 0.22f);
        elementHalo.enabled = currentElementImage.enabled;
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

    private void RefreshSkillIcon(int idx, SkillBase skill, PlayerUnit player)
    {
        if (skill == null)
        {
            if (skillNameTxts[idx] != null) skillNameTxts[idx].text = "---";
            skillMotion[idx]?.SetProgress(0f, 0, false);
            SetSkillAvailabilityVisual(idx, false);
            return;
        }

        bool inPlayerTurn = player.IsAlive && !GameManager.IsResolvingVictory
            && GameManager.Instance?.CurrentState == GameManager.GameState.PlayerTurn;
        bool hasAction = player.CanUseActionForSkill(skill);
        // 충전형 스킬 (Skill_Teleport)
        if (skill is Skill_Teleport tp)
        {
            float fill = tp.maxCharges > 0 ? (float)tp.Charges / tp.maxCharges : 1f;
            if (skillFillRings[idx] != null) skillFillRings[idx].enabled = fill < 1f;
            if (skillFillRings[idx] != null)
            {
                skillFillRings[idx].color = tp.Charges > 0
                    ? SkillRingColors[idx] : new Color(0.35f, 0.35f, 0.4f, 0.28f);
            }
            skillMotion[idx]?.SetProgress(fill, 0, true);
            if (skillNameTxts[idx] != null)
                skillNameTxts[idx].text = tp.Charges > 0
                    ? $"{skill.skillName}\n{(hasAction ? "이동 소모" : "이동 완료")}"
                    : $"{skill.skillName}\n충전 중";
            SetSkillAvailabilityVisual(idx,
                inPlayerTurn && tp.Charges > 0 && hasAction);
            return;
        }

        // 일반 쿨타임 스킬 (원소별 개별 쿨타임 스킬은 DisplayCooldown이 현재 원소 기준으로 오버라이드됨)
        int cd    = skill.DisplayCooldown;
        int maxCd = skill.maxCooldown;
        float fillAmt = maxCd <= 0 ? 1f : 1f - (cd / (float)maxCd);

        if (skillFillRings[idx] != null)
        {
            skillFillRings[idx].enabled = cd > 0;
            skillFillRings[idx].color = BattlePixelStyle.Line;
        }
        int identity = skill is Skill_ElementPlace && player is ElementalPlayerUnit elemental
            ? (int)elemental.CurrentElement + 1 : 0;
        bool usable = inPlayerTurn && cd <= 0 && hasAction;
        skillMotion[idx]?.SetProgress(fillAmt, identity, usable);

        if (skillNameTxts[idx] != null)
        {
            string displayName = skill is Skill_ElementChange ? "원소 선택"
                : skill is Skill_ElementPlace ? "원소 설치" : skill.skillName;
            skillNameTxts[idx].text = inPlayerTurn && player.HasActedThisTurn && !skill.IsFree
                ? $"{displayName}\n<color=#A1ABB1>행동 부족</color>"
                : cd > 0 ? $"{displayName}\n<color=#F1BF7A>{cd}턴</color>"
                : skill.IsFree ? $"{displayName}\n<color=#80EEDB>행동 소모 없음</color>"
                : !hasAction ? $"{displayName}\n사용 완료"
                : skill is Skill_ArcaneBlast ? $"{displayName}\n관통 2 · 잔상 1"
                : maxCd>0 ? $"{displayName}\n쿨타임 {maxCd}턴" : displayName;
        }
        SetSkillAvailabilityVisual(idx, usable);
    }

    private void SetSkillAvailabilityVisual(int idx, bool usable)
    {
        if (idx < 0 || idx >= skillIconImgs.Length) return;

        Color iconTint = usable ? Color.white : new Color(0.48f, 0.52f, 0.58f, 0.46f);
        if (skillIconImgs[idx] != null) skillIconImgs[idx].color = iconTint;

        if (skillKeyTxts[idx] != null)
            skillKeyTxts[idx].color = usable ? BattlePixelStyle.Paper : BattlePixelStyle.Muted;
    }

    public void SetStage(int stage)
    {
        hitPortraitTargetHp = -1;
        idlePortraitHp = -1;
        pixelPortraitFraming = false;
        if (stage != currentStage || battlePortraitAnimation == null)
        {
            battlePortraitAnimation?.Dispose();
            battlePortraitAnimation = BattlePortraitAnimation.Load(stage);
        }
        currentStage = stage;
        lastGalleryHp = 3;
        defeatPortrait = null;
        defeatPortraitUntil = 0f;
        displayedHp = 0;
        foreach (var motion in skillMotion) motion?.ResetProgress();
        for (int i = 0; i < hpHearts.Length; i++) ResetLostHeart(i);
        if (stageText != null) stageText.text = $"STAGE {stage}";
        if (charNameText != null)
            charNameText.text = stage switch { 1 => "원소마법사", 2 => "흑백마법사", _ => "비전마법사" };
        attuneSpinAt = -1f;
        if (skillIconImgs[1] != null) skillIconImgs[1].rectTransform.localRotation = Quaternion.identity;
        LoadPortraitsForStage(stage);
        LoadSkillIcons(stage);
        RefreshPortraitLayout();

        // 흑/백 슬라이더 게이지는 2스테이지에서만 표시
        if (gaugeRoot != null)
        {
            gaugeRoot.SetActive(stage == 2);
            // 초기 Gauge=50 → 양쪽 fill 모두 0 (중앙 상태)
            if (stage == 2)
            {
                SetGaugeVisualImmediate(50f);
                if (gaugeStateText != null)
                {
                    gaugeStateText.text = "중립 · 강화까지 2회";
                    gaugeStateText.color = UITheme.MutedText;
                }
            }
        }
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
        txt.resizeTextForBestFit = true;
        txt.resizeTextMinSize = 17;
        txt.resizeTextMaxSize = fontSize;
        UITheme.StyleText(txt);
        BattlePixelStyle.UsePixelText(txt);
        return txt;
    }

}
