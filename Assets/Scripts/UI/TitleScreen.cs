using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 홈/타이틀 화면 — 게임 시작 전 전체화면 오버레이
/// </summary>
public class TitleScreen : MonoBehaviour
{
    public static TitleScreen Instance { get; private set; }

    private GameObject panel;
    private Button startButton;
    private Selectable lastFocusedButton;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Update()
    {
        if (panel == null || !panel.activeInHierarchy || SettingsPanel.IsOpen || HowToPlayPanel.IsOpen) return;

        var current = MenuFocusOutline.Current;
        if (MenuFocusOutline.IsWithin(current, panel))
            lastFocusedButton = current;
        else if (!MenuFocusOutline.CanSelect(current))
            RestoreFocus();
    }

    public void Build(Canvas canvas)
    {
        panel = new GameObject("TitlePanel");
        panel.transform.SetParent(canvas.transform, false);

        // ── 전체화면 배경 ─────────────────────────────────────────────────
        var rt = panel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;

        var bg = panel.AddComponent<Image>();
        UITheme.ApplyScreen(bg);

        BuildBackdrop(panel.transform);

        MakeText(panel.transform, "Eyebrow",
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(397f, 270f), new Vector2(650f, 48f),
            "고양이 마법 전술", 27, UITheme.RuneCyan, TextAnchor.MiddleLeft);

        // ── 제목 텍스트 ───────────────────────────────────────────────────
        var titleText = MakeText(panel.transform, "Title",
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(397f, 100f), new Vector2(650f, 290f),
            "MAGIC\nCATS",
            112, UITheme.FrostText, TextAnchor.MiddleLeft);
        titleText.font = UITheme.DisplayFont;

        // ── 서브타이틀 ────────────────────────────────────────────────────
        MakeText(panel.transform, "Subtitle",
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(397f, -85f), new Vector2(650f, 70f),
            "고양이 마법사를 움직여 전장을 돌파하세요.\n적과 함정에 숨은 그림을 찾을 수 있어요.",
            25, UITheme.MutedText, TextAnchor.MiddleLeft);

        // ── 조작 안내 ─────────────────────────────────────────────────────
        MakeText(panel.transform, "Controls",
            new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(397f, 78f), new Vector2(650f, 46f),
            "↑ / ↓ · Enter    /    방향 패드 · A/×",
            22, UITheme.MutedText, TextAnchor.MiddleLeft);

        // ── 게임 시작 버튼 ────────────────────────────────────────────────
        var btnGo = new GameObject("StartButton");
        btnGo.transform.SetParent(panel.transform, false);
        var brt = btnGo.AddComponent<RectTransform>();
        brt.anchorMin = new Vector2(1f, 0.5f);
        brt.anchorMax = new Vector2(1f, 0.5f);
        brt.anchoredPosition = new Vector2(-360f, 180f);
        brt.sizeDelta = new Vector2(430f, 104f);
        var btnImg = btnGo.AddComponent<Image>();
        btnImg.color = new Color(0.2f, 0.5f, 0.95f);
        var btn = btnGo.AddComponent<Button>();
        startButton = btn;
        UITheme.PrepareButton(btn, UITheme.RuneCyan);
        AtlasUI.Surface(btnImg, AtlasUI.Shape.Tab, AtlasUI.Paper);
        btn.onClick.AddListener(OnStartClicked);
        var startLabel = MakeText(btnGo.transform, "StartLabel",
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            "게임 시작", 34, AtlasUI.Ink, TextAnchor.MiddleCenter);
        startLabel.GetComponent<Shadow>().enabled = false;
        UITheme.FitButtonLabel(startLabel, 22, 34, 36f, 12f);

        // ── 갤러리 버튼 ───────────────────────────────────────────────────
        var galGo = new GameObject("GalleryButton");
        galGo.transform.SetParent(panel.transform, false);
        var grt = galGo.AddComponent<RectTransform>();
        grt.anchorMin = new Vector2(1f, 0.5f);
        grt.anchorMax = new Vector2(1f, 0.5f);
        grt.anchoredPosition = new Vector2(-360f, 70f);
        grt.sizeDelta = new Vector2(430f, 88f);
        var galImg = galGo.AddComponent<Image>();
        galImg.color = new Color(0.45f, 0.25f, 0.65f);
        var galBtn = galGo.AddComponent<Button>();
        UITheme.PrepareButton(galBtn, new Color(0.42f, 0.34f, 0.68f));
        AtlasUI.Surface(galImg, AtlasUI.Shape.Tab, new Color(0.37f, 0.29f, 0.20f));
        galBtn.onClick.AddListener(() => { Hide(); GalleryScreen.Instance?.Show(); });
        var galleryLabel = MakeText(galGo.transform, "GalleryLabel",
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            "그림 모음", 29, Color.white, TextAnchor.MiddleCenter);
        UITheme.FitButtonLabel(galleryLabel, 20, 29, 34f, 10f);

        // ── 게임 방법 버튼 ───────────────────────────────────────────────
        var guideGo = new GameObject("HowToPlayButton");
        guideGo.transform.SetParent(panel.transform, false);
        var guideRt = guideGo.AddComponent<RectTransform>();
        guideRt.anchorMin = guideRt.anchorMax = new Vector2(1f, 0.5f);
        guideRt.anchoredPosition = new Vector2(-360f, -30f);
        guideRt.sizeDelta = new Vector2(430f, 82f);
        guideGo.AddComponent<Image>();
        var guideBtn = guideGo.AddComponent<Button>();
        UITheme.PrepareButton(guideBtn, new Color(0.20f, 0.42f, 0.54f));
        AtlasUI.Surface(guideBtn.image, AtlasUI.Shape.Tab, new Color(0.21f, 0.30f, 0.25f));
        guideBtn.onClick.AddListener(() => HowToPlayPanel.Instance?.Show());
        var guideLabel = MakeText(guideGo.transform, "HowToPlayLabel",
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            "게임 방법", 27, Color.white, TextAnchor.MiddleCenter);
        UITheme.FitButtonLabel(guideLabel, 19, 27, 34f, 10f);

        // ── 설정 버튼 ─────────────────────────────────────────────────────
        var settGo = new GameObject("SettingsButton");
        settGo.transform.SetParent(panel.transform, false);
        var srt = settGo.AddComponent<RectTransform>();
        srt.anchorMin = new Vector2(1f, 0.5f);
        srt.anchorMax = new Vector2(1f, 0.5f);
        srt.anchoredPosition = new Vector2(-360f, -130f);
        srt.sizeDelta = new Vector2(430f, 82f);
        var settImg = settGo.AddComponent<Image>();
        settImg.color = new Color(0.22f, 0.35f, 0.45f);
        var settBtn = settGo.AddComponent<Button>();
        UITheme.PrepareButton(settBtn, new Color(0.24f, 0.48f, 0.56f));
        AtlasUI.Surface(settImg, AtlasUI.Shape.Tab, new Color(0.29f, 0.25f, 0.19f));
        settBtn.onClick.AddListener(() => SettingsPanel.Instance?.Show());
        var settingsLabel = MakeText(settGo.transform, "SettingsLabel",
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            "설정", 29, Color.white, TextAnchor.MiddleCenter);
        UITheme.FitButtonLabel(settingsLabel, 20, 29, 34f, 10f);

        // ── 게임 종료 버튼 ────────────────────────────────────────────────
        var quitGo = new GameObject("QuitButton");
        quitGo.transform.SetParent(panel.transform, false);
        var qrt = quitGo.AddComponent<RectTransform>();
        qrt.anchorMin = new Vector2(1f, 0.5f);
        qrt.anchorMax = new Vector2(1f, 0.5f);
        qrt.anchoredPosition = new Vector2(-360f, -230f);
        qrt.sizeDelta = new Vector2(430f, 82f);
        var quitImg = quitGo.AddComponent<Image>();
        quitImg.color = new Color(0.45f, 0.12f, 0.12f);
        var quitBtn = quitGo.AddComponent<Button>();
        UITheme.PrepareButton(quitBtn, new Color(0.42f, 0.16f, 0.18f));
        AtlasUI.Surface(quitImg, AtlasUI.Shape.Tab, new Color(0.37f, 0.21f, 0.16f));
        quitBtn.onClick.AddListener(() => Application.Quit());
        var quitLabel = MakeText(quitGo.transform, "QuitLabel",
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            "게임 종료", 29, Color.white, TextAnchor.MiddleCenter);
        UITheme.FitButtonLabel(quitLabel, 20, 29, 34f, 10f);

        MenuFocusOutline.Connect(btn, down: galBtn);
        MenuFocusOutline.Connect(galBtn, up: btn, down: guideBtn);
        MenuFocusOutline.Connect(guideBtn, up: galBtn, down: settBtn);
        MenuFocusOutline.Connect(settBtn, up: guideBtn, down: quitBtn);
        MenuFocusOutline.Connect(quitBtn, up: settBtn);

        Show();
    }

    private static void BuildBackdrop(Transform parent)
    {
        Sprite landscape = UnitSpriteCache.LoadSprite("Stage/Stage1/Landscape_1");
        if (landscape == null) return;

        var artwork = new GameObject("TitleLandscape", typeof(RectTransform), typeof(Image));
        artwork.transform.SetParent(parent, false);
        var image = artwork.GetComponent<Image>();
        image.sprite = landscape;
        image.color = new Color(0.56f, 0.63f, 0.70f);
        image.raycastTarget = false;
        var fit = artwork.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = landscape.rect.width / landscape.rect.height;
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
    }

    private void OnStartClicked()
    {
        Hide();
        StageSelectScreen.Instance?.Show();
    }

    // 외부에서 타이틀로 돌아올 때 사용
    public void Show()
    {
        panel.SetActive(true);
        RestoreFocus();
        AudioManager.Instance?.PlayBGM("BGM_Title");
    }

    public void Hide()
    {
        var current = MenuFocusOutline.Current;
        if (MenuFocusOutline.IsWithin(current, panel))
            lastFocusedButton = current;
        MenuFocusOutline.ClearWithin(panel);
        panel.SetActive(false);
    }

    private void RestoreFocus() => MenuFocusOutline.Select(
        MenuFocusOutline.CanSelect(lastFocusedButton) ? lastFocusedButton : startButton);

    // ── 헬퍼 ─────────────────────────────────────────────────────────────
    private Text MakeText(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax,
        Vector2 anchoredPos, Vector2 sizeDelta,
        string content, int fontSize, Color color, TextAnchor alignment)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin        = anchorMin;
        rt.anchorMax        = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta        = sizeDelta;
        var txt = go.AddComponent<Text>();
        txt.text      = content;
        txt.fontSize  = fontSize;
        txt.color     = color;
        txt.alignment = alignment;
        txt.font      = UITheme.BodyFont;
        txt.supportRichText = true;
        UITheme.StyleText(txt, fontSize >= 32);
        return txt;
    }
}
