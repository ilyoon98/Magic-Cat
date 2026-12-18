using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// 전장별 그림 목록과 원본 감상 화면.
/// </summary>
public class GalleryScreen : MonoBehaviour
{
    public static GalleryScreen Instance { get; private set; }


    private const int COLS = 9;
    private const int ROWS = 2;
    private const int MAX_DEFEAT_CELLS = 6;

    private GameObject detailPanel;
    private readonly Button[] stageCards = new Button[3];
    private readonly Image[] heroes = new Image[3];
    private Text collection, focusName, focusHint;
    private readonly Image[] monsterArt = new Image[MAX_DEFEAT_CELLS];

    private Image[,]      cellImgs  = new Image[ROWS, COLS];
    private readonly Button[,] cellButtons = new Button[ROWS, COLS];
    private readonly AspectRatioFitter[,] cellPhotoFitters = new AspectRatioFitter[ROWS, COLS];
    private Image detailBackdrop;
    private GameObject[,] lockIcons = new GameObject[ROWS, COLS];
    private Text[,]       cellStateTexts = new Text[ROWS, COLS];
    private readonly Text[,] cellCaptions = new Text[ROWS, COLS];
    private readonly Image[,] cellExpandMarks = new Image[ROWS, COLS];
    private bool[,]       cellUnlocked = new bool[ROWS, COLS];
    private string[,]     cellTitles = new string[ROWS, COLS];
    private string[,]     cellUnlockHints = new string[ROWS, COLS];
    private Text          detailTitle;

    private GameObject portraitCategoryRoot;
    private GameObject battlefieldCategoryRoot;
    private GameObject defeatCategoryRoot;
    private readonly Button[] categoryButtons = new Button[3];
    private int currentCategory;
    private int defeatCount;
    private Button detailBack, fullClose;
    private CanvasGroup movingPage;
    private float pageMotionAt, pageMotionFrom;
    private Vector2 detailSize;


    private int currentStage = 0;

    private GameObject fullViewPanel;
    private Image      fullViewImage;
    private Image      fullViewLockedOverlay;
    private Text       fullViewLockedText;
    private Text       fullViewTitle;
    private Button     fvPrevBtn, fvNextBtn;
    private Text       fvPageText;

    private int fullViewIndex;
    // 현재 스테이지의 모든 셀 순서 (row, col)
    private readonly List<(int row, int col)> fullViewOrder = new List<(int, int)>();

    private Text  toastText;
    private float toastTimer;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Update()
    {

        if (detailPanel != null && detailPanel.activeInHierarchy)
        {
            Vector2 size = ((RectTransform)detailPanel.transform).rect.size;
            if (size != detailSize) LayoutDetailPage();
        }
        if (movingPage != null)
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - pageMotionAt) / 0.19f);
            float rest = Mathf.Pow(1f - progress, 3f);
            MovePageHorizontally((RectTransform)movingPage.transform, pageMotionFrom * rest);
            movingPage.alpha = 1f - 0.30f * rest;
            if (progress >= 1f) movingPage = null;
        }
        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            if (toastTimer <= 0f && toastText != null) toastText.text = "";
        }

        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;

        // 전체화면 감상 중 ← → 키 네비게이션
        if (fullViewPanel != null && fullViewPanel.activeSelf)
        {
            if (keyboard?.leftArrowKey.wasPressedThisFrame == true || gamepad?.dpad.left.wasPressedThisFrame == true)  NavigateFullView(-1);
            else if (keyboard?.rightArrowKey.wasPressedThisFrame == true || gamepad?.dpad.right.wasPressedThisFrame == true) NavigateFullView(1);
        }


        if (keyboard?.escapeKey.wasPressedThisFrame != true && gamepad?.buttonEast.wasPressedThisFrame != true) return;

        if (fullViewPanel != null && fullViewPanel.activeSelf)
        {
            CloseFullView();
        }
        else if (detailPanel != null && detailPanel.activeSelf)
        {
            Hide();
            TitleScreen.Instance?.Show();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Build
    // ═══════════════════════════════════════════════════════════════════════
    public void Build(Transform canvasRoot)
    {
        BuildDetailPanel(canvasRoot);
        BuildFullViewPanel(canvasRoot);
        detailPanel.SetActive(false);
    }

    private void BuildDetailPanel(Transform canvasRoot)
    {
        detailPanel = new GameObject("GalleryDetail");
        detailPanel.transform.SetParent(canvasRoot, false);
        var rt = detailPanel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        detailPanel.AddComponent<Image>().color = BattlePixelStyle.Ink;
        detailBackdrop = AtlasUI.AddScenicBackdrop(detailPanel.transform,1);
        detailBackdrop.color = new Color(.32f,.40f,.55f,.38f);
        var page = StarLayout.Page(detailPanel.transform);
        StarLayout.Box(page,"Header",0,490,2100,103,BattlePixelStyle.Ink);
        StarLayout.TextAt(page,"GalleryTitle",-670,488,430,64,"그림 모음",40,BattlePixelStyle.Paper,TextAnchor.MiddleLeft);
        detailBack = StarLayout.Action(page,"BackBtn","닫기",787,489,183,64,29);
        detailBack.onClick.AddListener(() => { Hide(); TitleScreen.Instance?.Show(); });
        StarLayout.Box(page,"Frame",0,-84,1694,686,BattlePixelStyle.Line);
        StarLayout.Box(page,"Inset",0,-84,1686,678,BattlePixelStyle.Panel);
        StarLayout.Box(page,"Line",-360,-84,3,550,BattlePixelStyle.Line);
        StarLayout.Icon(page,AtlasUI.Shape.Ring,-602,12,326,new Color(.45f,.86f,.84f,.30f));
        detailTitle = StarLayout.TextAt(page,"Hero",-602,-288,408,62,"",42,BattlePixelStyle.Paper);
        collection = StarLayout.TextAt(page,"Collected",-602,-355,420,49,"",29,StarLayout.Gold);
        for(int i=0;i<3;i++)
        {
            int stage = i+1;
            var tab = stageCards[i] = StarLayout.Action(page,"StageTab"+stage,
                $"0{stage}   {StarLayout.Places[i]}",-657+i*398,342,376,76,32);
            heroes[i] = StarLayout.Hero(page,stage,-602,-33,2.75f);
            tab.onClick.AddListener(() => OpenDetail(stage));
            var category = categoryButtons[i] = StarLayout.Action(page,"CategoryTab"+i,
                "",-108+i*363,158,336,68,27);
            int index = i;
            category.onClick.AddListener(() => { SetDetailCategory(index); MenuFocusOutline.Select(category); });
        }
        portraitCategoryRoot = MakeCategoryRoot(page,"PortraitCategory");
        battlefieldCategoryRoot = MakeCategoryRoot(page,"BattlefieldCategory");
        defeatCategoryRoot = MakeCategoryRoot(page,"DefeatCategory");
        for(int c=0;c<4;c++) BuildCell(portraitCategoryRoot.transform,0,c,240,300);
        for(int c=0;c<3;c++) BuildCell(battlefieldCategoryRoot.transform,1,c,324,250);
        for(int c=0;c<MAX_DEFEAT_CELLS;c++) BuildCell(defeatCategoryRoot.transform,1,3+c,164,233);
        StarLayout.Box(page,"CaptionRule",245,-247,1068,2,BattlePixelStyle.Line);
        focusName = StarLayout.TextAt(page,"FocusName",245,-290,1060,49,"",31,StarLayout.Gold,TextAnchor.MiddleLeft);
        focusHint = StarLayout.TextAt(page,"FocusHint",245,-355,1060,54,"",26,BattlePixelStyle.Muted,TextAnchor.MiddleLeft);
        toastText = StarLayout.TextAt(page,"Toast",0,-475,1300,53,"",27,StarLayout.Gold);
        detailPanel.SetActive(false);
    }


    private static GameObject MakeCategoryRoot(Transform parent, string name)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        var rt = root.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(657,302);
        rt.offsetMax = new Vector2(-167,-437);
        root.AddComponent<CanvasGroup>();
        return root;
    }

    private void SetDetailCategory(int category)
    {
        bool changed = currentCategory != category;
        currentCategory = Mathf.Clamp(category, 0, 2);
        detailBackdrop.enabled = currentCategory != 1 && detailBackdrop.sprite != null;
        if (portraitCategoryRoot != null) portraitCategoryRoot.SetActive(currentCategory == 0);
        if (battlefieldCategoryRoot != null) battlefieldCategoryRoot.SetActive(currentCategory == 1);
        if (defeatCategoryRoot != null) defeatCategoryRoot.SetActive(currentCategory == 2);

        for (int i = 0; i < categoryButtons.Length; i++)
        {
            if (categoryButtons[i] == null) continue;
            AtlasUI.Surface(categoryButtons[i].image, AtlasUI.Shape.Tab,
                i == currentCategory ? StarLayout.Gold : BattlePixelStyle.Selected);
            var text = categoryButtons[i].GetComponentInChildren<Text>();
            text.color = i == currentCategory ? BattlePixelStyle.Ink : BattlePixelStyle.Paper;

        }

        BuildFullViewOrder();
        LayoutDetailPage();
        if (changed) AnimateDetailPage(16f);
    }

    private void LayoutDetailPage()
    {
        detailSize = ((RectTransform)detailPanel.transform).rect.size;
        int count = fullViewOrder.Count;
        for(int c=0;c<MAX_DEFEAT_CELLS;c++)
            cellButtons[1,3+c].gameObject.SetActive(c<defeatCount);

        Button first = count>0 ? GetCard(0) : null;
        for(int i=0;i<3;i++)
        {
            MenuFocusOutline.Connect(stageCards[i], down: categoryButtons[i],left: i>0 ? stageCards[i-1] : null,
                right: i<2 ? stageCards[i+1] : detailBack);
            MenuFocusOutline.Connect(categoryButtons[i],up:stageCards[i],down:first,
                left:i>0 ? categoryButtons[i-1] : null,right:i<2 ? categoryButtons[i+1] : null);
        }
        MenuFocusOutline.Connect(detailBack,left:stageCards[2],down:categoryButtons[2]);
        float step = Mathf.Min(365f,1080f/Mathf.Max(1,count));
        for(int i=0;i<count;i++)
        {
            var (row,col) = fullViewOrder[i];
            var card = GetCard(i);
            var r = (RectTransform)card.transform;
            r.anchoredPosition = new Vector2((i-(count-1)*.5f)*step,0);
            r.sizeDelta = new Vector2(step-18,currentCategory==0 ? 311 : 254);
            MenuFocusOutline.Connect(card,up:categoryButtons[currentCategory],
                left:i>0 ? GetCard(i-1) : null,right:i<count-1 ? GetCard(i+1) : null,
                selected: () => Describe(row,col));
        }
        if(count>0) Describe(fullViewOrder[0].row, fullViewOrder[0].col);
    }

    private void Describe(int row,int col)
    {
        focusName.text = cellTitles[row,col];
        focusHint.text = cellUnlocked[row,col] ? "수집 완료" : cellUnlockHints[row,col];
    }

    private GameObject ActiveCategory => currentCategory == 0 ? portraitCategoryRoot
        : currentCategory == 1 ? battlefieldCategoryRoot : defeatCategoryRoot;

    private Button GetCard(int index)
    {
        var (row, col) = fullViewOrder[index];
        return cellButtons[row, col];
    }

    private void AnimateDetailPage(float offset)
    {
        if (movingPage != null)
        {
            MovePageHorizontally((RectTransform)movingPage.transform, 0f);
            movingPage.alpha = 1f;
        }
        var root = ActiveCategory;
        movingPage = root.GetComponent<CanvasGroup>();
        pageMotionAt = Time.unscaledTime;
        pageMotionFrom = offset;
        MovePageHorizontally((RectTransform)root.transform, offset);
        movingPage.alpha = 0.70f;
    }

    private static void MovePageHorizontally(RectTransform page, float x) =>
        page.anchoredPosition = new Vector2(245+x, page.anchoredPosition.y);

    private GameObject BuildCell(Transform parent, int row, int col, float w, float h)
    {
        var cell = new GameObject($"Cell_{row}_{col}");
        cell.transform.SetParent(parent, false);
        var crt = cell.AddComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(w, h);
        var hitArea = cell.AddComponent<Image>();
        hitArea.color = Color.clear;

        var photoArea = new GameObject("PhotoArea", typeof(RectTransform));
        photoArea.transform.SetParent(cell.transform, false);
        var photoRect = (RectTransform)photoArea.transform;
        photoRect.anchorMin = Vector2.zero;
        photoRect.anchorMax = Vector2.one;
        photoRect.offsetMin = new Vector2(4f, 50f);
        photoRect.offsetMax = new Vector2(-4f, -4f);
        var mask = new GameObject("RoundedPhoto").AddComponent<Image>();
        mask.transform.SetParent(photoArea.transform, false);
        mask.raycastTarget = false;
        AtlasUI.Surface(mask, AtlasUI.Shape.PhotoMask, Color.white);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var fitter = mask.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        cellPhotoFitters[row, col] = fitter;

        var imgGo = new GameObject("Img"); imgGo.transform.SetParent(mask.transform, false);
        var irt = imgGo.AddComponent<RectTransform>();
        irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
        irt.offsetMin = irt.offsetMax = Vector2.zero;
        var img = imgGo.AddComponent<Image>();
        img.raycastTarget = false;
        cellImgs[row, col] = img;

        // 잠금 오버레이
        var lockGo = new GameObject("Lock"); lockGo.transform.SetParent(cell.transform, false);
        var lrt = lockGo.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = photoRect.offsetMin; lrt.offsetMax = photoRect.offsetMax;
        AtlasUI.Surface(lockGo.AddComponent<Image>(), AtlasUI.Shape.PhotoMask, BattlePixelStyle.Selected);
        var padlock = new GameObject("Padlock").AddComponent<Image>();
        padlock.transform.SetParent(lockGo.transform, false);
        padlock.rectTransform.anchorMin = padlock.rectTransform.anchorMax = new Vector2(0.5f, 0.54f);
        padlock.rectTransform.sizeDelta = new Vector2(69f, 69f);
        AtlasUI.Surface(padlock, AtlasUI.Shape.Lock, AtlasUI.Paper);
        padlock.raycastTarget = false;
        cellStateTexts[row, col] = MakeText(lockGo.transform, "StateText",
            new Vector2(0.05f, 0.20f), new Vector2(0.95f, 0.49f), Vector2.zero, Vector2.zero,
            "", 23, AtlasUI.Paper, TextAnchor.MiddleCenter);
        if (row == 1 && col>=3)
        {
            monsterArt[col-3] = StarLayout.Box(lockGo.transform,"Monster",0,-3,122,122,Color.white);
            monsterArt[col-3].preserveAspect = true;
            padlock.rectTransform.anchorMin = padlock.rectTransform.anchorMax = Vector2.one;
            padlock.rectTransform.sizeDelta = new Vector2(34,34);
            padlock.rectTransform.anchoredPosition = new Vector2(-25,-25);
            padlock.transform.SetAsLastSibling();
        }
        lockIcons[row, col] = lockGo;
        var caption = MakeText(cell.transform, "Caption", new Vector2(0.06f, 0f), new Vector2(0.94f, 0f),
            new Vector2(0f, 24f), new Vector2(0f, 42f), "", 30, AtlasUI.Paper, TextAnchor.MiddleCenter);
        caption.resizeTextForBestFit = true;
        caption.resizeTextMinSize = 16;
        caption.resizeTextMaxSize = 24;
        caption.color = BattlePixelStyle.Paper;
        cellCaptions[row, col] = caption;
        var marker = new GameObject("ExpandSeal").AddComponent<Image>();
        marker.transform.SetParent(mask.transform, false);
        marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = Vector2.one;
        marker.rectTransform.anchoredPosition = new Vector2(-43f, -43f);
        marker.rectTransform.sizeDelta = new Vector2(47f, 47f);
        marker.raycastTarget = false;
        AtlasUI.Surface(marker, AtlasUI.Shape.Seal, new Color(0.22f, 0.17f, 0.11f));
        var mark = new GameObject("ExpandMark").AddComponent<Image>();
        mark.transform.SetParent(marker.transform, false);
        mark.rectTransform.anchorMin = Vector2.zero;
        mark.rectTransform.anchorMax = Vector2.one;
        mark.rectTransform.offsetMin = Vector2.one * 3f;
        mark.rectTransform.offsetMax = Vector2.one * -3f;
        mark.raycastTarget = false;
        AtlasUI.Surface(mark, AtlasUI.Shape.Expand, AtlasUI.Paper);
        cellExpandMarks[row, col] = marker;

        // 클릭 버튼
        int r = row, c = col;
        var btn = cell.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = hitArea;
        cellButtons[row, col] = btn;
        cell.AddComponent<UIButtonFeedback>();
        btn.onClick.AddListener(() => OnCellClick(r, c));

        return cell;
    }

    // ── 전체화면 감상 패널 ────────────────────────────────────────────────
    private void BuildFullViewPanel(Transform canvasRoot)
    {
        fullViewPanel = new GameObject("GalleryFullView");
        fullViewPanel.transform.SetParent(canvasRoot, false);
        var rt = fullViewPanel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        fullViewPanel.AddComponent<Image>().color = new Color(0.018f, 0.032f, 0.045f, 1f);

        fullViewTitle = MakeText(fullViewPanel.transform, "FullViewTitle",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -50f), new Vector2(1100f, 58f),
            "", 34, UITheme.FrostText, TextAnchor.MiddleCenter);

        // ── 메인 이미지 ───────────────────────────────────────────────────
        fullViewImage = new GameObject("FullImg").AddComponent<Image>();
        fullViewImage.transform.SetParent(fullViewPanel.transform, false);
        var irt = fullViewImage.rectTransform;
        irt.anchorMin = new Vector2(0.065f, 0.075f);
        irt.anchorMax = new Vector2(0.935f, 0.90f);
        irt.sizeDelta = Vector2.zero;
        fullViewImage.preserveAspect = true;

        // ── 잠금/비공개 오버레이 (이미지 영역 위) ────────────────────────
        var lockOvGo = new GameObject("LockedOverlay");
        lockOvGo.transform.SetParent(fullViewPanel.transform, false);
        var lovrt = lockOvGo.AddComponent<RectTransform>();
        lovrt.anchorMin = irt.anchorMin;
        lovrt.anchorMax = irt.anchorMax;
        lovrt.sizeDelta = Vector2.zero;
        fullViewLockedOverlay = lockOvGo.AddComponent<Image>();
        fullViewLockedOverlay.color = new Color(0.04f, 0.04f, 0.08f, 1f);

        var lockMsgGo = new GameObject("LockMsg");
        lockMsgGo.transform.SetParent(lockOvGo.transform, false);
        var lmrt = lockMsgGo.AddComponent<RectTransform>();
        lmrt.anchorMin = lmrt.anchorMax = new Vector2(0.5f, 0.5f);
        lmrt.anchoredPosition = Vector2.zero;
        lmrt.sizeDelta = new Vector2(800f, 180f);
        fullViewLockedText = lockMsgGo.AddComponent<Text>();
        fullViewLockedText.font           = UITheme.BodyFont;
        fullViewLockedText.fontSize       = 34;
        fullViewLockedText.alignment      = TextAnchor.MiddleCenter;
        fullViewLockedText.color          = new Color(0.55f, 0.58f, 0.72f);
        fullViewLockedText.supportRichText = true;
        // 기본 잠금 메시지 — ShowFullViewAt()에서 상황에 맞게 덮어씀
        fullViewLockedText.text =
            "🔒  봉인된 기억\n<size=22><color=#666880>아직 공개되지 않은 이야기입니다\n모험을 계속하면 열립니다</color></size>";

        // ── 이전 버튼 ◀ ──────────────────────────────────────────────────
        fvPrevBtn = MakeButton(fullViewPanel.transform, "FVPrev",
            new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(72f, 130f));
        SetBtnStyle(fvPrevBtn, "◀", new Color(0.15f, 0.18f, 0.28f, 0.88f));
        fvPrevBtn.GetComponentInChildren<Text>().fontSize = 30;
        fvPrevBtn.onClick.AddListener(() => NavigateFullView(-1));

        // ── 다음 버튼 ▶ ──────────────────────────────────────────────────
        fvNextBtn = MakeButton(fullViewPanel.transform, "FVNext",
            new Vector2(1f, 0.5f), new Vector2(-44f, 0f), new Vector2(72f, 130f));
        SetBtnStyle(fvNextBtn, "▶", new Color(0.15f, 0.18f, 0.28f, 0.88f));
        fvNextBtn.GetComponentInChildren<Text>().fontSize = 30;
        fvNextBtn.onClick.AddListener(() => NavigateFullView(1));

        // ── 페이지 표시 (하단 중앙) ───────────────────────────────────────
        fvPageText = MakeText(fullViewPanel.transform, "FVPage",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 40f), new Vector2(300f, 40f),
            "", 20, new Color(0.55f, 0.6f, 0.75f), TextAnchor.MiddleCenter);

        // ── 닫기 버튼 ────────────────────────────────────────────────────
        var closeBtn = MakeButton(fullViewPanel.transform, "FVClose",
            new Vector2(1f, 1f), new Vector2(-70f, -70f), new Vector2(120f, 50f));
        SetBtnStyle(closeBtn, "✕ 닫기", new Color(0.5f, 0.2f, 0.2f));
        fullClose = closeBtn;
        closeBtn.onClick.AddListener(CloseFullView);
        MenuFocusOutline.Connect(fvPrevBtn, up: closeBtn, right: fvNextBtn);
        MenuFocusOutline.Connect(fvNextBtn, up: closeBtn, left: fvPrevBtn);
        MenuFocusOutline.Connect(closeBtn, down: fvNextBtn, left: fvPrevBtn);

        fullViewPanel.SetActive(false);
    }

    // ── 풀뷰 순서 목록 빌드 ──────────────────────────────────────────────
    private void BuildFullViewOrder()
    {
        fullViewOrder.Clear();
        switch (currentCategory)
        {
            case 0:
                for (int c = 0; c < 4; c++) fullViewOrder.Add((0, c));
                break;
            case 1:
                for (int c = 0; c < 3; c++) fullViewOrder.Add((1, c));
                break;
            case 2:
                for (int k = 0; k < defeatCount; k++) fullViewOrder.Add((1, 3 + k));
                break;
        }
    }

    // ── 인덱스 지정 풀뷰 표시 ────────────────────────────────────────────
    private void ShowFullViewAt(int index)
    {
        if (fullViewOrder.Count == 0) return;
        fullViewIndex = ((index % fullViewOrder.Count) + fullViewOrder.Count) % fullViewOrder.Count;

        var (row, col) = fullViewOrder[fullViewIndex];
        bool unlocked   = cellUnlocked[row, col];
        bool showImages = CheatManager.Instance == null || CheatManager.Instance.ShowSensitiveImages;
        var  img        = cellImgs[row, col];

        if (fullViewTitle != null)
            fullViewTitle.text = cellTitles[row, col] ?? "기록 이미지";

        if (!unlocked)
        {
            fullViewImage.gameObject.SetActive(false);
            fullViewLockedOverlay.gameObject.SetActive(true);
            fullViewLockedText.text =
                $"🔒  봉인된 기억\n<size=22><color=#7C8396>{cellUnlockHints[row, col]}</color></size>";
        }
        else if (!showImages || img == null || img.sprite == null)
        {
            fullViewImage.gameObject.SetActive(false);
            fullViewLockedOverlay.gameObject.SetActive(true);
            fullViewLockedText.text = !showImages
                ? "◈  기록 이미지 숨김\n<size=22><color=#7C8396>F1 개발 패널에서 이미지 보기를 켜세요</color></size>"
                : "◇  기록 원본이 연결되지 않았습니다\n<size=22><color=#7C8396>이미지를 다시 프로젝트에 넣으면 자동으로 표시됩니다</color></size>";
        }
        else
        {
            fullViewImage.sprite = img.sprite;
            fullViewImage.gameObject.SetActive(true);
            fullViewLockedOverlay.gameObject.SetActive(false);
        }

        if (fvPageText != null)
            fvPageText.text = $"{fullViewIndex + 1}  /  {fullViewOrder.Count}";
    }

    // ── 이전/다음 네비게이션 ─────────────────────────────────────────────
    private void NavigateFullView(int dir) => ShowFullViewAt(fullViewIndex + dir);

    private void CloseFullView()
    {
        MenuFocusOutline.ClearWithin(fullViewPanel);
        fullViewPanel.SetActive(false);
        LayoutDetailPage();
        MenuFocusOutline.Select(fullViewOrder.Count > 0 ? GetCard(fullViewIndex) : categoryButtons[currentCategory]);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 공개 API
    // ═══════════════════════════════════════════════════════════════════════
    public void Show()
    {
        fullViewPanel.SetActive(false);
        OpenDetail(Mathf.Max(1,currentStage));
        AudioManager.Instance?.PlayBGM("BGM_Gallery");
    }

    public void Hide()
    {
        MenuFocusOutline.ClearWithin(fullViewPanel);
        MenuFocusOutline.ClearWithin(detailPanel);
        detailPanel.SetActive(false);
        fullViewPanel.SetActive(false);
    }

    private void OpenDetail(int stage)
    {
        currentStage = stage;
        detailPanel.SetActive(true);
        AtlasUI.SetScenicBackdrop(detailBackdrop, stage);
        for(int i=0;i<3;i++)
        {
            bool active = i == stage-1;
            heroes[i].gameObject.SetActive(active && ProgressManager.IsStageUnlocked(stage));
            stageCards[i].image.color = active ? StarLayout.Gold : BattlePixelStyle.Selected;
            stageCards[i].GetComponentInChildren<Text>().color = active ? BattlePixelStyle.Ink : BattlePixelStyle.Paper;
        }
        detailTitle.text = StarLayout.Heroes[stage-1];
        RefreshDetail();
        SetDetailCategory(currentCategory);
        AnimateDetailPage(34);
        MenuFocusOutline.Select(stageCards[stage-1]);
    }
    /// <summary>외부 (CheatPanel 등)에서 호출 — 이미지 표시 상태 즉시 갱신</summary>
    public void RefreshAll()
    {

        if (currentStage > 0 && detailPanel != null && detailPanel.activeSelf)
            RefreshDetail();
        if (fullViewPanel != null && fullViewPanel.activeSelf)
            ShowFullViewAt(fullViewIndex);
    }

    public void RefreshImageBlocker() => RefreshAll();


    private void RefreshDetail()
    {
        int s = currentStage;

        // ── Row 0: 초상화 HP3·2·1·0 ──────────────────────────────────────
        int[] hpOrder = { 3, 2, 1, 0 };
        string[] hpTitles = { "온전한 초상", "상처 입은 초상 · HP 2", "위태로운 초상 · HP 1", "패배의 초상 · HP 0" };
        string[] hpHints =
        {
            "해당 스테이지가 열리면 복원됩니다",
            "스테이지 클리어 또는 체력 2 도달 시 해금됩니다",
            "스테이지 클리어 또는 체력 1 도달 시 해금됩니다",
            "스테이지 클리어 또는 체력 0 도달 시 해금됩니다",
        };
        for (int c = 0; c < 4; c++)
        {
            int hp        = hpOrder[c];
            bool unlocked = ProgressManager.IsStageUnlocked(s)
                         && ProgressManager.IsGalleryUnlocked(s, hp);
            SetCellMetadata(0, c, hpTitles[c], hpHints[c]);
            Sprite hpSprite = s == 3
                ? LoadSprite($"Portraits/Stage3/Stage3A_HP{hp}")
                  ?? LoadSprite($"Portraits/Stage3/Stage3_HP{hp}")
                : LoadSprite($"Portraits/Stage{s}/Stage{s}_Status_HP{hp}")
                  ?? LoadSprite($"Portraits/Stage{s}/Stage{s}_HP{hp}");
            SetCell(0, c, unlocked,
                unlocked ? hpSprite : null);
        }

        // ── Row 1 col 0: 스테이지 입장 (Landscape) ───────────────────────
        {
            bool unlocked = ProgressManager.IsStageUnlocked(s);
            SetCellMetadata(1, 0, "스테이지 입장", "스테이지가 열리면 해금됩니다");
            SetCell(1, 0, unlocked,
                unlocked
                    ? StageArt.Entrance(s)
                      ?? (s == 3 ? LoadSprite("Stage/Stage3/Landscape_Character_3A") : null)
                      ?? LoadSprite($"Stage/Stage{s}/Landscape_Character_{s}")
                      ?? LoadSprite($"Stage/Stage{s}/Landscape_{s}")
                    : null);
        }
        // ── Row 1 col 1: 배경 ────────────────────────────────────────────
        {
            bool unlocked = ProgressManager.IsBackgroundUnlocked(s);
            SetCellMetadata(1, 1, "전장의 풍경", "해당 스테이지에 처음 진입하면 해금됩니다");
            SetCell(1, 1, unlocked,
                unlocked ? StageArt.Battle(s) ?? LoadSprite($"Stage/Stage{s}/Background_{s}") : null);
        }
        // ── Row 1 col 2: 클리어 ──────────────────────────────────────────
        {
            bool unlocked = ProgressManager.IsClearUnlocked(s);
            SetCellMetadata(1, 2, "승리의 기록", "클리어하면 이 스테이지의 그림이 모두 열립니다");
            SetCell(1, 2, unlocked,
                unlocked
                    ? StageArt.Victory(s)
                      ?? (s == 3 ? LoadSprite("Stage/Stage3/StageClear_Character_3A") : null)
                      ?? LoadSprite($"Stage/Stage{s}/StageClear_Character_{s}")
                      ?? LoadSprite($"Stage/Stage{s}/StageClear_{s}")
                    : null);
        }
        // ── Row 1 col 3~8: 패배 이미지 (스테이지별 활성/비활성) ─────────
        var killerKeys  = GetStageKillerKeys(s);
        defeatCount = Mathf.Min(killerKeys.Count, MAX_DEFEAT_CELLS);

        for (int k = 0; k < defeatCount; k++)
        {
            bool unlocked = ProgressManager.IsDefeatUnlocked(s, killerKeys[k].key);
            string defeatHint = killerKeys[k].key == "Trap"
                ? "스테이지 클리어 또는 함정 피해로 패배 시 해금됩니다"
                : $"스테이지 클리어 또는 {KoreanLabel(killerKeys[k].key)}에게 패배 시 해금됩니다";
            SetCellMetadata(1, 3 + k, killerKeys[k].displayLabel, defeatHint);
            Sprite defeatSprite = (s >= 1 && s <= 3
                                   ? LoadSprite($"Defeat/Stage{s}/GameOver_Stage{s}A_{killerKeys[k].key}")
                                   : null)
                                ?? LoadSprite($"Defeat/Stage{s}/GameOver_Stage{s}_{killerKeys[k].key}");
            SetCell(1, 3 + k, unlocked, unlocked ? defeatSprite : null);
            var art = monsterArt[k];
            string key = killerKeys[k].key;
            string id = key == "Centaur" ? "Centaurus" : key;
            art.sprite = key == "Trap"
                ? UnitSpriteCache.LoadSprite($"FloorObjects/Stage{s}/Trap_Stage{s}")
                : UnitSpriteCache.LoadSprite($"Units/Stage{s}/{id}_Stage{s}") ?? UnitSpriteCache.LoadSprite($"Units/Stage{s}/{id}");
            art.enabled = !unlocked && art.sprite != null;
            art.color = ProgressManager.IsStageUnlocked(s) ? new Color(.90f,.93f,1f,.95f) : new Color(.23f,.27f,.33f);
            if (art.enabled) cellStateTexts[1,3+k].text = "";
        }
        int[] totals = {4,3,defeatCount};
        string[] labels = {"캐릭터 그림","전장 그림","패배 그림"};
        int collected = 0;
        for(int i=0;i<3;i++)
        {
            int n = 0;
            for(int j=0;j<totals[i];j++)
                if(cellUnlocked[i==0 ? 0 : 1,j+(i==2 ? 3 : 0)]) n++;
            categoryButtons[i].GetComponentInChildren<Text>().text = $"{labels[i]}   {n}/{totals[i]}";
            collected += n;
        }
        collection.text = $"수집한 그림   {collected} / {7+defeatCount}";
        BuildFullViewOrder();
        LayoutDetailPage();
    }

    // ── 스테이지별 패배 이미지 키 목록 ───────────────────────────────────────

    private struct KillerKeyEntry
    {
        public string key;          // 영문 식별 키 (LastKillerName · 이미지 파일명 공용)
        public string displayLabel; // 갤러리 헤더 한국어 표시 이름
    }

    private List<KillerKeyEntry> GetStageKillerKeys(int stage)
    {
        // EnemySpawnManager 가 있으면 CSV 기반 동적 조회
        if (EnemySpawnManager.Instance != null)
        {
            var list    = new List<KillerKeyEntry>();
            var indices = EnemySpawnManager.Instance.GetUniqueEnemyIndices(stage);
            foreach (int idx in indices)
            {
                string k = EnemyDataTable.Contains(idx)
                    ? EnemyDataTable.Get(idx).Name.Replace(" ", "")
                    : $"Monster{idx}";
                k = Unit.NormalizePlayerKillerKey(k);
                list.Add(new KillerKeyEntry { key = k, displayLabel = KoreanLabel(k) + " 패배" });
            }
            list.Add(new KillerKeyEntry { key = "Trap", displayLabel = TrapStoryTitle(stage) });
            return list;
        }

        // EnemySpawnManager 가 없을 때 하드코딩 폴백
        return GetFallbackKillerKeys(stage);
    }

    /// <summary>
    /// EnemySpawnManager 가 씬에 없을 때 사용하는 정적 폴백.
    /// 기획서 v1.4 기준 스테이지별 몬스터 목록을 하드코딩.
    /// </summary>
    private static List<KillerKeyEntry> GetFallbackKillerKeys(int stage)
    {
        string[] keys = stage switch
        {
            1 => new[] { "Orc", "Goblin", "Centaur", "BriarHound" },
            2 => new[] { "Slime", "Eyeball", "ShadowHand", "Golem", "EclipseMarten" },
            3 => new[] { "StarMoth", "Doppelganger", "ChronoOwl", "Archmage" },
            _ => new string[0]
        };

        var list = new List<KillerKeyEntry>();
        foreach (var k in keys)
            list.Add(new KillerKeyEntry { key = k, displayLabel = KoreanLabel(k) + " 패배" });
        list.Add(new KillerKeyEntry { key = "Trap", displayLabel = TrapStoryTitle(stage) });
        return list;
    }

    /// <summary>영문 식별 키 → 갤러리 표시용 한국어 이름</summary>
    private static string KoreanLabel(string key) => key switch
    {
        "Orc"        => "오크",
        "Goblin"     => "고블린",
        "Centaur"    => "켄타우로스",
        "BriarHound" => "가시 사냥개",
        "Slime"      => "슬라임",
        "Eyeball"    => "아이볼",
        "ShadowHand" => "그림자 손",
        "Golem"      => "골렘",
        "EclipseMarten" => "월식 담비",
        "StarMoth"     => "별나방",
        "Doppelganger" => "도플갱어",
        "Archmage"     => "대마법사",
        "ChronoOwl"    => "시계 부엉이",
        _            => key   // 미등록 키는 영문 그대로
    };

    private static string TrapStoryTitle(int stage) => stage switch
    {
        1 => "가시꽃의 올가미",
        2 => "달빛의 덫",
        _ => "별무늬의 봉인",
    };

    private void SetCellMetadata(int row, int col, string title, string unlockHint)
    {
        cellTitles[row, col] = title;
        cellUnlockHints[row, col] = unlockHint;
        cellCaptions[row, col].text = title;
    }

    private void SetCell(int row, int col, bool unlocked, Sprite sprite)
    {
        if (cellImgs[row, col] == null) return; // 미사용 슬롯 방어

        cellUnlocked[row, col] = unlocked;

        bool showImages = CheatManager.Instance == null || CheatManager.Instance.ShowSensitiveImages;
        cellExpandMarks[row, col].gameObject.SetActive(unlocked && showImages && sprite != null);

        if (!unlocked)
        {
            lockIcons[row, col].SetActive(true);
            if (cellStateTexts[row, col] != null)
                cellStateTexts[row, col].text = "";
            cellImgs[row, col].sprite = null;
            cellImgs[row, col].color  = Color.clear;
        }
        else if (!showImages)
        {
            lockIcons[row, col].SetActive(true);
            if (cellStateTexts[row, col] != null)
                cellStateTexts[row, col].text =
                    "F1에서 그림 표시";
            cellImgs[row, col].sprite = null;
            cellImgs[row, col].color = Color.clear;
        }
        else if (sprite != null)
        {
            lockIcons[row, col].SetActive(false);
            cellImgs[row, col].sprite = sprite;
            cellImgs[row, col].color  = Color.white;
            cellPhotoFitters[row, col].aspectRatio = sprite.rect.width / sprite.rect.height;
        }
        else
        {
            lockIcons[row, col].SetActive(true);
            if (cellStateTexts[row, col] != null)
                cellStateTexts[row, col].text =
                    "그림 파일 없음";
            cellImgs[row, col].sprite = null;
            cellImgs[row, col].color = Color.clear;
        }
    }

    private void OnCellClick(int row, int col)
    {
        if (!cellUnlocked[row, col])
        {
            ShowToast(cellUnlockHints[row, col] ?? "아직 봉인된 기록입니다.");
            return;
        }

        // 풀뷰 순서에서 해당 셀 인덱스 찾기
        int idx = fullViewOrder.IndexOf((row, col));
        if (idx < 0) return;

        ShowFullViewAt(idx);
        fullViewPanel.transform.SetAsLastSibling();
        fullViewPanel.SetActive(true);
        MenuFocusOutline.Select(fullClose);
    }

    private void ShowToast(string msg, float duration = 2f)
    {
        if (toastText == null) return;
        toastText.text = msg;
        toastTimer = duration;
    }

    // ── 헬퍼 ─────────────────────────────────────────────────────────────
    private static Sprite LoadSprite(string path)
    {
        return UnitSpriteCache.LoadSprite(path);
    }

    private void SetBtnStyle(Button btn, string label, Color color)
    {
        UITheme.SetButtonAccent(btn.GetComponent<Image>(), color);
        btn.GetComponentInChildren<Text>().text = label;
    }

    private Button MakeButton(Transform parent, string name,
        Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        UITheme.PrepareButton(btn, UITheme.CardSoft);
        var lgo = new GameObject("Label"); lgo.transform.SetParent(go.transform, false);
        var lrt = lgo.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.sizeDelta = Vector2.zero;
        var txt = lgo.AddComponent<Text>();
        txt.fontSize = 27; txt.color = Color.white; txt.alignment = TextAnchor.MiddleCenter;
        txt.font = UITheme.BodyFont;
        UITheme.StyleText(txt, true);
        UITheme.FitButtonLabel(txt, 15, 27, 22f, 8f);
        return btn;
    }

    private Text MakeText(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size,
        string content, int fontSize, Color color, TextAnchor alignment)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var txt = go.AddComponent<Text>();
        txt.text = content; txt.fontSize = Mathf.Max(20, fontSize); txt.color = color;
        txt.alignment = alignment;
        txt.font = UITheme.BodyFont;
        txt.supportRichText = true;
        UITheme.StyleText(txt, fontSize >= 30);
        return txt;
    }
}
