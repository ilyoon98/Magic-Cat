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

    // ── UI 참조 ───────────────────────────────────────────────────────────
    private GameObject stageSelectPanel;
    private RectTransform stageCoverGroup;
    private Vector2 stagePanelSize;
    private GameObject detailPanel;
    private readonly Button[] stageCards = new Button[3];

    private readonly Text[]   cardCountTexts = new Text[3];
    private readonly Image[]  cardProgressFills = new Image[3];
    private readonly Text[]   cardStatusTexts = new Text[3];
    private readonly Image[]  cardPortraitImgs = new Image[3];
    private readonly bool[] safeCardPortraits = new bool[3];
    private readonly GameObject[] cardImageBlockers = new GameObject[3];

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
    private int detailPage;
    private int defeatCount;
    private Button pageBack, pageNext;
    private Button detailBack, fullClose;
    private Text detailPageNumber;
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
        if (stageSelectPanel != null && stageSelectPanel.activeInHierarchy
            && ((RectTransform)stageSelectPanel.transform).rect.size != stagePanelSize)
            LayoutStageCovers();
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
        else if (detailPanel != null && detailPanel.activeSelf)
        {
            if (keyboard?.pageUpKey.wasPressedThisFrame == true) ShiftPage(-1);
            else if (keyboard?.pageDownKey.wasPressedThisFrame == true) ShiftPage(1);
        }

        if (keyboard?.escapeKey.wasPressedThisFrame != true && gamepad?.buttonEast.wasPressedThisFrame != true) return;

        if (fullViewPanel != null && fullViewPanel.activeSelf)
        {
            CloseFullView();
        }
        else if (detailPanel != null && detailPanel.activeSelf)
        {
            MenuFocusOutline.ClearWithin(detailPanel);
            detailPanel.SetActive(false);
            ShowStageCards();
        }
        else if (stageSelectPanel != null && stageSelectPanel.activeSelf)
        { Hide(); TitleScreen.Instance?.Show(); }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Build
    // ═══════════════════════════════════════════════════════════════════════
    public void Build(Transform canvasRoot)
    {
        BuildStageSelectPanel(canvasRoot);
        BuildDetailPanel(canvasRoot);
        BuildFullViewPanel(canvasRoot);
        stageSelectPanel.SetActive(false);
        detailPanel.SetActive(false);
    }

    // ── 갤러리 스테이지 선택 패널 ─────────────────────────────────────────
    private void BuildStageSelectPanel(Transform canvasRoot)
    {
        stageSelectPanel = new GameObject("GalleryStageSelect");
        stageSelectPanel.transform.SetParent(canvasRoot, false);
        var rt = stageSelectPanel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        UITheme.ApplyScreen(stageSelectPanel.AddComponent<Image>(), new Color(0.088f, 0.091f, 0.068f));
        AtlasUI.AddScenicBackdrop(stageSelectPanel.transform, 1);

        MakeText(stageSelectPanel.transform, "Title",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -76), new Vector2(760, 80),
            "그림 모음", 56, UITheme.StarlightGold, TextAnchor.MiddleCenter);

        stageCoverGroup = (RectTransform)new GameObject("Covers", typeof(RectTransform)).transform;
        stageCoverGroup.SetParent(stageSelectPanel.transform, false);
        stageCoverGroup.anchorMin = stageCoverGroup.anchorMax = Vector2.one * 0.5f;
        stageCoverGroup.anchoredPosition = Vector2.zero;

        float[] xPos = { -510f, 0f, 510f };
        Color[] colors = {
            new Color(0.35f, 0.65f, 1.00f),
            new Color(0.70f, 0.35f, 1.00f),
            new Color(0.95f, 0.85f, 0.30f),
        };

        for (int i = 0; i < 3; i++)
        {
            int stage = i + 1;
            var card = new GameObject($"StageCard{stage}");
            card.transform.SetParent(stageCoverGroup, false);
            var crt = card.AddComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            // 스테이지 선택 화면과 같은 세로 리듬을 사용해 부제와 카드가 겹치지 않게 한다.
            crt.anchoredPosition = new Vector2(xPos[i], -50f);
            crt.sizeDelta = new Vector2(480f, 600f);
            AtlasUI.Surface(card.AddComponent<Image>(), AtlasUI.Shape.Paper,
                new Color(0.22f, 0.18f, 0.13f, 0.99f));

            var portraitFrame = new GameObject("PortraitFrame");
            portraitFrame.transform.SetParent(card.transform, false);
            var portraitFrameRt = portraitFrame.AddComponent<RectTransform>();
            portraitFrameRt.anchorMin = portraitFrameRt.anchorMax = new Vector2(0.5f, 0.5f);
            portraitFrameRt.anchoredPosition = new Vector2(0f, 59f);
            portraitFrameRt.sizeDelta = new Vector2(243f, 346f);
            AtlasUI.Surface(portraitFrame.AddComponent<Image>(), AtlasUI.Shape.PhotoMask,
                new Color(0.10f, 0.15f, 0.20f, 1f));
            portraitFrame.AddComponent<Mask>();

            Sprite portraitSprite = (stage == 3 ? LoadSprite("UI/StageSelect/StageSelect_Stage3A") : null)
                                 ?? LoadSprite($"UI/StageSelect/StageSelect_Stage{stage}");
            safeCardPortraits[i] = portraitSprite != null;
            portraitSprite ??= LoadSprite($"Portraits/Stage{stage}/Stage{stage}_HP3");
            if (portraitSprite != null)
            {
                var portraitGo = new GameObject("Portrait");
                portraitGo.transform.SetParent(portraitFrame.transform, false);
                var portraitRt = portraitGo.AddComponent<RectTransform>();
                portraitRt.anchorMin = Vector2.zero;
                portraitRt.anchorMax = Vector2.one;
                Vector2 inset = Vector2.one * (stage == 3 ? -3f : 2f);
                portraitRt.offsetMin = inset;
                portraitRt.offsetMax = -inset;
                var portrait = portraitGo.AddComponent<Image>();
                portrait.sprite = portraitSprite;
                portrait.preserveAspect = true;
                portrait.color = Color.white;
                cardPortraitImgs[i] = portrait;

                var blocker = new GameObject("ImageBlocker");
                blocker.transform.SetParent(portraitFrame.transform, false);
                var blockerRt = blocker.AddComponent<RectTransform>();
                blockerRt.anchorMin = Vector2.zero;
                blockerRt.anchorMax = Vector2.one;
                blockerRt.offsetMin = new Vector2(8f, 8f);
                blockerRt.offsetMax = new Vector2(-8f, -8f);
                blocker.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.065f, 0.96f);
                MakeText(blocker.transform, "BlockerLabel",
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    "◈  기록 이미지 숨김\n<size=18><color=#8294A8>F1 · 이미지 보기</color></size>",
                    25, UITheme.MutedText, TextAnchor.MiddleCenter);
                cardImageBlockers[i] = blocker;
            }
            else
            {
                MakeText(portraitFrame.transform, "PortraitPlaceholder",
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    $"0{stage}\n<size=22>기록 준비 중</size>", 82,
                    new Color(colors[i].r, colors[i].g, colors[i].b, 0.32f),
                    TextAnchor.MiddleCenter);
            }

            // 상단 컬러 바
            var bar = new GameObject("Bar"); bar.transform.SetParent(card.transform, false);
            var brt = bar.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0,1); brt.anchorMax = new Vector2(1,1);
            brt.pivot = new Vector2(0.5f,1f); brt.anchoredPosition = Vector2.zero; brt.sizeDelta = new Vector2(0,8);
            bar.AddComponent<Image>().color = colors[i];

            MakeText(card.transform, "StageLbl",
                new Vector2(0.5f,1f), new Vector2(0.5f,1f),
                new Vector2(0,-52), new Vector2(440,48),
                $"STAGE 0{stage}", 31, colors[i], TextAnchor.MiddleCenter);

            MakeText(card.transform, "CharLbl",
                new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
                new Vector2(0,-132), new Vector2(440,48),
                StageManager.GetCharacterName(stage), 34, UITheme.FrostText, TextAnchor.MiddleCenter);

            cardCountTexts[i] = MakeText(card.transform, "CountLbl",
                new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
                new Vector2(0,-180), new Vector2(380,34),
                "수집 기록  0 / 0", 23, UITheme.MutedText, TextAnchor.MiddleCenter);

            var progressTrack = new GameObject("ProgressTrack");
            progressTrack.transform.SetParent(card.transform, false);
            var progressTrackRt = progressTrack.AddComponent<RectTransform>();
            progressTrackRt.anchorMin = progressTrackRt.anchorMax = new Vector2(0.5f, 0.5f);
            progressTrackRt.anchoredPosition = new Vector2(0f, -216f);
            progressTrackRt.sizeDelta = new Vector2(360f, 10f);
            progressTrack.AddComponent<Image>().color = new Color(0.08f, 0.12f, 0.18f, 1f);

            var progressFill = new GameObject("ProgressFill");
            progressFill.transform.SetParent(progressTrack.transform, false);
            var progressFillRt = progressFill.AddComponent<RectTransform>();
            progressFillRt.anchorMin = Vector2.zero;
            progressFillRt.anchorMax = new Vector2(0f, 1f);
            progressFillRt.pivot = new Vector2(0f, 0.5f);
            progressFillRt.offsetMin = Vector2.zero;
            progressFillRt.offsetMax = Vector2.zero;
            cardProgressFills[i] = progressFill.AddComponent<Image>();
            cardProgressFills[i].color = colors[i];

            cardStatusTexts[i] = MakeText(card.transform, "StatusLbl",
                new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
                new Vector2(0,-252), new Vector2(400,30),
                "", 20, colors[i], TextAnchor.MiddleCenter);

            var btn = card.AddComponent<Button>();
            card.AddComponent<UIButtonFeedback>();
            btn.transition = Selectable.Transition.ColorTint;
            var colors2 = btn.colors;
            colors2.highlightedColor = new Color(1.2f,1.2f,1.2f,1f);
            btn.colors = colors2;
            btn.onClick.AddListener(() => AudioManager.Instance?.PlaySFX("SFX_UI_Click"));
            btn.onClick.AddListener(() => OpenDetail(stage));
            stageCards[i] = btn;
        }

        var closeBtn = MakeButton(stageSelectPanel.transform, "CloseBtn",
            new Vector2(0.5f, 0f), new Vector2(0, 38), new Vector2(230, 78));
        SetBtnStyle(closeBtn, "닫기", new Color(0.28f, 0.28f, 0.33f));
        closeBtn.onClick.AddListener(() => { Hide(); TitleScreen.Instance?.Show(); });
        for (int i = 0; i < stageCards.Length; i++)
            MenuFocusOutline.Connect(stageCards[i], down: closeBtn,
                left: i > 0 ? stageCards[i - 1] : null,
                right: i + 1 < stageCards.Length ? stageCards[i + 1] : null);
        MenuFocusOutline.Connect(closeBtn, up: stageCards[0]);
    }

    // ── 상세 패널 ─────────────────────────────────────────────────────────
    private void BuildDetailPanel(Transform canvasRoot)
    {
        detailPanel = new GameObject("GalleryDetail");
        detailPanel.transform.SetParent(canvasRoot, false);
        var rt = detailPanel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        UITheme.ApplyScreen(detailPanel.AddComponent<Image>(), new Color(0.088f, 0.091f, 0.068f));
        detailBackdrop = AtlasUI.AddScenicBackdrop(detailPanel.transform, 1);

        detailTitle = MakeText(detailPanel.transform, "DetailTitle",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -65), new Vector2(800, 64),
            "", 48, UITheme.StarlightGold, TextAnchor.MiddleCenter);

        // 상세 화면 탐색은 하단의 작은 뒤로 버튼 대신 좌측 상단에 고정한다.
        var backBtn = MakeButton(detailPanel.transform, "BackBtn",
            new Vector2(0f, 1f), new Vector2(128f, -62f), new Vector2(210f, 68f));
        detailBack = backBtn;
        SetBtnStyle(backBtn, "← 그림 모음", new Color(0.20f, 0.27f, 0.36f));
        backBtn.onClick.AddListener(() =>
        {
            MenuFocusOutline.ClearWithin(detailPanel);
            detailPanel.SetActive(false);
            ShowStageCards();
        });

        string[] tabLabels = { "캐릭터 그림", "전장 그림", "패배 그림" };
        for (int i = 0; i < categoryButtons.Length; i++)
        {
            int category = i;
            categoryButtons[i] = MakeButton(detailPanel.transform, $"CategoryTab{i}",
                new Vector2(0.5f, 1f), new Vector2((i - 1) * 338f, -139f), new Vector2(310f, 70f));
            var label = categoryButtons[i].GetComponentInChildren<Text>();
            label.text = tabLabels[i];
            UITheme.FitButtonLabel(label, 22, 34, 22f, 9f);
            categoryButtons[i].onClick.AddListener(() =>
            {
                SetDetailCategory(category);
                MenuFocusOutline.Select(categoryButtons[category]);
            });
        }

        portraitCategoryRoot = MakeCategoryRoot(detailPanel.transform, "PortraitCategory");
        battlefieldCategoryRoot = MakeCategoryRoot(detailPanel.transform, "BattlefieldCategory");
        defeatCategoryRoot = MakeCategoryRoot(detailPanel.transform, "DefeatCategory");

        for (int c = 0; c < 4; c++)
            BuildCell(portraitCategoryRoot.transform, 0, c, 450f, 570f);
        for (int c = 0; c < 3; c++)
            BuildCell(battlefieldCategoryRoot.transform, 1, c, 1070f, 574f);
        for (int k = 0; k < MAX_DEFEAT_CELLS; k++)
            BuildCell(defeatCategoryRoot.transform, 1, 3 + k, 640f, 448f);

        var bottom = new Vector2(0.5f, 0f);
        pageBack = MakeButton(detailPanel.transform, "PrevPage", bottom, new Vector2(-162f, 57f), new Vector2(115f, 58f));
        pageNext = MakeButton(detailPanel.transform, "NextPage", bottom, new Vector2(162f, 57f), new Vector2(115f, 58f));
        AtlasUI.Surface(backBtn.image, AtlasUI.Shape.Tab, AtlasUI.Charcoal);
        foreach (var button in new[] { pageBack, pageNext })
            AtlasUI.Surface(button.image, AtlasUI.Shape.Tab, new Color(0.49f, 0.35f, 0.22f));
        pageBack.GetComponentInChildren<Text>().text = "←";
        pageNext.GetComponentInChildren<Text>().text = "→";
        pageBack.onClick.AddListener(() => ShiftPage(-1));
        pageNext.onClick.AddListener(() => ShiftPage(1));
        detailPageNumber = MakeText(detailPanel.transform, "DetailPage", bottom, bottom,
            new Vector2(0f, 57f), new Vector2(140f, 53f), "", 28, AtlasUI.Paper, TextAnchor.MiddleCenter);

        // 잠금 클릭 토스트
        toastText = MakeText(detailPanel.transform, "ToastText",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -204), new Vector2(770, 34),
            "", 22, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter);

        SetDetailCategory(0);
    }

    private static GameObject MakeCategoryRoot(Transform parent, string name)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        var rt = root.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(22f, 90f);
        rt.offsetMax = new Vector2(-22f, -184f);
        root.AddComponent<CanvasGroup>();
        return root;
    }

    private void SetDetailCategory(int category)
    {
        bool changed = currentCategory != category;
        currentCategory = Mathf.Clamp(category, 0, 2);
        detailPage = 0;
        detailBackdrop.enabled = currentCategory != 1 && detailBackdrop.sprite != null;
        if (portraitCategoryRoot != null) portraitCategoryRoot.SetActive(currentCategory == 0);
        if (battlefieldCategoryRoot != null) battlefieldCategoryRoot.SetActive(currentCategory == 1);
        if (defeatCategoryRoot != null) defeatCategoryRoot.SetActive(currentCategory == 2);

        for (int i = 0; i < categoryButtons.Length; i++)
        {
            if (categoryButtons[i] == null) continue;
            AtlasUI.Surface(categoryButtons[i].image, AtlasUI.Shape.Tab,
                i == currentCategory ? UITheme.StarlightGold : new Color(0.35f, 0.29f, 0.19f));
            var text = categoryButtons[i].GetComponentInChildren<Text>();
            text.color = i == currentCategory ? AtlasUI.Ink : new Color(1f, 0.87f, 0.63f);
            text.GetComponent<Shadow>().enabled = i != currentCategory;
        }

        BuildFullViewOrder();
        LayoutDetailPage();
        if (changed) AnimateDetailPage(16f);
    }

    private void ShiftPage(int direction)
    {
        int page = Mathf.Clamp(detailPage + direction, 0, DetailPageCount - 1);
        if (page == detailPage) return;
        detailPage = page;
        LayoutDetailPage();
        AnimateDetailPage(direction * 38f);
        Button arrow = direction > 0 ? pageNext : pageBack;
        if (!arrow.interactable)
            MenuFocusOutline.Select(direction > 0 ? pageBack : pageNext);
        else if (!MenuFocusOutline.CanSelect(MenuFocusOutline.Current))
            MenuFocusOutline.Select(arrow);
    }

    private int CardsPerPage => currentCategory == 1 ? 1 : 2;
    private int DetailPageCount => Mathf.Max(1, (fullViewOrder.Count + CardsPerPage - 1) / CardsPerPage);

    private void LayoutDetailPage()
    {
        detailSize = ((RectTransform)detailPanel.transform).rect.size;
        detailPage = Mathf.Clamp(detailPage, 0, DetailPageCount - 1);
        int first = detailPage * CardsPerPage;
        int count = Mathf.Min(CardsPerPage, fullViewOrder.Count - first);
        for (int row = 0; row < ROWS; row++)
        for (int col = 0; col < COLS; col++)
        {
            if (cellImgs[row, col] == null) continue;
            int index = fullViewOrder.IndexOf((row, col));
            var card = cellButtons[row, col].gameObject;
            bool visible = index >= first && index < first + count;
            if (card.activeSelf != visible) card.SetActive(visible);
        }
        Vector2 nominal = currentCategory switch
        {
            0 => new Vector2(450f, 570f),
            1 => new Vector2(1070f, 574f),
            _ => count == 1 ? new Vector2(1010f, 536f) : new Vector2(640f, 444f)
        };
        float spacing = currentCategory == 0 ? 500f : 686f;
        var region = ActiveCategory.GetComponent<RectTransform>().rect;
        float rowWidth = nominal.x + Mathf.Max(0, count - 1) * spacing;
        float fit = Mathf.Clamp(Mathf.Min((region.width - 20f) / rowWidth, (region.height - 16f) / nominal.y), 0.1f, 1f);
        for (int i = 0; i < count; i++)
        {
            var (row, col) = fullViewOrder[first + i];
            var rect = (RectTransform)cellButtons[row, col].transform;
            rect.anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * spacing * fit, 0f);
            rect.sizeDelta = nominal * fit;
        }
        pageBack.interactable = detailPage > 0;
        pageNext.interactable = detailPage + 1 < DetailPageCount;
        detailPageNumber.text = $"{detailPage + 1} / {DetailPageCount}";
        Button firstCard = count > 0 ? GetCard(first) : null;
        Button pager = pageNext.interactable ? pageNext : pageBack;
        for (int i = 0; i < categoryButtons.Length; i++)
            MenuFocusOutline.Connect(categoryButtons[i], down: firstCard,
                left: i > 0 ? categoryButtons[i - 1] : detailBack,
                right: i < categoryButtons.Length - 1 ? categoryButtons[i + 1] : null);
        MenuFocusOutline.Connect(detailBack, down: categoryButtons[0], right: categoryButtons[0]);
        for (int i = 0; i < count; i++)
            MenuFocusOutline.Connect(GetCard(first + i), up: categoryButtons[currentCategory], down: pager,
                left: i > 0 ? GetCard(first + i - 1) : null,
                right: i < count - 1 ? GetCard(first + i + 1) : null);
        MenuFocusOutline.Connect(pageBack, up: firstCard, right: pageNext);
        MenuFocusOutline.Connect(pageNext, up: firstCard, left: pageBack);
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
        page.anchoredPosition = new Vector2(x, page.anchoredPosition.y);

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
        AtlasUI.Surface(lockGo.AddComponent<Image>(), AtlasUI.Shape.PhotoMask, new Color(0.24f, 0.22f, 0.18f, 0.88f));
        var padlock = new GameObject("Padlock").AddComponent<Image>();
        padlock.transform.SetParent(lockGo.transform, false);
        padlock.rectTransform.anchorMin = padlock.rectTransform.anchorMax = new Vector2(0.5f, 0.54f);
        padlock.rectTransform.sizeDelta = new Vector2(69f, 69f);
        AtlasUI.Surface(padlock, AtlasUI.Shape.Lock, AtlasUI.Paper);
        padlock.raycastTarget = false;
        cellStateTexts[row, col] = MakeText(lockGo.transform, "StateText",
            new Vector2(0.05f, 0.20f), new Vector2(0.95f, 0.49f), Vector2.zero, Vector2.zero,
            "", 23, AtlasUI.Paper, TextAnchor.MiddleCenter);
        lockIcons[row, col] = lockGo;
        var caption = MakeText(cell.transform, "Caption", new Vector2(0.06f, 0f), new Vector2(0.94f, 0f),
            new Vector2(0f, 24f), new Vector2(0f, 42f), "", 30, AtlasUI.Paper, TextAnchor.MiddleCenter);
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
        detailPage = fullViewIndex / CardsPerPage;
        LayoutDetailPage();
        MenuFocusOutline.Select(fullViewOrder.Count > 0 ? GetCard(fullViewIndex) : categoryButtons[currentCategory]);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 공개 API
    // ═══════════════════════════════════════════════════════════════════════
    public void Show()
    {
        RefreshCoverPortraits();
        detailPanel.SetActive(false);
        fullViewPanel.SetActive(false);
        ShowStageCards();
        AudioManager.Instance?.PlayBGM("BGM_Gallery");
    }

    private void RefreshCoverPortraits()
    {
        bool showImages = CheatManager.Instance == null || CheatManager.Instance.ShowSensitiveImages;
        for (int i = 0; i < 3; i++)
        {
            bool showPortrait = safeCardPortraits[i] || showImages;
            if (cardPortraitImgs[i] != null)
                cardPortraitImgs[i].enabled = showPortrait;
            if (cardImageBlockers[i] != null)
                cardImageBlockers[i].SetActive(!showPortrait);
        }
    }

    public void Hide()
    {
        MenuFocusOutline.ClearWithin(fullViewPanel);
        MenuFocusOutline.ClearWithin(detailPanel);
        MenuFocusOutline.ClearWithin(stageSelectPanel);
        stageSelectPanel.SetActive(false);
        detailPanel.SetActive(false);
        fullViewPanel.SetActive(false);
    }

    private void ShowStageCards()
    {
        stageSelectPanel.SetActive(true);
        LayoutStageCovers();
        RefreshStageCards();
        MenuFocusOutline.Select(stageCards[Mathf.Clamp(currentStage - 1, 0, stageCards.Length - 1)]);
    }

    private void LayoutStageCovers()
    {
        stagePanelSize = ((RectTransform)stageSelectPanel.transform).rect.size;
        if (stagePanelSize.x <= 0f || stagePanelSize.y <= 0f) return;
        float widthScale = (stagePanelSize.x - 64f) / 1500f;
        float heightScale = (stagePanelSize.y - 230f) / 600f;
        float fit = Mathf.Clamp(Mathf.Min(widthScale, heightScale), 0.2f, 1f);
        stageCoverGroup.localScale = Vector3.one * fit;
    }

    private void OpenDetail(int stage)
    {
        currentStage = stage;
        AtlasUI.SetScenicBackdrop(detailBackdrop, stage);
        detailTitle.text = $"스테이지 {stage}  ·  {StageManager.GetCharacterName(stage)}";
        MenuFocusOutline.ClearWithin(stageSelectPanel);
        stageSelectPanel.SetActive(false);
        detailPanel.SetActive(true);
        SetDetailCategory(0);
        RefreshDetail();
        MenuFocusOutline.Select(categoryButtons[0]);
    }

    /// <summary>외부 (CheatPanel 등)에서 호출 — 이미지 표시 상태 즉시 갱신</summary>
    public void RefreshAll()
    {
        RefreshCoverPortraits();
        RefreshStageCards();
        if (currentStage > 0 && detailPanel != null && detailPanel.activeSelf)
            RefreshDetail();
        if (fullViewPanel != null && fullViewPanel.activeSelf)
            ShowFullViewAt(fullViewIndex);
    }

    public void RefreshImageBlocker() => RefreshAll();

    private void RefreshStageCards()
    {
        for (int stage = 1; stage <= 3; stage++)
        {
            int index = stage - 1;
            GetCollectionProgress(stage, out int collected, out int total);

            if (cardCountTexts[index] != null)
                cardCountTexts[index].text = $"수집 기록  {collected} / {total}";

            if (cardProgressFills[index] != null)
            {
                float ratio = total > 0 ? collected / (float)total : 0f;
                cardProgressFills[index].rectTransform.anchorMax = new Vector2(ratio, 1f);
            }

            if (cardStatusTexts[index] != null)
            {
                bool complete = total > 0 && collected >= total;
                cardStatusTexts[index].text = complete ? "모든 그림 수집" : "";
            }
        }
    }

    private void GetCollectionProgress(int stage, out int collected, out int total)
    {
        collected = 0;
        total = 0;

        for (int hp = 3; hp >= 0; hp--)
        {
            total++;
            if (ProgressManager.IsStageUnlocked(stage) && ProgressManager.IsGalleryUnlocked(stage, hp))
                collected++;
        }

        total += 3;
        if (ProgressManager.IsStageUnlocked(stage)) collected++;
        if (ProgressManager.IsBackgroundUnlocked(stage)) collected++;
        if (ProgressManager.IsClearUnlocked(stage)) collected++;

        var killerKeys = GetStageKillerKeys(stage);
        int defeatCount = Mathf.Min(killerKeys.Count, 5);
        total += defeatCount;
        for (int i = 0; i < defeatCount; i++)
            if (ProgressManager.IsDefeatUnlocked(stage, killerKeys[i].key)) collected++;
    }

    private void RefreshDetail()
    {
        int s = currentStage;

        // ── Row 0: 초상화 HP3·2·1·0 ──────────────────────────────────────
        int[] hpOrder = { 3, 2, 1, 0 };
        string[] hpTitles = { "온전한 초상", "상처 입은 초상 · HP 2", "위태로운 초상 · HP 1", "패배의 초상 · HP 0" };
        string[] hpHints =
        {
            "해당 스테이지가 열리면 복원됩니다",
            "전투 중 체력 2에 도달하면 해금됩니다",
            "전투 중 체력 1에 도달하면 해금됩니다",
            "전투 중 체력 0에 도달하면 해금됩니다",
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
                    ? (s == 3 ? LoadSprite("Stage/Stage3/Landscape_Character_3A") : null)
                      ?? LoadSprite($"Stage/Stage{s}/Landscape_Character_{s}")
                      ?? LoadSprite($"Stage/Stage{s}/Landscape_{s}")
                    : null);
        }
        // ── Row 1 col 1: 배경 ────────────────────────────────────────────
        {
            bool unlocked = ProgressManager.IsBackgroundUnlocked(s);
            SetCellMetadata(1, 1, "전장의 풍경", "해당 스테이지에 처음 진입하면 해금됩니다");
            SetCell(1, 1, unlocked,
                unlocked ? LoadSprite($"Stage/Stage{s}/Background_{s}") : null);
        }
        // ── Row 1 col 2: 클리어 ──────────────────────────────────────────
        {
            bool unlocked = ProgressManager.IsClearUnlocked(s);
            SetCellMetadata(1, 2, "승리의 기록", "보스를 처치하면 해금됩니다");
            SetCell(1, 2, unlocked,
                unlocked
                    ? (s == 3 ? LoadSprite("Stage/Stage3/StageClear_Character_3A") : null)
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
                ? "함정을 밟아 패배하면 해금됩니다"
                : $"{KoreanLabel(killerKeys[k].key)}에게 패배하면 해금됩니다";
            SetCellMetadata(1, 3 + k, killerKeys[k].displayLabel, defeatHint);
            Sprite defeatSprite = (s >= 1 && s <= 3
                                   ? LoadSprite($"Defeat/Stage{s}/GameOver_Stage{s}A_{killerKeys[k].key}")
                                   : null)
                                ?? LoadSprite($"Defeat/Stage{s}/GameOver_Stage{s}_{killerKeys[k].key}");
            SetCell(1, 3 + k, unlocked, unlocked ? defeatSprite : null);
        }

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
                cellStateTexts[row, col].text =
                    cellUnlockHints[row, col];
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
