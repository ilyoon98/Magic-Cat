using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

/// <summary>Runtime battle HUD. Combat state stays with the turn, stage and unit components.</summary>
public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    private TurnDisplay turnDisplay;
    private BossWarningOverlay bossWarning;
    private BossHealthBar bossHealth;

    internal void RefreshBossHealth(EnemyUnit boss) => bossHealth?.Refresh(boss);
    private bool WarningActive => bossWarning != null && bossWarning.isActiveAndEnabled;
    internal static bool BlocksBattleInput => ResultScreen.BlocksGameplayInput
        || SpecialSceneController.Instance?.IsTransitioning == true
        || (Instance != null && Instance.WarningActive);
    private Text   actionAttackText;
    private Text   actionMoveText;
    private Text   actionSkillText;
    private Button endTurnButton;
    private Text endTurnLabel;
    private RectTransform leftActionPanel;
    private Text remainingActionValue;

    private float remainingActionPop;
    internal enum ActionAim { None, Attack, Skill }
    private ActionAim actionAim;
    private readonly Image[] actionIcons = new Image[3];
    private readonly AtlasUI.Shape[] actionShapes = { AtlasUI.Shape.Move, AtlasUI.Shape.Attack, AtlasUI.Shape.Spell };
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
    private RectTransform topBar;
    private readonly Rect[] blocked = new Rect[5]; // 이동, 조준, 행동, 보스 경고, 체력·자원
    private Text tileInfoTitle;
    private Text tileInfoBody;
    private Vector2 tileInfoScreenPosition;
    private float tileInfoGap;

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

        if (bossCastPanel != null && bossCastPanel.activeSelf)
        {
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
        particles = StarParticles.Build(canvas.transform);
        var layout = StarLayout.Page(canvas.transform,true);
        var topPanel = MakePanel(layout, "TopPanel", Vector2.up, Vector2.one,
            new Vector2(0,-50), new Vector2(0,100), BattlePixelStyle.Ink);
        topPanel.raycastTarget = false;
        topBar = topPanel.rectTransform;
        BattlePixelStyle.Rule(topPanel.rectTransform,97,0);
        turnDisplay = topPanel.gameObject.AddComponent<TurnDisplay>();
        turnDisplay.Build(topPanel.transform,canvasRect);
        bossHealth = new BossHealthBar(topPanel.transform);
        enemyCount = BattlePixelStyle.Label(topPanel.transform,"Enemies",Vector2.one,new Vector2(-317,-50),
            new Vector2(202,56),"",27,BattlePixelStyle.Muted,TextAnchor.MiddleCenter);
        BuildRemainingActionPanel(layout);
        BuildActionPanel(leftActionPanel);
        var portrait = layout.gameObject.AddComponent<PortraitPanel>();
        portrait.Build(layout,topPanel.transform,leftActionPanel);
        endTurnButton = StarLayout.Action(leftActionPanel,"EndTurnBtn","턴 종료",0,-213,346,80,31);
        endTurnLabel = endTurnButton.GetComponentInChildren<Text>();
        SetBattleInput(null);
        endTurnButton.navigation = new Navigation { mode = Navigation.Mode.None };
        endTurnButton.onClick.AddListener(() => TurnManager.Instance?.SkipTurn());
        var menuBtn = StarLayout.Action(topPanel.transform,"MenuBtn","메뉴",0,0,182,66,31);
        menuBtn.image.rectTransform.anchorMin = menuBtn.image.rectTransform.anchorMax = Vector2.one;
        menuBtn.image.rectTransform.anchoredPosition = new Vector2(-135,-50);
        menuBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        menuBtn.onClick.AddListener(OpenMenu);


        // ━━━ 중앙: 이벤트 알림 ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        var notifyPanelImage = MakePanel(layout, "NotifyPanel",
            new Vector2(.5f, 0), new Vector2(.5f, 0),
            new Vector2(0f, 25f), new Vector2(790f, 40f), Color.clear);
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

        previewText = BattlePixelStyle.Label(layout,"AimResult",new Vector2(.5f,0),
            new Vector2(0,23),new Vector2(915,45),"",24,StarLayout.Mint,TextAnchor.MiddleCenter);
        BuildBossCastIndicator(layout);

        BuildEnemyTracker(canvas.transform);

        BuildTileInspector(canvas.transform);

        // ━━━ 인게임 메뉴 패널 ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        BuildInGameMenu(canvas.transform);
        enemyTrackerPanel.transform.SetParent(inGameMenuPanel.transform, false);
        ElementPicker.Build(canvas.transform);
    }

    internal void SetBattleInput(Gamepad pad)
    {
        var (first, second, end) = pad switch
        {
            null => ("Q", "E", "Space"),
            UnityEngine.InputSystem.DualShock.DualShockGamepad => ("L1", "R1", "□"),
            _ when pad.leftShoulder.shortDisplayName == "L" && pad.buttonWest.shortDisplayName == "Y"
                => ("L", "R", "Y"),
            _ => ("LB", "RB", "X")
        };
        PortraitPanel.Instance?.SetSkillKeys(first, second);
        if (endTurnLabel != null) endTurnLabel.text = $"턴 종료   [{end}]";
    }

    internal StarParticles particles { get; private set; }
    private Text enemyCount, previewText;
    internal void Preview(string result)
    {
        if (previewText == null) return;
        previewText.text = result;
        notifyText.enabled = string.IsNullOrEmpty(result);
    }
    private void BuildActionPanel(Transform parent)
    {
        actionMoveText = BuildActionLabel(parent, "MoveText", 0, "이동", AtlasUI.Shape.Move);
        actionAttackText = BuildActionLabel(parent, "AttackText", 1, "공격", AtlasUI.Shape.Attack);
        actionSkillText = BuildActionLabel(parent, "SkillText", 2, "스킬", AtlasUI.Shape.Spell);
    }

    private void BuildRemainingActionPanel(Transform root)
    {
        leftActionPanel = BattlePixelStyle.Plate(root,"RemainingActions",new Vector2(0,.5f),
            new Vector2(250,-42),new Vector2(410,552),BattlePixelStyle.Line).rectTransform;
        StarLayout.Box(leftActionPanel,"Fill",0,0,404,546,BattlePixelStyle.Panel);
        BattlePixelStyle.Rule(leftActionPanel,162,30);
        BattlePixelStyle.Rule(leftActionPanel,406,30);
        StarLayout.TextAt(leftActionPanel,"Count",-101,219,172,54,"남은 행동",34,BattlePixelStyle.Paper);
        remainingActionValue = StarLayout.TextAt(leftActionPanel,"RemainingActionValue",162,219,60,62,"0",40,StarLayout.Gold);
        for (int i=0;i<actionPips.Length;i++)
        {
            var slot = StarLayout.Box(leftActionPanel,$"ActionSlot{i+1}",34+62*i,219,32,32,BattlePixelStyle.Muted);
            slot.rectTransform.localRotation = Quaternion.Euler(0,0,45);
            actionPips[i] = StarLayout.Box(slot.transform,"Fill",0,0,22,22,BattlePixelStyle.Panel);
        }
    }

    private Text BuildActionLabel(Transform parent,string name,int column,string label,AtlasUI.Shape glyph)
    {
        float x = -164 + 121 * column;
        actionIcons[column] = StarLayout.Icon(parent,glyph,x,151,26,StarLayout.Mint);
        return StarLayout.TextAt(parent,name,x+55,151,76,44,label,26,BattlePixelStyle.Paper);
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
        label.text = action;
        label.color = !available ? BattlePixelStyle.Muted : aiming ? StarLayout.Gold : BattlePixelStyle.Paper;
        AtlasUI.Surface(actionIcons[index], spent ? AtlasUI.Shape.Check : actionShapes[index], available && !aiming ? StarLayout.Mint : label.color);
    }

    public void RefreshTacticalGuidance() => RefreshBossShelterHint();

    private void RefreshActionPips(int remaining, bool canAct, bool isEnemyTurn, PlayerUnit player)
    {
        int previousRemaining = displayedRemainingActions;
        bool playerChanged = actionPanelPlayer != player;
        actionPanelPlayer = player;
        displayedRemainingActions = remaining;
        if (remainingActionValue != null)
        {
            remainingActionValue.text = remaining.ToString();

            if (playerChanged || !canAct) remainingActionPop = 0f;
            else if (previousRemaining > remaining && CombatPresentationSettings.Density > 0)
                remainingActionPop = 1f;
        }

        for (int i = 0; i < actionPips.Length; i++)
        {
            if (playerChanged || previousRemaining < 0 || (!canAct && !isEnemyTurn))
                actionPipFeedback[i] = 0f;
            else if ((i < previousRemaining) != (i < remaining))
                {
                actionPipFeedback[i] = canAct ? 1f : 0f;
                if (canAct) particles.Accent(actionPips[i].rectTransform,StarLayout.Gold);
            }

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
        Color restColor = available ? StarLayout.Gold : BattlePixelStyle.Panel;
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

        EnemyUnit boss = null;
        string bossName = null;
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

            if (enemy.IsBoss)
            {
                boss = enemy;
                bossName = summary.DisplayName;
            }
            summary.Count++;
            total++;
        }

        bossHealth?.Bind(boss, bossName);
        enemyCount.text = $"남은 적   {total}";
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
            Vector2.up, Vector2.one, new Vector2(0, -26), new Vector2(-36, 36),
            "", 25, UITheme.FrostText, TextAnchor.MiddleLeft);
        tileInfoTitle.font = UITheme.StrongFont;
        tileInfoTitle.raycastTarget = false;

        tileInfoBody = MakeText(panel.transform, "InspectorBody",
            Vector2.zero, Vector2.one, new Vector2(0, -17), new Vector2(-36, -58),
            "", 20, BattlePixelStyle.Muted, TextAnchor.UpperLeft);
        tileInfoBody.raycastTarget = false;
        tileInfoPanel.SetActive(false);
    }

    public void ShowTileInfo(string title, string body, Vector2 screenPosition, bool clearTile = false)
    {
        if (tileInfoPanel == null || canvasRect == null) return;
        if (string.IsNullOrWhiteSpace(title)) { HideTileInfo(); return; }

        body ??= "";
        if (tileInfoTitle.text != title || tileInfoBody.text != body)
        {
            tileInfoTitle.text = title;
            tileInfoBody.text = body;
            // 폭을 먼저 정한 뒤 실제 줄바꿈 높이를 쓴다. 좌우 여백 18, 위 46, 아래 12.
            float width = Mathf.Max(tileInfoTitle.preferredWidth, tileInfoBody.preferredWidth);
            tileInfoRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Clamp(Mathf.Ceil(width) + 40f, 212f, 380f));
            float height = body.Length == 0 ? 52f : 60f + Mathf.Ceil(tileInfoBody.preferredHeight);
            tileInfoRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }
        tileInfoScreenPosition = screenPosition;
        tileInfoGap = clearTile ? 60f : 24f;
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

        const float edgeGap = 18f;
        const float gap = 12f;
        Vector2 size = tileInfoRect.rect.size;
        Rect bounds = canvasRect.rect;
        float minX = bounds.xMin + edgeGap;
        float maxX = Mathf.Max(minX, bounds.xMax - edgeGap - size.x);
        float minY = bounds.yMin + edgeGap;
        float maxY = Mathf.Max(minY, CanvasBounds(topBar).yMin - gap - size.y);

        int count = 0;
        float tileGap = tileInfoGap;
        if (TryGetMoveArea(camera, out Rect moves, out Vector2 gridOrigin))
        {
            blocked[count++] = moves;
            // 이동 영역은 세 칸 너비다. 조준한 칸 하나도 온전히 남긴다.
            tileGap = Mathf.Max(tileGap, moves.width / 6f);
        }
        blocked[count++] = new Rect(anchor - Vector2.one * tileGap, Vector2.one * (2 * tileGap));
        blocked[count++] = CanvasBounds(leftActionPanel);
        if (bossCastPanel.activeSelf) blocked[count++] = CanvasBounds((RectTransform)bossCastPanel.transform);
        var vitals = PortraitPanel.Instance.Vitals;
        blocked[count++] = CanvasBounds(vitals);
        Rect portrait = CanvasBounds((RectTransform)vitals.parent);

        // 기본 위치와 보호 영역의 네 변을 조합하면 패널 사이의 빈 공간도 찾을 수 있다.
        // 화면에 들어오는 후보 중 커서와 가깝고 초상화가 보이는 위치를 먼저 쓴다.
        Vector2 preferred = anchor - new Vector2(size.x * .5f, size.y + tileGap + gap);
        Vector2 best = new Vector2(Mathf.Clamp(preferred.x, minX, maxX), Mathf.Clamp(preferred.y, minY, maxY));
        float bestScore = float.PositiveInfinity;
        float cell = moves.width / 3f;
        for (int i = 0; i <= count * 2; i++)
        {
            float x = i == 0 ? preferred.x : (i % 2 == 1 ? blocked[(i-1)/2].xMin - gap - size.x
                                                     : blocked[(i-1)/2].xMax + gap);
            x = Mathf.Clamp(x, minX, maxX);
            for (int j = 0; j <= count * 2; j++)
            {
                float y = j == 0 ? preferred.y : (j % 2 == 1 ? blocked[(j-1)/2].yMin - gap - size.y
                                                              : blocked[(j-1)/2].yMax + gap);
                y = Mathf.Clamp(y, minY, maxY);
                var candidate = new Rect(x, y, size.x, size.y);
                float score = (candidate.center - anchor).sqrMagnitude;
                if (candidate.Overlaps(portrait)) score += size.sqrMagnitude;
                if (score >= bestScore) continue;
                bool clear = true;
                for (int k = 0; k < count; k++)
                {
                    if (!candidate.Overlaps(blocked[k])) continue;
                    clear = false;
                    break;
                }
                if (!clear) continue;
                // 같은 거리라면 적이나 함정, 안전 칸을 덮지 않는 쪽을 선택한다.
                if (cell > 0 && CoversBoardContent(candidate, gridOrigin, cell))
                    score += 6f * cell * cell;
                if (score >= bestScore) continue;
                bestScore = score;
                best = candidate.position;
            }
        }
        tileInfoRect.anchoredPosition = best + Vector2.up * size.y - bounds.center;
    }

    private Rect CanvasBounds(RectTransform rect)
    {
        Vector2 min = canvasRect.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
        Vector2 max = canvasRect.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static bool CoversBoardContent(Rect candidate, Vector2 origin, float cell)
    {
        var board = BoardManager.Instance;
        var floors = FloorObjectManager.Instance;
        // 전체 보드 대신 툴팁 아래에 놓이는 타일만 검사한다. 테두리의 작은 겹침은 허용한다.
        int left = Mathf.Max(0, Mathf.FloorToInt((candidate.xMin - origin.x) / cell + .1f));
        int right = Mathf.Min(board.Width - 1, Mathf.FloorToInt((candidate.xMax - origin.x) / cell - .1f));
        int bottom = Mathf.Max(0, Mathf.FloorToInt((candidate.yMin - origin.y) / cell + .1f));
        int top = Mathf.Min(board.Height - 1, Mathf.FloorToInt((candidate.yMax - origin.y) / cell - .1f));
        for (int y = bottom; y <= top; y++)
        for (int x = left; x <= right; x++)
        {
            var pos = new Vector2Int(x,y);
            var tile = board.GetTile(pos);
            if (tile != null && (tile.IsOccupied || tile.IsDanger || tile.IsWaveShelter ||
                                 tile.WaveThreatTurns > 0 || floors?.GetAt(pos) != null)) return true;
        }
        return false;
    }

    private bool TryGetMoveArea(Camera uiCamera, out Rect area, out Vector2 gridOrigin)
    {
        area = default;
        gridOrigin = default;
        var board = BoardManager.Instance;
        var player = TurnManager.Instance?.GetPlayer();
        var worldCamera = Camera.main;
        if (board == null || player == null || worldCamera == null) return false;

        // 보드와 HUD의 배율은 다를 수 있어, 실제 타일 간격을 캔버스 좌표로 환산한다.
        Vector3 origin = board.GridToWorld(player.GridPos);
        Vector3 span = (board.GridToWorld(player.GridPos + Vector2Int.one) - origin) * 1.5f;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,
                worldCamera.WorldToScreenPoint(origin - span), uiCamera, out var min) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,
                worldCamera.WorldToScreenPoint(origin + span), uiCamera, out var max)) return false;
        area = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        gridOrigin = area.center - ((Vector2)player.GridPos + Vector2.one * .5f) * (area.width / 3f);
        return true;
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

    internal void ShowBossWarning(bool retry)
    {
        turnDisplay.HideBanner();
        if (bossWarning == null) bossWarning = BossWarningOverlay.Build(canvasRect);
        bossWarning.Play(retry);
    }

    internal void HideBossWarning()
    {
        if (bossWarning != null) bossWarning.gameObject.SetActive(false);
    }

    public void ShowTurnBanner(bool playerTurn)
    {
        if (turnDisplay == null || GameManager.IsResolvingVictory || WarningActive) return;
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

    private void BuildBossCastIndicator(Transform root)
    {
        var rim = BattlePixelStyle.Plate(root,"BossCastIndicator",new Vector2(0,.5f),
            new Vector2(250,251),new Vector2(410,256),BattlePixelStyle.Warning);
        bossCastPanel = rim.gameObject;
        var body = StarLayout.Box(rim.transform,"Fill",0,0,404,250,BattlePixelStyle.Panel);
        bossCastTitleText = StarLayout.TextAt(body.transform,"CastTitle",-29,76,286,54,"인형화 파동",34,BattlePixelStyle.Warning,TextAnchor.MiddleLeft);
        bossCastCountText = StarLayout.TextAt(body.transform,"Countdown",144,76,64,52,"3",36,StarLayout.Gold);
        bossCastStatusText = StarLayout.TextAt(body.transform,"CastStatus",0,-31,352,154,"",26,BattlePixelStyle.Paper,TextAnchor.MiddleLeft);
        bossCastStatusText.lineSpacing = 1.3f;
        bossCastPanel.SetActive(false);
    }

    public void ShowBossCountdown(int turnsLeft, int maximum, int accumulatedDamage, int cancelDamage)
    {
        if (bossCastPanel == null) return;

        bossCastTurnsLeft = Mathf.Clamp(turnsLeft, 0, Mathf.Max(1, maximum));
        bool imminent = bossCastTurnsLeft <= 1;
        bossCastCountText.text = bossCastTurnsLeft.ToString();
        bossCastCountText.color = imminent ? new Color(1f, 0.78f, 0.72f) : UITheme.FrostText;
        bossCastTitleText.text = "인형화 파동";
        string timing = imminent ? "다음 적 턴에 즉사 파동" : $"적 턴 {bossCastTurnsLeft}번 뒤 즉사 파동";
        bossCastInstruction = $"{timing}\n파동 취소 · 보스 피해 {accumulatedDamage}/{cancelDamage}";

        leftActionPanel.anchoredPosition = new Vector2(250,-164);
        bossCastPanel.SetActive(true);
        RefreshBossShelterHint();
    }

    private void RefreshBossShelterHint()
    {
        if (bossCastPanel == null || !bossCastPanel.activeSelf) return;
        var player = TurnManager.Instance?.GetPlayer();
        bool sheltered = player != null && BoardManager.Instance?.GetTile(player.GridPos)?.IsWaveShelter == true;
        bossCastStatusText.text = $"{bossCastInstruction}\n{(sheltered ? "내 칸 · 파동 안전" : "내 칸 위험 · 방패로 이동")}";
    }

    public void HideBossCountdown()
    {
        if (bossCastPanel != null) bossCastPanel.SetActive(false);
        leftActionPanel.anchoredPosition = new Vector2(250,-42);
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
        if (game == null || MenuClosedThisFrame || BlocksBattleInput || GameManager.IsResolvingVictory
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
        Preview("");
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
    IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    ISelectHandler, IDeselectHandler, ISubmitHandler
{
    internal MenuSelectionMotion SelectionMotion { get; set; }
    private RectTransform rect;
    private Button button;
    private bool hovered, selected, pressed, attention;
    private float kick, lastBurst = -1;
    private void Awake()
    {
        rect = transform as RectTransform;
        button = GetComponent<Button>();
    }

    private void Update()
    {
        bool active = button == null || button.IsInteractable();
        if (SelectionMotion != null)
        {
            // Pointer movement selects the button too. A stationary pointer must
            // not keep a second selection when the player switches to the pad.
            SelectionMotion.Tick(active && selected, pressed);
            return;
        }
        if (!pressed && !hovered && !selected && !attention && kick == 0 && Mathf.Abs(rect.localScale.x-1)<.0001f) return;
        bool motion = CombatPresentationSettings.Density > 0;
        float target = 1f;
        if (active && motion)
        {
            if (pressed) target = .958f;
            else if (selected || hovered) target = rect.rect.height > 400 ? 1.008f : 1.026f;
            else if (attention) target += (1 + Mathf.Sin(Time.unscaledTime * 5)) * .012f;
            target += kick * .02f;
        }
        kick = Mathf.MoveTowards(kick,0,Time.unscaledDeltaTime * 6);
        if (Mathf.Abs(rect.localScale.x - target) > .0001f)
            rect.localScale = Vector3.one * Mathf.Lerp(rect.localScale.x,target,1-Mathf.Exp(-22*Time.unscaledDeltaTime));
    }

    private void Flash(bool submit)
    {
        if (button != null && !button.IsInteractable()) return;
        if (!submit && Time.unscaledTime - lastBurst < .07f) return;
        lastBurst = Time.unscaledTime;
        kick = 1;
        var fx = GameUI.Instance?.particles;
        if (fx == null) return;
        fx.Accent(rect,submit ? StarLayout.Mint : StarLayout.Gold,submit ? 24 : 16,submit ? 86 : 62);
        if (rect.rect.height > 400)
        {
            var action = rect.Find("Start") as RectTransform;
            if (action != null) fx.Accent(action,StarLayout.Gold,22,96);
        }
    }

    public void SetAttention(bool value) => attention = value;
    public void OnSelect(BaseEventData e) { selected = true; Flash(false); }
    public void OnDeselect(BaseEventData e) => selected = false;
    public void OnSubmit(BaseEventData e) => Flash(true);
    public void OnPointerEnter(PointerEventData e)
    {
        hovered = true;
        Flash(false);
    }
    public void OnPointerMove(PointerEventData e)
    {
        // 메뉴가 정지된 커서 아래 열려도 키보드·패드의 첫 선택을 유지한다.
        if (e.delta != Vector2.zero && !selected && button != null &&
            button.navigation.mode == Navigation.Mode.Explicit && button.GetComponent<MenuFocusOutline>() != null)
            MenuFocusOutline.Select(button);
    }
    public void OnPointerExit(PointerEventData e) { hovered = pressed = false; }
    public void OnPointerDown(PointerEventData e) { pressed = true; Flash(true); }
    public void OnPointerUp(PointerEventData e) => pressed = false;
    private void OnDisable()
    {
        selected = hovered = pressed = false;
        SelectionMotion?.Reset();
        kick = 0;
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
