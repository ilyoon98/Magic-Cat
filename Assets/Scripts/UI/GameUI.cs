using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 게임 HUD (Screen Space)
/// - 상단: 턴 상태 (좌측 포트레이트 패널 오른쪽부터)
/// - 하단 중앙: 행동 현황 + 턴 종료 버튼
/// - 우상단: 메뉴 버튼
/// - 중앙: 이벤트 알림 (적 공격 등)
/// </summary>
public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    private TurnDisplay turnDisplay;
    private Text   actionAttackText;
    private Text   actionMoveText;
    private Text   actionSkillText;
    private Button endTurnButton;
    private Text endTurnLabel;
    private RectTransform leftActionPanel;
    private Text remainingActionValue;
    private Text spentActionText;
    private float remainingActionPop;
    internal enum ActionAim { None, Attack, Skill }
    private ActionAim actionAim;
    private readonly Image[] actionIcons = new Image[3];
    private readonly AtlasUI.Shape[] actionShapes = { AtlasUI.Shape.Move, AtlasUI.Shape.Attack, AtlasUI.Shape.Spell };
    internal Vector2Int? OpeningPracticeCell { get; private set; }
    private readonly Image[] actionPips = new Image[2];
    private readonly float[] actionPipFeedback = new float[2];
    private int displayedRemainingActions = -1;
    private PlayerUnit actionPanelPlayer;
    private Text   notifyText;
    private GameObject notifyPanel;
    private CanvasGroup notifyGroup;
    private float  notifyTimer;
    private readonly List<NotifyEntry> notifyHistory = new List<NotifyEntry>();

    // 좌측 전황 기록 — 현재 남은 몬스터를 타입별로 묶고 패배 이미지 수집 여부를 함께 표시한다.
    private GameObject enemyTrackerPanel;
    private RectTransform enemyTrackerRect;
    private Text enemyTrackerTotalText;
    private Transform enemyTrackerRowsRoot;
    private readonly List<GameObject> enemyTrackerRows = new List<GameObject>();

    private sealed class EnemyTrackerSummary
    {
        public int EnemyIndex;
        public int Count;
        public string DisplayName;
        public string KillerKey;
    }

    private sealed class NotifyEntry
    {
        public string Message;
        public int Count;
        public float CreatedAt;
    }

    // 스테이지 3 보스 전용 — 일반 알림과 분리된 상시 천체 관측 다이얼
    private GameObject bossCastPanel;
    private RectTransform bossOrbitRing;
    private Text bossCastCountText;
    private Text bossCastTitleText;
    private Text bossCastStatusText;
    private int bossCastTurnsLeft;
    private string bossCastInstruction;

    private Image screenFlash;
    private Coroutine screenFlashRoutine;

    // 보드 타일 호버 정보 — 전투 화면을 가리지 않도록 커서 주변에만 잠시 표시한다.
    private Canvas hudCanvas;
    private RectTransform canvasRect;
    private GameObject tileInfoPanel;
    private RectTransform tileInfoRect;
    private Text tileInfoTitle;
    private Text tileInfoBody;
    private Vector2 tileInfoScreenPosition;

    // 인게임 메뉴 패널
    private GameObject inGameMenuPanel;
    private Button resumeMenuButton;
    private int menuClosedFrame = -1;
    public static bool IsMenuOpen => Instance != null && Instance.inGameMenuPanel != null
                                  && Instance.inGameMenuPanel.activeSelf;
    public static bool MenuClosedThisFrame => Instance != null && Instance.menuClosedFrame == Time.frameCount;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Update()
    {
        AnimateActionPips();

        if (IsMenuOpen && !SettingsPanel.IsOpen && !HowToPlayPanel.IsOpen
            && !MenuFocusOutline.IsWithin(MenuFocusOutline.Current, inGameMenuPanel))
            MenuFocusOutline.Select(resumeMenuButton);

        if (bossCastPanel != null && bossCastPanel.activeSelf && bossOrbitRing != null)
        {
            bossOrbitRing.Rotate(0f, 0f, -18f * Time.unscaledDeltaTime);
            float pulse = bossCastTurnsLeft <= 1
                ? 1f + (Mathf.Sin(Time.unscaledTime * 8f) * 0.5f + 0.5f) * 0.08f
                : 1f;
            bossCastCountText.rectTransform.localScale = Vector3.one * pulse;
        }

        if (notifyTimer > 0f)
        {
            notifyTimer -= Time.unscaledDeltaTime;

            if (notifyGroup != null)
            {
                float targetAlpha = notifyTimer < 0.20f
                    ? Mathf.Clamp01(notifyTimer / 0.20f)
                    : 1f;
                notifyGroup.alpha = Mathf.MoveTowards(
                    notifyGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 9f);
            }

            if (notifyTimer <= 0f)
            {
                notifyText.text = "";
                notifyHistory.Clear();
                if (notifyPanel != null) notifyPanel.SetActive(false);
            }
        }
    }

    public void Build(Canvas canvas)
    {
        hudCanvas = canvas;
        canvasRect = canvas.transform as RectTransform;
        BuildScreenFlash(canvas.transform);

        // ━━━ 상단 바: 전체 너비. PortraitPanel이 좌측 42%를 채움 ━━━━━━━━━━
        var topPanel = MakePanel(canvas.transform, "TopPanel",
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -56.25f), new Vector2(0f, 112.5f),
            BattlePixelStyle.Ink);
        topPanel.raycastTarget = false;
        BattlePixelStyle.Rule(topPanel.rectTransform, 109.5f, 0f);

        // ━━━ 캐릭터 정보 패널 (사이드바 없음 — 상단 바 + 우측 초상화 + 좌하단 스킬 바) ━━━━━━━━━━
        var portraitPanelGo = new GameObject("PortraitPanel", typeof(RectTransform));
        var portraitPanelRoot = (RectTransform)portraitPanelGo.transform;
        portraitPanelRoot.SetParent(canvas.transform, false);
        portraitPanelRoot.anchorMin = Vector2.zero;
        portraitPanelRoot.anchorMax = Vector2.one;
        portraitPanelRoot.offsetMin = portraitPanelRoot.offsetMax = Vector2.zero;
        var portraitPanel = portraitPanelGo.AddComponent<PortraitPanel>();
        portraitPanel.Build(canvas.transform, topPanel.transform);

        turnDisplay = topPanel.gameObject.AddComponent<TurnDisplay>();
        turnDisplay.Build(topPanel.transform, canvasRect);

        BuildActionPanel(canvas.transform);
        BuildRemainingActionPanel(canvas.transform);

        // ━━━ 좌측 하단: 턴 종료 버튼 (SkillBar 위) ━━━━━━━━━━━━━━━━━━━━━━━━━
        endTurnButton = MakeButton(leftActionPanel, "EndTurnBtn",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 62f), new Vector2(339f, 75f), BattlePixelStyle.Selected);
        endTurnButton.image.sprite = null;
        endTurnButton.image.type = Image.Type.Simple;
        endTurnLabel = endTurnButton.GetComponentInChildren<Text>();
        SetEndTurnInput(false);
        endTurnLabel.fontSize = 39;
        endTurnLabel.color = BattlePixelStyle.Paper;
        BattlePixelStyle.UsePixelText(endTurnLabel);
        endTurnButton.navigation = new Navigation { mode = Navigation.Mode.None };
        endTurnButton.onClick.AddListener(() => TurnManager.Instance?.SkipTurn());

        // ━━━ 우상단: 메뉴 버튼 ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        var menuBtn = MakeButton(canvas.transform, "MenuBtn",
            new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-153f, -63f), new Vector2(201f, 75f), BattlePixelStyle.Selected);
        BattlePixelStyle.NormalizePanel(menuBtn.image.rectTransform);
        menuBtn.image.sprite = null;
        menuBtn.image.type = Image.Type.Simple;
        var menuLabel = menuBtn.GetComponentInChildren<Text>();
        menuLabel.text = "≡ 메뉴";
        menuLabel.fontSize = 39;
        menuLabel.color = BattlePixelStyle.Paper;
        BattlePixelStyle.UsePixelText(menuLabel);
        menuBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        menuBtn.onClick.AddListener(OpenMenu);

        // ━━━ 중앙: 이벤트 알림 ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        var notifyPanelImage = MakePanel(canvas.transform, "NotifyPanel",
            new Vector2(0.42f, 1f), new Vector2(0.83f, 1f),
            new Vector2(0f, -80f), new Vector2(0f, 30f), Color.clear);
        notifyPanel = notifyPanelImage.gameObject;
        notifyGroup = notifyPanel.AddComponent<CanvasGroup>();
        notifyGroup.interactable = false;
        notifyGroup.blocksRaycasts = false;
        notifyGroup.alpha = 0f;
        notifyText = MakeText(notifyPanel.transform, "NotifyText",
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            "", 24, new Color(1f, 0.84f, 0.62f), TextAnchor.MiddleCenter);
        notifyText.resizeTextForBestFit = true;
        notifyText.resizeTextMinSize = 18;
        notifyText.resizeTextMaxSize = 24;
        notifyText.font = UITheme.StrongFont;
        notifyPanel.SetActive(false);

        BuildBossCastIndicator(canvas.transform);

        BuildEnemyTracker(canvas.transform);

        BuildTileInspector(canvas.transform);

        // ━━━ 인게임 메뉴 패널 ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        BuildInGameMenu(canvas.transform);
        enemyTrackerPanel.transform.SetParent(inGameMenuPanel.transform, false);
        ElementPicker.Build(canvas.transform);
    }

    internal void SetEndTurnInput(bool gamepad)
    {
        if (endTurnLabel != null)
            endTurnLabel.text = gamepad ? "턴 종료   [패드]" : "턴 종료   [Space]";
    }

    private void BuildActionPanel(Transform canvasRoot)
    {
        var panel = MakePanel(canvasRoot, "ActionPanel",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 45f), new Vector2(798f, 69f), BattlePixelStyle.Panel);
        BattlePixelStyle.NormalizePanel(panel.rectTransform);
        panel.raycastTarget = false;
        BattlePixelStyle.Rule(panel.rectTransform, 0f);

        actionMoveText = BuildActionLabel(panel.transform, "MoveText", 0, "이동", AtlasUI.Shape.Move);
        actionAttackText = BuildActionLabel(panel.transform, "AtkText", 1, "공격", AtlasUI.Shape.Attack);
        actionSkillText = BuildActionLabel(panel.transform, "SkillText", 2, "스킬", AtlasUI.Shape.Spell);
    }

    private void BuildRemainingActionPanel(Transform canvasRoot)
    {
        var plate = BattlePixelStyle.Plate(canvasRoot, "RemainingActions", Vector2.zero,
            new Vector2(268.5f, 574.5f), new Vector2(405f, 363f), BattlePixelStyle.Panel);
        leftActionPanel = plate.rectTransform;
        BattlePixelStyle.NormalizePanel(leftActionPanel);
        BattlePixelStyle.Rule(leftActionPanel, 0f);
        BattlePixelStyle.Rule(leftActionPanel, 230f, 36f);

        spentActionText = BattlePixelStyle.Label(leftActionPanel, "SpentActions", Vector2.up,
            new Vector2(145f, -48f), new Vector2(212f, 45f), "", 36, BattlePixelStyle.Muted, TextAnchor.MiddleLeft);
        BattlePixelStyle.Label(leftActionPanel, "ActionCount", Vector2.up,
            new Vector2(144f, -111f), new Vector2(210f, 57f), "남은 행동", 42, UITheme.StarlightGold, TextAnchor.MiddleLeft);
        remainingActionValue = BattlePixelStyle.Label(leftActionPanel, "RemainingActionValue", Vector2.up,
            new Vector2(333f, -135f), new Vector2(86f, 111f), "0", 87, BattlePixelStyle.Paper, TextAnchor.MiddleRight);

        for (int i = 0; i < actionPips.Length; i++)
        {
            var slot = BattlePixelStyle.Plate(leftActionPanel, $"ActionSlot{i + 1}", Vector2.up,
                new Vector2(69f + i * 63f, -180f), new Vector2(32f, 32f), BattlePixelStyle.Muted);
            slot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            actionPips[i] = BattlePixelStyle.Plate(slot.transform, "Fill", Vector2.one * 0.5f,
                Vector2.zero, new Vector2(22f, 22f), BattlePixelStyle.Panel);
        }
    }

    private Text BuildActionLabel(Transform parent, string name, int column, string label, AtlasUI.Shape glyph)
    {
        int position = column == 0 ? 1 : column == 1 ? 0 : 2;
        Vector2 left = new Vector2(position / 3f, 0.5f);
        Vector2 right = new Vector2((position + 1f) / 3f, 0.5f);
        var icon = MakePanel(parent, name + "Glyph", left, left,
            new Vector2(53f, 0f), new Vector2(34f, 34f), AtlasUI.Paper);
        AtlasUI.Surface(icon, glyph, AtlasUI.Paper);
        icon.raycastTarget = false;
        actionIcons[column] = icon;

        var text = MakeText(parent, name, left, right, Vector2.zero, Vector2.zero,
            label, 33, BattlePixelStyle.Paper, TextAnchor.MiddleLeft);
        text.rectTransform.offsetMin = new Vector2(88f, -23.5f);
        text.rectTransform.offsetMax = new Vector2(-16f, 23.5f);
        text.raycastTarget = false;
        BattlePixelStyle.UsePixelText(text);
        return text;
    }

    internal void SetActionAim(ActionAim aim)
    {
        if (actionAim == aim) return;
        actionAim = aim;
        RefreshActionSymbols();
    }

    private void RefreshActionSymbols()
    {
        var player = actionPanelPlayer;
        bool active = player != null && player.IsAlive && displayedRemainingActions > 0;
        SetActionState(0, actionMoveText, "이동", player?.HasMovedThisTurn == true, active && player.CanMove, false);
        SetActionState(1, actionAttackText, "공격", player?.HasAttackedThisTurn == true, active && player.CanAttack, actionAim == ActionAim.Attack);
        bool freeElementSelection = displayedRemainingActions == 0 && player != null && player.IsAlive
            && GameManager.Instance?.CurrentState == GameManager.GameState.PlayerTurn && !GameManager.IsResolvingVictory
            && player.GetSkill(2) is Skill_ElementChange elementChange && elementChange.CanUse();
        SetActionState(2, actionSkillText, "스킬", player?.HasUsedSkillThisTurn == true && !freeElementSelection,
            (active && player.CanUseSkill) || freeElementSelection, actionAim == ActionAim.Skill);
    }

    private void SetActionState(int index, Text label, string action, bool spent, bool available, bool aiming)
    {
        if (label == null) return;
        label.text = spent ? $"{action} 완료" : action;
        label.color = spent && displayedRemainingActions > 0 ? BattlePixelStyle.Ready
            : (aiming || index == 0) && available ? BattlePixelStyle.Blue
            : available ? BattlePixelStyle.Paper : BattlePixelStyle.Muted;
        AtlasUI.Surface(actionIcons[index], spent ? AtlasUI.Shape.Check : actionShapes[index], label.color);
    }

    private void RefreshOpeningMarker(PlayerUnit player, bool canAct, int mapTurn)
    {
        OpeningPracticeCell = null;
        var stage = StageManager.Instance;
        if (!canAct || mapTurn != 1 || player.ActionsUsed != 0
            || stage == null || stage.CurrentStage != 1 || stage.CurrentMap != 1
            || ProgressManager.IsMapCleared(1, 1))
            return;

        var board = BoardManager.Instance;
        if (board == null || board.GetTile(player.GridPos)?.IsDanger == true) return;
        var goblin = EnemyManager.Instance.GetActiveEnemies().Find(enemy => enemy.EnemyIndex == 1);
        if (goblin != null && goblin.GridPos.y == player.GridPos.y)
        {
            Vector2Int direction = GridUtil.SnapToCardinal(goblin.GridPos - player.GridPos);
            Tile cell = board.GetTile(player.GridPos + direction);
            if (cell != null && !cell.IsWall && !cell.IsOccupied && !cell.IsDanger)
                OpeningPracticeCell = cell.GridPos;
        }
    }

    public void RefreshTacticalGuidance()
    {
        var player = TurnManager.Instance?.GetPlayer();
        bool canAct = GameManager.Instance?.CurrentState == GameManager.GameState.PlayerTurn
            && player != null && player.IsAlive && !GameManager.IsResolvingVictory;
        RefreshOpeningMarker(player, canAct, StageManager.Instance?.CurrentMapTurns ?? 0);
    }

    private void RefreshActionPips(int remaining, bool canAct, bool isEnemyTurn, PlayerUnit player)
    {
        int previousRemaining = displayedRemainingActions;
        bool playerChanged = actionPanelPlayer != player;
        actionPanelPlayer = player;
        displayedRemainingActions = remaining;
        if (remainingActionValue != null)
        {
            remainingActionValue.text = remaining.ToString();
            spentActionText.text = player != null ? $"행동 {player.ActionsUsed} / {actionPips.Length}" : "";
            if (playerChanged || !canAct) remainingActionPop = 0f;
            else if (previousRemaining > remaining && CombatPresentationSettings.Density > 0)
                remainingActionPop = 1f;
        }

        for (int i = 0; i < actionPips.Length; i++)
        {
            if (playerChanged || previousRemaining < 0 || (!canAct && !isEnemyTurn))
                actionPipFeedback[i] = 0f;
            else if ((i < previousRemaining) != (i < remaining))
                actionPipFeedback[i] = canAct ? 1f : 0f;

            ApplyActionPipVisual(i);
        }
    }

    private void AnimateActionPips()
    {
        if (remainingActionValue != null && (remainingActionPop > 0f || remainingActionValue.rectTransform.localScale != Vector3.one))
        {
            float popScale = 1f + 0.12f * remainingActionPop * CombatPresentationSettings.MotionScale;
            remainingActionValue.rectTransform.localScale = Vector3.one * popScale;
            remainingActionPop = Mathf.MoveTowards(remainingActionPop, 0f, Time.unscaledDeltaTime / 0.12f);
        }

        for (int i = 0; i < actionPipFeedback.Length; i++)
        {
            if (actionPipFeedback[i] <= 0f) continue;
            actionPipFeedback[i] = Mathf.MoveTowards(actionPipFeedback[i], 0f, Time.unscaledDeltaTime / 0.18f);
            ApplyActionPipVisual(i);
        }
    }

    private void ApplyActionPipVisual(int index)
    {
        var pip = actionPips[index];
        bool available = index < displayedRemainingActions;
        float feedback = actionPipFeedback[index];
        Color restColor = available ? BattlePixelStyle.Blue : BattlePixelStyle.Panel;
        Color flashColor = available ? BattlePixelStyle.Paper : BattlePixelStyle.Muted;
        pip.color = Color.Lerp(restColor, flashColor, feedback * 0.72f);
        float scaleY = 1f + (available ? 0.24f : -0.24f) * feedback * CombatPresentationSettings.MotionScale;
        pip.rectTransform.localScale = new Vector3(1f, scaleY, 1f);
    }

    private void BuildEnemyTracker(Transform canvasRoot)
    {
        var panel = MakePanel(canvasRoot, "EnemyTracker",
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(182f, -122f), new Vector2(332f, 136f),
            new Color(0.018f, 0.045f, 0.072f, 0.93f));
        enemyTrackerPanel = panel.gameObject;
        enemyTrackerRect = panel.rectTransform;
        enemyTrackerRect.pivot = new Vector2(0.5f, 1f);
        MakeHudAccent(panel.transform, "ThreatAccent", new Color(1f, 0.42f, 0.28f));

        var marker = new GameObject("ThreatMarker");
        marker.transform.SetParent(panel.transform, false);
        var markerRt = marker.AddComponent<RectTransform>();
        markerRt.anchorMin = markerRt.anchorMax = new Vector2(0f, 1f);
        markerRt.anchoredPosition = new Vector2(27f, -31f);
        markerRt.sizeDelta = new Vector2(10f, 10f);
        var markerImage = marker.AddComponent<Image>();
        markerImage.sprite = UnitSpriteCache.CircleSprite;
        markerImage.color = new Color(1f, 0.42f, 0.28f);
        markerImage.raycastTarget = false;

        var title = MakeText(panel.transform, "ThreatTitle",
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(98f, -31f), new Vector2(126f, 38f),
            "남은 적", 22, UITheme.FrostText, TextAnchor.MiddleLeft);
        title.font = UITheme.StrongFont;
        title.raycastTarget = false;

        enemyTrackerTotalText = MakeText(panel.transform, "ThreatTotal",
            new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-52f, -31f), new Vector2(80f, 36f),
            "0마리", 20, new Color(1f, 0.74f, 0.55f), TextAnchor.MiddleRight);
        enemyTrackerTotalText.raycastTarget = false;

        var divider = new GameObject("HeaderDivider");
        divider.transform.SetParent(panel.transform, false);
        var dividerRt = divider.AddComponent<RectTransform>();
        dividerRt.anchorMin = new Vector2(0f, 1f);
        dividerRt.anchorMax = new Vector2(1f, 1f);
        dividerRt.offsetMin = new Vector2(16f, -61f);
        dividerRt.offsetMax = new Vector2(-16f, -59f);
        var dividerImage = divider.AddComponent<Image>();
        dividerImage.color = new Color(0.35f, 0.55f, 0.70f, 0.24f);
        dividerImage.raycastTarget = false;

        var rows = new GameObject("ThreatRows");
        rows.transform.SetParent(panel.transform, false);
        var rowsRt = rows.AddComponent<RectTransform>();
        rowsRt.anchorMin = Vector2.zero;
        rowsRt.anchorMax = Vector2.one;
        rowsRt.offsetMin = Vector2.zero;
        rowsRt.offsetMax = Vector2.zero;
        enemyTrackerRowsRoot = rows.transform;

        RefreshEnemyTracker();
    }

    /// <summary>
    /// 현재 활성 적을 타입별로 묶어 남은 수와 갤러리 패배 기록 수집 여부를 갱신한다.
    /// 슬라임 분열·보스 소환처럼 전투 중 편성이 변하는 경우에도 EnemyManager가 호출한다.
    /// </summary>
    public void RefreshEnemyTracker()
    {
        if (enemyTrackerPanel == null || enemyTrackerRowsRoot == null) return;

        foreach (GameObject row in enemyTrackerRows)
        {
            if (row == null) continue;
            row.SetActive(false);
            Destroy(row);
        }
        enemyTrackerRows.Clear();

        var summaries = new List<EnemyTrackerSummary>();
        int total = 0;
        List<EnemyUnit> activeEnemies = EnemyManager.Instance != null
            ? EnemyManager.Instance.GetActiveEnemies()
            : new List<EnemyUnit>();

        foreach (EnemyUnit enemy in activeEnemies)
        {
            if (enemy == null || !enemy.IsAlive || !enemy.gameObject.activeInHierarchy) continue;

            int enemyIndex = enemy.EnemyIndex > 0
                ? enemy.EnemyIndex
                : ResolveEnemyIndex(enemy);
            EnemyTrackerSummary summary = summaries.Find(item => item.EnemyIndex == enemyIndex);
            if (summary == null)
            {
                string dataName = enemyIndex > 0 && EnemyDataTable.Contains(enemyIndex)
                    ? EnemyDataTable.Get(enemyIndex).Name
                    : enemy.gameObject.name;
                summary = new EnemyTrackerSummary
                {
                    EnemyIndex = enemyIndex,
                    Count = 0,
                    DisplayName = GetEnemyDisplayName(enemyIndex, dataName),
                    KillerKey = Unit.NormalizePlayerKillerKey(dataName)
                };
                summaries.Add(summary);
            }

            summary.Count++;
            total++;
        }

        enemyTrackerTotalText.text = total == 0 ? "정리 완료" : $"{total}마리";
        enemyTrackerTotalText.color = total == 0
            ? new Color(0.48f, 0.88f, 0.76f)
            : new Color(1f, 0.74f, 0.55f);

        if (summaries.Count == 0)
            BuildEnemyTrackerEmptyRow();
        else
            for (int i = 0; i < summaries.Count; i++)
                BuildEnemyTrackerRow(summaries[i], i);

        // 작은 슬라임까지 별도 종류로 추가되는 2스테이지에서도 보드를 과하게 덮지 않도록
        // 행 높이를 줄이고 헤더/행 간격을 일정하게 유지한다.
        float height = 68f + Mathf.Max(1, summaries.Count) * 60f;
        enemyTrackerRect.sizeDelta = new Vector2(332f, height);
    }

    private void BuildEnemyTrackerRow(EnemyTrackerSummary summary, int rowIndex)
    {
        const float rowHeight = 54f;
        var row = MakePanel(enemyTrackerRowsRoot, $"Threat_{summary.EnemyIndex}",
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(166f, -91f - rowIndex * 60f), new Vector2(304f, rowHeight),
            new Color(0.055f, 0.105f, 0.14f, 0.86f));
        row.raycastTarget = false;
        enemyTrackerRows.Add(row.gameObject);

        var iconPlate = new GameObject("MonsterIconPlate");
        iconPlate.transform.SetParent(row.transform, false);
        var plateRt = iconPlate.AddComponent<RectTransform>();
        plateRt.anchorMin = plateRt.anchorMax = new Vector2(0f, 0.5f);
        plateRt.anchoredPosition = new Vector2(31f, 0f);
        plateRt.sizeDelta = new Vector2(42f, 42f);
        var plateImage = iconPlate.AddComponent<Image>();
        plateImage.sprite = UnitSpriteCache.CircleSprite;
        plateImage.color = new Color(0.025f, 0.05f, 0.075f, 0.96f);
        plateImage.raycastTarget = false;

        var iconObject = new GameObject("MonsterIcon");
        iconObject.transform.SetParent(iconPlate.transform, false);
        var iconRt = iconObject.AddComponent<RectTransform>();
        iconRt.anchorMin = Vector2.zero;
        iconRt.anchorMax = Vector2.one;
        iconRt.offsetMin = new Vector2(4f, 4f);
        iconRt.offsetMax = new Vector2(-4f, -4f);
        var icon = iconObject.AddComponent<Image>();
        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        Sprite monsterSprite = summary.EnemyIndex > 0
            ? EnemySpawnManager.LoadEnemySprite(summary.EnemyIndex, stage)
            : null;
        icon.sprite = monsterSprite != null ? monsterSprite : UnitSpriteCache.CircleSprite;
        icon.color = monsterSprite != null
            ? Color.white
            : EnemySpawnManager.GetEnemyFallbackColor(summary.EnemyIndex);
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        Text name = MakeText(row.transform, "MonsterName",
            new Vector2(0f, 0.48f), new Vector2(1f, 1f),
            new Vector2(32f, 0f), new Vector2(-126f, -1f),
            summary.DisplayName, 19, UITheme.FrostText, TextAnchor.MiddleLeft);
        name.font = UITheme.StrongFont;
        name.raycastTarget = false;

        int currentStage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        bool collected = !string.IsNullOrEmpty(summary.KillerKey)
            && ProgressManager.IsDefeatUnlocked(currentStage, summary.KillerKey);
        Text collection = MakeText(row.transform, "CollectionState",
            new Vector2(0f, 0f), new Vector2(1f, 0.48f),
            new Vector2(32f, 0f), new Vector2(-126f, -1f),
            collected ? "장면 발견" : "미발견 패배 장면",
            15,
            collected ? new Color(0.45f, 0.88f, 0.78f) : new Color(0.96f, 0.70f, 0.34f),
            TextAnchor.MiddleLeft);
        collection.raycastTarget = false;

        Text count = MakeText(row.transform, "MonsterCount",
            new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(-34f, 0f), new Vector2(58f, -6f),
            $"×{summary.Count}", 25, Color.white, TextAnchor.MiddleCenter);
        count.font = UITheme.StrongFont;
        count.raycastTarget = false;
    }

    private void BuildEnemyTrackerEmptyRow()
    {
        var row = MakePanel(enemyTrackerRowsRoot, "ThreatsCleared",
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(166f, -91f), new Vector2(304f, 54f),
            new Color(0.035f, 0.105f, 0.105f, 0.72f));
        row.raycastTarget = false;
        enemyTrackerRows.Add(row.gameObject);

        Text cleared = MakeText(row.transform, "ClearedText",
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-22f, -6f),
            "전장의 위협을 모두 정리했습니다", 18,
            new Color(0.55f, 0.90f, 0.80f), TextAnchor.MiddleCenter);
        cleared.raycastTarget = false;
    }

    private static int ResolveEnemyIndex(EnemyUnit enemy)
    {
        if (enemy is GoblinUnit) return 1;
        if (enemy is CentaurusUnit) return 3;
        if (enemy is SmallSlimeUnit) return 5;
        if (enemy is SlimeUnit) return 4;
        if (enemy is GolemUnit) return 6;
        if (enemy is EyeballUnit) return 7;
        if (enemy is ShadowHandUnit) return 8;
        if (enemy is StarMothUnit) return 9;
        if (enemy is DoppelgangerUnit) return 10;
        if (enemy is ArchmageUnit) return 11;

        string normalizedName = enemy != null
            ? enemy.gameObject.name.Replace(" ", string.Empty)
            : string.Empty;
        foreach (EnemyDataTable.EnemyData data in EnemyDataTable.All)
            if (string.Equals(data.Name.Replace(" ", string.Empty), normalizedName,
                System.StringComparison.OrdinalIgnoreCase))
                return data.Index;
        return 0;
    }

    private static string GetEnemyDisplayName(int enemyIndex, string fallback) => enemyIndex switch
    {
        1 => "고블린",
        2 => "오크",
        3 => "켄타우로스",
        4 => "슬라임",
        5 => "작은 슬라임",
        6 => "골렘",
        7 => "아이볼",
        8 => "그림자 손",
        9 => "별나방",
        10 => "도플갱어",
        11 => "대마법사",
        12 => "월식 담비",
        13 => "가시 사냥개",
        14 => "시계 부엉이",
        _ => string.IsNullOrWhiteSpace(fallback) ? "알 수 없는 위협" : fallback,
    };

    private void BuildTileInspector(Transform canvasRoot)
    {
        var panel = MakePanel(canvasRoot, "TileInspector",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(380f, 116f),
            new Color(0.018f, 0.045f, 0.072f, 0.96f));
        tileInfoPanel = panel.gameObject;
        tileInfoRect = panel.rectTransform;
        tileInfoRect.pivot = new Vector2(0f, 1f);
        panel.raycastTarget = false;
        MakeHudAccent(panel.transform, "InspectorAccent", UITheme.RuneCyan);

        tileInfoTitle = MakeText(panel.transform, "InspectorTitle",
            new Vector2(0f, 0.56f), new Vector2(1f, 1f),
            new Vector2(22f, -4f), new Vector2(-44f, -10f),
            "", 25, UITheme.FrostText, TextAnchor.MiddleLeft);
        tileInfoTitle.font = UITheme.StrongFont;
        tileInfoTitle.raycastTarget = false;

        tileInfoBody = MakeText(panel.transform, "InspectorBody",
            new Vector2(0f, 0f), new Vector2(1f, 0.60f),
            new Vector2(22f, 5f), new Vector2(-44f, -10f),
            "", 20, UITheme.MutedText, TextAnchor.UpperLeft);
        tileInfoBody.raycastTarget = false;
        tileInfoPanel.SetActive(false);
    }

    public void ShowTileInfo(string title, string body, Vector2 screenPosition)
    {
        if (tileInfoPanel == null || canvasRect == null) return;
        if (string.IsNullOrWhiteSpace(title)) { HideTileInfo(); return; }

        tileInfoTitle.text = title;
        tileInfoBody.text = body ?? "";
        tileInfoScreenPosition = screenPosition;
        tileInfoPanel.SetActive(true);
        tileInfoPanel.transform.SetAsLastSibling();
        PositionTileInfo();
    }

    private void LateUpdate()
    {
        if (tileInfoPanel != null && tileInfoPanel.activeSelf)
            PositionTileInfo();
    }

    private void PositionTileInfo()
    {
        Camera camera = hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : hudCanvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect, tileInfoScreenPosition, camera, out Vector2 anchor)) return;

        const float pointerGap = 24f;
        const float edgeGap = 18f;
        const float panelGap = 12f;
        Vector2 size = tileInfoRect.rect.size;
        Rect bounds = canvasRect.rect;
        Vector2 center = bounds.center;
        float minX = bounds.xMin + edgeGap;
        float maxX = Mathf.Max(minX, bounds.xMax - edgeGap - size.x);
        float maxY = bounds.yMax - edgeGap;
        float minY = Mathf.Min(maxY, bounds.yMin + edgeGap + size.y);
        float x = anchor.x + pointerGap;
        if (x > maxX) x = anchor.x - pointerGap - size.x;
        x = Mathf.Clamp(x, minX, maxX);
        float y = Mathf.Clamp(anchor.y - pointerGap, minY, maxY);

        if (bossCastPanel != null && bossCastPanel.activeSelf)
        {
            var bossRect = (RectTransform)bossCastPanel.transform;
            Vector2 bossMin = canvasRect.InverseTransformPoint(bossRect.TransformPoint(bossRect.rect.min));
            Vector2 bossMax = canvasRect.InverseTransformPoint(bossRect.TransformPoint(bossRect.rect.max));
            var reserved = Rect.MinMaxRect(bossMin.x - panelGap, bossMin.y - panelGap,
                bossMax.x + panelGap, bossMax.y + panelGap);
            if (new Rect(x, y - size.y, size.x, size.y).Overlaps(reserved))
            {
                // 카운트다운 아래 오른쪽 여백을 써서 툴팁이 보드 쪽으로 퍼지지 않게 한다.
                if (reserved.yMin >= minY)
                {
                    x = Mathf.Clamp(Mathf.Max(x, bossMax.x - size.x), minX, maxX);
                    y = reserved.yMin;
                }
                else if (reserved.xMin - size.x >= minX) x = reserved.xMin - size.x;
                else if (reserved.yMax + size.y <= maxY) y = reserved.yMax + size.y;
                else if (reserved.xMax <= maxX) x = reserved.xMax;
                else if (tileInfoPanel.transform.GetSiblingIndex() > bossRect.GetSiblingIndex())
                    tileInfoPanel.transform.SetSiblingIndex(bossRect.GetSiblingIndex());
            }
        }

        tileInfoRect.anchoredPosition = new Vector2(x, y) - center;
    }

    public void HideTileInfo()
    {
        if (tileInfoPanel != null) tileInfoPanel.SetActive(false);
    }

    private void BuildScreenFlash(Transform canvasRoot)
    {
        var go = new GameObject("ScreenFlash");
        go.transform.SetParent(canvasRoot, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        screenFlash = go.AddComponent<Image>();
        screenFlash.raycastTarget = false;
        screenFlash.color = Color.clear;
        // HUD보다 뒤, 월드보다 앞에서 은은하게만 보인다.
        go.transform.SetAsFirstSibling();
    }

    private void MakeHudAccent(Transform parent, string name, Color color)
    {
        var accent = new GameObject(name);
        accent.transform.SetParent(parent, false);
        var rt = accent.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(0f, -3f);
        rt.offsetMax = Vector2.zero;
        var image = accent.AddComponent<Image>();
        image.color = new Color(color.r, color.g, color.b, 0.82f);
        image.raycastTarget = false;
    }

    public void ShowTurnBanner(bool playerTurn)
    {
        if (turnDisplay == null || GameManager.IsResolvingVictory) return;
        AudioManager.Instance?.PlaySFX(playerTurn ? "SFX_Turn_Player" : "SFX_Turn_Enemy");
        if (playerTurn) turnDisplay.ShowBanner();
        else turnDisplay.HideBanner();
    }

    /// <summary>피격·폭발·회복에서 공용으로 사용하는 짧은 화면 색상 피드백.</summary>
    public void ShowImpactFlash(Color color, float duration = 0.22f)
    {
        if (screenFlash == null) return;
        if (screenFlashRoutine != null) StopCoroutine(screenFlashRoutine);
        screenFlashRoutine = StartCoroutine(AnimateScreenFlash(color, Mathf.Max(0.08f, duration)));
    }

    internal void ClearImpactFlash()
    {
        if (screenFlashRoutine != null) StopCoroutine(screenFlashRoutine);
        screenFlashRoutine = null;
        if (screenFlash != null) screenFlash.color = Color.clear;
    }

    private void BuildBossCastIndicator(Transform canvasRoot)
    {
        var panel = MakePanel(canvasRoot, "BossCastIndicator",
            Vector2.one, Vector2.one,
            new Vector2(-207f, -166f), new Vector2(370f, 118f),
            new Color(0.025f, 0.055f, 0.11f, 0.96f));
        bossCastPanel = panel.gameObject;
        MakeHudAccent(panel.transform, "AstralAccent", new Color(0.48f, 0.38f, 0.90f));

        // 겹친 원 두 개로 얇은 궤도 고리를 만든다. 기존 장식 프레임보다 작고 명확하다.
        var orbit = new GameObject("OrbitRing");
        orbit.transform.SetParent(panel.transform, false);
        bossOrbitRing = orbit.AddComponent<RectTransform>();
        bossOrbitRing.anchorMin = bossOrbitRing.anchorMax = new Vector2(0f, 0.5f);
        bossOrbitRing.anchoredPosition = new Vector2(54f, 0f);
        bossOrbitRing.sizeDelta = new Vector2(68f, 68f);
        var orbitImage = orbit.AddComponent<Image>();
        orbitImage.sprite = UnitSpriteCache.CircleSprite;
        orbitImage.color = new Color(0.46f, 0.35f, 0.92f, 0.92f);
        orbitImage.raycastTarget = false;

        var inner = new GameObject("OrbitCore");
        inner.transform.SetParent(orbit.transform, false);
        var innerRt = inner.AddComponent<RectTransform>();
        innerRt.anchorMin = innerRt.anchorMax = new Vector2(0.5f, 0.5f);
        innerRt.sizeDelta = new Vector2(54f, 54f);
        var innerImage = inner.AddComponent<Image>();
        innerImage.sprite = UnitSpriteCache.CircleSprite;
        innerImage.color = new Color(0.035f, 0.075f, 0.14f, 1f);
        innerImage.raycastTarget = false;

        bossCastCountText = MakeText(panel.transform, "Countdown",
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(54f, 0f), new Vector2(72f, 72f),
            "3", 36, UITheme.FrostText, TextAnchor.MiddleCenter);
        bossCastCountText.raycastTarget = false;
        UITheme.StyleText(bossCastCountText, true);

        bossCastTitleText = MakeText(panel.transform, "CastTitle",
            new Vector2(0.24f, 0.65f), new Vector2(0.96f, 0.98f),
            Vector2.zero, Vector2.zero,
            "인형화 파동", 23, UITheme.FrostText, TextAnchor.MiddleLeft);
        UITheme.StyleText(bossCastTitleText, true);

        bossCastStatusText = MakeText(panel.transform, "CastStatus",
            new Vector2(0.24f, 0.04f), new Vector2(0.96f, 0.65f),
            Vector2.zero, Vector2.zero,
            "", 17, UITheme.FrostText, TextAnchor.MiddleLeft);

        bossCastPanel.SetActive(false);
    }

    public void ShowBossCountdown(int turnsLeft, int maximum, int accumulatedDamage, int cancelDamage)
    {
        if (bossCastPanel == null) return;

        bossCastTurnsLeft = Mathf.Clamp(turnsLeft, 0, Mathf.Max(1, maximum));
        bool imminent = bossCastTurnsLeft <= 1;
        bossCastCountText.text = bossCastTurnsLeft.ToString();
        bossCastCountText.color = imminent ? new Color(1f, 0.78f, 0.72f) : UITheme.FrostText;
        bossCastTitleText.text = "대마법사의 인형화 파동";
        string timing = imminent ? "다음 적 턴에 즉사 파동" : $"적 턴 {bossCastTurnsLeft}번 뒤 즉사 파동";
        bossCastInstruction = $"{timing}\n대마법사 피해 {accumulatedDamage}/{cancelDamage} → 주문 취소";

        bossCastPanel.SetActive(true);
        RefreshBossShelterHint();
    }

    private void RefreshBossShelterHint()
    {
        if (bossCastPanel == null || !bossCastPanel.activeSelf) return;
        var player = TurnManager.Instance?.GetPlayer();
        bool sheltered = player != null && BoardManager.Instance?.GetTile(player.GridPos)?.IsWaveShelter == true;
        bossCastStatusText.text = $"{bossCastInstruction}\n{(sheltered ? "내 칸 · 파동 안전" : "내 칸 위험 · 방패 칸으로 피하기")}";
    }

    public void HideBossCountdown()
    {
        if (bossCastPanel != null) bossCastPanel.SetActive(false);
        bossCastTurnsLeft = 0;
        if (bossCastCountText != null) bossCastCountText.rectTransform.localScale = Vector3.one;
    }

    private IEnumerator AnimateScreenFlash(Color color, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float alpha = Mathf.Sin(t * Mathf.PI) * color.a;
            screenFlash.color = new Color(color.r, color.g, color.b, alpha);
            yield return null;
        }
        screenFlash.color = Color.clear;
        screenFlashRoutine = null;
    }

    // ── 인게임 메뉴 빌드 ─────────────────────────────────────────────────
    private void BuildInGameMenu(Transform canvasRoot)
    {
        // 전체화면 반투명 오버레이
        inGameMenuPanel = new GameObject("InGameMenu");
        inGameMenuPanel.transform.SetParent(canvasRoot, false);
        var rt = inGameMenuPanel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        inGameMenuPanel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        // 메뉴 카드
        var card = new GameObject("MenuCard");
        card.transform.SetParent(inGameMenuPanel.transform, false);
        var crt = card.AddComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(600f, 680f);
        crt.anchoredPosition = Vector2.zero;
        var cardImage = card.AddComponent<Image>();
        AtlasUI.Surface(cardImage, AtlasUI.Shape.Paper, AtlasUI.Charcoal);

        // 제목
        MakeText(card.transform, "MenuTitle",
            new Vector2(0f, 0.78f), new Vector2(1f, 1f),
            Vector2.zero, Vector2.zero,
            "게임 일시정지", 42, UITheme.StarlightGold, TextAnchor.MiddleCenter);

        // 구분선
        var div = new GameObject("Div"); div.transform.SetParent(card.transform, false);
        var drt = div.AddComponent<RectTransform>();
        drt.anchorMin = new Vector2(0.08f, 0.80f); drt.anchorMax = new Vector2(0.92f, 0.805f);
        drt.sizeDelta = Vector2.zero;
        div.AddComponent<Image>().color = new Color(UITheme.StarlightGold.r, UITheme.StarlightGold.g, UITheme.StarlightGold.b, 0.5f);

        // ── 계속하기 버튼
        var resumeBtn = MakeButton(card.transform, "ResumeBtn",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 158f), new Vector2(420f, 66f),
            UITheme.StarlightGold);
        resumeBtn.GetComponentInChildren<Text>().text = "계속하기";
        resumeBtn.GetComponentInChildren<Text>().fontSize = 29;
        UITheme.ApplyPrimaryAction(resumeBtn);
        resumeBtn.onClick.AddListener(CloseMenu);
        resumeMenuButton = resumeBtn;

        var retryBtn = MakeButton(card.transform, "RetryMapBtn",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 76f), new Vector2(420f, 66f),
            new Color(0.41f, 0.34f, 0.24f));
        retryBtn.GetComponentInChildren<Text>().text = "다시 시작";
        retryBtn.GetComponentInChildren<Text>().fontSize = 27;
        retryBtn.onClick.AddListener(RetryMap);

        // ── 게임 방법 버튼
        var guideBtn = MakeButton(card.transform, "HowToPlayBtn",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -6f), new Vector2(420f, 66f),
            new Color(0.20f, 0.42f, 0.54f));
        guideBtn.GetComponentInChildren<Text>().text = "게임 방법";
        guideBtn.GetComponentInChildren<Text>().fontSize = 27;
        guideBtn.onClick.AddListener(() => HowToPlayPanel.Instance?.Show());

        // ── 화면/사운드 설정 버튼
        var settingsBtn = MakeButton(card.transform, "SettingsBtn",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -88f), new Vector2(420f, 66f),
            new Color(0.24f, 0.48f, 0.56f));
        settingsBtn.GetComponentInChildren<Text>().text = "설정";
        settingsBtn.GetComponentInChildren<Text>().fontSize = 27;
        settingsBtn.onClick.AddListener(() => SettingsPanel.Instance?.Show());

        // ── 스테이지 선택 버튼
        var selectBtn = MakeButton(card.transform, "SelectBtn",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -170f), new Vector2(420f, 66f),
            new Color(0.22f, 0.28f, 0.40f));
        selectBtn.GetComponentInChildren<Text>().text = "전장 선택";
        selectBtn.GetComponentInChildren<Text>().fontSize = 27;
        selectBtn.onClick.AddListener(GoStageSelect);

        // ── 타이틀로 버튼
        var titleBtn = MakeButton(card.transform, "TitleBtn",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -252f), new Vector2(420f, 66f),
            new Color(0.32f, 0.25f, 0.34f));
        titleBtn.GetComponentInChildren<Text>().text = "타이틀로 돌아가기";
        titleBtn.GetComponentInChildren<Text>().fontSize = 27;
        titleBtn.onClick.AddListener(GoTitle);

        MenuFocusOutline.Connect(resumeBtn, up: titleBtn, down: retryBtn, cancel: CloseMenu);
        MenuFocusOutline.Connect(retryBtn, up: resumeBtn, down: guideBtn, cancel: CloseMenu);
        MenuFocusOutline.Connect(guideBtn, up: retryBtn, down: settingsBtn, cancel: CloseMenu);
        MenuFocusOutline.Connect(settingsBtn, up: guideBtn, down: selectBtn, cancel: CloseMenu);
        MenuFocusOutline.Connect(selectBtn, up: settingsBtn, down: titleBtn, cancel: CloseMenu);
        MenuFocusOutline.Connect(titleBtn, up: selectBtn, down: resumeBtn, cancel: CloseMenu);

        MakeText(card.transform, "MenuHint",
            new Vector2(0.1f, 0.01f), new Vector2(0.9f, 0.08f),
            Vector2.zero, Vector2.zero,
            "Esc / B·○  ·  전투로 돌아가기", 21, UITheme.MutedText, TextAnchor.MiddleCenter);

        inGameMenuPanel.SetActive(false);
    }

    // ── 메뉴 열기/닫기 ───────────────────────────────────────────────────
    public void OpenMenu()
    {
        var game = GameManager.Instance;
        if (game == null || MenuClosedThisFrame || ResultScreen.BlocksGameplayInput || GameManager.IsResolvingVictory
            || SpecialSceneController.Instance?.IsTransitioning == true
            || game.CurrentState is not (GameManager.GameState.PlayerTurn or GameManager.GameState.EnemyTurn))
            return;
        game.Pause();
        ElementPicker.Instance?.Close();
        HideTileInfo();
        turnDisplay.HideBanner();
        inGameMenuPanel.transform.SetAsLastSibling();
        inGameMenuPanel.SetActive(true);
        MenuFocusOutline.Select(resumeMenuButton);
    }

    public void CloseMenu()
    {
        HideInGameMenu();
        GameManager.Instance?.Resume();
    }

    private void HideInGameMenu()
    {
        MenuFocusOutline.ClearWithin(inGameMenuPanel);
        inGameMenuPanel.SetActive(false);
        menuClosedFrame = Time.frameCount;
    }

    private void RetryMap()
    {
        if (GameManager.Instance?.TryRetryCurrentMap() != true) return;
        HideInGameMenu();
    }

    private void GoTitle()
    {
        HideInGameMenu();
        // Resume() 대신 Idle로 전환 — PlayerTurn 상태로 복귀하면
        // 타이틀 화면에서도 PlayerInputController가 입력을 처리하는 버그 발생
        GameManager.Instance?.ReturnToIdle();
        TitleScreen.Instance?.Show();
    }

    private void GoStageSelect()
    {
        HideInGameMenu();
        GameManager.Instance?.ReturnToIdle();
        StageSelectScreen.Instance?.Show();
    }

    // ResultScreen으로 이전 — 하위 호환용 스텁
    public void ShowClearPanel(string msg) { }
    public void HideClearPanel()           { }

    public void Refresh()
    {
        var turnManager = TurnManager.Instance;
        if (turnManager == null) return;

        RefreshEnemyTracker();
        RefreshBossShelterHint();

        var gameState = GameManager.Instance?.CurrentState;
        bool isPlayerTurn = turnManager.CurrentPhase == TurnManager.TurnPhase.PlayerTurn
                         && gameState == GameManager.GameState.PlayerTurn;
        bool isEnemyTurn = gameState == GameManager.GameState.EnemyTurn;
        bool awaitingVictory = (isPlayerTurn || isEnemyTurn) && GameManager.IsResolvingVictory;
        var player = turnManager.GetPlayer();
        bool playerChanged = actionPanelPlayer != player;
        bool canAct = isPlayerTurn && !awaitingVictory && player != null && player.IsAlive;
        int remaining = canAct ? Mathf.Clamp(actionPips.Length - player.ActionsUsed, 0, actionPips.Length) : 0;

        int currentMapTurn = StageManager.Instance?.CurrentMapTurns ?? turnManager.TurnCount;
        turnDisplay.ShowPhase(isPlayerTurn, isEnemyTurn, awaitingVictory, currentMapTurn);

        if (!canAct || playerChanged)
            actionAim = ActionAim.None;
        RefreshActionPips(remaining, canAct, isEnemyTurn && !awaitingVictory, player);
        RefreshOpeningMarker(player, canAct, currentMapTurn);

        RefreshActionSymbols();

        endTurnButton.interactable = canAct;
        endTurnLabel.color = !canAct ? BattlePixelStyle.Muted : BattlePixelStyle.Paper;

        endTurnButton.image.color = !canAct ? BattlePixelStyle.Ink : BattlePixelStyle.Selected;

        endTurnButton.GetComponent<UIButtonFeedback>()?.SetAttention(
            canAct && remaining == 0);

        if (player != null)
            PortraitPanel.Instance?.Refresh(player);
    }

    /// <param name="onlyIfIdle">
    /// true면 이미 표시 중인 알림을 덮어쓰지 않는다.
    /// 구체적인 실패 사유("설치할 공간이 없습니다")가 일반 메시지("스킬 사용 불가")에
    /// 같은 프레임에 지워지는 것을 막는 용도.
    /// </param>
    public void ShowNotify(string msg, float duration = 1.5f, bool onlyIfIdle = false)
    {
        if (onlyIfIdle && notifyTimer > 0f) return;
        if (string.IsNullOrWhiteSpace(msg)) return;

        // 보드를 가리지 않고 상단 안내 한 줄을 사용한다.
        float now = Time.unscaledTime;
        NotifyEntry matching = notifyHistory.Find(entry =>
            entry.Message == msg && now - entry.CreatedAt <= 0.35f);
        if (matching != null)
        {
            matching.Count++;
            matching.CreatedAt = now;
            notifyHistory.Remove(matching);
            notifyHistory.Insert(0, matching);
        }
        else
        {
            notifyHistory.Insert(0, new NotifyEntry
            {
                Message = msg,
                Count = 1,
                CreatedAt = now
            });
            if (notifyHistory.Count > 3)
                notifyHistory.RemoveAt(notifyHistory.Count - 1);
        }

        RebuildNotifyText();
        notifyTimer = Mathf.Max(notifyTimer, duration);
        if (notifyPanel != null)
        {
            bool wasHidden = !notifyPanel.activeSelf;
            notifyPanel.SetActive(true);
            if (wasHidden && notifyGroup != null)
                notifyGroup.alpha = 1f;
        }
    }

    private void RebuildNotifyText()
    {
        if (notifyText == null || notifyHistory.Count == 0) return;
        NotifyEntry entry = notifyHistory[0];
        notifyText.text = entry.Count > 1 ? $"{entry.Message} ×{entry.Count}" : entry.Message;
    }

    public void ClearCombatNotifications()
    {
        notifyHistory.Clear();
        notifyTimer = 0f;
        if (notifyPanel != null) notifyPanel.SetActive(false);
        if (notifyGroup != null) notifyGroup.alpha = 0f;
    }

    // ── 헬퍼 ─────────────────────────────────────────────────────────────
    private Image MakePanel(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        var img = go.AddComponent<Image>();
        // 얇은 HUD에는 9-slice 장식 프레임을 쓰지 않는다.
        // 낮은 높이에 프레임을 압축하면 테두리가 여러 겹으로 튀어나와 보이므로
        // 상단 바/알림/행동 패널은 차분한 반투명 면으로 유지한다.
        img.sprite = null;
        img.type = Image.Type.Simple;
        img.color = color;
        return img;
    }

    private Text MakeText(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta,
        string content, int fontSize, Color color, TextAnchor alignment)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        var text = go.AddComponent<Text>();
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.font = UITheme.BodyFont;
        text.supportRichText = true;
        UITheme.StyleText(text);
        return text;
    }

    private Button MakeButton(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color color)
    {
        var panel = MakePanel(parent, name, anchorMin, anchorMax, anchoredPos, sizeDelta, color);
        UITheme.ApplyButton(panel, color);
        var btn = panel.gameObject.AddComponent<Button>();
        panel.gameObject.AddComponent<UIButtonFeedback>();
        btn.onClick.AddListener(() => AudioManager.Instance?.PlaySFX("SFX_UI_Click"));
        var textGo = new GameObject("Text");
        textGo.transform.SetParent(panel.transform, false);
        var trt = textGo.AddComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(34f, 16f);
        trt.offsetMax = new Vector2(-34f, -16f);
        var text = textGo.AddComponent<Text>();
        text.fontSize = 26;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        text.font = UITheme.BodyFont;
        text.supportRichText = true;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 16;
        text.resizeTextMaxSize = 34;
        UITheme.StyleText(text, true);
        return btn;
    }
}

/// <summary>런타임 생성 버튼에 가벼운 호버·클릭·주의 펄스를 더한다.</summary>
public class UIButtonFeedback : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private RectTransform rect;
    private Button button;
    private bool hovered;
    private bool pressed;
    private bool attention;
    private float phase;

    private void Awake()
    {
        rect = transform as RectTransform;
        button = GetComponent<Button>();
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        if (rect == null) return;
        bool usable = button == null || button.interactable;

        float scale = 1f;
        if (usable)
        {
            if (pressed) scale = 0.955f;
            else if (hovered) scale = 1.025f;
            else if (attention) scale = 1f + (Mathf.Sin(Time.unscaledTime * 4.8f + phase) * 0.5f + 0.5f) * 0.022f;
        }

        rect.localScale = Vector3.Lerp(
            rect.localScale, Vector3.one * scale, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
    }

    public void SetAttention(bool value) => attention = value;

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
    }
    public void OnPointerDown(PointerEventData eventData)
    {
        if (button == null || button.interactable) pressed = true;
    }
    public void OnPointerUp(PointerEventData eventData) => pressed = false;

    private void OnDisable()
    {
        hovered = false;
        pressed = false;
        if (rect != null) rect.localScale = Vector3.one;
    }
}

/// <summary>
/// 런타임으로 생성되는 uGUI에 공통 원화와 가독성 설정을 적용한다.
/// Resources/UI/Frames의 공통 규격을 따르며, 런타임 도형 폴백도 유지한다.
/// </summary>
public static class UITheme
{
    public static readonly Color Ink       = new Color(0.025f, 0.055f, 0.085f, 1f);   // #07101A
    public static readonly Color Card      = new Color(0.045f, 0.105f, 0.145f, 0.96f);
    public static readonly Color CardSoft  = new Color(0.065f, 0.13f, 0.18f, 0.88f);
    public static readonly Color RuneCyan  = new Color(0.38f, 0.85f, 0.91f, 1f);
    public static readonly Color StarlightGold = new Color32(0xE5, 0xB8, 0x5E, 0xFF);
    public static readonly Color SpellGold = new Color(0.96f, 0.79f, 0.36f, 1f);
    public static readonly Color FrostText = new Color(0.92f, 0.97f, 0.98f, 1f);
    public static readonly Color MutedText = new Color(0.62f, 0.74f, 0.79f, 1f);

    private static Sprite roundedSurfaceSprite;
    private static Font bodyFont;
    private static Font strongFont;
    private static Font displayFont;
    private static bool loaded;
    private static CanvasScaler boundScaler;
    private static int uiScaleStep;
    private static bool uiScaleLoaded;

    private const string UI_SCALE_KEY = "UIScaleStep";
    private static readonly float[] UIScales = { 1f, 1.12f, 1.25f };
    private static readonly string[] UIScaleLabels =
    {
        "보통  ·  100%",
        "크게  ·  112%",
        "아주 크게  ·  125%",
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        // 플레이 모드 재진입 시 이전 세션에서 생성한 Sprite가 Unity fake-null로 남지 않게 한다.
        roundedSurfaceSprite = null;
        bodyFont = null;
        strongFont = null;
        displayFont = null;
        loaded = false;
        boundScaler = null;
        uiScaleLoaded = false;
    }

    public static Font BodyFont
    {
        get { EnsureLoaded(); return bodyFont; }
    }

    public static Font DisplayFont
    {
        get { EnsureLoaded(); return displayFont; }
    }

    public static Font StrongFont
    {
        get { EnsureLoaded(); return strongFont; }
    }

    public static string UIScaleLabel
    {
        get
        {
            EnsureUIScaleLoaded();
            return UIScaleLabels[uiScaleStep];
        }
    }

    public static void BindCanvasScaler(CanvasScaler scaler)
    {
        boundScaler = scaler;
        EnsureUIScaleLoaded();
        ApplyUIScale();
    }

    public static string CycleUIScale()
    {
        EnsureUIScaleLoaded();
        uiScaleStep = (uiScaleStep + 1) % UIScales.Length;
        PlayerPrefs.SetInt(UI_SCALE_KEY, uiScaleStep);
        PlayerPrefs.Save();
        ApplyUIScale();
        return UIScaleLabels[uiScaleStep];
    }

    private static void EnsureUIScaleLoaded()
    {
        if (uiScaleLoaded) return;
        uiScaleLoaded = true;
        uiScaleStep = Mathf.Clamp(PlayerPrefs.GetInt(UI_SCALE_KEY, 1), 0, UIScales.Length - 1);
    }

    private static void ApplyUIScale()
    {
        if (boundScaler == null) return;
        float scale = UIScales[uiScaleStep];
        boundScaler.referenceResolution = new Vector2(1920f / scale, 1080f / scale);
        BoardManager.Instance?.SetHudScale(scale);
    }

    private static void EnsureLoaded()
    {
        // 런타임 리소스가 씬 전환/플레이 모드 재진입으로 소멸했으면 즉시 다시 만든다.
        if (roundedSurfaceSprite == null)
            roundedSurfaceSprite = CreateRoundedRectSprite();

        if (loaded) return;
        loaded = true;
        bodyFont        = Resources.Load<Font>("Fonts/NanumGothic-Regular");
        strongFont      = Resources.Load<Font>("Fonts/NanumGothic-Bold");
        displayFont     = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (bodyFont == null) bodyFont = displayFont;
        if (strongFont == null) strongFont = bodyFont;
    }

    public static void ApplyPanel(Image image, Color fallbackColor)
    {
        if (image == null) return;
        Color fill = Color.Lerp(Ink, fallbackColor, 0.72f);
        fill.a = Mathf.Max(0.94f, fallbackColor.a);
        ConfigureSurface(image, fill,
            new Color(RuneCyan.r, RuneCyan.g, RuneCyan.b, 0.56f), 1.5f);
    }

    public static void ApplyScreen(Image image, Color? tint = null)
    {
        if (image == null) return;
        image.sprite = null;
        image.type = Image.Type.Simple;
        image.color = tint ?? Ink;
    }

    public static void ApplyCard(Image image, Color? tint = null)
    {
        if (image == null) return;
        Color fill = tint ?? Card;
        fill.a = Mathf.Max(0.92f, fill.a);
        ConfigureSurface(image, fill,
            new Color(RuneCyan.r, RuneCyan.g, RuneCyan.b, 0.34f), 1f);
    }

    public static void PrepareButton(Button button, Color accent)
    {
        if (button == null) return;
        ApplyButton(button.GetComponent<Image>(), accent);
        if (button.GetComponent<UIButtonFeedback>() == null)
            button.gameObject.AddComponent<UIButtonFeedback>();
        button.onClick.AddListener(() => AudioManager.Instance?.PlaySFX("SFX_UI_Click"));

        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.pressedColor = new Color(0.82f, 0.88f, 0.92f, 1f);
        colors.disabledColor = new Color(0.38f, 0.42f, 0.46f, 0.65f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
    }

    internal static void ApplyPrimaryAction(Button button)
    {
        SetButtonAccent(button.image, StarlightGold);
        AtlasUI.Surface(button.image, AtlasUI.Shape.Tab, StarlightGold);
        Text label = button.GetComponentInChildren<Text>(true);
        label.color = AtlasUI.Ink;
        if (label.TryGetComponent<Shadow>(out var shadow)) shadow.enabled = false;
    }

    public static void ApplyButton(Image image, Color accent)
    {
        if (image == null) return;
        SetButtonAccent(image, accent);
    }

    /// <summary>
    /// 금장 프레임처럼 콘텐츠 안전 영역을 잠식하지 않는 얇은 관측판 스타일의 공용 면이다.
    /// 테두리는 UI Effect로 면 바깥에 그리므로 텍스트와 이미지가 쓸 수 있는 공간이 줄지 않는다.
    /// </summary>
    private static void ConfigureSurface(Image image, Color fill, Color border, float borderWidth)
    {
        EnsureLoaded();
        image.sprite = roundedSurfaceSprite;
        image.type = roundedSurfaceSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = 1f;
        image.preserveAspect = false;
        image.color = fill;

        var outline = image.GetComponent<Outline>();
        if (outline == null) outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = border;
        outline.effectDistance = new Vector2(borderWidth, -borderWidth);
        outline.useGraphicAlpha = true;
    }

    /// <summary>
    /// Unity 버전마다 존재 여부가 다른 UI/Skin 내장 리소스 대신 사용하는 작은 영구 9-slice 마스크.
    /// 면 색상과 얇은 외곽선은 각 Image에서 따로 적용하므로 이 텍스처는 흰색 알파만 가진다.
    /// </summary>
    private static Sprite CreateRoundedRectSprite()
    {
        const int size = 64;
        const float radius = 14f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "RuntimeRoundedUISurface",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        Vector2 inner = new Vector2(center.x - radius, center.y - radius);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 q = new Vector2(
                Mathf.Max(Mathf.Abs(x - center.x) - inner.x, 0f),
                Mathf.Max(Mathf.Abs(y - center.y) - inner.y, 0f));
            float distance = q.magnitude;
            float alpha = 1f - Mathf.SmoothStep(radius - 1.25f, radius + 0.75f, distance);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);

        const float sliceBorder = 17f;
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), size, 0u, SpriteMeshType.FullRect,
            new Vector4(sliceBorder, sliceBorder, sliceBorder, sliceBorder));
        sprite.name = "RuntimeRoundedUISurfaceSprite";
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    public static void SetButtonAccent(Image image, Color accent)
    {
        if (image == null) return;
        Color fill = Color.Lerp(
            new Color(0.035f, 0.075f, 0.11f, 0.97f),
            new Color(accent.r, accent.g, accent.b, 1f), 0.18f);
        fill.a = 0.97f;

        Color border = Color.Lerp(accent, FrostText, 0.10f);
        border.a = 0.78f;
        ConfigureSurface(image, fill, border, 1.5f);
    }

    public static void ApplySkillSlot(Image image)
    {
        if (image == null) return;
        ConfigureSurface(image,
            new Color(0.045f, 0.085f, 0.135f, 0.96f),
            new Color(RuneCyan.r, RuneCyan.g, RuneCyan.b, 0.42f), 1f);
    }

    public static void StyleText(Text text, bool strong = false)
    {
        if (text == null) return;
        if (strong && (text.font == null || text.font == BodyFont))
            text.font = StrongFont;
        text.fontStyle = strong ? FontStyle.Bold : text.fontStyle;
        text.lineSpacing = 1.08f;
        if (text.GetComponent<Shadow>() != null) return;

        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, strong ? 0.88f : 0.68f);
        shadow.effectDistance = strong ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
        shadow.useGraphicAlpha = true;
    }

    /// <summary>버튼 글자가 프레임 장식과 겹치거나 바깥으로 밀려나지 않게 안전 영역과 자동 축소를 적용한다.</summary>
    public static void FitButtonLabel(Text text, int minSize = 16, int maxSize = 0,
                                      float horizontalPadding = 28f, float verticalPadding = 10f)
    {
        if (text == null) return;

        var rt = text.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(horizontalPadding, verticalPadding);
        rt.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);

        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(10, minSize);
        text.resizeTextMaxSize = Mathf.Max(text.resizeTextMinSize, maxSize > 0 ? maxSize : text.fontSize);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
    }
}
