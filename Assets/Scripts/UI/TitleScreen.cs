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
        StarLayout.TextAt(page, "Eyebrow", -560, 411, 530, 60, "고양이 마법 전술", 32, StarLayout.Gold, TextAnchor.MiddleLeft);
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
        string[] names = { "StartButton", "HowToPlayButton", "GalleryButton", "SettingsButton", "QuitButton" };
        string[] labels = { "게임 시작", "전술 교본", "그림 모음", "설정", "게임 종료" };
        AtlasUI.Shape[] marks = { AtlasUI.Shape.Spell, AtlasUI.Shape.Paper, AtlasUI.Shape.Moon, AtlasUI.Shape.Sun, AtlasUI.Shape.Expand };
        var controls = new Button[names.Length];
        for(int i = 0; i < controls.Length; i++)
        {
            var b = StarLayout.Action(page,names[i],labels[i],-565, i==0 ? 12 : 2-82*i,520,i==0 ? 88 : 70,i==0 ? 38 : 31,i==0);
            StarLayout.Icon(b.transform, marks[i], -204, 0, 34, i==0 ? BattlePixelStyle.Ink : BattlePixelStyle.Muted);
            controls[i] = b;
        }
        for(int i = 0; i < controls.Length; i++)
            MenuFocusOutline.Connect(controls[i], up: i>0 ? controls[i-1] : null, down: i<4 ? controls[i+1] : null);
        startButton = controls[0];
        startButton.onClick.AddListener(OnStartClicked);
        controls[1].onClick.AddListener(() => HowToPlayPanel.Instance?.Show());
        controls[2].onClick.AddListener(() => { Hide(); GalleryScreen.Instance?.Show(); });
        controls[3].onClick.AddListener(() => SettingsPanel.Instance?.Show());
        controls[4].onClick.AddListener(() => Application.Quit());
        Show();
    }

    private static void BuildLogo(Transform page)
    {
        string[] words = { "MAGIC", "CATS" };
        for (int i = 0; i < 2; i++)
        {
            float y = i == 0 ? 305 : 153;
            StarLayout.TextAt(page,"LogoShadow", -559, y-9, 582, 168, words[i], i==0 ? 145 : 157,
                new Color32(103,58,49,255), TextAnchor.MiddleLeft);
            StarLayout.TextAt(page,"Logo", -559, y, 582, 168, words[i], i==0 ? 145 : 157,
                StarLayout.Gold, TextAnchor.MiddleLeft);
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
