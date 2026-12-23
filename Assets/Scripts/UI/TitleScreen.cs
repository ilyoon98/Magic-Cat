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
    private Text galleryCount;
    private Selectable lastFocusedButton;
    private HomeMagic aurora, meteor, tide, twins, atlas;
    private float homeStarted;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Update()
    {
        if (panel == null || !panel.activeInHierarchy || SettingsPanel.IsOpen || HowToPlayPanel.IsOpen) return;

        int density = CombatPresentationSettings.Density;
        float elapsed = Time.unscaledTime - homeStarted;
        float sky = density == 0 ? -1 : Mathf.Repeat(elapsed, 4.8f);
        float cycle = density == 0 ? -1 : Mathf.Repeat(elapsed, density == 1 ? 7.2f : 5.6f);
        aurora.Sample(sky, 4.8f, density == 2 ? .84f : .64f);
        meteor.Sample(cycle - 1.6f, 1.08f);
        tide.Sample(cycle - .25f, 1.42f);
        twins.Sample(cycle - 2.15f, 1.52f);
        atlas.Sample(cycle - 3.94f, 1.58f);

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

        StarLayout.Backdrop(panel.transform, StageArt.Home);
        StarParticles.BuildAmbient(panel.transform);
        var page = StarLayout.Page(panel.transform);
        aurora = HomeMagic.Aurora(page);
        meteor = HomeMagic.Meteor(page);
        StarLayout.TextAt(page, "Eyebrow", -534, 438, 540, 60, "고양이 마법 전술", 28, StarLayout.Mint);
        BuildLogo(page);
        void Shadow(float x, float y, float width)
        {
            var shadow = StarLayout.Box(page, "Shadow", x, y, width, 72, new Color(.01f,.025f,.085f,.92f));
            shadow.sprite = UnitSpriteCache.SoftGlowSprite;
        }
        Shadow(35, -359, 326);
        Shadow(640, -359, 326);
        Shadow(326, -410, 410);
        twins = HomeMagic.Spell(StarLayout.Hero(page, 2, 35, -150, 3), 2);
        atlas = HomeMagic.Spell(StarLayout.Hero(page, 3, 640, -150, 3), 3);
        tide = HomeMagic.Spell(StarLayout.Hero(page, 1, 326, -136, 4), 1);
        startButton = StarLayout.Action(page, "StartButton", "게임 시작", -534, 2, 555, 97, 37, true);
        StarLayout.Icon(startButton.transform, AtlasUI.Shape.Spell, -230, 0, 34, BattlePixelStyle.Ink);
        var gallery = StarLayout.Action(page, "GalleryButton", "그림 모음", -534, -105, 555, 84, 30);
        galleryCount = StarLayout.Counter(gallery, 555);
        var guide = StarLayout.Action(page, "HowToPlayButton", "전술 교본", -534, -204, 555, 81, 28);
        var settings = StarLayout.Action(page, "SettingsButton", "설정", -534, -301, 555, 81, 28);
        var quit = StarLayout.Action(page, "QuitButton", "게임 종료", -534, -398, 555, 81, 28);
        var rows = new[] { startButton, gallery, guide, settings, quit };
        for (int i = 0; i < rows.Length; i++)
        {
            MenuSelectionMotion.BindTab(rows[i], compact: false);
            MenuFocusOutline.Connect(rows[i], up: i > 0 ? rows[i-1] : null,
                down: i+1 < rows.Length ? rows[i+1] : null);
        }

        startButton.onClick.AddListener(OnStartClicked);
        gallery.onClick.AddListener(() => { Hide(); GalleryScreen.Instance?.Show(); });
        guide.onClick.AddListener(() => HowToPlayPanel.Instance?.Show());
        settings.onClick.AddListener(() => SettingsPanel.Instance?.Show());
        quit.onClick.AddListener(() => Application.Quit());
        Show();
    }

    private static void BuildLogo(Transform page)
    {
        string[] words = { "MAGIC", "CATS" };
        for (int i = 0; i < 2; i++)
        {
            float y = i == 0 ? 316 : 180;
            int size = i == 0 ? 130 : 145;
            StarLayout.TextAt(page, "LogoShadow", -534, y-8, 600, 168, words[i], size, new Color32(150,79,51,255));
            StarLayout.TextAt(page, "Logo", -534, y, 600, 168, words[i], size,
                i == 0 ? BattlePixelStyle.Paper : StarLayout.Gold);
        }
    }

    private void OnStartClicked()
    {
        Hide();
        StageSelectScreen.Instance?.Show();
    }

    // 외부에서 타이틀로 돌아올 때 사용
    public void Show()
    {
        galleryCount.text = GalleryScreen.CollectionCount();
        homeStarted = Time.unscaledTime;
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

}
