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

    private static readonly (string q, string e)[] StageInfo =
    {
        ("원소 설치", "원소 선택"), ("흑마법", "백마법"), ("순간이동", "마나탄")
    };

    private GameObject panel;
    private Button backButton, galleryButton;
    private Text galleryCount;
    private bool fromGallery;
    private Button lastStageButton;
    private Button latestUnlockedButton;

    private readonly Image[] rims = new Image[3], faces = new Image[3], actions = new Image[3];
    private readonly Text[] status = new Text[3], captions = new Text[3], stageRecords = new Text[3];
    private readonly Image[] shine = new Image[3];
    private readonly Image[] halos = new Image[3];
    private readonly HomeMagic[] spells = new HomeMagic[3];
    private readonly float[] shineAt = {-1,-1,-1};
    private readonly MenuSelectionMotion[] selection = new MenuSelectionMotion[3];
    private readonly RectTransform[] scenery = new RectTransform[3], strips = new RectTransform[3];
    private readonly Image[] stars = new Image[3];
    private readonly GameObject[] lockOverlays = new GameObject[3];
    private readonly Button[] startBtns = new Button[3];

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
        panel.AddComponent<Image>().color = BattlePixelStyle.Ink;
        AtlasUI.AddScenicBackdrop(panel.transform, StageArt.Home);
        var page = StarLayout.Page(panel.transform);
        (backButton, galleryButton, galleryCount) = StarLayout.MenuHeader(page, false);
        for (int i=0;i<3;i++) BuildCard(page,i+1,(i-1)*596f);
        galleryButton.onClick.AddListener(() =>
        {
            int stage = System.Array.IndexOf(startBtns, GetDefaultFocus()) + 1;
            Hide();
            GalleryScreen.Instance?.Show(stage, !fromGallery);
        });
        backButton.onClick.AddListener(GoBack);
        panel.SetActive(false);
    }

    private void BuildCard(Transform parent,int stage,float x)
    {
        int i = stage-1;
        var tint = StarLayout.Tints[i];
        Image rim = rims[i] = StarLayout.Box(parent,"StageCard"+stage,x,-54,562,808,BattlePixelStyle.Line);
        AnchorLeft(rim.rectTransform);
        var inset = StarLayout.Box(rim.transform,"Inset",0,0,0,0,BattlePixelStyle.Ink).rectTransform;
        inset.anchorMin = Vector2.zero;
        inset.anchorMax = Vector2.one;
        inset.offsetMin = Vector2.one * 4;
        inset.offsetMax = Vector2.one * -4;
        // Only the frame grows. Pin the hit area and all content to its old centre.
        var body = StarLayout.Box(rim.transform,"Card",0,0,554,800,Color.clear);
        body.rectTransform.anchorMin = body.rectTransform.anchorMax = new Vector2(0, .5f);
        body.rectTransform.anchoredPosition = new Vector2(281, 0);
        body.raycastTarget = true;
        var btn = startBtns[i] = body.gameObject.AddComponent<Button>();
        btn.targetGraphic = body;
        btn.transition = Selectable.Transition.None;
        btn.gameObject.AddComponent<UIButtonFeedback>();
        selection[i] = MenuSelectionMotion.BindCard(btn);
        btn.onClick.AddListener(() => { AudioManager.Instance?.PlaySFX("SFX_UI_Click"); StartFromStage(stage); });
        var t = body.transform;
        var art = StarLayout.Box(t,"Landscape",0,220,554,360,BattlePixelStyle.Ink);
        StarLayout.Backdrop(art.transform,stage);
        scenery[i] = AnchorLeft(art.rectTransform);
        strips[i] = AnchorLeft(StarLayout.Box(t,"StageStrip",0,370,554,60,new Color(.03f,.065f,.13f,.83f)).rectTransform);
        halos[i] = StarLayout.Box(t,"HeroHalo",0,166,362,330,Color.clear);
        halos[i].sprite = UnitSpriteCache.SoftGlowSprite;
        faces[i] = StarLayout.Hero(t,stage,0,185,2.03f);
        spells[i] = HomeMagic.Spell(faces[i],stage);
        StarLayout.TextAt(t,"Number",-153,371,196,50,$"STAGE  0{stage}",23,tint,TextAnchor.MiddleLeft);
        status[i] = StarLayout.TextAt(t,"Status",151,371,198,50,"",23,tint,TextAnchor.MiddleRight);
        StarLayout.TextAt(t,"Class",0,10,492,52,StarLayout.Heroes[i]+" · "+StarLayout.Roles[i],27,tint);
        StarLayout.TextAt(t,"Place",0,-54,502,64,StarLayout.Places[i],46,BattlePixelStyle.Paper);
        Skill(t, stage, "Q", StageInfo[i].q, -190);
        Skill(t, stage, "E", StageInfo[i].e, 40);
        stageRecords[i] = StarLayout.TextAt(t,"Record",0,-219,518,50,"",24,BattlePixelStyle.Muted);
        var action = actions[i] = StarLayout.Box(t,"Start",0,-312,492,80,BattlePixelStyle.Selected);
        AnchorLeft(action.rectTransform);
        AtlasUI.Surface(action, AtlasUI.Shape.Tab, BattlePixelStyle.Selected);
        shine[i] = StarLayout.Box(action.transform,"Glint",0,0,36,74,Color.clear);
        shine[i].rectTransform.localRotation = Quaternion.Euler(0,0,-18);
        captions[i] = StarLayout.TextAt(action.transform,"Caption",0,0,410,68,"전투 시작",34,BattlePixelStyle.Paper);
        captions[i].rectTransform.anchorMin = captions[i].rectTransform.anchorMax = new Vector2(0, .5f);
        captions[i].rectTransform.anchoredPosition = new Vector2(246, 0);
        stars[i] = StarLayout.Icon(action.transform, AtlasUI.Shape.Spell, -34, 0, 30, BattlePixelStyle.Ink);
        stars[i].rectTransform.anchorMin = stars[i].rectTransform.anchorMax = new Vector2(1, .5f);
        stars[i].enabled = false;
        lockOverlays[i] = StarLayout.Box(t,"Locked",0,190,554,300,new Color(.04f,.08f,.15f,.57f)).gameObject;
    }

    private static RectTransform AnchorLeft(RectTransform rect)
    {
        rect.anchoredPosition -= new Vector2(rect.rect.width * rect.pivot.x, 0);
        rect.pivot = new Vector2(0, .5f);
        return rect;
    }

    private static void Skill(Transform parent, int stage, string key, string label, float x)
    {
        var icon = StarLayout.Box(parent, "Skill"+key, x, -140, 56, 56, Color.white);
        icon.sprite = UnitSpriteCache.LoadSprite($"SkillIcons/Stage{stage}/Stage{stage}_{key}");
        icon.preserveAspect = true;
        icon.enabled = icon.sprite != null;
        StarLayout.TextAt(parent, key, x+120, -140, 156, 54, label, 26, BattlePixelStyle.Paper, TextAnchor.MiddleLeft);
    }

    private void LateUpdate()
    {
        if (panel == null || !panel.activeInHierarchy) return;
        bool motion = CombatPresentationSettings.Density != 0;
        var focus = MenuFocusOutline.Current;
        for (int i=0; i<3; i++)
        {
            bool active = focus == startBtns[i] && startBtns[i].interactable;
            float progress = (Time.unscaledTime-shineAt[i])/.47f;
            bool flash = active && progress<1 && motion;
            shine[i].enabled = flash;
            if (flash)
            {
                shine[i].rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-181,181,progress),0);
                shine[i].color = new Color(1,1,.83f,.5f*Mathf.Sin(progress*Mathf.PI));
            }
            float amount = selection[i].Value;
            float f = Mathf.Clamp01(amount);
            float extra = Mathf.Round(22 * amount);
            rims[i].rectTransform.sizeDelta = new Vector2(562+extra, 808);
            scenery[i].sizeDelta = new Vector2(554+extra, 360);
            strips[i].sizeDelta = new Vector2(554+extra, 60);
            actions[i].rectTransform.sizeDelta = new Vector2(492+extra, 80);
            stars[i].enabled = amount > 0;
            stars[i].rectTransform.localScale = Vector3.one * amount;
            rims[i].color = Color.Lerp(BattlePixelStyle.Line,StarLayout.Gold,f);
            Color halo = StarLayout.Tints[i];
            halo.a = startBtns[i].interactable ? .075f + .35f * f : 0;
            halos[i].color = halo;
            bool play = active && motion;
            spells[i].Sample(play ? Time.unscaledTime - shineAt[i] : -1, 1.2f);
            actions[i].color = Color.Lerp(BattlePixelStyle.Selected,StarLayout.Gold,f);
            captions[i].color = Color.Lerp(BattlePixelStyle.Paper,BattlePixelStyle.Ink,f);
        }
    }

    public void Show(int stage = 0, bool fromGallery = false)
    {
        this.fromGallery = fromGallery;
        galleryCount.text = GalleryScreen.CollectionCount();
        if (stage > 0 && stage <= 3 && ProgressManager.IsStageUnlocked(stage))
            lastStageButton = startBtns[stage - 1];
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
        if (fromGallery) GalleryScreen.Instance?.Show();
        else TitleScreen.Instance?.Show();
    }

    private void ConnectNavigation()
    {
        latestUnlockedButton = FindUnlockedButton(2, -1);
        var defaultFocus = GetDefaultFocus();
        MenuFocusOutline.Connect(backButton, down: defaultFocus, right: galleryButton, cancel: GoBack);
        MenuFocusOutline.Connect(galleryButton, left: backButton, down: defaultFocus, cancel: GoBack);

        for (int i = 0; i < startBtns.Length; i++)
        {
            var stageButton = startBtns[i];
            if (!MenuFocusOutline.CanSelect(stageButton)) continue;
            MenuFocusOutline.Connect(stageButton, up: i == 0 ? backButton : galleryButton, left: FindUnlockedButton(i - 1, -1),
                right: FindUnlockedButton(i + 1, 1), cancel: GoBack, selected: () => RememberStageFocus(stageButton));
        }
    }

    private Button GetDefaultFocus() => MenuFocusOutline.CanSelect(lastStageButton)
        ? lastStageButton
        : latestUnlockedButton != null ? latestUnlockedButton : backButton;

    private Button FindUnlockedButton(int start, int direction)
    {
        for (int i = start; i >= 0 && i < startBtns.Length; i += direction)
            if (MenuFocusOutline.CanSelect(startBtns[i])) return startBtns[i];
        return null;
    }

    private void RememberStageFocus(Button stageButton)
    {
        lastStageButton = stageButton;
        int index = System.Array.IndexOf(startBtns,stageButton);
        if (index >= 0) shineAt[index] = Time.unscaledTime;
        var navigation = backButton.navigation;
        navigation.selectOnDown = stageButton;
        backButton.navigation = navigation;
        navigation = galleryButton.navigation;
        navigation.selectOnDown = stageButton;
        galleryButton.navigation = navigation;
    }

    /// <summary>PlayerPrefs에서 잠금 상태를 읽어 카드 UI를 갱신</summary>
    private void RefreshLockState()
    {
        for(int i=0;i<3;i++)
        {
            int stage = i+1;
            bool open = ProgressManager.IsStageUnlocked(stage);
            bool cleared = open && ProgressManager.IsMapCleared(stage,3);
            startBtns[i].interactable = open;
            lockOverlays[i].SetActive(!open);
            status[i].text = !open ? "잠김" : cleared ? "완료" : "진행 가능";
            captions[i].text = !open ? "잠김" : cleared ? "다시 도전" : "전투 시작";
            int a = ProgressManager.GetBestMapTurns(stage,1), b = ProgressManager.GetBestMapTurns(stage,2), c = ProgressManager.GetBestMapTurns(stage,3);
            stageRecords[i].text = !open ? $"{StarLayout.Places[Mathf.Max(0,i-1)]} 클리어 시 열림"
                : cleared && a+b+c == 0 ? "클리어  ·  그림 모두 해금"
                : a+b+c>0 ? $"최단 기록   {FormatTurns(a)}  /  {FormatTurns(b)}  /  {FormatTurns(c)}"
                : "일반 전투 2회  ·  보스전 1회";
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

}
