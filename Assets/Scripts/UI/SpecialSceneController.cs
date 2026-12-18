using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 페이드 + 특별 씬 컨트롤러
///
/// [게임오버]
///   보드 위 패배 모션 → 패배 일러스트 교차 페이드 → 재도전 또는 타이틀 선택
///
/// [스테이지 클리어]
///   승리 일러스트에서 다음 전장이나 타이틀로 이동한다.
///   다음 전장의 입구를 보여준 뒤 AdvanceMap()을 호출한다.
///
/// [올 클리어]
///   아스터의 승리 일러스트에서 단체 엔딩으로 전환한다.
/// </summary>
public class SpecialSceneController : MonoBehaviour
{
    public static SpecialSceneController Instance { get; private set; }

    /// <summary>
    /// 특별 씬이 입력을 점유하는 동안 true.
    /// 페이드 중뿐 아니라 결과 화면과 풍경 연출을 보는 동안도 ESC로
    /// 뒤쪽 인게임 메뉴가 열리지 않게 하는 소유권 플래그다.
    /// </summary>
    public bool IsTransitioning { get; private set; }

    // ── UI 요소 ───────────────────────────────────────────────────────────
    private Image  fadeOverlay;       // 전체화면 검정 페이드용

    private GameObject sceneRoot;    // 특별 씬 루트
    private CanvasGroup resultGroup;
    private Image      sceneImage;   // 메인 일러스트
    private Image      sceneBottomShade; // 원화 위 버튼 가독성용 하단 음영
    private Image      finaleLead;
    private float      finaleStarted;
    private StarParticles victoryLights;
    private Button     btn1, btn2;   // 하단 버튼
    private Button     stageRestartButton;
    private bool       resultAcceptsInput;
    private GameObject sceneFallbackRoot;
    private Text       sceneFallbackTitle;
    private Text       sceneFallbackSubtitle;
    private Text       sceneFallbackMark;
    private GameObject defeatCaption;
    private Text defeatSourceText;
    private Text defeatDiscoveryText;
    private string preloadedDefeatPath;
    private ResourceRequest preloadedDefeatArt;

    // 패배 원화 16종의 평균 밝기(sRGB 휘도)를 이 값 근처로 맞춘다. 2026-10 측정 기준
    // Stage 1 숲 장면 0.17~0.19, Stage 2·3 야간 장면 0.11~0.18.
    private const float DefeatTargetLuminance = 0.155f;
    private const float DefeatMinExposure     = 0.84f;   // 원화 대비가 무너지지 않도록 최대 16%만 낮춘다
    private const float BottomShadeHeight     = 230f;
    private const float BottomShadeAlpha      = 0.72f;
    private readonly Dictionary<Texture, float> luminanceCache = new Dictionary<Texture, float>();

    private GameObject landscapeRoot; // 풍경 씬 루트
    private GameObject scenicIntroCaption;
    private Text scenicIntroName;
    private Text scenicIntroObjective;
    private Image      landscapeImg;
    private RectTransform landscapeRt;
    private Button skipLandscapeButton;
    private bool skipLandscape;

    // Landscape 원화가 없을 때 사용하는 마도서 장(章) 전환 연출
    private GameObject introFallbackRoot;
    private CanvasGroup introFallbackGroup;
    private Image introFallbackBackground;
    private Image introAccentWash;
    private Image introAccentLine;
    private Text introChapterText;
    private Text introStageNameText;
    private Text introDescriptionText;
    private Text introMarkText;
    private RectTransform introMarkRect;
    private RectTransform introDiamondOuter;
    private RectTransform introDiamondInner;

    // 클리어 연출 오버레이
    private GameObject clearEffectRoot;
    private Text       clearEffectText;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Update()
    {
        if (finaleLead != null && finaleLead.isActiveAndEnabled)
        {
            float t = (Time.unscaledTime - finaleStarted - 1.6f) / .85f;
            finaleLead.color = new Color(1, 1, 1, Mathf.SmoothStep(1, 0, t));
            if (t >= 1f) finaleLead.gameObject.SetActive(false);
        }
        if (!resultAcceptsInput) return;

        var current = MenuFocusOutline.Current;
        if (!MenuFocusOutline.IsWithin(current, sceneRoot) || !MenuFocusOutline.CanSelect(current))
            MenuFocusOutline.Select(btn1);
    }

    public void Build(Transform canvasRoot)
    {
        // ── ① 특별 씬 패널 ────────────────────────────────────────────────
        sceneRoot = MakeFullPanel(canvasRoot, "SpecialSceneRoot", Color.black);
        resultGroup = sceneRoot.AddComponent<CanvasGroup>();

        sceneImage = MakeImage(sceneRoot.transform, "SceneImage", Vector2.zero, Vector2.one);
        sceneImage.preserveAspect = true;
        sceneImage.raycastTarget = false;
        finaleLead = MakeImage(sceneRoot.transform, "AsterVictory", Vector2.zero, Vector2.one);
        finaleLead.preserveAspect = true;
        finaleLead.raycastTarget = false;
        finaleLead.gameObject.SetActive(false);
        victoryLights = StarParticles.BuildAmbient(sceneRoot.transform);

        sceneBottomShade = MakeImage(sceneRoot.transform, "SceneBottomShade", Vector2.zero, new Vector2(1f, 0f));
        var shadeRect = sceneBottomShade.rectTransform;
        shadeRect.pivot = new Vector2(0.5f, 0f);
        shadeRect.sizeDelta = new Vector2(0f, BottomShadeHeight);
        sceneBottomShade.sprite = UnitSpriteCache.BottomShadeSprite;
        sceneBottomShade.color = new Color(0f, 0f, 0f, BottomShadeAlpha);
        sceneBottomShade.raycastTarget = false;

        BuildSceneFallback(sceneRoot.transform);
        BuildDefeatCaption(sceneRoot.transform);

        // 하단 버튼 영역
        var btnRow = new GameObject("BtnRow");
        btnRow.transform.SetParent(sceneRoot.transform, false);
        var brrt = btnRow.AddComponent<RectTransform>();
        brrt.anchorMin = brrt.anchorMax = new Vector2(0.5f, 0f);
        brrt.anchoredPosition = new Vector2(0, 80);
        brrt.sizeDelta = new Vector2(860, 78);

        btn1 = MakeButton(btnRow.transform, "Btn1", new Vector2(-190, 0), new Vector2(340, 72));
        stageRestartButton = MakeButton(btnRow.transform, "StageRestart", Vector2.zero, new Vector2(264, 72));
        btn2 = MakeButton(btnRow.transform, "Btn2", new Vector2( 190, 0), new Vector2(340, 72));
        MenuFocusOutline.Connect(stageRestartButton, left: btn1, right: btn2, cancel: FocusTitleButton);
        stageRestartButton.gameObject.SetActive(false);

        sceneRoot.SetActive(false);

        // ── ② 풍경 씬 패널 ────────────────────────────────────────────────
        landscapeRoot = MakeFullPanel(canvasRoot, "LandscapeRoot", Color.black);

        var limgGo = new GameObject("LandscapeImage");
        limgGo.transform.SetParent(landscapeRoot.transform, false);
        landscapeRt = limgGo.AddComponent<RectTransform>();
        landscapeRt.anchorMin = new Vector2(0, 0.5f);
        landscapeRt.anchorMax = new Vector2(0, 0.5f);
        landscapeRt.pivot     = new Vector2(0, 0.5f);
        landscapeRt.anchoredPosition = Vector2.zero;
        landscapeRt.sizeDelta = new Vector2(3840, 1080);
        landscapeImg = limgGo.AddComponent<Image>();
        landscapeImg.raycastTarget = false;

        StarParticles.BuildAmbient(landscapeRoot.transform);
        BuildIntroFallback(landscapeRoot.transform);
        scenicIntroCaption = new GameObject("BattlefieldCaption", typeof(RectTransform), typeof(Image));
        scenicIntroCaption.transform.SetParent(landscapeRoot.transform, false);
        var captionRect = (RectTransform)scenicIntroCaption.transform;
        captionRect.anchorMin = captionRect.anchorMax = Vector2.zero;
        captionRect.pivot = Vector2.zero;
        captionRect.anchoredPosition = new Vector2(44f, 38f);
        captionRect.sizeDelta = new Vector2(700f, 164f);
        var captionPlate = scenicIntroCaption.GetComponent<Image>();
        captionPlate.raycastTarget = false;
        captionPlate.color = new Color(.035f, .08f, .16f, .975f);
        scenicIntroName = MakeIntroText(scenicIntroCaption.transform, "Name",
            Vector2.zero, new Vector2(28f, 109f), new Vector2(635f, 60f), "", 46, TextAnchor.MiddleLeft, false);
        scenicIntroObjective = MakeIntroText(scenicIntroCaption.transform, "Objective",
            Vector2.zero, new Vector2(29f, 48f), new Vector2(630f, 42f), "", 27, TextAnchor.MiddleLeft, false);
        scenicIntroName.color = StarLayout.Gold;
        scenicIntroObjective.color = BattlePixelStyle.Paper;
        scenicIntroCaption.SetActive(false);

        skipLandscapeButton = MakeButton(landscapeRoot.transform, "SkipLandscape", Vector2.zero, new Vector2(270f, 64f));
        var skipRect = (RectTransform)skipLandscapeButton.transform;
        skipRect.anchorMin = skipRect.anchorMax = new Vector2(1f, 0f);
        skipRect.anchoredPosition = new Vector2(-165f, 55f);
        AtlasUI.Surface(skipLandscapeButton.image, AtlasUI.Shape.Tab, BattlePixelStyle.Selected);
        skipLandscapeButton.GetComponentInChildren<Text>().text = "건너뛰기";
        skipLandscapeButton.onClick.AddListener(RequestLandscapeSkip);
        MenuFocusOutline.Connect(skipLandscapeButton, cancel: RequestLandscapeSkip);
        skipLandscapeButton.gameObject.SetActive(false);

        landscapeRoot.SetActive(false);

        // ── ③ 클리어 연출 오버레이 ───────────────────────────────────────
        clearEffectRoot = new GameObject("ClearEffect");
        clearEffectRoot.transform.SetParent(canvasRoot, false);
        var cert = clearEffectRoot.AddComponent<RectTransform>();
        cert.anchorMin = Vector2.zero; cert.anchorMax = Vector2.one; cert.sizeDelta = Vector2.zero;
        clearEffectRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);

        var ceTxtGo = new GameObject("ClearText");
        ceTxtGo.transform.SetParent(clearEffectRoot.transform, false);
        var cetrt = ceTxtGo.AddComponent<RectTransform>();
        cetrt.anchorMin = cetrt.anchorMax = new Vector2(0.5f, 0.5f);
        cetrt.anchoredPosition = Vector2.zero;
        cetrt.sizeDelta = new Vector2(900f, 160f);
        clearEffectText = ceTxtGo.AddComponent<Text>();
        clearEffectText.font      = UITheme.BodyFont;
        clearEffectText.fontSize  = 88;
        clearEffectText.fontStyle = FontStyle.Bold;
        clearEffectText.alignment = TextAnchor.MiddleCenter;
        clearEffectText.color     = new Color(1f, 0.92f, 0.2f);
        UITheme.StyleText(clearEffectText, true);
        clearEffectRoot.SetActive(false);

        // ── ④ 페이드 오버레이 (가장 마지막 = 최상단) ───────────────────────
        var fadGo = new GameObject("FadeOverlay");
        fadGo.transform.SetParent(canvasRoot, false);
        var frt = fadGo.AddComponent<RectTransform>();
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.sizeDelta = Vector2.zero;
        fadeOverlay = fadGo.AddComponent<Image>();
        fadeOverlay.color = new Color(0, 0, 0, 0);
        fadeOverlay.raycastTarget = false;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 공개 진입점
    // ═══════════════════════════════════════════════════════════════════════

    internal void PreloadDefeatArt(int stage, string killerKey)
    {
        string path = GetDefeatArtPath(stage, killerKey, preferred: true);
        if (string.IsNullOrEmpty(path) || path == preloadedDefeatPath) return;
        preloadedDefeatPath = path;
        preloadedDefeatArt = Resources.LoadAsync<Sprite>(path);
    }

    private static string GetDefeatArtPath(int stage, string killerKey, bool preferred)
    {
        if (stage < 1 || stage > 3 || string.IsNullOrEmpty(killerKey)) return null;
        string variation = preferred ? "A" : "";
        return $"Defeat/Stage{stage}/GameOver_Stage{stage}{variation}_{killerKey}";
    }

    public void ShowGameOver(int stage, string killerName = "")
    {
        killerName = Unit.NormalizePlayerKillerKey(killerName);
        PreloadDefeatArt(stage, killerName);
        AudioManager.Instance?.CrossfadeBGM("BGM_Result_Defeat", 0.65f);
        AudioManager.Instance?.PlaySFX("SFX_Result_Defeat");
        StartCoroutine(GameOverSeq(stage, killerName));
    }
    public void ShowStageClear(int stage, ProgressManager.MapClearRecord record = default)
    {
        AudioManager.Instance?.CrossfadeBGM("BGM_Result_Clear", 0.9f);
        AudioManager.Instance?.PlaySFX("SFX_Result_Clear");
        StartCoroutine(StageClearSeq(stage, record));
    }
    public void ShowAllClear(ProgressManager.MapClearRecord record = default)
    {
        AudioManager.Instance?.CrossfadeBGM("BGM_Result_AllClear", 1.2f);
        AudioManager.Instance?.PlaySFX("SFX_Result_AllClear");
        StartCoroutine(AllClearSeq(record));
    }
    /// <summary>스테이지 선택 후 인트로 연출 (풍경 패닝 → 게임 시작)</summary>
    public void ShowStageIntro(int stage)
    {
        StartCoroutine(StageIntroSeq(stage));
    }

    // ── 클리어 연출 (보스 클리어 시 보드 위에서 먼저 재생) ────────────────
    private IEnumerator PlayClearEffect(string text, ProgressManager.MapClearRecord record)
    {
        if (clearEffectText != null)
        {
            string summary = ResultScreen.DescribeMapRecord(record);
            clearEffectText.text = summary.Length > 0 ? $"{text}\n<size=30>{summary}</size>" : text;
        }
        if (clearEffectRoot != null) clearEffectRoot.SetActive(true);

        // 텍스트 페이드인
        var img  = clearEffectRoot?.GetComponent<Image>();
        var txtC = clearEffectText;
        float t  = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.3f;
            float a = Mathf.Clamp01(t);
            if (img  != null) img.color  = new Color(0f, 0f, 0f, 0.65f * a);
            if (txtC != null) txtC.color = new Color(1f, 0.92f, 0.2f, a);
            yield return null;
        }

        yield return new WaitForSeconds(1.5f);

        // 텍스트 페이드아웃
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.35f;
            float a = 1f - Mathf.Clamp01(t);
            if (img  != null) img.color  = new Color(0f, 0f, 0f, 0.65f * a);
            if (txtC != null) txtC.color = new Color(1f, 0.92f, 0.2f, a);
            yield return null;
        }

        if (clearEffectRoot != null) clearEffectRoot.SetActive(false);
    }

    // ── 게임오버 ──────────────────────────────────────────────────────────
    private IEnumerator GameOverSeq(int stage, string killerName)
    {
        BeginTransition();
        string preferredPath = GetDefeatArtPath(stage, killerName, preferred: true);
        Sprite defeatArt = null;
        if (preloadedDefeatArt != null && preloadedDefeatPath == preferredPath)
        {
            ResourceRequest request = preloadedDefeatArt;
            preloadedDefeatArt = null;
            preloadedDefeatPath = null;
            yield return request;
            defeatArt = request.asset as Sprite;
        }
        defeatArt ??= UnitSpriteCache.LoadSprite(preferredPath)
                   ?? UnitSpriteCache.LoadSprite(GetDefeatArtPath(stage, killerName, preferred: false));
        bool newDiscovery = defeatArt != null && !ProgressManager.IsDefeatUnlocked(stage, killerName);
        if (newDiscovery) ProgressManager.UnlockDefeat(stage, killerName);

        Sprite sp = defeatArt ?? LoadImage($"Defeat/Stage{stage}", $"GameOver_Stage{stage}")
                             ?? LoadImage("Defeat", "GameOver");

        ResolveDefeatCopy(stage, killerName, out string defeatTitle,
            out string defeatSubtitle, out string defeatMark);
        SetupScene(sp, new Color(0.12f, 0.02f, 0.02f),
            defeatTitle, defeatSubtitle, defeatMark, isDefeat: true);
        if (!string.IsNullOrEmpty(killerName))
        {
            SetResultCaption(CombatHitSource.GetDisplayName(killerName), newDiscovery ? "새 그림" : null);
            defeatSourceText.color = Color.Lerp(EffectManager.GetImpactColor(killerName), Color.white, 0.40f);
        }

        bool canRetryMap = StageManager.Instance?.CanRetryCurrentMap == true;
        SetBtn(btn1, "다시 시작", null,
               () => StartCoroutine(RetryBattleSeq(stage, canRetryMap)));
        if (canRetryMap)
            SetBtn(stageRestartButton, "스테이지 첫 맵부터", new Color(0.42f, 0.25f, 0.32f),
                   () => StartCoroutine(RetryBattleSeq(stage, retryCurrentMap: false)));
        SetBtn(btn2, "타이틀로", new Color(0.28f, 0.28f, 0.33f), GoTitle);
        yield return StartCoroutine(RevealResult(canRetryMap, newDiscovery ? 0.36f : 0.23f));
    }

    /// <summary>
    /// 원인별 패배 원화의 상황이 제목만 읽어도 구분되도록 적별 문구를 제공한다.
    /// 미등록 적은 기존 공통 문구를 유지한다.
    /// </summary>
    private static void ResolveDefeatCopy(int stage, string killerName,
        out string title, out string subtitle, out string mark)
    {
        title = "전투 패배";
        subtitle = "전열을 가다듬고 다시 도전하세요";
        mark = "DEFEAT";

        if (stage == 1 && killerName == "Goblin")
        {
            title = "고블린의 전리품";
            subtitle = "고블린 무리에게 둘러싸여 장비를 빼앗겼습니다";
            mark = "CAPTURED";
            return;
        }

        if (stage == 1 && killerName == "BriarHound")
        {
            title = "가시덤불의 포획";
            subtitle = "살아 있는 덩굴이 지팡이와 몸을 단단히 붙잡았습니다";
            mark = "ENTANGLED";
            return;
        }

        if (stage == 2 && killerName == "EclipseMarten")
        {
            title = "월식에 빼앗긴 불꽃";
            subtitle = "월식 담비가 두 속성 불꽃을 보석에 가두었습니다";
            mark = "DRAINED";
            return;
        }

        if (stage == 3 && killerName == "ChronoOwl")
        {
            title = "멈춰 버린 관측 시간";
            subtitle = "시계 부엉이가 주문과 움직임을 시간 고리에 봉인했습니다";
            mark = "TIME LOCKED";
            return;
        }

        if (stage != 3) return;

        switch (killerName)
        {
            case "StarMoth":
                title = "마력 고갈";
                subtitle = "별나방에게 마력을 모두 빼앗겼습니다";
                mark = "DRAINED";
                break;
            case "Doppelganger":
                title = "거울 속 패배";
                subtitle = "도플갱어의 그림자에 제압당했습니다";
                mark = "REPLACED";
                break;
            case "Archmage":
                title = "파동에 굴복";
                subtitle = "대마법사의 인형화 파동을 피하지 못했습니다";
                mark = "OVERWHELMED";
                break;
            case "Trap":
                title = "표본 포획";
                subtitle = "천문대의 포획 장치에 갇혔습니다";
                mark = "CAPTURED";
                break;
        }
    }

    // ── 스테이지 클리어 ───────────────────────────────────────────────────
    private IEnumerator StageClearSeq(int stage, ProgressManager.MapClearRecord record)
    {
        BeginTransition();
        // 보드 위에 클리어 텍스트 연출
        yield return StartCoroutine(PlayClearEffect("STAGE  CLEAR !", record));
        yield return StartCoroutine(FadeToBlack(0.55f));

        // 캐릭터 포함 클리어 이미지를 우선 사용하고, 없는 스테이지는 기존 이미지로 폴백한다.
        Sprite clearSp = StageArt.Victory(stage)
                      ?? (stage == 3
                         ? LoadImage("Stage/Stage3", "StageClear_Character_3A")
                         : null)
                      ?? LoadImage($"Stage/Stage{stage}", $"StageClear_Character_{stage}")
                      ?? LoadImage($"Stage/Stage{stage}", $"StageClear_{stage}");
        SetupScene(clearSp, new Color(0.08f, 0.06f, 0.01f),
            $"STAGE {stage:00} COMPLETE", "새로운 전장이 열렸습니다", $"{stage:00}");
        SetResultCaption($"{StageManager.GetBattlefieldName(stage)} 돌파",
            record.IsFirstClear ? "이 스테이지 그림 모두 해금" : null);

        SetBtn(btn1, $"스테이지 {stage + 1} 시작", null,
               () => StartCoroutine(LandscapeSeq(stage)));
        SetBtn(btn2, "타이틀로",   new Color(0.28f, 0.28f, 0.33f), GoTitle);
        yield return StartCoroutine(RevealResult());
    }

    // ── 올 클리어 ─────────────────────────────────────────────────────────
    private IEnumerator AllClearSeq(ProgressManager.MapClearRecord record)
    {
        BeginTransition();
        yield return StartCoroutine(PlayClearEffect("ALL  CLEAR !", record));
        yield return StartCoroutine(FadeToBlack(0.55f));

        Sprite finale = LoadImage("Stage/Shared", "Finale") ?? LoadImage("Stage/Shared", "AllClear");
        SetupScene(finale, new Color(0.05f, 0.02f, 0.12f),
            "모든 전장 정복", "세 명의 고양이 마법사가 모든 시련을 돌파했습니다", "ALL CLEAR");
        if (finale != null && CombatPresentationSettings.Density != 0)
        {
            finaleLead.sprite = StageArt.Victory(3);
            finaleLead.color = Color.white;
            finaleLead.gameObject.SetActive(finaleLead.sprite != null);
            finaleStarted = Time.unscaledTime;
        }
        SetResultCaption("전체 클리어", record.IsFirstClear ? "이 스테이지 그림 모두 해금" : null);

        SetBtn(btn1, "스테이지 1 다시", null,
            () => StartCoroutine(RetryBattleSeq(1, retryCurrentMap: false)));
        SetBtn(btn2, "타이틀로",  new Color(0.28f, 0.28f, 0.33f), GoTitle);
        yield return StartCoroutine(RevealResult());
    }

    // ── 스테이지 인트로 (스테이지 선택 → 게임 시작) ──────────────────────
    private IEnumerator StageIntroSeq(int stage)
    {
        BeginTransition();
        AudioManager.Instance?.CrossfadeBGM($"BGM_Stage{stage}", 0.9f);
        AudioManager.Instance?.PlaySFX($"SFX_StageIntro_{Mathf.Clamp(stage, 1, 3)}");
        // 보드가 보이지 않도록 즉시 검정 처리 (페이드 없이 바로)
        fadeOverlay.raycastTarget = true;
        fadeOverlay.color = new Color(0, 0, 0, 1f);
        yield return null; // 한 프레임 대기 (렌더링 반영)

        string objective = stage switch
        {
            1 => "적이 지날 길목에 원소를 설치하세요",
            2 => "흑마법과 백마법으로 길을 여세요",
            _ => "순간이동으로 적의 사각을 노리세요",
        };
        float maxPan = PrepareLandscape(stage, objective);
        yield return StartCoroutine(FadeIn(0.45f));
        yield return StartCoroutine(PanLandscape(maxPan, Mathf.Clamp(maxPan / 800f, 1.8f, 2.5f)));

        // 페이드 아웃 → 게임 초기화 → 페이드 인
        yield return StartCoroutine(FadeToBlack(0.45f));
        landscapeRoot.SetActive(false);

        GameManager.Instance?.StartGame(stage);

        yield return new WaitForSeconds(0.1f);
        yield return StartCoroutine(FadeIn(0.45f));
        IsTransitioning = false;
    }

    // ── 풍경 패닝 씬 (좌→우) ─────────────────────────────────────────────
    private IEnumerator LandscapeSeq(int stage)
    {
        BeginTransition();
        AudioManager.Instance?.PlaySFX("SFX_MapTransition");
        yield return StartCoroutine(FadeToBlack(0.4f));
        sceneRoot.SetActive(false);

        float maxPan = PrepareLandscape(Mathf.Min(stage + 1, 3), "");
        yield return StartCoroutine(FadeIn(0.4f));
        yield return StartCoroutine(PanLandscape(maxPan, 2.1f));

        // 페이드 아웃 → 다음 맵
        yield return StartCoroutine(FadeToBlack(0.5f));
        landscapeRoot.SetActive(false);

        // 다음 맵 전환 후 페이드 인
        StageManager.Instance.AdvanceMap();
        yield return new WaitForSeconds(0.1f);
        yield return StartCoroutine(FadeIn(0.4f));
        IsTransitioning = false;
    }

    private float PrepareLandscape(int stage, string objective)
    {
        Sprite art = StageArt.Entrance(stage);
        if (art == null && stage == 1) art = LoadImage("Stage/Stage1", "Landscape_1_Pixel");
        if (art == null && (CheatManager.Instance == null || CheatManager.Instance.ShowSensitiveImages))
        {
            art = (stage == 3 ? LoadImage("Stage/Stage3", "Landscape_Character_3A") : null)
                ?? LoadImage($"Stage/Stage{stage}", $"Landscape_Character_{stage}")
                ?? LoadImage($"Stage/Stage{stage}", $"Landscape_{stage}");
        }

        landscapeRoot.SetActive(true);
        landscapeImg.sprite = art;
        landscapeImg.color = art != null ? Color.white : Color.clear;
        landscapeRt.anchoredPosition = Vector2.zero;
        scenicIntroCaption.SetActive(art != null && !string.IsNullOrEmpty(objective));
        var viewport = ((RectTransform)landscapeRoot.transform).rect;
        if (art == null)
        {
            landscapeRt.sizeDelta = viewport.size;
            ConfigureIntroFallback(stage, string.IsNullOrEmpty(objective) ? "다음 전장이 열립니다" : objective);
            return 0;
        }

        introFallbackRoot.SetActive(false);
        scenicIntroName.text = StageManager.GetBattlefieldName(stage);
        scenicIntroObjective.text = objective;
        float ratio = art.rect.width / art.rect.height;
        bool animate = CombatPresentationSettings.Density != 0;
        float width = Mathf.Max(viewport.width * (animate ? 1.1f : 1f), viewport.height * ratio);
        landscapeRt.sizeDelta = new Vector2(width, width / ratio);
        return animate ? width - viewport.width : 0;
    }

    private IEnumerator PanLandscape(float distance, float duration)
    {
        skipLandscape = false;
        skipLandscapeButton.gameObject.SetActive(true);
        MenuFocusOutline.Select(skipLandscapeButton);

        float elapsed = 0f;
        while (elapsed < duration && !skipLandscape)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            landscapeRt.anchoredPosition = new Vector2(-distance * t, 0f);
            AnimateIntroFallback(t);
            yield return null;
        }

        MenuFocusOutline.ClearWithin(landscapeRoot);
        skipLandscapeButton.gameObject.SetActive(false);
    }

    private void RequestLandscapeSkip() => skipLandscape = true;

    // ═══════════════════════════════════════════════════════════════════════
    // 내부 헬퍼
    // ═══════════════════════════════════════════════════════════════════════

    private void BeginTransition()
    {
        IsTransitioning = true;
        resultAcceptsInput = false;
        MenuFocusOutline.ClearWithin(sceneRoot.transform.parent.gameObject);
    }

    private IEnumerator RevealResult(bool showStageRestart = false, float crossfade = 0f)
    {
        ConfigureResultLayout(showStageRestart);
        SetResultButtonsInteractable(false);
        btn2.gameObject.SetActive(true);
        resultGroup.alpha = crossfade > 0f ? 0f : 1f;
        sceneRoot.SetActive(true);
        if (crossfade > 0f)
        {
            float elapsed = 0f;
            while (elapsed < crossfade)
            {
                elapsed += Time.unscaledDeltaTime;
                resultGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / crossfade));
                yield return null;
            }
            resultGroup.alpha = 1f;
        }
        else
            yield return StartCoroutine(FadeIn(0.5f));

        SetResultButtonsInteractable(true);
        resultAcceptsInput = true;
        MenuFocusOutline.Select(btn1);
    }

    private void ConfigureResultLayout(bool showStageRestart)
    {
        stageRestartButton.gameObject.SetActive(showStageRestart);
        var primaryRect = (RectTransform)btn1.transform;
        var titleRect = (RectTransform)btn2.transform;
        float outerOffset = showStageRestart ? 286f : 190f;
        var size = new Vector2(showStageRestart ? 264f : 340f, 72f);
        primaryRect.anchoredPosition = new Vector2(-outerOffset, 0f);
        titleRect.anchoredPosition = new Vector2(outerOffset, 0f);
        primaryRect.sizeDelta = titleRect.sizeDelta = size;

        MenuFocusOutline.Connect(btn1, right: showStageRestart ? stageRestartButton : btn2, cancel: FocusTitleButton);
        MenuFocusOutline.Connect(btn2, left: showStageRestart ? stageRestartButton : btn1, cancel: FocusTitleButton);
    }

    private void SetResultButtonsInteractable(bool interactable)
    {
        btn1.interactable = interactable;
        stageRestartButton.interactable = interactable;
        btn2.interactable = interactable;
    }

    private void FocusTitleButton()
    {
        if (resultAcceptsInput) MenuFocusOutline.Select(btn2);
    }

    private void SetupScene(Sprite sp, Color bgColor, string fallbackTitle,
        string fallbackSubtitle, string fallbackMark, bool isDefeat = false)
    {
        defeatCaption.SetActive(false);
        sceneRoot.GetComponent<Image>().color = bgColor;
        bool hasArt = sp != null;
        finaleLead.gameObject.SetActive(false);
        victoryLights.gameObject.SetActive(hasArt && !isDefeat);
        sceneBottomShade.gameObject.SetActive(hasArt);
        sceneBottomShade.color = new Color(0f, 0f, 0f, isDefeat ? BottomShadeAlpha : .52f);
        if (hasArt)
        {
            sceneImage.sprite = sp;
            sceneImage.color = isDefeat ? ResolveDefeatExposure(sp.texture) : Color.white;
        }
        else
        {
            sceneImage.sprite = null;
            sceneImage.color = Color.clear;
        }

        if (sceneFallbackRoot != null)
        {
            sceneFallbackRoot.SetActive(!hasArt);
            if (!hasArt)
            {
                sceneFallbackTitle.text = fallbackTitle;
                sceneFallbackSubtitle.text = fallbackSubtitle;
                sceneFallbackMark.text = fallbackMark;
            }
        }
    }

    private void BuildDefeatCaption(Transform parent)
    {
        var plate = new GameObject("DefeatCause");
        plate.transform.SetParent(parent, false);
        var rt = plate.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(38f, -34f);
        rt.sizeDelta = new Vector2(322f, 86f);
        var background = plate.AddComponent<Image>();
        background.color = new Color(0.065f, 0.048f, 0.084f, 0.94f);
        background.raycastTarget = false;

        defeatDiscoveryText = MakeCaptionLabel(plate.transform, "Discovery", 20, false);
        defeatDiscoveryText.color = new Color(0.99f, 0.81f, 0.46f);
        defeatSourceText = MakeCaptionLabel(plate.transform, "Source", 30, true);
        defeatCaption = plate;
        defeatCaption.SetActive(false);
    }

    private Text MakeCaptionLabel(Transform parent, string name, int size, bool strong)
    {
        var label = MakeIntroText(parent, name, new Vector2(0f, 1f), Vector2.zero, Vector2.zero,
            "", size, TextAnchor.MiddleLeft, strong);
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 16;
        label.resizeTextMaxSize = size;
        return label;
    }

    private static void PositionCaptionLabel(Text label, float lower, float upper)
    {
        var rt = label.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(18f, lower);
        rt.offsetMax = new Vector2(-18f, upper);
    }

    private void SetResultCaption(string title, string subtitle = null)
    {
        defeatCaption.SetActive(true);
        bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
        ((RectTransform)defeatCaption.transform).sizeDelta = new Vector2(322f, hasSubtitle ? 86f : 58f);
        defeatSourceText.text = title;
        defeatSourceText.color = UITheme.StarlightGold;
        PositionCaptionLabel(defeatSourceText, hasSubtitle ? -74f : -51f, hasSubtitle ? -32f : -7f);
        defeatDiscoveryText.enabled = hasSubtitle;
        defeatDiscoveryText.text = subtitle ?? "";
        PositionCaptionLabel(defeatDiscoveryText, -34f, -8f);
    }

    private void BuildSceneFallback(Transform parent)
    {
        sceneFallbackRoot = new GameObject("SceneFallback");
        sceneFallbackRoot.transform.SetParent(parent, false);
        var rootRt = sceneFallbackRoot.AddComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;

        var washGo = new GameObject("MysticWash");
        washGo.transform.SetParent(sceneFallbackRoot.transform, false);
        var washRt = washGo.AddComponent<RectTransform>();
        washRt.anchorMin = new Vector2(0.15f, 0.17f);
        washRt.anchorMax = new Vector2(0.85f, 0.83f);
        washRt.offsetMin = washRt.offsetMax = Vector2.zero;
        var wash = washGo.AddComponent<Image>();
        wash.color = new Color(0.29f, 0.11f, 0.48f, 0.16f);
        wash.raycastTarget = false;

        sceneFallbackMark = MakeIntroText(sceneFallbackRoot.transform, "ResultMark",
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 360f),
            "ALL CLEAR", 150, TextAnchor.MiddleCenter, true);
        sceneFallbackMark.color = new Color(0.65f, 0.38f, 0.92f, 0.14f);

        sceneFallbackTitle = MakeIntroText(sceneFallbackRoot.transform, "ResultTitle",
            new Vector2(0.5f, 0.5f), new Vector2(0f, 92f), new Vector2(1400f, 130f),
            "모든 전장 정복", 72, TextAnchor.MiddleCenter, true);
        sceneFallbackTitle.color = UITheme.FrostText;

        sceneFallbackSubtitle = MakeIntroText(sceneFallbackRoot.transform, "ResultSubtitle",
            new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(1300f, 70f),
            "세 명의 고양이 마법사가 모든 시련을 돌파했습니다", 28,
            TextAnchor.MiddleCenter, false);
        sceneFallbackSubtitle.color = UITheme.MutedText;

        var lineGo = new GameObject("ResultAccent");
        lineGo.transform.SetParent(sceneFallbackRoot.transform, false);
        var lineRt = lineGo.AddComponent<RectTransform>();
        lineRt.anchorMin = lineRt.anchorMax = new Vector2(0.5f, 0.5f);
        lineRt.anchoredPosition = new Vector2(0f, 45f);
        lineRt.sizeDelta = new Vector2(620f, 3f);
        var line = lineGo.AddComponent<Image>();
        line.color = new Color(0.65f, 0.38f, 0.92f, 0.72f);
        line.raycastTarget = false;

        sceneFallbackRoot.SetActive(false);
    }

    private void BuildIntroFallback(Transform parent)
    {
        introFallbackRoot = new GameObject("IntroFallback");
        introFallbackRoot.transform.SetParent(parent, false);
        var rootRt = introFallbackRoot.AddComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
        introFallbackBackground = introFallbackRoot.AddComponent<Image>();
        introFallbackBackground.raycastTarget = false;
        introFallbackGroup = introFallbackRoot.AddComponent<CanvasGroup>();
        introFallbackGroup.interactable = false;
        introFallbackGroup.blocksRaycasts = false;

        var wash = new GameObject("AccentWash");
        wash.transform.SetParent(introFallbackRoot.transform, false);
        var washRt = wash.AddComponent<RectTransform>();
        washRt.anchorMin = new Vector2(0.54f, 0f);
        washRt.anchorMax = Vector2.one;
        washRt.offsetMin = washRt.offsetMax = Vector2.zero;
        introAccentWash = wash.AddComponent<Image>();
        introAccentWash.raycastTarget = false;

        var line = new GameObject("RuneLine");
        line.transform.SetParent(introFallbackRoot.transform, false);
        var lineRt = line.AddComponent<RectTransform>();
        lineRt.anchorMin = lineRt.anchorMax = new Vector2(0f, 0.5f);
        lineRt.anchoredPosition = new Vector2(138f, 0f);
        lineRt.sizeDelta = new Vector2(4f, 560f);
        introAccentLine = line.AddComponent<Image>();
        introAccentLine.raycastTarget = false;

        introChapterText = MakeIntroText(introFallbackRoot.transform, "Chapter",
            new Vector2(0f, 0.5f), new Vector2(190f, 154f), new Vector2(760f, 52f),
            "CHAPTER 01", 28, TextAnchor.MiddleLeft, true);
        introStageNameText = MakeIntroText(introFallbackRoot.transform, "StageName",
            new Vector2(0f, 0.5f), new Vector2(190f, 58f), new Vector2(900f, 112f),
            StageManager.GetBattlefieldName(1), 72, TextAnchor.MiddleLeft, false);
        introDescriptionText = MakeIntroText(introFallbackRoot.transform, "Description",
            new Vector2(0f, 0.5f), new Vector2(190f, -45f), new Vector2(900f, 62f),
            "마법진이 열리고 전장이 모습을 드러냅니다", 27, TextAnchor.MiddleLeft, false);

        introDiamondOuter = MakeDiamond(introFallbackRoot.transform, "OuterSigil",
            new Vector2(0.76f, 0.5f), 360f, 4f);
        introDiamondInner = MakeDiamond(introFallbackRoot.transform, "InnerSigil",
            new Vector2(0.76f, 0.5f), 244f, 3f);

        introMarkText = MakeIntroText(introFallbackRoot.transform, "StageMark",
            new Vector2(0.76f, 0.5f), Vector2.zero, new Vector2(460f, 460f),
            "01", 190, TextAnchor.MiddleCenter, true);
        introMarkRect = introMarkText.rectTransform;

        introFallbackRoot.SetActive(false);
    }

    private void ConfigureIntroFallback(int stage, string description)
    {
        Color[] accents =
        {
            new Color(0.34f, 0.78f, 0.90f),
            new Color(0.67f, 0.42f, 0.94f),
            new Color(0.96f, 0.76f, 0.30f),
        };

        int index = Mathf.Clamp(stage - 1, 0, accents.Length - 1);
        Color accent = accents[index];
        introFallbackBackground.color = Color.Lerp(UITheme.Ink, new Color(accent.r, accent.g, accent.b, 1f), 0.075f);
        introAccentWash.color = new Color(accent.r, accent.g, accent.b, 0.075f);
        introAccentLine.color = new Color(accent.r, accent.g, accent.b, 0.82f);
        introChapterText.text = $"CHAPTER  0{stage}";
        introChapterText.color = accent;
        introStageNameText.text = StageManager.GetBattlefieldName(stage);
        introStageNameText.color = UITheme.FrostText;
        introDescriptionText.text = description;
        introDescriptionText.color = UITheme.MutedText;
        introMarkText.text = $"0{stage}";
        introMarkText.color = new Color(accent.r, accent.g, accent.b, 0.22f);

        SetDiamondColor(introDiamondOuter, new Color(accent.r, accent.g, accent.b, 0.58f));
        SetDiamondColor(introDiamondInner, new Color(accent.r, accent.g, accent.b, 0.34f));
        introDiamondOuter.localRotation = Quaternion.Euler(0f, 0f, 45f);
        introDiamondInner.localRotation = Quaternion.Euler(0f, 0f, 45f);
        introMarkRect.localScale = Vector3.one * 0.92f;
        introFallbackGroup.alpha = 1f;
        introFallbackRoot.SetActive(true);
    }

    private void AnimateIntroFallback(float progress)
    {
        if (introFallbackRoot == null || !introFallbackRoot.activeSelf) return;
        introDiamondOuter.localRotation = Quaternion.Euler(0f, 0f, 45f + progress * 18f);
        introDiamondInner.localRotation = Quaternion.Euler(0f, 0f, 45f - progress * 26f);
        float pulse = 0.96f + Mathf.Sin(progress * Mathf.PI) * 0.055f;
        introMarkRect.localScale = Vector3.one * pulse;
        introFallbackGroup.alpha = Mathf.Clamp01(Mathf.Sin(progress * Mathf.PI) * 1.8f + 0.18f);
    }

    private Text MakeIntroText(Transform parent, string name, Vector2 anchor,
        Vector2 position, Vector2 size, string content, int fontSize,
        TextAnchor alignment, bool display)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        if (alignment == TextAnchor.UpperLeft || alignment == TextAnchor.MiddleLeft ||
            alignment == TextAnchor.LowerLeft)
            rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        var text = go.AddComponent<Text>();
        text.text = content;
        text.font = display ? UITheme.DisplayFont : UITheme.BodyFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = UITheme.FrostText;
        text.raycastTarget = false;
        UITheme.StyleText(text, display || fontSize >= 60);
        return text;
    }

    private RectTransform MakeDiamond(Transform parent, string name,
        Vector2 anchor, float size, float thickness)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(size, size);
        rt.localRotation = Quaternion.Euler(0f, 0f, 45f);

        MakeDiamondEdge(rt, "Top", new Vector2(0.5f, 1f), new Vector2(size, thickness));
        MakeDiamondEdge(rt, "Bottom", new Vector2(0.5f, 0f), new Vector2(size, thickness));
        MakeDiamondEdge(rt, "Left", new Vector2(0f, 0.5f), new Vector2(thickness, size));
        MakeDiamondEdge(rt, "Right", new Vector2(1f, 0.5f), new Vector2(thickness, size));
        return rt;
    }

    private void MakeDiamondEdge(RectTransform parent, string name, Vector2 anchor, Vector2 size)
    {
        var edge = new GameObject(name);
        edge.transform.SetParent(parent, false);
        var rt = edge.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
        var image = edge.AddComponent<Image>();
        image.color = UITheme.RuneCyan;
        image.raycastTarget = false;
    }

    private void SetDiamondColor(RectTransform diamond, Color color)
    {
        foreach (var image in diamond.GetComponentsInChildren<Image>())
            image.color = color;
    }

    private void SetBtn(Button btn, string label, Color? accent, UnityEngine.Events.UnityAction action)
    {
        btn.onClick.RemoveAllListeners();
        if (accent.HasValue)
        {
            UITheme.SetButtonAccent(btn.image, accent.Value);
            AtlasUI.Surface(btn.image, AtlasUI.Shape.Tab, btn == btn2 ? BattlePixelStyle.Selected : accent.Value);
        }
        else UITheme.ApplyPrimaryAction(btn);
        btn.GetComponentInChildren<Text>().text = label;
        btn.onClick.AddListener(() => ConfirmResultAction(action));
    }

    private void ConfirmResultAction(UnityEngine.Events.UnityAction action)
    {
        if (!resultAcceptsInput || !sceneRoot.activeInHierarchy) return;
        resultAcceptsInput = false;
        MenuFocusOutline.ClearWithin(sceneRoot);
        SetResultButtonsInteractable(false);
        AudioManager.Instance?.PlaySFX("SFX_UI_Click");
        action();
    }

    private void GoTitle() => StartCoroutine(ReturnToTitleSeq());

    private IEnumerator ReturnToTitleSeq()
    {
        yield return StartCoroutine(FadeToBlack(0.4f));
        sceneRoot.SetActive(false);
        landscapeRoot.SetActive(false);
        GameManager.Instance?.ReturnToIdle();

        var events = EventSystem.current;
        bool previousNavigation = events != null && events.sendNavigationEvents;
        if (events != null) events.sendNavigationEvents = false;
        try
        {
            TitleScreen.Instance?.Show();
            yield return StartCoroutine(FadeIn(0.35f));
        }
        finally
        {
            if (events != null) events.sendNavigationEvents = previousNavigation;
        }

        IsTransitioning = false;
    }

    private IEnumerator RetryBattleSeq(int stage, bool retryCurrentMap)
    {
        yield return StartCoroutine(FadeToBlack(0.35f));
        sceneRoot.SetActive(false);
        landscapeRoot.SetActive(false);

        if (!retryCurrentMap || GameManager.Instance?.TryRetryCurrentMap() != true)
        {
            yield return StartCoroutine(StageIntroSeq(stage));
            yield break;
        }

        yield return new WaitForSeconds(0.1f);
        yield return StartCoroutine(FadeIn(0.45f));
        IsTransitioning = false;
    }

    // ── 패배 원화 노출 보정 ───────────────────────────────────────────────
    /// <summary>
    /// 원화의 평균 밝기를 측정해 기준보다 밝은 패배 원화만 살짝 어둡게 맞춘다.
    /// 어두운 원화는 그대로 둔다 (곱셈 틴트로는 밝힐 수 없고, 밝히면 노이즈가 드러난다).
    /// </summary>
    private Color ResolveDefeatExposure(Texture tex)
    {
        float lum = MeasureLuminance(tex);
        if (lum <= 0f) return Color.white;
        float k = Mathf.Clamp(DefeatTargetLuminance / lum, DefeatMinExposure, 1f);
        return new Color(k, k, k, 1f);
    }

    /// <summary>
    /// 텍스처를 sRGB RenderTexture로 축소해 평균 휘도를 구한다. 밉맵이 없는 원화도
    /// 256×144 표본이면 평균 오차가 1~2% 안쪽이다. 결과는 텍스처별로 캐시한다.
    /// </summary>
    private float MeasureLuminance(Texture tex)
    {
        if (tex == null) return 0f;
        if (luminanceCache.TryGetValue(tex, out float cached)) return cached;

        const int w = 256, h = 144;
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture prev = RenderTexture.active;
        var probe = new Texture2D(w, h, TextureFormat.RGBA32, false);
        float lum = 0f;
        try
        {
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            probe.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            probe.Apply(false);
            Color32[] px = probe.GetPixels32();
            double sum = 0;
            foreach (Color32 c in px)
                sum += 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
            lum = (float)(sum / (px.Length * 255.0));
        }
        finally
        {
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(probe);
        }
        luminanceCache[tex] = lum;
        return lum;
    }

    // ── Resources 로드 (Sprite → Texture2D 폴백) ──────────────────────────
    /// <param name="folder">예: "Defeat", "Stage", "Scenes"</param>
    private Sprite LoadImage(string folder, string name)
    {
        return UnitSpriteCache.LoadSprite($"{folder}/{name}");
    }

    // ── 페이드 코루틴 ─────────────────────────────────────────────────────
    private IEnumerator FadeToBlack(float dur)
    {
        fadeOverlay.raycastTarget = true;
        yield return StartCoroutine(LerpAlpha(fadeOverlay, 0f, 1f, dur));
    }

    private IEnumerator FadeIn(float dur)
    {
        yield return StartCoroutine(LerpAlpha(fadeOverlay, 1f, 0f, dur));
        fadeOverlay.raycastTarget = false;
    }

    private IEnumerator LerpAlpha(Image img, float from, float to, float dur)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / dur;
            img.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t));
            yield return null;
        }
        img.color = new Color(0, 0, 0, to);
    }

    // ── UI 빌더 헬퍼 ──────────────────────────────────────────────────────
    private GameObject MakeFullPanel(Transform parent, string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        go.AddComponent<Image>().color = color;
        return go;
    }

    private Image MakeImage(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.sizeDelta = Vector2.zero;
        return go.AddComponent<Image>();
    }

    private Button MakeButton(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        UITheme.PrepareButton(btn, UITheme.CardSoft);

        var lgo = new GameObject("Label");
        lgo.transform.SetParent(go.transform, false);
        var lrt = lgo.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.sizeDelta = Vector2.zero;
        var txt = lgo.AddComponent<Text>();
        txt.fontSize  = 30; txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.font      = UITheme.BodyFont;
        UITheme.StyleText(txt, true);
        UITheme.FitButtonLabel(txt, 17, 30, 28f, 10f);
        return btn;
    }
}
