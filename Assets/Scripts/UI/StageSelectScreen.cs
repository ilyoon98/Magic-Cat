using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// 스테이지 선택 화면 — 타이틀에서 게임 시작 시 표시
/// 3개 카드: 원소마법사(1) / 흑백마법사(2) / 비전마법사(3)
/// </summary>
public class StageSelectScreen : MonoBehaviour
{
    public static StageSelectScreen Instance { get; private set; }

    private static readonly (string name, string emoji, string skills, Color color)[] StageInfo =
    {
        ("원소마법사",  "🐱",
         "Q: 원소포설 (빈 칸에 현재 원소 설치)\nE: 원소변경 (행동 소모 없음)",
         new Color(0.35f, 0.65f, 1.00f)),

        ("흑백마법사",  "🌓",
         "Q: 흑마법 (직선 관통)\nE: 백마법 (신성 지역 · 쿨2)",
         new Color(0.70f, 0.35f, 1.00f)),

        ("비전마법사",  "✨",
         "Q: 순간이동 (이동 행동·공간 잔상)\nE: 마나탄 (직선 관통·잔상 연계)",
         new Color(0.95f, 0.85f, 0.30f)),
    };

    private GameObject panel;
    private Button backButton;
    private Button lastStageButton;
    private Button firstUnlockedButton;

    // 잠금 상태 갱신용 참조
    private Button[]     startBtns    = new Button[3];
    private Button[]     cardBtns     = new Button[3];
    private GameObject[] lockOverlays = new GameObject[3]; // 잠긴 카드 어두운 오버레이
    private Image[]      stageImgs    = new Image[3];      // 스테이지 배경 이미지
    private readonly Text[] stageRecords = new Text[3];

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Update()
    {
        if (panel == null || !panel.activeInHierarchy) return;

        var current = MenuFocusOutline.Current;
        if (MenuFocusOutline.IsWithin(current, panel) && MenuFocusOutline.CanSelect(current)) return;

        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            GoBack();
        else
            MenuFocusOutline.Select(GetDefaultFocus());
    }

    public void Build(Transform canvasRoot)
    {
        panel = new GameObject("StageSelectScreen");
        panel.transform.SetParent(canvasRoot, false);

        var rt = panel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        UITheme.ApplyScreen(panel.AddComponent<Image>());

        // ── 타이틀 ────────────────────────────────────────────────────────
        MakeText(panel.transform, "Title",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -82), new Vector2(900, 92),
            "전장 선택", 58, UITheme.FrostText, TextAnchor.MiddleCenter);

        MakeText(panel.transform, "Sub",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -150), new Vector2(760, 48),
            "← → 전장 선택   ·   Enter 시작   ·   Esc 뒤로", 26, UITheme.MutedText, TextAnchor.MiddleCenter);

        // ── 스테이지 카드 3개 ─────────────────────────────────────────────
        // 125% UI 배율에서도 양쪽 카드가 잘리지 않도록 좌우 여백을 확보한다.
        float[] xPos = { -510f, 0f, 510f };
        for (int i = 0; i < 3; i++)
            BuildCard(panel.transform, i + 1, xPos[i]);

        // ── 뒤로 버튼 ─────────────────────────────────────────────────────
        backButton = MakeButton(panel.transform, "BackBtn",
            new Vector2(0f, 1f), new Vector2(135f, -55f), new Vector2(230, 78));
        SetBtnStyle(backButton, "← 뒤로", new Color(0.28f, 0.28f, 0.33f));
        backButton.onClick.AddListener(GoBack);

        panel.SetActive(false);
    }

    private void BuildCard(Transform parent, int stage, float xOffset)
    {
        var info = StageInfo[stage - 1];

        // ── 카드 배경 ─────────────────────────────────────────────────────
        var card = new GameObject($"Stage{stage}Card");
        card.transform.SetParent(parent, false);
        var crt = card.AddComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        // 상단 제목/설명과 카드가 겹치지 않도록 카드 묶음에 호흡을 준다.
        crt.anchoredPosition = new Vector2(xOffset, -50f);
        // 125% UI 배율에서도 부제와 하단 뒤로 버튼 사이에 완전히 들어오는 높이.
        crt.sizeDelta        = new Vector2(480, 600);
        var cardImage = card.AddComponent<Image>();
        UITheme.ApplyCard(cardImage);

        // 버튼 한 줄뿐 아니라 카드 전체가 선택 영역이다.
        int selectedStage = stage;
        var cardButton = card.AddComponent<Button>();
        cardButton.targetGraphic = cardImage;
        cardButton.navigation = new Navigation { mode = Navigation.Mode.None };
        var cardColors = cardButton.colors;
        cardColors.normalColor = Color.white;
        cardColors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        cardColors.pressedColor = new Color(0.86f, 0.90f, 0.94f, 1f);
        cardColors.disabledColor = new Color(0.48f, 0.48f, 0.52f, 0.72f);
        cardButton.colors = cardColors;
        card.AddComponent<UIButtonFeedback>();
        cardButton.onClick.AddListener(() => AudioManager.Instance?.PlaySFX("SFX_UI_Click"));
        cardButton.onClick.AddListener(() => StartFromStage(selectedStage));
        cardBtns[stage - 1] = cardButton;

        // ── 스테이지 배경 이미지 (카드 전체 영역, 잠금시 숨김) ───────────────
        var imgGo = new GameObject("StageImage");
        imgGo.transform.SetParent(card.transform, false);
        var imgRt = imgGo.AddComponent<RectTransform>();
        imgRt.anchorMin = Vector2.zero; imgRt.anchorMax = Vector2.one; imgRt.sizeDelta = Vector2.zero;
        var stageImg = imgGo.AddComponent<Image>();
        stageImg.preserveAspect = true; // 비율 유지, 중앙 정렬
        // 이미지 로드 시도 (색상은 RefreshLockState에서 결정)
        Sprite stageSp = LoadStageImage(stage);
        if (stageSp != null) stageImg.sprite = stageSp;
        stageImg.color = Color.clear; // Show() → RefreshLockState()에서 갱신
        stageImgs[stage - 1] = stageImg;

        // ── 상단 컬러 바 ──────────────────────────────────────────────────
        var bar = new GameObject("TopBar");
        bar.transform.SetParent(card.transform, false);
        var brt = bar.AddComponent<RectTransform>();
        brt.anchorMin       = new Vector2(0, 1);
        brt.anchorMax       = new Vector2(1, 1);
        brt.pivot           = new Vector2(0.5f, 1f);
        brt.anchoredPosition = Vector2.zero;
        brt.sizeDelta       = new Vector2(0, 8);
        bar.AddComponent<Image>().color = info.color;

        // ── STAGE 번호 ────────────────────────────────────────────────────
        var stageLabel = MakeText(card.transform, "StageNum",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -52), new Vector2(420, 54),
            $"STAGE 0{stage}", 30,
            new Color(info.color.r, info.color.g, info.color.b, 0.9f), TextAnchor.MiddleCenter);
        stageLabel.font = UITheme.DisplayFont;

        // ── 캐릭터 초상 슬롯 ──────────────────────────────────────────────
        // Portraits 원본을 수정하지 않고 선택 화면에서만 온전히 보여준다.
        var portraitFrame = new GameObject("PortraitFrame");
        portraitFrame.transform.SetParent(card.transform, false);
        var portraitFrameRt = portraitFrame.AddComponent<RectTransform>();
        portraitFrameRt.anchorMin = portraitFrameRt.anchorMax = new Vector2(0.5f, 0.5f);
        portraitFrameRt.anchoredPosition = new Vector2(-105f, 45f);
        portraitFrameRt.sizeDelta = new Vector2(250f, 350f);
        portraitFrame.AddComponent<Image>().color = new Color(info.color.r, info.color.g, info.color.b, 0.9f);

        var portraitPlate = new GameObject("PortraitPlate");
        portraitPlate.transform.SetParent(portraitFrame.transform, false);
        var portraitPlateRt = portraitPlate.AddComponent<RectTransform>();
        portraitPlateRt.anchorMin = Vector2.zero;
        portraitPlateRt.anchorMax = Vector2.one;
        portraitPlateRt.offsetMin = new Vector2(4f, 4f);
        portraitPlateRt.offsetMax = new Vector2(-4f, -4f);
        portraitPlate.AddComponent<Image>().color = new Color(0.018f, 0.035f, 0.055f, 1f);

        // 선택 화면 전용 파생 초상화를 우선 사용한다. 원본 Portraits는 전투/기록용으로
        // 그대로 보존하며, 파생 이미지가 없는 스테이지는 기존 원본으로 안전하게 폴백한다.
        Sprite portraitSprite = (stage == 3
                                ? Resources.Load<Sprite>("UI/StageSelect/StageSelect_Stage3A")
                                : null)
                             ?? Resources.Load<Sprite>($"UI/StageSelect/StageSelect_Stage{stage}")
                             ?? Resources.Load<Sprite>($"Portraits/Stage{stage}/Stage{stage}_HP3");
        if (portraitSprite != null)
        {
            var portraitGo = new GameObject("Portrait");
            portraitGo.transform.SetParent(portraitPlate.transform, false);
            var portraitRt = portraitGo.AddComponent<RectTransform>();
            portraitRt.anchorMin = Vector2.zero;
            portraitRt.anchorMax = Vector2.one;
            portraitRt.offsetMin = new Vector2(5f, 5f);
            portraitRt.offsetMax = new Vector2(-5f, -5f);
            var portrait = portraitGo.AddComponent<Image>();
            portrait.sprite = portraitSprite;
            portrait.preserveAspect = true;
            portrait.color = Color.white;
        }
        else
        {
            var stageMark = MakeText(portraitPlate.transform, "PortraitPlaceholder",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                $"0{stage}", 84, new Color(info.color.r, info.color.g, info.color.b, 0.28f), TextAnchor.MiddleCenter);
            stageMark.font = UITheme.DisplayFont;
        }

        // ── 캐릭터 이름 ───────────────────────────────────────────────────
        MakeText(card.transform, "CharName",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(128f, 112f), new Vector2(188, 64),
            info.name, 31, UITheme.FrostText, TextAnchor.MiddleCenter);

        // ── 스킬 설명 ─────────────────────────────────────────────────────
        MakeText(card.transform, "Skills",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(128f, -2f), new Vector2(188, 158),
            info.skills, 20, UITheme.MutedText, TextAnchor.MiddleCenter);

        var record = MakeText(card.transform, "StageRecords",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -167f), new Vector2(430f, 52f),
            "", 19, UITheme.SpellGold, TextAnchor.MiddleCenter);
        record.raycastTarget = false;
        stageRecords[stage - 1] = record;

        // ── 시작 버튼 ─────────────────────────────────────────────────────
        var startBtn = MakeButton(card.transform, "StartBtn",
            new Vector2(0.5f, 0f), new Vector2(0, 54), new Vector2(430, 94));
        SetBtnStyle(startBtn, $"스테이지 {stage} 시작", info.color);
        startBtn.onClick.AddListener(() => StartFromStage(selectedStage));
        startBtns[stage - 1] = startBtn;

        // ── 잠금 오버레이 (잠긴 스테이지에만 표시) ───────────────────────
        var lockGo = new GameObject("LockOverlay");
        lockGo.transform.SetParent(card.transform, false);
        var lrt2 = lockGo.AddComponent<RectTransform>();
        lrt2.anchorMin = Vector2.zero; lrt2.anchorMax = Vector2.one; lrt2.sizeDelta = Vector2.zero;
        lockGo.AddComponent<Image>().color = new Color(0f, 0f, 0.05f, 0.82f);

        // 잠금 배지 카드 (가운데)
        var badge = new GameObject("LockBadge");
        badge.transform.SetParent(lockGo.transform, false);
        var badgeRt = badge.AddComponent<RectTransform>();
        badgeRt.anchorMin = badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
        badgeRt.anchoredPosition = Vector2.zero;
        badgeRt.sizeDelta = new Vector2(330, 170);
        UITheme.ApplyCard(badge.AddComponent<Image>(), new Color(0.035f, 0.055f, 0.10f, 0.97f));

        MakeText(badge.transform, "LockText",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0, 28), new Vector2(250, 64),
            "LOCKED", 34, UITheme.SpellGold, TextAnchor.MiddleCenter);
        MakeText(badge.transform, "LockSub",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0, -28), new Vector2(250, 52),
            "이전 스테이지의 보스를\n클리어하면 해금됩니다", 22,
            new Color(0.65f, 0.65f, 0.75f), TextAnchor.MiddleCenter);
        lockOverlays[stage - 1] = lockGo;
    }

    public void Show()
    {
        RefreshLockState();
        panel.SetActive(true);
        ConnectNavigation();
        MenuFocusOutline.Select(GetDefaultFocus());
        AudioManager.Instance?.PlayBGM("BGM_StageSelect");
    }

    public void Hide()
    {
        MenuFocusOutline.ClearWithin(panel);
        panel.SetActive(false);
    }

    private void GoBack()
    {
        Hide();
        TitleScreen.Instance?.Show();
    }

    private void ConnectNavigation()
    {
        firstUnlockedButton = FindUnlockedButton(0, 1);
        var defaultFocus = GetDefaultFocus();
        MenuFocusOutline.Connect(backButton, down: defaultFocus == backButton ? null : defaultFocus, cancel: GoBack);

        for (int i = 0; i < startBtns.Length; i++)
        {
            var stageButton = startBtns[i];
            if (!MenuFocusOutline.CanSelect(stageButton)) continue;
            MenuFocusOutline.Connect(stageButton, up: backButton, left: FindUnlockedButton(i - 1, -1),
                right: FindUnlockedButton(i + 1, 1), cancel: GoBack, selected: () => RememberStageFocus(stageButton));
        }
    }

    private Button GetDefaultFocus() => MenuFocusOutline.CanSelect(lastStageButton)
        ? lastStageButton
        : firstUnlockedButton != null ? firstUnlockedButton : backButton;

    private Button FindUnlockedButton(int start, int direction)
    {
        for (int i = start; i >= 0 && i < startBtns.Length; i += direction)
            if (MenuFocusOutline.CanSelect(startBtns[i])) return startBtns[i];
        return null;
    }

    private void RememberStageFocus(Button stageButton)
    {
        lastStageButton = stageButton;
        var navigation = backButton.navigation;
        navigation.selectOnDown = stageButton;
        backButton.navigation = navigation;
    }

    /// <summary>PlayerPrefs에서 잠금 상태를 읽어 카드 UI를 갱신</summary>
    private void RefreshLockState()
    {
        bool showImages = CheatManager.Instance != null && CheatManager.Instance.ShowSensitiveImages;

        for (int i = 0; i < 3; i++)
        {
            int  stage    = i + 1;
            bool unlocked = ProgressManager.IsStageUnlocked(stage);

            if (startBtns[i]    != null) startBtns[i].interactable    = unlocked;
            if (cardBtns[i]     != null) cardBtns[i].interactable     = unlocked;
            if (lockOverlays[i] != null) lockOverlays[i].SetActive(!unlocked);

            int first = ProgressManager.GetBestMapTurns(stage, 1);
            int second = ProgressManager.GetBestMapTurns(stage, 2);
            int boss = ProgressManager.GetBestMapTurns(stage, 3);
            bool hasRecord = unlocked && (first > 0 || second > 0 || boss > 0);
            stageRecords[i].gameObject.SetActive(hasRecord);
            if (hasRecord)
                stageRecords[i].text = $"최단 기록  ·  1맵 {FormatTurns(first)}  /  2맵 {FormatTurns(second)}  /  보스 {FormatTurns(boss)}";

            // 이미지: 해금 + ShowSensitiveImages 모두 충족해야 표시
            if (stageImgs[i] != null && stageImgs[i].sprite != null)
            {
                if (!unlocked || !showImages)
                    stageImgs[i].color = Color.clear;
                else
                    stageImgs[i].color = new Color(1f, 1f, 1f, 0.28f);
            }

        }
    }

    private static string FormatTurns(int turns) => turns > 0 ? $"{turns}턴" : "–";

    private void StartFromStage(int stage)
    {
        if (!panel.activeInHierarchy || !ProgressManager.IsStageUnlocked(stage)) return;
        RememberStageFocus(startBtns[stage - 1]);
        Hide();
        // 인트로 풍경 패닝 연출 후 게임 시작 (SpecialSceneController 내부에서 StartGame 호출)
        SpecialSceneController.Instance?.ShowStageIntro(stage);
    }

    // ── 헬퍼 ─────────────────────────────────────────────────────────────
    private Sprite LoadStageImage(int stage)
    {
        return UnitSpriteCache.LoadSprite($"Stage/Stage{stage}/Landscape_{stage}");
    }

    private void SetBtnStyle(Button btn, string label, Color color)
    {
        UITheme.SetButtonAccent(btn.GetComponent<Image>(), color);
        btn.GetComponentInChildren<Text>().text = label;
    }

    private Button MakeButton(Transform parent, string name,
        Vector2 anchor, Vector2 anchoredPos, Vector2 size)
    {
        var go  = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = anchoredPos; rt.sizeDelta = size;
        go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        UITheme.PrepareButton(btn, UITheme.CardSoft);

        var lgo = new GameObject("Label");
        lgo.transform.SetParent(go.transform, false);
        var lrt = lgo.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(34f, 12f); lrt.offsetMax = new Vector2(-34f, -12f);
        var txt = lgo.AddComponent<Text>();
        txt.fontSize  = 27; txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.font      = UITheme.BodyFont;
        txt.resizeTextForBestFit = true;
        txt.resizeTextMinSize = 17;
        txt.resizeTextMaxSize = 27;
        UITheme.StyleText(txt, true);
        return btn;
    }

    private Text MakeText(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta,
        string content, int fontSize, Color color, TextAnchor alignment)
    {
        var go  = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos; rt.sizeDelta = sizeDelta;
        var txt = go.AddComponent<Text>();
        txt.text      = content;   txt.fontSize = fontSize;
        txt.color     = color;     txt.alignment = alignment;
        txt.font      = UITheme.BodyFont;
        txt.supportRichText = true;
        UITheme.StyleText(txt, fontSize >= 30);
        return txt;
    }
}
