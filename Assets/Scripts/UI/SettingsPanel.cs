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
    private Slider     bgmSlider;
    private Slider     sfxSlider;
    private Text       bgmValText;
    private Text       sfxValText;
    private Button     displayModeButton;
    private Text       displayModeText;
    private Button     uiScaleButton;
    private Text       uiScaleText;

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
        panel.AddComponent<Button>().onClick.AddListener(() => { }); // 빈 버튼으로 레이캐스트 차단

        // ── 카드 ──────────────────────────────────────────────────────────
        var card = new GameObject("Card");
        card.transform.SetParent(panel.transform, false);
        var crt = card.AddComponent<RectTransform>();
        crt.anchorMin        = new Vector2(0.5f, 0.5f);
        crt.anchorMax        = new Vector2(0.5f, 0.5f);
        crt.anchoredPosition = Vector2.zero;
        crt.sizeDelta        = new Vector2(760f, 720f);
        UITheme.ApplyCard(card.AddComponent<Image>(), new Color(0.035f, 0.085f, 0.12f, 0.99f));

        // ── 제목 ──────────────────────────────────────────────────────────
        MakeLabel(card.transform, "Title",
            new Vector2(0f, 296f), new Vector2(680f, 72f),
            "화면과 사운드", 46, UITheme.FrostText);

        MakeLabel(card.transform, "Subtitle",
            new Vector2(0f, 252f), new Vector2(680f, 40f),
            "플레이 중에도 언제든 변경할 수 있습니다", 23, UITheme.MutedText);

        // ── 구분선 ────────────────────────────────────────────────────────
        var divider = new GameObject("Divider");
        divider.transform.SetParent(card.transform, false);
        var drt = divider.AddComponent<RectTransform>();
        drt.anchorMin        = new Vector2(0.5f, 0.5f);
        drt.anchorMax        = new Vector2(0.5f, 0.5f);
        drt.anchoredPosition = new Vector2(0f, 224f);
        drt.sizeDelta        = new Vector2(650f, 3f);
        divider.AddComponent<Image>().color = new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.38f);

        // ── BGM 행 ────────────────────────────────────────────────────────
        MakeLabel(card.transform, "BGMLabel",
            new Vector2(-280f, 158f), new Vector2(140f, 44f),
            "배경 음악", 29, UITheme.MutedText);

        bgmSlider = MakeSlider(card.transform, "BGMSlider",
            new Vector2(25f, 158f), new Vector2(390f, 46f),
            AudioManager.Instance != null ? AudioManager.Instance.BGMVolume : 0.8f,
            v =>
            {
                AudioManager.Instance?.SetBGMVolume(v);
                if (bgmValText != null) bgmValText.text = Mathf.RoundToInt(v * 100) + "%";
            });

        bgmValText = MakeLabel(card.transform, "BGMVal",
            new Vector2(310f, 158f), new Vector2(90f, 44f),
            Mathf.RoundToInt((AudioManager.Instance != null ? AudioManager.Instance.BGMVolume : 0.8f) * 100) + "%",
            25, UITheme.FrostText);

        // ── SFX 행 ────────────────────────────────────────────────────────
        MakeLabel(card.transform, "SFXLabel",
            new Vector2(-280f, 72f), new Vector2(140f, 44f),
            "효과음", 29, UITheme.MutedText);

        sfxSlider = MakeSlider(card.transform, "SFXSlider",
            new Vector2(25f, 72f), new Vector2(390f, 46f),
            AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f,
            v =>
            {
                AudioManager.Instance?.SetSFXVolume(v);
                if (sfxValText != null) sfxValText.text = Mathf.RoundToInt(v * 100) + "%";
            });

        sfxValText = MakeLabel(card.transform, "SFXVal",
            new Vector2(310f, 72f), new Vector2(90f, 44f),
            Mathf.RoundToInt((AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f) * 100) + "%",
            25, UITheme.FrostText);

        // ── 화면 모드 행 ──────────────────────────────────────────────────
        MakeLabel(card.transform, "DisplayLabel",
            new Vector2(-270f, -28f), new Vector2(160f, 48f),
            "화면 모드", 29, UITheme.MutedText);

        var displayGo = new GameObject("DisplayModeButton");
        displayGo.transform.SetParent(card.transform, false);
        var displayRt = displayGo.AddComponent<RectTransform>();
        displayRt.anchorMin = displayRt.anchorMax = new Vector2(0.5f, 0.5f);
        displayRt.anchoredPosition = new Vector2(96f, -28f);
        displayRt.sizeDelta = new Vector2(420f, 62f);
        displayGo.AddComponent<Image>();
        displayModeButton = displayGo.AddComponent<Button>();
        UITheme.PrepareButton(displayModeButton, new Color(0.26f, 0.46f, 0.58f));
        displayModeButton.onClick.AddListener(ToggleDisplayMode);
        displayModeText = MakeLabel(displayGo.transform, "DisplayModeLabel",
            Vector2.zero, Vector2.zero, "", 27, UITheme.FrostText, true);
        RefreshDisplayModeLabel();

        // ── UI 크기 행 ────────────────────────────────────────────────────
        MakeLabel(card.transform, "UIScaleLabel",
            new Vector2(-270f, -116f), new Vector2(160f, 48f),
            "UI 크기", 29, UITheme.MutedText);

        var uiScaleGo = new GameObject("UIScaleButton");
        uiScaleGo.transform.SetParent(card.transform, false);
        var uiScaleRt = uiScaleGo.AddComponent<RectTransform>();
        uiScaleRt.anchorMin = uiScaleRt.anchorMax = new Vector2(0.5f, 0.5f);
        uiScaleRt.anchoredPosition = new Vector2(96f, -116f);
        uiScaleRt.sizeDelta = new Vector2(420f, 62f);
        uiScaleGo.AddComponent<Image>();
        uiScaleButton = uiScaleGo.AddComponent<Button>();
        UITheme.PrepareButton(uiScaleButton, new Color(0.20f, 0.54f, 0.60f));
        uiScaleButton.onClick.AddListener(CycleUIScale);
        uiScaleText = MakeLabel(uiScaleGo.transform, "UIScaleValue",
            Vector2.zero, Vector2.zero, UITheme.UIScaleLabel, 27, UITheme.FrostText, true);

        MakeLabel(card.transform, "DisplayHint",
            new Vector2(22f, -166f), new Vector2(600f, 34f),
            "작은 글씨가 불편하면 UI 크기를 한 단계 올려보세요", 21, UITheme.MutedText);

        MakeLabel(card.transform, "ScreenshotHint",
            new Vector2(22f, -207f), new Vector2(600f, 34f),
            "F12 스크린샷  ·  프로젝트 > Screenshots", 20,
            new Color(0.48f, 0.72f, 0.78f));

        // ── 닫기 버튼 ─────────────────────────────────────────────────────
        var closeGo = new GameObject("CloseBtn");
        closeGo.transform.SetParent(card.transform, false);
        var closert = closeGo.AddComponent<RectTransform>();
        closert.anchorMin        = new Vector2(0.5f, 0.5f);
        closert.anchorMax        = new Vector2(0.5f, 0.5f);
        closert.anchoredPosition = new Vector2(0f, -286f);
        closert.sizeDelta        = new Vector2(320f, 72f);
        closeGo.AddComponent<Image>().color = new Color(0.28f, 0.28f, 0.38f);
        var closeBtn = closeGo.AddComponent<Button>();
        UITheme.PrepareButton(closeBtn, new Color(0.24f, 0.48f, 0.56f));
        closeBtn.onClick.AddListener(Hide);
        MakeLabel(closeGo.transform, "CloseLbl",
            Vector2.zero, Vector2.zero,
            "설정 닫기   [Esc]", 29, Color.white, true);

        panel.SetActive(false);
    }

    public void Show()
    {
        if (AudioManager.Instance != null)
        {
            if (bgmSlider != null)
            {
                bgmSlider.value = AudioManager.Instance.BGMVolume;
                if (bgmValText != null) bgmValText.text = Mathf.RoundToInt(AudioManager.Instance.BGMVolume * 100) + "%";
            }
            if (sfxSlider != null)
            {
                sfxSlider.value = AudioManager.Instance.SFXVolume;
                if (sfxValText != null) sfxValText.text = Mathf.RoundToInt(AudioManager.Instance.SFXVolume * 100) + "%";
            }
        }
        panel.SetActive(true);
    }

    public void Hide() => panel.SetActive(false);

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

    private void Update()
    {
        if (panel == null || !panel.activeSelf) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            escapeConsumedFrame = Time.frameCount;
            Hide();
        }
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
