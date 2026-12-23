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
    private const float GridX = 589;
    private int previewIndex, returnStage;
    private Button expand, stageButton;
    private Image preview, previewLock, hintRule;
    private Text previewState, stageHint, stageNumber;
    private readonly Image[] stageLines = new Image[3];
    private readonly Image[,] selectionLines = new Image[ROWS, COLS];
    private Text collection, focusName, focusHint;
    private readonly Image[] monsterArt = new Image[MAX_DEFEAT_CELLS];

    private Image[,]      cellImgs  = new Image[ROWS, COLS];
    private readonly Button[,] cellButtons = new Button[ROWS, COLS];
    private Image detailBackdrop;
    private GameObject[,] lockIcons = new GameObject[ROWS, COLS];
    private Text[,]       cellStateTexts = new Text[ROWS, COLS];
    private bool[,]       cellUnlocked = new bool[ROWS, COLS];
    private string[,]     cellTitles = new string[ROWS, COLS];
    private string[,]     cellUnlockHints = new string[ROWS, COLS];
    private Text          detailTitle;

    private GameObject portraitCategoryRoot;
    private GameObject battlefieldCategoryRoot;
    private GameObject defeatCategoryRoot;
    private readonly Button[] categoryButtons = new Button[3];
    private int currentCategory = 1;
    private int defeatCount;
    private Button detailBack, fullClose;
    private CanvasGroup movingPage;
    private float pageMotionAt, pageMotionFrom;

    private int currentStage = 0;

    private GameObject fullViewPanel;
    private Image      fullViewImage;
    private Text       fullViewTitle;
    private Button     fvPrevBtn, fvNextBtn;
    private Text       fvPageText;

    private int fullViewIndex;
    // 현재 스테이지의 모든 셀 순서 (row, col)
    private readonly List<(int row, int col)> fullViewOrder = new List<(int, int)>();

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Update()
    {
        if (detailPanel == null || !detailPanel.activeInHierarchy) return;
        if (!MenuFocusOutline.CanSelect(MenuFocusOutline.Current))
            MenuFocusOutline.Select(fullViewPanel.activeSelf ? fullClose : GetCard(previewIndex));
        if (movingPage != null)
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - pageMotionAt) / 0.19f);
            float rest = Mathf.Pow(1f - progress, 3f);
            MovePageHorizontally((RectTransform)movingPage.transform, pageMotionFrom * rest);
            movingPage.alpha = 1f - 0.30f * rest;
            if (progress >= 1f) movingPage = null;
        }
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;

        // 전체화면 감상 중 ← → 키 네비게이션
        if (fullViewPanel != null && fullViewPanel.activeSelf)
        {
            if (keyboard?.leftArrowKey.wasPressedThisFrame == true || gamepad?.dpad.left.wasPressedThisFrame == true)  NavigateFullView(-1);
            else if (keyboard?.rightArrowKey.wasPressedThisFrame == true || gamepad?.dpad.right.wasPressedThisFrame == true) NavigateFullView(1);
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
        detailPanel = new GameObject("GalleryDetail", typeof(RectTransform));
        var rt = (RectTransform)detailPanel.transform;
        rt.SetParent(canvasRoot, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        detailPanel.AddComponent<Image>().color = BattlePixelStyle.Ink;
        detailBackdrop = AtlasUI.AddScenicBackdrop(rt, 1);
        detailBackdrop.color = new Color(.40f,.46f,.60f,.36f);
        var page = StarLayout.Page(rt);
        (detailBack, stageButton, stageNumber) = StarLayout.MenuHeader(page, true);
        detailBack.onClick.AddListener(GoBack);
        stageButton.onClick.AddListener(() =>
        {
            Hide();
            StageSelectScreen.Instance?.Show(currentStage, returnStage == 0);
        });

        for (int i = 0; i < 3; i++)
        {
            int index = i;
            var tab = stageCards[i] = StarLayout.Action(page, "StageTab"+(i+1),
                $"0{i+1}  {StarLayout.Places[i]}", -755+i*295, 333, 274, 76, 28);
            stageLines[i] = StarLayout.Box(tab.transform, "Underline", 0, -40, 248, 5, StarLayout.Gold);
            MenuSelectionMotion.BindTab(tab, compact: true);
            tab.onClick.AddListener(() => OpenDetail(index+1));
            var category = categoryButtons[i] = StarLayout.Action(page, "CategoryTab"+i, "",
                183+i*282, 333, 264, 76, 27);
            MenuSelectionMotion.BindTab(category, compact: true);
            category.onClick.AddListener(() => SetDetailCategory(index));
        }

        var frame = StarLayout.Box(page, "PreviewFrame", -329, -70, 1122, 636, StarLayout.Gold);
        var surface = StarLayout.Box(frame.transform, "Preview", 0, 0, 1114, 628, BattlePixelStyle.Ink);
        surface.raycastTarget = true;
        expand = surface.gameObject.AddComponent<Button>();
        expand.transition = Selectable.Transition.None;
        expand.targetGraphic = surface;
        expand.onClick.AddListener(() =>
        {
            var (row,col) = fullViewOrder[previewIndex];
            OnCellClick(row,col);
        });
        preview = StarLayout.Box(surface.transform, "Artwork", 0, 0, 1114, 628, Color.white);
        preview.preserveAspect = true;
        previewLock = StarLayout.Icon(surface.transform, AtlasUI.Shape.Lock, 0, 30, 104, BattlePixelStyle.Muted);
        previewState = StarLayout.TextAt(surface.transform, "State", 0, -95, 980, 66, "", 30, BattlePixelStyle.Muted);
        StarLayout.Box(page, "CaptionShade", -329, -452, 1122, 102, new Color32(7,17,35,205));
        focusName = StarLayout.TextAt(page, "FocusName", -642, -455, 452, 68, "", 30, StarLayout.Gold, TextAnchor.MiddleLeft);
        focusHint = StarLayout.TextAt(page, "FocusHint", -105, -455, 620, 92, "", 24, BattlePixelStyle.Paper, TextAnchor.MiddleRight);

        StarLayout.Box(page, "LibraryFrame", 589, -119, 610, 735, BattlePixelStyle.Line);
        StarLayout.Box(page, "Library", 589, -119, 604, 729, BattlePixelStyle.Panel);
        detailTitle = StarLayout.TextAt(page, "Hero", 486, 191, 330, 60, "", 34, StarLayout.Mint, TextAnchor.MiddleLeft);
        collection = StarLayout.TextAt(page, "Collected", 755, 191, 206, 54, "", 27, StarLayout.Gold, TextAnchor.MiddleRight);
        stageHint = StarLayout.TextAt(page, "StageHint", 589, -382, 548, 142, "", 26, BattlePixelStyle.Paper, TextAnchor.MiddleLeft);
        hintRule = StarLayout.Box(page,"Rule",589,-284,540,2,BattlePixelStyle.Line);

        portraitCategoryRoot = MakeCategoryRoot(page, "PortraitCategory");
        battlefieldCategoryRoot = MakeCategoryRoot(page, "BattlefieldCategory");
        defeatCategoryRoot = MakeCategoryRoot(page, "DefeatCategory");
        for (int c=0;c<4;c++) BuildCell(portraitCategoryRoot.transform,0,c);
        for (int c=0;c<3;c++) BuildCell(battlefieldCategoryRoot.transform,1,c);
        for (int c=0;c<MAX_DEFEAT_CELLS;c++) BuildCell(defeatCategoryRoot.transform,1,3+c);
        detailPanel.SetActive(false);
    }

    private static GameObject MakeCategoryRoot(Transform parent, string name)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        var rt = (RectTransform)root.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = new Vector2(GridX, -146);
        rt.sizeDelta = new Vector2(540, 552);
        return root;
    }

    private void SetDetailCategory(int category)
    {
        bool changed = currentCategory != category;
        currentCategory = category;
        if (changed) previewIndex = 0;
        portraitCategoryRoot.SetActive(category == 0);
        battlefieldCategoryRoot.SetActive(category == 1);
        defeatCategoryRoot.SetActive(category == 2);
        stageHint.gameObject.SetActive(category != 2);
        hintRule.enabled = category != 2;
        for (int i = 0; i < categoryButtons.Length; i++)
        {
            categoryButtons[i].image.color = i == category ? StarLayout.Gold : BattlePixelStyle.Selected;
            categoryButtons[i].GetComponentInChildren<Text>().color = i == category ? BattlePixelStyle.Ink : BattlePixelStyle.Paper;
        }
        BuildFullViewOrder();
        LayoutDetailPage();
        if (changed) AnimateDetailPage(16f);
    }

    private void LayoutDetailPage()
    {
        int count = fullViewOrder.Count;
        previewIndex = Mathf.Clamp(previewIndex, 0, count-1);
        for (int c=0;c<MAX_DEFEAT_CELLS;c++)
            cellButtons[1,3+c].gameObject.SetActive(c<defeatCount);

        MenuFocusOutline.Connect(detailBack, right:stageButton, down:stageCards[currentStage-1], cancel:GoBack);
        MenuFocusOutline.Connect(stageButton, left:detailBack, down:categoryButtons[currentCategory], cancel:GoBack);
        for (int i=0;i<3;i++)
        {
            MenuFocusOutline.Connect(stageCards[i], up:detailBack, down:expand, left:i>0 ? stageCards[i-1] : null,
                right:i<2 ? stageCards[i+1] : categoryButtons[0], cancel:GoBack);
            MenuFocusOutline.Connect(categoryButtons[i], up:stageButton, down:GetCard(i==2 ? 1 : 0),
                left:i>0 ? categoryButtons[i-1] : stageCards[2], right:i<2 ? categoryButtons[i+1] : null, cancel:GoBack);
        }
        MenuFocusOutline.Connect(expand, up:stageCards[currentStage-1], right:GetCard(previewIndex), cancel:GoBack);
        for (int i=0;i<count;i++)
        {
            int index = i;
            MenuFocusOutline.Connect(GetCard(i), up:i<2 ? categoryButtons[currentCategory] : GetCard(i-2),
                down:i+2<count ? GetCard(i+2) : i+1<count && i%2==1 ? GetCard(i+1) : null,
                left:i%2==0 ? expand : GetCard(i-1), right:i%2==0 && i+1<count ? GetCard(i+1) : null,
                cancel:GoBack, selected:() => Describe(index));
        }
        Describe(previewIndex);
    }

    private void Describe(int index)
    {
        previewIndex = index;
        var (row,col) = fullViewOrder[index];
        var nav = expand.navigation;
        nav.selectOnRight = GetCard(index);
        expand.navigation = nav;
        for (int i=0;i<fullViewOrder.Count;i++)
        {
            var (r,c) = fullViewOrder[i];
            selectionLines[r,c].enabled = i == index;
        }
        preview.sprite = cellImgs[row,col].sprite;
        preview.enabled = preview.sprite != null;
        previewLock.enabled = !preview.enabled;
        previewState.text = preview.enabled ? "" : !cellUnlocked[row,col] ? "잠김" : cellStateTexts[row,col].text;
        focusName.text = cellTitles[row,col];
        focusHint.text = !ProgressManager.IsStageUnlocked(currentStage)
            ? $"{StarLayout.Places[currentStage-2]} 클리어 시 열림"
            : !cellUnlocked[row,col] ? cellUnlockHints[row,col] : preview.enabled ? "크게 보기" : "";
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
        if (CombatPresentationSettings.Density == 0) { movingPage = null; return; }
        var root = ActiveCategory;
        movingPage = root.GetComponent<CanvasGroup>();
        pageMotionAt = Time.unscaledTime;
        pageMotionFrom = offset;
        MovePageHorizontally((RectTransform)root.transform, offset);
        movingPage.alpha = 0.70f;
    }

    private static void MovePageHorizontally(RectTransform page, float x) =>
        page.anchoredPosition = new Vector2(GridX+x, page.anchoredPosition.y);

    private void BuildCell(Transform parent, int row, int col)
    {
        int index = col >= 3 && row == 1 ? col-3 : col;
        var area = StarLayout.Box(parent, $"Cell_{row}_{col}", index%2==0 ? -142 : 142,
            192 - (index/2)*192, 256, 168, BattlePixelStyle.Ink);
        area.raycastTarget = true;
        var cell = area.transform;
        var image = cellImgs[row,col] = StarLayout.Box(cell, "Img", 0, 0, 256, 168, Color.white);
        image.preserveAspect = true;
        var cover = StarLayout.Box(cell, "Lock", 0, 0, 256, 168, BattlePixelStyle.Selected);
        lockIcons[row,col] = cover.gameObject;
        bool monster = row == 1 && col >= 3;
        if (monster)
        {
            monsterArt[col-3] = StarLayout.Box(cover.transform,"Monster",0,0,134,134,Color.white);
            monsterArt[col-3].preserveAspect = true;
        }
        StarLayout.Icon(cover.transform, AtlasUI.Shape.Lock, monster ? 98 : 0, monster ? 54 : 20,
            monster ? 35 : 55, BattlePixelStyle.Muted);
        cellStateTexts[row,col] = StarLayout.TextAt(cover.transform, "State", 0, -39, 242, 48, "", 21, BattlePixelStyle.Muted);
        selectionLines[row,col] = StarLayout.Box(cell, "Selected", 0, -81, 256, 6, StarLayout.Gold);
        var btn = cellButtons[row,col] = cell.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = area;
        cell.gameObject.AddComponent<UIButtonFeedback>();
        btn.onClick.AddListener(() => OnCellClick(row, col));
    }

    // ── 전체화면 감상 패널 ────────────────────────────────────────────────
    private void BuildFullViewPanel(Transform canvasRoot)
    {
        fullViewPanel = new GameObject("GalleryFullView");
        fullViewPanel.transform.SetParent(canvasRoot, false);
        var rt = fullViewPanel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        fullViewPanel.AddComponent<Image>().color = new Color(0.018f, 0.032f, 0.045f, 1f);

        fullViewImage = StarLayout.Box(rt, "FullImg", 0, 0, 0, 0, Color.white);
        fullViewImage.rectTransform.anchorMin = Vector2.zero;
        fullViewImage.rectTransform.anchorMax = Vector2.one;
        fullViewImage.preserveAspect = true;

        var page = StarLayout.Page(rt);
        fullClose = StarLayout.Action(page, "FVClose", "닫기", 799, 439, 175, 74, 29);
        fullClose.onClick.AddListener(CloseFullView);
        fvPrevBtn = StarLayout.Action(page, "FVPrev", "◀", -852, 0, 90, 98, 36);
        fvNextBtn = StarLayout.Action(page, "FVNext", "▶", 852, 0, 90, 98, 36);
        fvPrevBtn.onClick.AddListener(() => NavigateFullView(-1));
        fvNextBtn.onClick.AddListener(() => NavigateFullView(1));
        MenuFocusOutline.Connect(fvPrevBtn, up:fullClose, cancel:CloseFullView);
        MenuFocusOutline.Connect(fvNextBtn, up:fullClose, cancel:CloseFullView);
        MenuFocusOutline.Connect(fullClose, down:fvNextBtn, cancel:CloseFullView);

        var strip = StarLayout.Box(page, "Caption", 0, -447, 622, 84, new Color32(7,17,35,222));
        AtlasUI.Surface(strip, AtlasUI.Shape.Tab, strip.color);
        fullViewTitle = StarLayout.TextAt(strip.transform, "FullViewTitle", -70, 0, 438, 68, "", 32, BattlePixelStyle.Paper);
        fvPageText = StarLayout.TextAt(strip.transform, "FVPage", 218, 0, 150, 64, "", 25, StarLayout.Gold);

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
        var sprite = cellImgs[row,col].sprite;
        if (sprite == null)
        {
            // The F1 filter may change while a picture is open.
            CloseFullView();
            return;
        }
        fullViewImage.sprite = sprite;
        fullViewTitle.text = cellTitles[row,col];
        int number = 0, count = 0;
        for (int i = 0; i < fullViewOrder.Count; i++)
        {
            var (r,c) = fullViewOrder[i];
            if (cellImgs[r,c].sprite == null) continue;
            count++;
            if (i == fullViewIndex) number = count;
        }
        fvPageText.text = $"{number} / {count}";
        fvPrevBtn.gameObject.SetActive(count > 1);
        fvNextBtn.gameObject.SetActive(count > 1);
    }

    // ── 이전/다음 네비게이션 ─────────────────────────────────────────────
    private void NavigateFullView(int dir)
    {
        int count = fullViewOrder.Count;
        for (int step = 1; step < count; step++)
        {
            int index = (fullViewIndex + dir*step + count) % count;
            var (row,col) = fullViewOrder[index];
            if (cellImgs[row,col].sprite == null) continue;
            ShowFullViewAt(index);
            return;
        }
    }

    private void CloseFullView()
    {
        MenuFocusOutline.ClearWithin(fullViewPanel);
        fullViewPanel.SetActive(false);
        fullViewImage.sprite = null;
        MenuFocusOutline.Select(GetCard(fullViewIndex));
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 공개 API
    // ═══════════════════════════════════════════════════════════════════════
    public void Show(int stage = 0, bool fromStages = false)
    {
        returnStage = fromStages ? stage : 0;
        fullViewPanel.SetActive(false);
        if (stage == 0 && currentStage == 0)
        {
            stage = 3;
            while (stage > 1 && !ProgressManager.IsStageUnlocked(stage)) stage--;
        }
        OpenDetail(stage > 0 ? stage : currentStage);
        MenuFocusOutline.Select(GetCard(previewIndex));
        AudioManager.Instance?.PlayBGM("BGM_Gallery");
    }

    private void GoBack()
    {
        Hide();
        if (returnStage > 0) StageSelectScreen.Instance?.Show(returnStage);
        else TitleScreen.Instance?.Show();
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
        if (currentStage != stage) previewIndex = 0;
        currentStage = stage;
        detailPanel.SetActive(true);
        AtlasUI.SetScenicBackdrop(detailBackdrop, stage);
        for (int i=0;i<3;i++)
        {
            bool active = i == stage-1;
            stageLines[i].enabled = active;
            stageCards[i].image.color = Color.clear;
            stageCards[i].GetComponentInChildren<Text>().color = active ? StarLayout.Gold : BattlePixelStyle.Muted;
        }
        detailTitle.text = StarLayout.Heroes[stage-1] + "의 그림";
        detailTitle.color = StarLayout.Tints[stage-1];
        stageNumber.text = $"0{stage}";
        RefreshDetail();
        AnimateDetailPage(34);
        MenuFocusOutline.Select(stageCards[stage-1]);
    }

    // Count from the same stage roster as the gallery, without loading any artwork.
    internal static string CollectionCount()
    {
        int found = 0, total = 0;
        for (int stage=1;stage<=3;stage++)
        {
            var enemies = GetStageKillerKeys(stage);
            int count = Mathf.Min(enemies.Count, MAX_DEFEAT_CELLS);
            total += 7 + count;
            if (!ProgressManager.IsStageUnlocked(stage)) continue;
            found++; // entrance
            for (int hp=0;hp<=3;hp++)
                if (ProgressManager.IsGalleryUnlocked(stage,hp)) found++;
            if (ProgressManager.IsBackgroundUnlocked(stage)) found++;
            if (ProgressManager.IsClearUnlocked(stage)) found++;
            for (int i=0;i<count;i++)
                if (ProgressManager.IsDefeatUnlocked(stage,enemies[i].key)) found++;
        }
        return $"{found} / {total}";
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
            Sprite hpSprite = !unlocked || !ShowIllustrations ? null : s == 3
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
            Sprite defeatSprite = !unlocked || !ShowIllustrations ? null : (s >= 1 && s <= 3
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
        string[] labels = {"캐릭터","전장","패배"};
        int collected = 0;
        for(int i=0;i<3;i++)
        {
            int n = 0;
            for(int j=0;j<totals[i];j++)
                if(cellUnlocked[i==0 ? 0 : 1,j+(i==2 ? 3 : 0)]) n++;
            categoryButtons[i].GetComponentInChildren<Text>().text = $"{labels[i]}   {n}/{totals[i]}";
            collected += n;
        }
        collection.text = $"{collected} / {7+defeatCount}";
        string hint = !ProgressManager.IsStageUnlocked(s) ? $"{StarLayout.Places[s-2]} 클리어 시 열림"
            : collected == 7 + defeatCount ? "이 전장의 그림을 모두 모았어요"
            : "클리어하면 이 전장 그림이 모두 열려요";
        stageHint.text = $"{StarLayout.Places[s-1]}\n\n{hint}";
        SetDetailCategory(currentCategory);
    }

    // ── 스테이지별 패배 이미지 키 목록 ───────────────────────────────────────

    private struct KillerKeyEntry
    {
        public string key;          // 영문 식별 키 (LastKillerName · 이미지 파일명 공용)
        public string displayLabel; // 갤러리 헤더 한국어 표시 이름
    }

    private static List<KillerKeyEntry> GetStageKillerKeys(int stage)
    {
        // EnemySpawnManager 가 있으면 CSV 기반 동적 조회
        if (EnemySpawnManager.Instance != null)
        {
            var list    = new List<KillerKeyEntry>();
            var indices = EnemySpawnManager.Instance.GetUniqueEnemyIndices(stage);
            if (indices.Count == 0) return GetFallbackKillerKeys(stage);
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
    }

    // Only the shared scenery already shown in combat and menus is public.
    // Character illustrations and legacy landscape fallbacks keep the F1 filter.
    private static bool ShowIllustrations => CheatManager.Instance == null || CheatManager.Instance.ShowSensitiveImages;

    private bool CanDisplay(int row, int col, Sprite sprite)
    {
        if (ShowIllustrations) return true;
        if (row != 1 || sprite == null) return false;
        return col switch
        {
            0 => sprite == StageArt.Entrance(currentStage),
            1 => sprite == StageArt.Battle(currentStage),
            2 => sprite == StageArt.Victory(currentStage),
            _ => false
        };
    }

    private void SetCell(int row, int col, bool unlocked, Sprite sprite)
    {
        cellUnlocked[row,col] = unlocked;
        bool visible = CanDisplay(row, col, sprite);
        var image = cellImgs[row,col];
        image.sprite = unlocked && visible ? sprite : null;
        image.enabled = image.sprite != null;
        lockIcons[row,col].SetActive(!image.enabled);
        cellStateTexts[row,col].text = !unlocked ? "잠김" : !visible ? "F1에서 그림 표시" : "그림 파일 없음";
    }

    private void OnCellClick(int row, int col)
    {
        int index = fullViewOrder.IndexOf((row, col));
        if (index < 0) return;
        Describe(index);
        if (!preview.enabled) return;
        ShowFullViewAt(index);
        fullViewPanel.SetActive(true);
        MenuFocusOutline.Select(fullClose);
    }

    // ── 헬퍼 ─────────────────────────────────────────────────────────────
    private static Sprite LoadSprite(string path)
    {
        return UnitSpriteCache.LoadSprite(path);
    }
}
