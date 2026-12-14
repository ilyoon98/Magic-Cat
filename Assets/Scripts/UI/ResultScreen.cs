using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 게임 결과 화면 — MapClear / StageClear / AllClear / GameOver
/// ResultScreen.Instance.Show(type) 으로 호출
/// </summary>
public class ResultScreen : MonoBehaviour
{
    public static ResultScreen Instance { get; private set; }
    public static bool BlocksGameplayInput => Instance != null
        && (Instance.IsOpen || Instance.resultActionFrame == Time.frameCount);

    public enum ResultType { MapClear, StageClear, AllClear, GameOver }

    private GameObject panel;
    private Image      bgImage;
    private Image      scenery;
    private CanvasGroup resultPage;
    private Image resultGlyph;
    private GameObject route;
    private readonly Image[] milestones = new Image[3];
    private float openedAt;
    private Text       mainText;
    private Text       subText;
    private Text       recordText;
    private Button     primaryBtn;
    private Button     secondaryBtn;
    private int        resultActionFrame = -1;

    private bool IsOpen => panel != null && panel.activeInHierarchy;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Update()
    {
        if (!IsOpen) return;

        float progress = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.22f);
        float ease = 1f - Mathf.Pow(1f - progress, 3f);
        resultPage.alpha = ease;
        ((RectTransform)resultPage.transform).anchoredPosition = Vector2.down * (28f * (1f - ease));
        var current = MenuFocusOutline.Current;
        if (!MenuFocusOutline.IsWithin(current, panel) || !MenuFocusOutline.CanSelect(current))
            MenuFocusOutline.Select(primaryBtn);
    }

    public void Build(Transform canvasRoot)
    {
        panel = new GameObject("ResultScreen");
        panel.transform.SetParent(canvasRoot, false);

        var rt = panel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;

        bgImage = panel.AddComponent<Image>();
        UITheme.ApplyScreen(bgImage, new Color(0.05f, 0.045f, 0.028f, 0.73f));
        scenery = AtlasUI.AddScenicBackdrop(panel.transform, 1);
        scenery.color = new Color(.42f, .50f, .62f);
        var page = MakeMark(panel.transform, "ResultPage", Vector2.zero, new Vector2(814f, 554f),
            AtlasUI.Shape.Paper, new Color(.085f, .135f, .22f));
        var parent = page.transform;
        resultPage = page.gameObject.AddComponent<CanvasGroup>();
        var seal = MakeMark(parent, "ResultSeal", new Vector2(0f, 193f), new Vector2(102f, 102f),
            AtlasUI.Shape.Seal, new Color(.095f, .35f, .36f));
        resultGlyph = MakeMark(seal.transform, "ResultGlyph", Vector2.zero, new Vector2(64f, 64f),
            AtlasUI.Shape.Check, AtlasUI.Paper);

        // ── 메인 텍스트 ───────────────────────────────────────────────────
        mainText = MakeText(parent, "MainText",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0, 89), new Vector2(730, 96),
            "", 76, Color.white, TextAnchor.MiddleCenter);
        FitResultText(mainText, 42, 76);

        // ── 서브 텍스트 ───────────────────────────────────────────────────
        subText = MakeText(parent, "SubText",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0, 20), new Vector2(730, 53),
            "", 30, UITheme.MutedText, TextAnchor.MiddleCenter);
        FitResultText(subText, 20, 30);

        var routeLine = MakeMark(parent, "Route", new Vector2(0f, -43f), new Vector2(235f, 4f),
            AtlasUI.Shape.Tab, new Color(0.53f, 0.43f, 0.29f));
        route = routeLine.gameObject;
        for (int i = 0; i < milestones.Length; i++)
        {
            var stop = MakeMark(route.transform, $"RouteStop{i+1}", new Vector2((i - 1) * 110f, 0f),
                new Vector2(41f, 41f), AtlasUI.Shape.Seal, AtlasUI.Ink);
            milestones[i] = MakeMark(stop.transform, "Mark", Vector2.zero, new Vector2(29f, 29f),
                AtlasUI.Shape.Portal, AtlasUI.Paper);
        }

        recordText = MakeText(parent, "MapRecord",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0, -108), new Vector2(720, 42),
            "", 26, UITheme.StarlightGold, TextAnchor.MiddleCenter);
        recordText.raycastTarget = false;

        // ── 버튼 2개 ─────────────────────────────────────────────────────
        primaryBtn   = MakeButton(parent, "PrimaryBtn",   new Vector2(-165, -188));
        secondaryBtn = MakeButton(parent, "SecondaryBtn", new Vector2( 165, -188));

        // 타이틀 버튼은 항상 고정
        SetBtnStyle(secondaryBtn, "타이틀로", BattlePixelStyle.Selected);
        secondaryBtn.onClick.RemoveAllListeners();
        secondaryBtn.onClick.AddListener(() => ConfirmResultAction(GoTitle));

        MenuFocusOutline.Connect(primaryBtn, right: secondaryBtn, cancel: FocusTitleButton);
        MenuFocusOutline.Connect(secondaryBtn, left: primaryBtn, cancel: FocusTitleButton);

        panel.SetActive(false);
    }

    // ── 결과 타입에 따라 내용 세팅 후 표시 ───────────────────────────────
    public void Show(ResultType type, ProgressManager.MapClearRecord record = default)
    {
        openedAt = Time.unscaledTime;
        resultPage.alpha = 0f;
        panel.SetActive(true);
        recordText.text = DescribeMapRecord(record);
        recordText.color = record.IsNewBest ? UITheme.StarlightGold : UITheme.FrostText;
        recordText.gameObject.SetActive(record.Turns > 0);

        var sm       = StageManager.Instance;
        int   stage  = sm != null ? sm.CurrentStage : 1;
        string map   = sm != null ? sm.MapLabel     : "";
        route.SetActive(type == ResultType.MapClear);
        if (route.activeSelf) AtlasUI.SetScenicBackdrop(scenery, stage);
        else scenery.enabled = false;
        int cleared = sm?.CurrentMap ?? 1;
        for (int i = 0; i < milestones.Length; i++)
            AtlasUI.Surface(milestones[i], i < cleared ? AtlasUI.Shape.Check : AtlasUI.Shape.Spell,
                i <= cleared ? AtlasUI.Paper : new Color(0.43f, 0.36f, 0.25f));
        AtlasUI.Surface(resultGlyph, type == ResultType.GameOver ? AtlasUI.Shape.Spell : AtlasUI.Shape.Check, AtlasUI.Paper);

        switch (type)
        {
            // ── 일반 맵 클리어 ─────────────────────────────────────────
            case ResultType.MapClear:
                bgImage.color   = new Color(0.08f, 0.07f, 0.045f, 0.72f);
                mainText.text   = "전장 돌파";
                mainText.color  = UITheme.StarlightGold;
                subText.text    = StageManager.GetBattlefieldName(stage);
                SetPrimaryAction("다음 전장 →", AdvanceMap);
                AudioManager.Instance?.CrossfadeBGM("BGM_Result_Clear", 0.8f);
                AudioManager.Instance?.PlaySFX(record.IsNewBest ? "SFX_MapRecord" : "SFX_MapClear");
                break;

            // ── 보스 맵(스테이지) 클리어 ──────────────────────────────
            case ResultType.StageClear:
                bgImage.color   = new Color(0.10f, 0.08f, 0.01f, 0.92f);
                mainText.text   = $"STAGE {stage} CLEAR!";
                mainText.color  = UITheme.StarlightGold;
                subText.text    = "다음 스테이지가 해금됩니다";
                SetPrimaryAction("계속하기 →", AdvanceMap);
                AudioManager.Instance?.CrossfadeBGM("BGM_Result_Clear", 0.9f);
                AudioManager.Instance?.PlaySFX("SFX_Result_Clear");
                break;

            // ── 전체 클리어 ────────────────────────────────────────────
            case ResultType.AllClear:
                bgImage.color   = new Color(0.06f, 0.02f, 0.14f, 0.93f);
                mainText.text   = "ALL CLEAR!!";
                mainText.color  = UITheme.StarlightGold;
                subText.text    = "모든 스테이지를 클리어했습니다!";
                SetPrimaryAction("처음부터", GoRestart);
                AudioManager.Instance?.CrossfadeBGM("BGM_Result_AllClear", 1.2f);
                AudioManager.Instance?.PlaySFX("SFX_Result_AllClear");
                break;

            // ── 게임오버 ───────────────────────────────────────────────
            case ResultType.GameOver:
                bgImage.color   = new Color(0.14f, 0.02f, 0.02f, 0.93f);
                mainText.text   = "GAME OVER";
                mainText.color  = new Color(1.00f, 0.28f, 0.28f);
                subText.text    = $"Stage {stage} · {map}에서 쓰러졌습니다";
                SetPrimaryAction("재시작", GoRestart);
                AudioManager.Instance?.CrossfadeBGM("BGM_Result_Defeat", 1.0f);
                AudioManager.Instance?.PlaySFX("SFX_Result_Defeat");
                break;
        }

        MenuFocusOutline.Select(primaryBtn);
    }

    public void Hide()
    {
        if (panel == null) return;
        MenuFocusOutline.ClearWithin(panel);
        panel.SetActive(false);
    }

    private void FocusTitleButton() => MenuFocusOutline.Select(secondaryBtn);

    private void SetPrimaryAction(string label, System.Action action)
    {
        UITheme.ApplyPrimaryAction(primaryBtn);
        primaryBtn.GetComponentInChildren<Text>().text = label;
        primaryBtn.onClick.RemoveAllListeners();
        primaryBtn.onClick.AddListener(() => ConfirmResultAction(action));
    }

    private void ConfirmResultAction(System.Action action)
    {
        if (!IsOpen) return;
        resultActionFrame = Time.frameCount;
        Hide();
        AudioManager.Instance?.PlaySFX("SFX_UI_Click");
        action();
    }

    internal static string DescribeMapRecord(ProgressManager.MapClearRecord record)
    {
        if (record.Turns <= 0) return "";
        if (record.PreviousBest == 0) return $"첫 기록  ·  {record.Turns}턴";
        if (record.IsNewBest) return $"신기록  ·  {record.Turns}턴  ·  이전 {record.PreviousBest}턴";
        return $"이번 {record.Turns}턴  ·  최단 {record.BestTurns}턴";
    }

    private void GoTitle()
    {
        // 결과 화면도 인게임 메뉴와 같은 중앙 정리 경로를 사용한다.
        // 남아 있는 투사체·적 턴·맵 전환 콜백이 타이틀 위에서 실행되는 일을 막는다.
        GameManager.Instance?.ReturnToIdle();
        TitleScreen.Instance?.Show();
    }

    private void AdvanceMap() => StageManager.Instance?.AdvanceMap();

    private void GoRestart()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex);
    }

    // ── 버튼 스타일 적용 ─────────────────────────────────────────────────
    private void SetBtnStyle(Button btn, string label, Color color)
    {
        AtlasUI.Surface(btn.GetComponent<Image>(), AtlasUI.Shape.Tab, color);
        btn.GetComponentInChildren<Text>().text   = label;
    }

    private static Image MakeMark(Transform parent, string name, Vector2 position, Vector2 size,
        AtlasUI.Shape shape, Color color)
    {
        var image = new GameObject(name).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.one * 0.5f;
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.raycastTarget = false;
        AtlasUI.Surface(image, shape, color);
        return image;
    }

    // ── 헬퍼 ─────────────────────────────────────────────────────────────
    private Button MakeButton(Transform parent, string name, Vector2 anchoredPos)
    {
        var go  = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta        = new Vector2(300, 74);
        go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        UITheme.PrepareButton(btn, UITheme.CardSoft);

        var lgo = new GameObject("Label");
        lgo.transform.SetParent(go.transform, false);
        var lrt = lgo.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.sizeDelta = Vector2.zero;
        var txt = lgo.AddComponent<Text>();
        txt.fontSize  = 29;
        txt.color     = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.font      = UITheme.BodyFont;
        UITheme.StyleText(txt, true);
        UITheme.FitButtonLabel(txt, 17, 29, 28f, 10f);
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

    /// <summary>맵 이름이나 번역 문자열이 길어져도 결과 카드 밖으로 넘치지 않게 한다.</summary>
    private static void FitResultText(Text text, int minSize, int maxSize)
    {
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = minSize;
        text.resizeTextMaxSize = maxSize;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
    }
}
