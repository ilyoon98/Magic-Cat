using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// 설정 패널 — TitleScreen에서 열림
/// BGM · SFX 볼륨 슬라이더
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    public static SettingsPanel Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;
    public static bool ConsumedEscapeThisFrame => escapeConsumedFrame == Time.frameCount;

    private GameObject panel;
    private Selectable returnSelection;
    private Slider     bgmSlider;
    private Slider     sfxSlider;
    private Text       bgmValText;
    private Text       sfxValText;
    private Button     displayModeButton;
    private Text       displayModeText;
    private Button     uiScaleButton;
    private Text       uiScaleText;
    private Button     vfxDensityButton;
    private Text       vfxDensityText;
    private Button     cameraShakeButton;
    private Text       cameraShakeText;
    private Button     flashButton;
    private Text       flashText;
    private Button     hitStopButton;
    private Text       hitStopText;

    private const string FULLSCREEN_KEY = "DisplayFullscreen";
    private static int escapeConsumedFrame = -1;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        if (PlayerPrefs.HasKey(FULLSCREEN_KEY))
        {
            bool useFullscreen = PlayerPrefs.GetInt(FULLSCREEN_KEY, 1) == 1;
            Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            Screen.fullScreen = useFullscreen;
        }
    }

    public void Build(Transform canvasRoot)
    {
        // ── 전체화면 반투명 오버레이 ──────────────────────────────────────
        panel = new GameObject("SettingsPanel");
        panel.transform.SetParent(canvasRoot, false);
        var rt = panel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        panel.AddComponent<Image>().color = new Color(0.005f, 0.015f, 0.025f, 0.88f);

        // 클릭해도 아래로 통과하지 않게 버튼으로 막기
        panel.AddComponent<Button>().navigation = new Navigation { mode = Navigation.Mode.None };

        // ── 카드 ──────────────────────────────────────────────────────────
        var card = new GameObject("Card");
        card.transform.SetParent(panel.transform, false);
        var crt = card.AddComponent<RectTransform>();
        crt.anchorMin        = new Vector2(0.5f, 0.5f);
        crt.anchorMax        = new Vector2(0.5f, 0.5f);
        crt.anchoredPosition = Vector2.zero;
        crt.sizeDelta        = new Vector2(820f, 820f);
        card.AddComponent<Image>().color = new Color(0.035f, 0.065f, 0.095f, 1f);

        // ── 제목 ──────────────────────────────────────────────────────────
        MakeLabel(card.transform, "Title",
            new Vector2(0f, 346f), new Vector2(720f, 66f),
            "화면과 사운드", 46, UITheme.FrostText);

        MakeLabel(card.transform, "Subtitle",
            new Vector2(0f, 304f), new Vector2(720f, 36f),
            "플레이 중에도 언제든 변경할 수 있습니다", 23, UITheme.MutedText);

        // ── 구분선 ────────────────────────────────────────────────────────
        var divider = new GameObject("Divider");
        divider.transform.SetParent(card.transform, false);
        var drt = divider.AddComponent<RectTransform>();
        drt.anchorMin        = new Vector2(0.5f, 0.5f);
        drt.anchorMax        = new Vector2(0.5f, 0.5f);
        drt.anchoredPosition = new Vector2(0f, 274f);
        drt.sizeDelta        = new Vector2(700f, 3f);
        divider.AddComponent<Image>().color = new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.38f);

        // ── BGM 행 ────────────────────────────────────────────────────────
        MakeLabel(card.transform, "BGMLabel",
            new Vector2(-300f, 224f), new Vector2(150f, 42f),
            "배경 음악", 29, UITheme.MutedText);

        bgmSlider = MakeSlider(card.transform, "BGMSlider",
            new Vector2(25f, 224f), new Vector2(410f, 42f),
            AudioManager.Instance != null ? AudioManager.Instance.BGMVolume : 0.8f,
            v =>
            {
                AudioManager.Instance?.SetBGMVolume(v);
                if (bgmValText != null) bgmValText.text = Mathf.RoundToInt(v * 100) + "%";
            });

        bgmValText = MakeLabel(card.transform, "BGMVal",
            new Vector2(330f, 224f), new Vector2(90f, 42f),
            Mathf.RoundToInt((AudioManager.Instance != null ? AudioManager.Instance.BGMVolume : 0.8f) * 100) + "%",
            25, UITheme.FrostText);

        // ── SFX 행 ────────────────────────────────────────────────────────
        MakeLabel(card.transform, "SFXLabel",
            new Vector2(-300f, 164f), new Vector2(150f, 42f),
            "효과음", 29, UITheme.MutedText);

        sfxSlider = MakeSlider(card.transform, "SFXSlider",
            new Vector2(25f, 164f), new Vector2(410f, 42f),
            AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f,
            v =>
            {
                AudioManager.Instance?.SetSFXVolume(v);
                if (sfxValText != null) sfxValText.text = Mathf.RoundToInt(v * 100) + "%";
            });

        sfxValText = MakeLabel(card.transform, "SFXVal",
            new Vector2(330f, 164f), new Vector2(90f, 42f),
            Mathf.RoundToInt((AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f) * 100) + "%",
            25, UITheme.FrostText);

        // ── 화면 모드 행 ──────────────────────────────────────────────────
        MakeLabel(card.transform, "DisplayLabel",
            new Vector2(-290f, 94f), new Vector2(180f, 44f),
            "화면 모드", 29, UITheme.MutedText);

        var displayGo = new GameObject("DisplayModeButton");
        displayGo.transform.SetParent(card.transform, false);
        var displayRt = displayGo.AddComponent<RectTransform>();
        displayRt.anchorMin = displayRt.anchorMax = new Vector2(0.5f, 0.5f);
        displayRt.anchoredPosition = new Vector2(110f, 94f);
        displayRt.sizeDelta = new Vector2(450f, 58f);
        displayGo.AddComponent<Image>();
        displayModeButton = displayGo.AddComponent<Button>();
        UITheme.PrepareButton(displayModeButton, new Color(0.26f, 0.46f, 0.58f));
        displayModeButton.onClick.AddListener(ToggleDisplayMode);
        displayModeText = MakeLabel(displayGo.transform, "DisplayModeLabel",
            Vector2.zero, Vector2.zero, "", 27, UITheme.FrostText, true);
        RefreshDisplayModeLabel();

        // ── UI 크기 행 ────────────────────────────────────────────────────
        MakeLabel(card.transform, "UIScaleLabel",
            new Vector2(-290f, 29f), new Vector2(180f, 44f),
            "UI 크기", 29, UITheme.MutedText);

        var uiScaleGo = new GameObject("UIScaleButton");
        uiScaleGo.transform.SetParent(card.transform, false);
        var uiScaleRt = uiScaleGo.AddComponent<RectTransform>();
        uiScaleRt.anchorMin = uiScaleRt.anchorMax = new Vector2(0.5f, 0.5f);
        uiScaleRt.anchoredPosition = new Vector2(110f, 29f);
        uiScaleRt.sizeDelta = new Vector2(450f, 58f);
        uiScaleGo.AddComponent<Image>();
        uiScaleButton = uiScaleGo.AddComponent<Button>();
        UITheme.PrepareButton(uiScaleButton, new Color(0.20f, 0.54f, 0.60f));
        uiScaleButton.onClick.AddListener(CycleUIScale);
        uiScaleText = MakeLabel(uiScaleGo.transform, "UIScaleValue",
            Vector2.zero, Vector2.zero, UITheme.UIScaleLabel, 27, UITheme.FrostText, true);

        MakeLabel(card.transform, "VFXDensityLabel",
            new Vector2(-290f, -36f), new Vector2(180f, 44f),
            "연출 밀도", 29, UITheme.MutedText);
        vfxDensityButton = MakeOptionButton(card.transform, "VFXDensityButton",
            new Vector2(110f, -36f), new Color(0.48f, 0.30f, 0.66f), CycleVfxDensity,
            out vfxDensityText);

        MakeLabel(card.transform, "CameraShakeLabel",
            new Vector2(-290f, -101f), new Vector2(180f, 44f),
            "화면 흔들림", 29, UITheme.MutedText);
        cameraShakeButton = MakeOptionButton(card.transform, "CameraShakeButton",
            new Vector2(110f, -101f), new Color(0.46f, 0.32f, 0.54f), ToggleCameraShake,
            out cameraShakeText);

        MakeLabel(card.transform, "FlashLabel",
            new Vector2(-290f, -166f), new Vector2(180f, 44f),
            "화면 번쩍임", 29, UITheme.MutedText);
        flashButton = MakeOptionButton(card.transform, "FlashButton",
            new Vector2(110f, -166f), new Color(0.38f, 0.42f, 0.58f), ToggleFlash,
            out flashText);

        MakeLabel(card.transform, "HitStopLabel",
            new Vector2(-290f, -231f), new Vector2(180f, 44f),
            "타격 정지", 29, UITheme.MutedText);
        hitStopButton = MakeOptionButton(card.transform, "HitStopButton",
            new Vector2(110f, -231f), new Color(0.50f, 0.34f, 0.42f), ToggleHitStop,
            out hitStopText);

        MakeLabel(card.transform, "DisplayHint",
            new Vector2(22f, -282f), new Vector2(680f, 26f),
            "불편한 움직임이나 섬광은 플레이 중에도 바로 끌 수 있습니다", 20, UITheme.MutedText);

        MakeLabel(card.transform, "ScreenshotHint",
            new Vector2(22f, -312f), new Vector2(680f, 26f),
            "F12 스크린샷  ·  프로젝트 > Screenshots", 20,
            new Color(0.48f, 0.72f, 0.78f));

        // ── 닫기 버튼 ─────────────────────────────────────────────────────
        var closeGo = new GameObject("CloseBtn");
        closeGo.transform.SetParent(card.transform, false);
        var closert = closeGo.AddComponent<RectTransform>();
        closert.anchorMin        = new Vector2(0.5f, 0.5f);
        closert.anchorMax        = new Vector2(0.5f, 0.5f);
        closert.anchoredPosition = new Vector2(0f, -362f);
        closert.sizeDelta        = new Vector2(340f, 66f);
        closeGo.AddComponent<Image>().color = new Color(0.28f, 0.28f, 0.38f);
        var closeBtn = closeGo.AddComponent<Button>();
        UITheme.PrepareButton(closeBtn, new Color(0.24f, 0.48f, 0.56f));
        closeBtn.onClick.AddListener(Hide);
        MakeLabel(closeGo.transform, "CloseLbl",
            Vector2.zero, Vector2.zero,
            "설정 닫기   [Esc]", 29, Color.white, true);

        Selectable[] controls =
        {
            bgmSlider, sfxSlider, displayModeButton, uiScaleButton, vfxDensityButton,
            cameraShakeButton, flashButton, hitStopButton, closeBtn
        };
        for (int i = 0; i < controls.Length; i++)
            MenuFocusOutline.Connect(controls[i], up: i > 0 ? controls[i - 1] : null,
                down: i + 1 < controls.Length ? controls[i + 1] : null, cancel: Cancel);

        RefreshPresentationLabels();
        panel.SetActive(false);
    }

    public void Show()
    {
        if (!panel.activeSelf) returnSelection = MenuFocusOutline.Current;
        if (AudioManager.Instance != null)
        {
            if (bgmSlider != null)
            {
                bgmSlider.SetValueWithoutNotify(AudioManager.Instance.BGMVolume);
                if (bgmValText != null) bgmValText.text = Mathf.RoundToInt(AudioManager.Instance.BGMVolume * 100) + "%";
            }
            if (sfxSlider != null)
            {
                sfxSlider.SetValueWithoutNotify(AudioManager.Instance.SFXVolume);
                if (sfxValText != null) sfxValText.text = Mathf.RoundToInt(AudioManager.Instance.SFXVolume * 100) + "%";
            }
        }
        RefreshPresentationLabels();
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        MenuFocusOutline.Select(bgmSlider);
    }

    public void Hide()
    {
        if (!panel.activeSelf) return;
        MenuFocusOutline.ClearWithin(panel);
        panel.SetActive(false);
        MenuFocusOutline.Select(returnSelection);
        returnSelection = null;
    }

    private void ToggleDisplayMode()
    {
        bool useFullscreen = !Screen.fullScreen;
        Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
        Screen.fullScreen = useFullscreen;
        PlayerPrefs.SetInt(FULLSCREEN_KEY, useFullscreen ? 1 : 0);
        PlayerPrefs.Save();
        RefreshDisplayModeLabel();
    }

    private void RefreshDisplayModeLabel()
    {
        if (displayModeText == null) return;
        displayModeText.text = Screen.fullScreen ? "전체 화면" : "창 모드";
    }

    private void CycleUIScale()
    {
        if (uiScaleText != null)
            uiScaleText.text = UITheme.CycleUIScale();
    }

    private void CycleVfxDensity()
    {
        CombatPresentationSettings.Density = (CombatPresentationSettings.Density + 1) % 3;
        RefreshPresentationLabels();
    }

    private void ToggleCameraShake()
    {
        CombatPresentationSettings.CameraShakeEnabled = !CombatPresentationSettings.CameraShakeEnabled;
        RefreshPresentationLabels();
    }

    private void ToggleFlash()
    {
        CombatPresentationSettings.FlashEnabled = !CombatPresentationSettings.FlashEnabled;
        RefreshPresentationLabels();
    }

    private void ToggleHitStop()
    {
        CombatPresentationSettings.HitStopEnabled = !CombatPresentationSettings.HitStopEnabled;
        RefreshPresentationLabels();
    }

    private void RefreshPresentationLabels()
    {
        if (vfxDensityText != null)
            vfxDensityText.text = $"{CombatPresentationSettings.DensityLabel}  ›";
        if (cameraShakeText != null)
            cameraShakeText.text = CombatPresentationSettings.CameraShakeEnabled ? "켜짐" : "꺼짐";
        if (flashText != null)
            flashText.text = CombatPresentationSettings.FlashEnabled ? "켜짐" : "꺼짐";
        if (hitStopText != null)
            hitStopText.text = CombatPresentationSettings.HitStopEnabled ? "켜짐" : "꺼짐";
    }

    private void Update()
    {
        if (panel == null || !panel.activeInHierarchy || HowToPlayPanel.IsOpen) return;

        var current = MenuFocusOutline.Current;
        if (MenuFocusOutline.IsWithin(current, panel) && MenuFocusOutline.CanSelect(current)) return;

        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Cancel();
        else
            MenuFocusOutline.Select(bgmSlider);
    }

    private void Cancel()
    {
        escapeConsumedFrame = Time.frameCount;
        Hide();
    }

    private Button MakeOptionButton(Transform parent, string name, Vector2 anchoredPos,
        Color accent, UnityEngine.Events.UnityAction onClick, out Text label)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(450f, 58f);
        go.AddComponent<Image>();
        var button = go.AddComponent<Button>();
        UITheme.PrepareButton(button, accent);
        button.onClick.AddListener(() => AudioManager.Instance?.PlaySFX("SFX_UI_Click"));
        button.onClick.AddListener(onClick);
        label = MakeLabel(go.transform, "Value", Vector2.zero, Vector2.zero,
            "", 26, UITheme.FrostText, true);
        return button;
    }

    // ── 슬라이더 빌더 ────────────────────────────────────────────────────
    private Slider MakeSlider(Transform parent, string name,
        Vector2 anchoredPos, Vector2 size, float initialValue,
        UnityEngine.Events.UnityAction<float> onChange)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin        = new Vector2(0.5f, 0.5f);
        rt.anchorMax        = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta        = size;

        // 배경 트랙
        var bgGo = new GameObject("Background");
        bgGo.transform.SetParent(go.transform, false);
        var bgRt = bgGo.AddComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0.3f);
        bgRt.anchorMax = new Vector2(1f, 0.7f);
        bgRt.sizeDelta = Vector2.zero;
        bgGo.AddComponent<Image>().color = new Color(0.10f, 0.17f, 0.22f);

        // Fill Area
        var fillArea = new GameObject("Fill Area");
        fillArea.transform.SetParent(go.transform, false);
        var faRt = fillArea.AddComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.3f);
        faRt.anchorMax = new Vector2(1f, 0.7f);
        faRt.offsetMin = new Vector2(4f,  0f);
        faRt.offsetMax = new Vector2(-12f, 0f);

        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(fillArea.transform, false);
        var fillRt = fillGo.AddComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.sizeDelta = Vector2.zero;
        var fillImg = fillGo.AddComponent<Image>();
        fillImg.color = UITheme.RuneCyan;

        // Handle Slide Area
        var handleArea = new GameObject("Handle Slide Area");
        handleArea.transform.SetParent(go.transform, false);
        var haRt = handleArea.AddComponent<RectTransform>();
        haRt.anchorMin = Vector2.zero;
        haRt.anchorMax = Vector2.one;
        haRt.offsetMin = new Vector2(8f,  0f);
        haRt.offsetMax = new Vector2(-8f, 0f);

        var handleGo = new GameObject("Handle");
        handleGo.transform.SetParent(handleArea.transform, false);
        var hRt = handleGo.AddComponent<RectTransform>();
        hRt.sizeDelta = new Vector2(28f, 0f);
        hRt.anchorMin = new Vector2(0f, 0.1f);
        hRt.anchorMax = new Vector2(0f, 0.9f);
        var handleImg = handleGo.AddComponent<Image>();
        handleImg.color = UITheme.FrostText;

        var slider = go.AddComponent<Slider>();
        slider.fillRect      = fillRt;
        slider.handleRect    = hRt;
        slider.targetGraphic = handleImg;
        slider.direction     = Slider.Direction.LeftToRight;
        slider.minValue      = 0f;
        slider.maxValue      = 1f;
        slider.value         = initialValue;
        slider.onValueChanged.AddListener(onChange);

        return slider;
    }

    // ── 레이블 헬퍼 (anchoredPosition 기반) ──────────────────────────────
    private Text MakeLabel(Transform parent, string name,
        Vector2 anchoredPos, Vector2 size,
        string content, int fontSize, Color color, bool stretch = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        if (stretch)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
        }
        else
        {
            rt.anchorMin        = new Vector2(0.5f, 0.5f);
            rt.anchorMax        = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta        = size;
        }
        var txt = go.AddComponent<Text>();
        txt.text      = content;
        txt.fontSize  = fontSize;
        txt.color     = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.font      = UITheme.BodyFont;
        UITheme.StyleText(txt, fontSize >= 28);
        if (stretch)
            UITheme.FitButtonLabel(txt, 17, fontSize, 32f, 10f);
        return txt;
    }
}

/// <summary>
/// 세 장짜리 간단한 게임 방법 페이지. Resources/Tutorial/Guide_01~03 이미지를 우선 사용하고,
/// 이미지가 없으면 같은 영역에 런타임 보드 도식을 표시한다.
/// </summary>
public class HowToPlayPanel : MonoBehaviour
{
    public static HowToPlayPanel Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;
    public static bool ConsumedEscapeThisFrame => escapeConsumedFrame == Time.frameCount;

    private GameObject panel;
    private Selectable returnSelection;
    private Image guideImage;
    private GameObject diagramRoot;
    private readonly Image[] diagramCells = new Image[24];
    private Image playerToken;
    private Image enemyToken;
    private Text diagramCaption;
    private Text eyebrowText;
    private Text titleText;
    private Text bodyText;
    private Text pageText;
    private readonly Button[] tabButtons = new Button[3];
    private Button closeButton;
    private int pageIndex = -1;
    private static int escapeConsumedFrame = -1;

    private static readonly string[] Eyebrows =
    {
        "TURN / TWO ACTIONS", "MAGIC / Q · E", "READ / ENEMY INTENT"
    };

    private static readonly string[] Titles =
    {
        "두 번 행동하고\n턴을 넘기세요",
        "스킬은 타일과\n방향을 선택합니다",
        "위험 신호를 먼저\n읽고 움직이세요"
    };

    private static readonly string[] Bodies =
    {
        "한 턴에 최대 두 번 행동합니다.\n\n키보드·마우스\nWASD / 방향키  이동\n마우스  목표 선택·확정\nSpace  턴 종료\n\n패드\n왼쪽 스틱 / 방향 패드  이동\n오른쪽 스틱  조준 · A/×  선택·확정\nX/□  턴 종료 · 메뉴 버튼  일시정지",
        "Q / E 또는 패드 LB·L1 / RB·R1로 스킬을 선택합니다. 조준 중에는 방향 패드로 목표를 옮길 수 있습니다.\n\n우클릭 / B·○  조준 취소\n\n흑마법은 벽 앞의 적을 관통합니다. 순간이동 후 마나탄을 쓰면 잔상도 발사하며, 두 경로가 같은 적에 겹치면 분홍색으로 표시됩니다.",
        "붉은 모서리  다음 적 턴 공격 범위\n! 숫자  예상 피해 · !!  강력한 공격\n즉사  체력과 관계없는 패배 공격\n\n청록 방패는 인형화 파동을 막습니다. 붉은 모서리가 함께 있으면 다른 적의 공격에 주의하세요.\n\n불꽃  화상 · 번개  전도 · 별  무력화"
    };

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void Build(Transform canvasRoot)
    {
        panel = new GameObject("HowToPlayPanel");
        panel.transform.SetParent(canvasRoot, false);
        var panelRt = panel.AddComponent<RectTransform>();
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = panelRt.offsetMax = Vector2.zero;
        panel.AddComponent<Image>().color = new Color(0.002f, 0.012f, 0.022f, 0.94f);
        panel.AddComponent<Button>().navigation = new Navigation { mode = Navigation.Mode.None };

        var card = new GameObject("FieldManualCard");
        card.transform.SetParent(panel.transform, false);
        var cardRt = card.AddComponent<RectTransform>();
        cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(1320f, 760f);
        card.AddComponent<Image>().color = new Color(0.025f, 0.065f, 0.092f, 1f);

        eyebrowText = MakeText(card.transform, "Eyebrow", new Vector2(-610f, 322f),
            new Vector2(1160f, 38f), "", 20, UITheme.RuneCyan, TextAnchor.MiddleLeft, true);
        MakeText(card.transform, "ManualMark", new Vector2(585f, 322f),
            new Vector2(100f, 38f), "전술 교본", 18, UITheme.MutedText, TextAnchor.MiddleRight, true);

        var divider = new GameObject("TopDivider");
        divider.transform.SetParent(card.transform, false);
        var dividerRt = divider.AddComponent<RectTransform>();
        dividerRt.anchorMin = dividerRt.anchorMax = new Vector2(0.5f, 0.5f);
        dividerRt.anchoredPosition = new Vector2(0f, 292f);
        dividerRt.sizeDelta = new Vector2(1220f, 3f);
        divider.AddComponent<Image>().color = new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.36f);

        var imageFrame = new GameObject("GuideImageFrame");
        imageFrame.transform.SetParent(card.transform, false);
        var frameRt = imageFrame.AddComponent<RectTransform>();
        frameRt.anchorMin = frameRt.anchorMax = new Vector2(0.5f, 0.5f);
        frameRt.anchoredPosition = new Vector2(-225f, -8f);
        frameRt.sizeDelta = new Vector2(790f, 530f);
        imageFrame.AddComponent<Image>().color = new Color(0.008f, 0.022f, 0.032f, 1f);

        var imageObject = new GameObject("GuideScreenshot");
        imageObject.transform.SetParent(imageFrame.transform, false);
        var imageRt = imageObject.AddComponent<RectTransform>();
        imageRt.anchorMin = new Vector2(0.025f, 0.035f);
        imageRt.anchorMax = new Vector2(0.975f, 0.965f);
        imageRt.offsetMin = imageRt.offsetMax = Vector2.zero;
        guideImage = imageObject.AddComponent<Image>();
        guideImage.preserveAspect = true;
        guideImage.raycastTarget = false;

        BuildDiagram(imageFrame.transform);

        titleText = MakeText(card.transform, "GuideTitle", new Vector2(420f, 164f),
            new Vector2(380f, 170f), "", 42, UITheme.FrostText, TextAnchor.MiddleLeft, true);
        bodyText = MakeText(card.transform, "GuideBody", new Vector2(420f, -76f),
            new Vector2(380f, 292f), "", 23, UITheme.MutedText, TextAnchor.UpperLeft, false);
        bodyText.lineSpacing = 1.15f;
        bodyText.resizeTextForBestFit = true;
        bodyText.resizeTextMinSize = 17;
        bodyText.resizeTextMaxSize = 23;

        pageText = MakeText(card.transform, "PageCount", new Vector2(420f, -260f),
            new Vector2(380f, 34f), "", 18, UITheme.RuneCyan, TextAnchor.MiddleLeft, true);

        string[] tabLabels = { "기본 전투", "스킬", "위험 신호" };
        for (int i = 0; i < tabButtons.Length; i++)
        {
            int captured = i;
            tabButtons[i] = MakeButton(card.transform, $"GuideTab{i + 1}",
                new Vector2(-420f + i * 210f, -330f), new Vector2(190f, 56f), tabLabels[i], 21);
            tabButtons[i].onClick.AddListener(() => SetPage(captured));
        }

        var previous = MakeButton(card.transform, "PreviousPage",
            new Vector2(330f, -330f), new Vector2(130f, 56f), "‹ 이전", 21);
        previous.onClick.AddListener(() => SetPage((pageIndex + 2) % 3));
        var next = MakeButton(card.transform, "NextPage",
            new Vector2(480f, -330f), new Vector2(130f, 56f), "다음 ›", 21);
        next.onClick.AddListener(() => SetPage((pageIndex + 1) % 3));
        closeButton = MakeButton(card.transform, "CloseGuide",
            new Vector2(590f, 330f), new Vector2(84f, 50f), "닫기", 18);
        closeButton.onClick.AddListener(Hide);

        for (int i = 0; i < tabButtons.Length; i++)
        {
            int captured = i;
            var left = tabButtons[(i + tabButtons.Length - 1) % tabButtons.Length];
            var right = tabButtons[(i + 1) % tabButtons.Length];
            MenuFocusOutline.Connect(tabButtons[i], up: closeButton, down: next, left: left, right: right,
                cancel: Cancel, selected: () => SetPage(captured));
        }
        MenuFocusOutline.Connect(previous, up: closeButton, right: next, cancel: Cancel);
        MenuFocusOutline.Connect(next, up: closeButton, left: previous, cancel: Cancel);
        MenuFocusOutline.Connect(closeButton, down: tabButtons[0], cancel: Cancel);

        SetPage(0);
        panel.SetActive(false);
    }

    public void Show(int initialPage = 0)
    {
        if (!panel.activeSelf) returnSelection = MenuFocusOutline.Current;
        SetPage(initialPage);
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        MenuFocusOutline.Select(tabButtons[pageIndex]);
    }

    public void Hide()
    {
        if (!panel.activeSelf) return;
        MenuFocusOutline.ClearWithin(panel);
        panel.SetActive(false);
        MenuFocusOutline.Select(returnSelection);
        returnSelection = null;
    }

    private void Update()
    {
        if (panel == null || !panel.activeInHierarchy) return;

        var current = MenuFocusOutline.Current;
        if (MenuFocusOutline.IsWithin(current, panel) && MenuFocusOutline.CanSelect(current)) return;

        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Cancel();
        else
            MenuFocusOutline.Select(tabButtons[pageIndex]);
    }

    private void Cancel()
    {
        escapeConsumedFrame = Time.frameCount;
        Hide();
    }

    private void SetPage(int index)
    {
        int nextPage = Mathf.Clamp(index, 0, tabButtons.Length - 1);
        if (pageIndex == nextPage || eyebrowText == null) return;
        pageIndex = nextPage;

        var navigation = closeButton.navigation;
        navigation.selectOnDown = tabButtons[pageIndex];
        closeButton.navigation = navigation;

        eyebrowText.text = Eyebrows[pageIndex];
        titleText.text = Titles[pageIndex];
        bodyText.text = Bodies[pageIndex];
        pageText.text = $"PAGE  0{pageIndex + 1} / 03";

        Sprite screenshot = UnitSpriteCache.LoadSprite($"Tutorial/Guide_0{pageIndex + 1}");
        guideImage.sprite = screenshot;
        guideImage.color = screenshot != null ? Color.white : Color.clear;
        diagramRoot.SetActive(screenshot == null);
        ConfigureDiagram(pageIndex);

        for (int i = 0; i < tabButtons.Length; i++)
        {
            Color accent = i == pageIndex ? UITheme.RuneCyan : new Color(0.18f, 0.27f, 0.34f);
            UITheme.SetButtonAccent(tabButtons[i].GetComponent<Image>(), accent);
        }
    }

    private void BuildDiagram(Transform parent)
    {
        diagramRoot = new GameObject("GuideFallbackDiagram");
        diagramRoot.transform.SetParent(parent, false);
        var rootRt = diagramRoot.AddComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = new Vector2(20f, 22f);
        rootRt.offsetMax = new Vector2(-20f, -22f);
        diagramRoot.AddComponent<Image>().color = new Color(0.015f, 0.040f, 0.055f, 1f);

        const float cell = 82f;
        const float gap = 10f;
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 6; x++)
        {
            int index = y * 6 + x;
            var tile = new GameObject($"DiagramTile_{x}_{y}");
            tile.transform.SetParent(diagramRoot.transform, false);
            var tileRt = tile.AddComponent<RectTransform>();
            tileRt.anchorMin = tileRt.anchorMax = new Vector2(0.5f, 0.5f);
            tileRt.anchoredPosition = CellPosition(x, y, cell, gap);
            tileRt.sizeDelta = new Vector2(cell, cell);
            diagramCells[index] = tile.AddComponent<Image>();
        }

        playerToken = MakeDiagramToken(diagramRoot.transform, "PlayerToken", new Color(0.28f, 0.78f, 1f));
        enemyToken = MakeDiagramToken(diagramRoot.transform, "EnemyToken", new Color(1f, 0.28f, 0.24f));
        diagramCaption = MakeText(diagramRoot.transform, "DiagramCaption", new Vector2(0f, -204f),
            new Vector2(690f, 42f), "", 20, UITheme.FrostText, TextAnchor.MiddleCenter, true);
    }

    private void ConfigureDiagram(int page)
    {
        if (diagramCells[0] == null) return;
        Color normal = new Color(0.14f, 0.19f, 0.22f, 1f);
        for (int i = 0; i < diagramCells.Length; i++) diagramCells[i].color = normal;

        int playerX = page == 2 ? 1 : 2;
        int playerY = 1;
        int enemyX = page == 1 ? 4 : 3;
        int enemyY = page == 2 ? 2 : 1;
        PlaceDiagramToken(playerToken, playerX, playerY);
        PlaceDiagramToken(enemyToken, enemyX, enemyY);

        if (page == 0)
        {
            SetDiagramCell(2, 0, new Color(0.22f, 0.52f, 0.72f));
            SetDiagramCell(1, 1, new Color(0.22f, 0.52f, 0.72f));
            SetDiagramCell(3, 1, new Color(0.48f, 0.24f, 0.24f));
            SetDiagramCell(2, 2, new Color(0.22f, 0.52f, 0.72f));
            diagramCaption.text = "푸른 칸으로 이동하고 적이 있는 방향으로 공격";
        }
        else if (page == 1)
        {
            for (int x = 1; x <= 5; x++) SetDiagramCell(x, 2, new Color(0.18f, 0.60f, 0.42f));
            for (int y = 0; y < 4; y++) SetDiagramCell(3, y, new Color(0.18f, 0.60f, 0.42f));
            diagramCaption.text = "Q · E를 누른 뒤 빛나는 방향이나 타일을 선택";
        }
        else
        {
            for (int x = 2; x < 6; x++) SetDiagramCell(x, 2, new Color(0.66f, 0.18f, 0.20f));
            SetDiagramCell(0, 0, new Color(0.12f, 0.52f, 0.58f));
            SetDiagramCell(1, 0, new Color(0.12f, 0.52f, 0.58f));
            diagramCaption.text = "붉은 공격 범위를 피하고 청록 안전지대로 이동";
        }
    }

    private static Vector2 CellPosition(int x, int y, float cell = 82f, float gap = 10f)
    {
        return new Vector2((x - 2.5f) * (cell + gap), (y - 1.5f) * (cell + gap) + 16f);
    }

    private void SetDiagramCell(int x, int y, Color color) => diagramCells[y * 6 + x].color = color;

    private static Image MakeDiagramToken(Transform parent, string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(58f, 58f);
        var image = go.AddComponent<Image>();
        image.sprite = UnitSpriteCache.CircleSprite;
        image.color = color;
        return image;
    }

    private static void PlaceDiagramToken(Image token, int x, int y)
    {
        token.rectTransform.anchoredPosition = CellPosition(x, y);
        token.transform.SetAsLastSibling();
    }

    private static Text MakeText(Transform parent, string name, Vector2 position, Vector2 size,
        string content, int fontSize, Color color, TextAnchor alignment, bool strong)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        var text = go.AddComponent<Text>();
        text.text = content;
        text.font = strong ? UITheme.StrongFont : UITheme.BodyFont;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.supportRichText = true;
        text.raycastTarget = false;
        UITheme.StyleText(text, strong);
        return text;
    }

    private static Button MakeButton(Transform parent, string name, Vector2 position, Vector2 size,
        string label, int fontSize)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        go.AddComponent<Image>();
        var button = go.AddComponent<Button>();
        UITheme.PrepareButton(button, new Color(0.18f, 0.27f, 0.34f));
        button.onClick.AddListener(() => AudioManager.Instance?.PlaySFX("SFX_UI_Click"));
        MakeText(go.transform, "Label", Vector2.zero, size, label, fontSize,
            UITheme.FrostText, TextAnchor.MiddleCenter, true);
        return button;
    }
}
