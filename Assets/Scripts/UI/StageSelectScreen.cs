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

    private static readonly (string q, string e, Color color)[] StageInfo =
    {
        ("원소 설치", "원소 선택",
         new Color(0.35f, 0.65f, 1.00f)),

        ("흑마법", "백마법",
         new Color(0.70f, 0.35f, 1.00f)),

        ("순간이동", "마나탄",
         new Color(0.95f, 0.85f, 0.30f)),
    };

    private GameObject panel;
    private Button backButton;
    private Button lastStageButton;
    private Button firstUnlockedButton;

    private readonly Image[] rims = new Image[3], faces = new Image[3], actions = new Image[3];
    private readonly Text[] status = new Text[3], captions = new Text[3], stageRecords = new Text[3];
    private readonly Image[] shine = new Image[3];
    private readonly Image[] halos = new Image[3];
    private readonly HomeMagic[] spells = new HomeMagic[3];
    private readonly float[] shineAt = {-1,-1,-1};
    private readonly float[] lift = new float[3];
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
        StarLayout.TextAt(page,"Banner",0,480,580,44,"M A G I C   C A T S",24,StarLayout.Gold);
        StarLayout.TextAt(page,"Title",0,422,780,70,"전장 선택",52,BattlePixelStyle.Paper);
        for (int i=0;i<3;i++) BuildCard(page,i+1,(i-1)*556f);
        backButton = StarLayout.Action(page,"BackBtn","뒤로",-795,435,185,66,28);
        backButton.onClick.AddListener(GoBack);
        panel.SetActive(false);
    }

    private void BuildCard(Transform parent,int stage,float x)
    {
        int i = stage-1;
        var tint = StarLayout.Tints[i];
        Image rim = rims[i] = StarLayout.Box(parent,"StageCard"+stage,x,-54,514,824,BattlePixelStyle.Line);
        var body = StarLayout.Box(rim.transform,"Card",0,0,506,816,BattlePixelStyle.Ink);
        body.raycastTarget = true;
        var btn = startBtns[i] = body.gameObject.AddComponent<Button>();
        btn.targetGraphic = body;
        btn.transition = Selectable.Transition.None;
        btn.gameObject.AddComponent<UIButtonFeedback>();
        btn.onClick.AddListener(() => { AudioManager.Instance?.PlaySFX("SFX_UI_Click"); StartFromStage(stage); });
        var t = body.transform;
        var art = StarLayout.Box(t,"Landscape",0,215,506,386,BattlePixelStyle.Ink);
        StarLayout.Backdrop(art.transform,stage);
        StarLayout.Box(t,"StageStrip",0,371,506,74,new Color(.03f,.065f,.13f,.83f));
        StarLayout.Icon(t,AtlasUI.Shape.Ring,0,163,275,new Color(tint.r,tint.g,tint.b,.62f));
        halos[i] = StarLayout.Box(t,"HeroHalo",0,166,362,330,Color.clear);
        halos[i].sprite = UnitSpriteCache.SoftGlowSprite;
        faces[i] = StarLayout.Hero(t,stage,0,166,2.08f);
        spells[i] = HomeMagic.Spell(faces[i],stage);
        StarLayout.TextAt(t,"Number",-133,371,196,50,$"STAGE  0{stage}",23,tint,TextAnchor.MiddleLeft);
        status[i] = StarLayout.TextAt(t,"Status",129,371,198,50,"",23,tint,TextAnchor.MiddleRight);
        StarLayout.TextAt(t,"Class",0,-14,452,52,StarLayout.Heroes[i]+" · "+StarLayout.Roles[i],27,tint);
        StarLayout.TextAt(t,"Place",0,-76,450,64,StarLayout.Places[i],46,BattlePixelStyle.Paper);
        string[] hints = { "원소를 깔아 적의 길을 막으세요", "흑과 백을 오가며 마법을 강화하세요", "잔상과 함께 마나탄을 쏘세요" };
        StarLayout.TextAt(t,"Tactic",0,-139,480,48,hints[i],26,BattlePixelStyle.Muted);
        StarLayout.TextAt(t,"Skills",0,-204,460,49,$"Q  {StageInfo[i].q}     E  {StageInfo[i].e}",26,BattlePixelStyle.Paper);
        stageRecords[i] = StarLayout.TextAt(t,"Record",0,-260,472,50,"",23,BattlePixelStyle.Muted);
        var action = actions[i] = StarLayout.Box(t,"Start",0,-341,430,80,BattlePixelStyle.Selected);
        AtlasUI.Surface(action, AtlasUI.Shape.Tab, BattlePixelStyle.Selected);
        shine[i] = StarLayout.Box(action.transform,"Glint",0,0,36,74,Color.clear);
        shine[i].rectTransform.localRotation = Quaternion.Euler(0,0,-18);
        captions[i] = StarLayout.TextAt(action.transform,"Caption",0,0,410,68,"전투 시작",34,BattlePixelStyle.Paper);
        var locked = StarLayout.Box(t,"Locked",0,133,492,330,new Color(.04f,.08f,.15f,.44f));
        StarLayout.Icon(locked.transform,AtlasUI.Shape.Lock,0,0,98,tint);
        lockOverlays[i] = locked.gameObject;
    }

    private void LateUpdate()
    {
        if (panel == null || !panel.activeInHierarchy) return;
        var focus = MenuFocusOutline.Current;
        for (int i=0; i<3; i++)
        {
            bool active = focus == startBtns[i] && startBtns[i].interactable;
            float progress = (Time.unscaledTime-shineAt[i])/.47f;
            bool flash = active && progress<1 && CombatPresentationSettings.Density != 0;
            shine[i].enabled = flash;
            if (flash)
            {
                shine[i].rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-181,181,progress),0);
                shine[i].color = new Color(1,1,.83f,.5f*Mathf.Sin(progress*Mathf.PI));
            }
            float k = CombatPresentationSettings.Density == 0 ? 1 : 1-Mathf.Exp(-16*Time.unscaledDeltaTime);
            lift[i] = Mathf.Lerp(lift[i],active ? 1 : 0,k);
            float f = lift[i];
            rims[i].rectTransform.anchoredPosition = new Vector2((i-1)*556,-54+10*f);
            rims[i].color = Color.Lerp(BattlePixelStyle.Line,StarLayout.Gold,f);
            Color halo = StarLayout.Tints[i];
            halo.a = startBtns[i].interactable ? .075f + .35f * f : 0;
            halos[i].color = halo;
            bool play = active && CombatPresentationSettings.Density != 0;
            spells[i].Sample(play ? Time.unscaledTime - shineAt[i] : -1, 1.2f);
            actions[i].color = Color.Lerp(BattlePixelStyle.Selected,StarLayout.Gold,f);
            captions[i].color = Color.Lerp(BattlePixelStyle.Paper,BattlePixelStyle.Ink,f);
        }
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
        int index = System.Array.IndexOf(startBtns,stageButton);
        if (index >= 0) shineAt[index] = Time.unscaledTime;
        var navigation = backButton.navigation;
        navigation.selectOnDown = stageButton;
        backButton.navigation = navigation;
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
            faces[i].gameObject.SetActive(open);
            lockOverlays[i].SetActive(!open);
            status[i].text = !open ? "잠김" : cleared ? "완료" : "진행 가능";
            captions[i].text = !open ? "잠김" : cleared ? "다시 도전" : "전투 시작";
            int a = ProgressManager.GetBestMapTurns(stage,1), b = ProgressManager.GetBestMapTurns(stage,2), c = ProgressManager.GetBestMapTurns(stage,3);
            stageRecords[i].text = !open ? $"{StarLayout.Places[Mathf.Max(0,i-1)]} 보스 처치 시 열림"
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
