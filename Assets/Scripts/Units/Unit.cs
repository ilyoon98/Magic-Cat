using UnityEngine;
using UnityEngine.Serialization;
using System.Collections;
using System.Collections.Generic;

public abstract class Unit : MonoBehaviour
{
    public enum PlayerDefeatPresentation
    {
        Collapse,
        LightImpact,
        LightCapture,
        LightHypnosis,
        LightBinding,
        GoblinCarry,
        CentaurOverrun,
        GolemCrush,
        ArchmageDoll,
        TrapBinding,
        StarMothHypnosis,
        DoppelgangerReplacement
    }

    [Header("Stats")]
    [SerializeField, FormerlySerializedAs("maxHp")] private int maximumHealth = 3;
    [SerializeField, FormerlySerializedAs("currentHp")] private int health;
    [SerializeField, FormerlySerializedAs("attackDamage")] private int basicDamage = 1;
    [SerializeField, FormerlySerializedAs("attackRange")] private int basicRange = 1;

    public int maxHp { get => maximumHealth; protected set => maximumHealth = value; }
    public int currentHp { get => health; protected set => health = value; }
    public int attackDamage { get => basicDamage; protected set => basicDamage = value; }
    public int attackRange { get => basicRange; protected set => basicRange = value; }

    public Vector2Int GridPos { get; protected set; }
    public bool IsAlive => currentHp > 0;
    public bool IsBoss { get; private set; }
    public void SetAsBoss() { IsBoss = true; }

    private bool placed = false;
    private bool deathStarted = false;
    private bool defeatPresentationFinished;
    private Coroutine attackPoseRoutine;
    private Vector3 attackRestScale;
    private Quaternion attackRestRotation;
    private SpriteRenderer attackSpriteRenderer;
    private Sprite attackRestSprite;
    private bool attackRestFlipX;
    private Sprite attackImpactSprite;
    private float attackImpactAt;
    private int boardMotionVersion;
    private bool boardMotionActive;
    private System.Action restoreBoardMotionPose;
    private static readonly int SpriteTintId = Shader.PropertyToID("_Color");
    private SpriteRenderer hitFlashRenderer;
    private MaterialPropertyBlock originalSpriteProperties;
    private MaterialPropertyBlock hitFlashProperties;
    private Color originalSpriteTint;
    private Color hitFlashTint;
    private double hitFlashStartedAt;
    private float hitFlashDuration;
    internal bool IsInBoardMotion => boardMotionActive;
    internal bool IsPlayingDefeatPresentation =>
        deathStarted && !defeatPresentationFinished && gameObject.activeInHierarchy;

    private protected virtual UnitMotionProfile MotionProfile => UnitMotionProfile.Default;

    /// <summary>
    /// 패배 원인별 인게임 연출 선택 지점. 이후 보스 전용 연출은 이 매핑만 확장한다.
    /// </summary>
    public static string NormalizePlayerKillerKey(string killerName)
    {
        string key = string.IsNullOrWhiteSpace(killerName)
            ? string.Empty
            : killerName.Replace(" ", string.Empty);
        if (string.Equals(key, "SmallSlime", System.StringComparison.OrdinalIgnoreCase))
            return "Slime";
        if (string.Equals(key, "Centaurus", System.StringComparison.OrdinalIgnoreCase))
            return "Centaur";
        return key;
    }

    public static PlayerDefeatPresentation ResolvePlayerDefeatPresentation(int stage, string killerName)
    {
        string normalizedKiller = NormalizePlayerKillerKey(killerName);
        if (stage == 1
            && string.Equals(normalizedKiller, "Orc", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightImpact;
        if (stage == 1
            && string.Equals(normalizedKiller, "Goblin", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.GoblinCarry;
        if (stage == 1
            && string.Equals(normalizedKiller, "Centaur", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.CentaurOverrun;
        if (stage == 1
            && string.Equals(normalizedKiller, "Trap", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightBinding;
        if (stage == 1
            && string.Equals(normalizedKiller, "BriarHound", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightBinding;
        if (stage == 2
            && string.Equals(normalizedKiller, "Slime", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightCapture;
        if (stage == 2
            && string.Equals(normalizedKiller, "Eyeball", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightHypnosis;
        if (stage == 2
            && string.Equals(normalizedKiller, "ShadowHand", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightBinding;
        if (stage == 2
            && string.Equals(normalizedKiller, "Golem", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.GolemCrush;
        if (stage == 2
            && string.Equals(normalizedKiller, "EclipseMarten", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightCapture;
        if (stage == 2
            && string.Equals(normalizedKiller, "Trap", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightBinding;
        if (stage != 3) return PlayerDefeatPresentation.Collapse;

        if (string.Equals(normalizedKiller, "Archmage", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.ArchmageDoll;
        if (string.Equals(normalizedKiller, "Trap", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.TrapBinding;
        if (string.Equals(normalizedKiller, "StarMoth", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.StarMothHypnosis;
        if (string.Equals(normalizedKiller, "Doppelganger", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.DoppelgangerReplacement;
        if (string.Equals(normalizedKiller, "ChronoOwl", System.StringComparison.OrdinalIgnoreCase))
            return PlayerDefeatPresentation.LightHypnosis;
        return PlayerDefeatPresentation.Collapse;
    }

    public static float GetPlayerDefeatPresentationDuration(int stage, string killerName)
    {
        return ResolvePlayerDefeatPresentation(stage, killerName) switch
        {
            PlayerDefeatPresentation.GoblinCarry => 1.30f,
            PlayerDefeatPresentation.CentaurOverrun => 1.18f,
            PlayerDefeatPresentation.GolemCrush => 1.20f,
            PlayerDefeatPresentation.ArchmageDoll => 1.35f,
            PlayerDefeatPresentation.TrapBinding => 1.25f,
            PlayerDefeatPresentation.StarMothHypnosis => 1.30f,
            PlayerDefeatPresentation.DoppelgangerReplacement => 1.35f,
            PlayerDefeatPresentation.LightImpact => 0.92f,
            PlayerDefeatPresentation.LightCapture => 0.92f,
            PlayerDefeatPresentation.LightHypnosis => 0.92f,
            PlayerDefeatPresentation.LightBinding => 0.92f,
            _ => 1.00f
        };
    }

    protected virtual void Awake()
    {
        currentHp = maxHp;
    }

    protected virtual void LateUpdate()
    {
        if (hitFlashRenderer == null) return;

        float progress = (float)(Time.unscaledTimeAsDouble - hitFlashStartedAt) / hitFlashDuration;
        if (progress >= 1f)
        {
            StopHitFlash();
            return;
        }

        float strength = 1f - Mathf.Clamp01(progress);
        SetHitFlashTint(Color.Lerp(originalSpriteTint, hitFlashTint, strength * strength));
    }

    protected virtual void OnDisable()
    {
        StopAttackPose();
        CancelBoardMotion();
        StopHitFlash();
    }

    /// <summary>앞선 이동과 착지 콜백을 무효화하고, 마지막으로 선점한 칸에 표시말을 맞춘다.</summary>
    internal void CancelBoardMotion()
    {
        if (!boardMotionActive) return;
        boardMotionActive = false;
        restoreBoardMotionPose?.Invoke();
        restoreBoardMotionPose = null;

        if (placed && BoardManager.Instance != null)
            transform.position = BoardManager.Instance.GridToWorld(GridPos);
    }

    protected int BeginBoardMotion()
    {
        StopAttackPose();
        CancelBoardMotion();
        boardMotionActive = true;
        return ++boardMotionVersion;
    }

    protected bool OwnsBoardMotion(int motion) =>
        boardMotionActive && motion == boardMotionVersion && !deathStarted && isActiveAndEnabled;

    protected void SetBoardMotionSprite(int motion, SpriteRenderer renderer, Sprite sprite)
    {
        if (!OwnsBoardMotion(motion) || renderer == null || sprite == null) return;
        if (restoreBoardMotionPose == null)
        {
            Sprite rest = renderer.sprite;
            restoreBoardMotionPose = () => { if (renderer != null) renderer.sprite = rest; };
        }
        renderer.sprite = sprite;
    }

    protected bool CompleteBoardMotion(int motion)
    {
        if (!OwnsBoardMotion(motion)) return false;
        CancelBoardMotion();
        return true;
    }

    protected void SetBoardPosition(Vector2Int pos)
    {
        Tile oldTile = BoardManager.Instance.GetTile(GridPos);
        if (oldTile != null && oldTile.OccupiedUnit == this && GridPos != pos) oldTile.ClearUnit();

        GridPos = pos;
        BoardManager.Instance.GetTile(pos)?.SetUnit(this);
        if (this is EnemyUnit) GetComponent<EnemyHPDisplay>()?.UpdateAnchor(pos);
    }

    protected void ActivateLandingTile(Vector2Int pos)
    {
        if (!IsAlive || !isActiveAndEnabled || GridPos != pos) return;
        if (BoardManager.Instance?.GetTile(pos)?.OccupiedUnit == this)
            FloorObjectManager.Instance?.OnUnitEnterTile(this, pos);
    }

    public virtual void PlaceOnBoard(Vector2Int pos) => PlaceOnBoard(pos, null);

    protected void PlaceOnBoard(Vector2Int pos, Vector3? spawnOrigin)
    {
        if (deathStarted || !isActiveAndEnabled) return;
        int motion = BeginBoardMotion();
        SetBoardPosition(pos);
        Vector3 targetPos = BoardManager.Instance.GridToWorld(pos);

        if (!placed)
        {
            transform.position = targetPos;
            placed = true;
            if (this is EnemyUnit)
                StartCoroutine(SpawnAnimation(motion, spawnOrigin));
            else
                CompleteBoardMotion(motion);
            // 초기 배치 시에도 바닥 오브젝트 체크
            ActivateLandingTile(pos);
        }
        else
        {
            StartCoroutine(SmoothMoveAndCheck(motion, targetPos, pos));
        }
    }

    private IEnumerator SmoothMoveAndCheck(int motion, Vector3 target, Vector2Int gridPos)
    {
        Vector3 start = transform.position;
        var (duration, arcHeight, effectOnLanding) = MotionProfile.Move;
        var sparks = this is PlayerUnit ? GameUI.Instance?.particles : null;
        if (sparks != null)
        {
            sparks.World(start + Vector3.down * .33f, StarLayout.Gold, 12);
            if (CombatPresentationSettings.Density > 0) arcHeight = Mathf.Max(.16f, arcHeight);
        }
        if (!effectOnLanding) OnMovePresented(start, target);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!OwnsBoardMotion(motion)) yield break;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            Vector3 arc = Vector3.up * (Mathf.Sin(t * Mathf.PI) * arcHeight);
            transform.position = Vector3.Lerp(start, target, eased) + arc;
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (!CompleteBoardMotion(motion)) yield break;
        if (sparks != null) sparks.World(target + Vector3.down * .33f, StarLayout.Mint,18,true);
        if (effectOnLanding) OnMovePresented(start, target);
        // 이동 완료 후 바닥 오브젝트 발동
        ActivateLandingTile(gridPos);
    }

    private IEnumerator SpawnAnimation(int motion, Vector3? spawnOrigin)
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr == null)
        {
            CompleteBoardMotion(motion);
            yield break;
        }

        Vector3 finalScale = transform.localScale;
        Color finalColor = sr.color;
        Vector3 finalPosition = transform.position;
        Quaternion finalRotation = transform.rotation;
        restoreBoardMotionPose = () =>
        {
            transform.localScale = finalScale;
            transform.rotation = finalRotation;
            if (sr != null) sr.color = finalColor;
        };
        var (startScale, duration, verticalOffset, startTilt, wobble) = MotionProfile.Spawn;
        bool jumpingFromOrigin = spawnOrigin.HasValue;
        Vector3 startPosition = spawnOrigin ?? (finalPosition + Vector3.up * verticalOffset);
        if (!jumpingFromOrigin) OnSpawnPresented(finalPosition);

        transform.localScale = finalScale * startScale;
        transform.position = startPosition;
        transform.rotation = finalRotation * Quaternion.Euler(0f, 0f, startTilt);
        sr.color = new Color(finalColor.r, finalColor.g, finalColor.b, 0f);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!OwnsBoardMotion(motion)) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float p = t - 1f;
            float back = 1f + 2.70158f * p * p * p + 1.70158f * p * p;
            float settle = Mathf.LerpUnclamped(startScale, 1f, back);
            float squash = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * wobble;
            transform.localScale = new Vector3(finalScale.x * (settle + squash),
                finalScale.y * (settle - squash * 0.65f), finalScale.z * (wobble > 0f ? 1f : settle));
            float travel = jumpingFromOrigin ? t : back;
            float arc = jumpingFromOrigin ? Mathf.Sin(Mathf.PI * t) * verticalOffset : 0f;
            transform.position = Vector3.Lerp(startPosition, finalPosition, travel) + Vector3.up * arc;
            transform.rotation = Quaternion.Lerp(
                finalRotation * Quaternion.Euler(0f, 0f, startTilt), finalRotation, t);
            sr.color = new Color(finalColor.r, finalColor.g, finalColor.b, Mathf.Clamp01(t * 1.8f));
            yield return null;
        }

        if (CompleteBoardMotion(motion) && jumpingFromOrigin) OnSpawnPresented(finalPosition);
    }

    public virtual void TakeDamage(int amount, bool isCritical = false,
        ElementalPlayerUnit.Element? element = null, bool fromFloor = false) =>
        ApplyDamage(amount, isCritical, default, instantDefeat: false, element: element, fromFloor: fromFloor);

    internal void TakeImpact(int amount, CombatHitSource source, bool instantDefeat = false) =>
        ApplyDamage(amount, false, source, instantDefeat);

    private void ApplyDamage(int amount, bool isCritical, CombatHitSource source, bool instantDefeat,
        ElementalPlayerUnit.Element? element = null, bool fromFloor = false)
    {
        if (deathStarted || amount <= 0 || !IsAlive) return;

        // 치트: 무적 (플레이어만)
        bool playerHit = this is PlayerUnit;
        if (playerHit && !instantDefeat &&
            CheatManager.Instance != null && CheatManager.Instance.Invincible)
        {
            DamagePopup.Create(transform.position, 0, isHeal: false);
            return;
        }

        int previousHp = currentHp;
        currentHp = instantDefeat ? 0 : Mathf.Max(0, currentHp - amount);

        if (playerHit)
        {
            if (!IsAlive)
            {
                GameManager.LastKillerName = source.Key ?? "";
                GameManager.LastKillerUnit = source.Attacker;
            }
            EffectManager.Instance?.PlayPlayerImpact(source, transform.position, previousHp - currentHp, !IsAlive);
            DamagePopup.Create(transform.position, previousHp - currentHp, isPlayerDamage: true, instant: instantDefeat);
            PortraitPanel.Instance?.PlayHealthLoss(previousHp, currentHp);
            if (!string.IsNullOrEmpty(source.Key))
            {
                string cause = source.Attacker != null ? $"{source.Label}의 공격" : source.Label;
                GameUI.Instance?.ShowNotify(instantDefeat ? $"{cause} · 즉사"
                    : cause, 0.8f);
            }
        }
        else
        {
            var impact = new EnemyImpact(transform.position, isCritical || amount > 1, !IsAlive, element);
            EffectManager.Instance?.PlayEnemyHit(transform.position, impact, fromFloor ? element : null);
            DamagePopup.Create(transform.position, previousHp - currentHp, isCritical: impact.Heavy,
                impactTint: impact.Tint);
            OnDamagePresented(impact);
            if (IsAlive && CombatPresentationSettings.FlashEnabled)
                StartHitFlash(impact.Heavy, impact.Tint);
        }

        OnHpChanged();
        if (playerHit) GameManager.Instance?.RefreshCombatPressure();

        if (playerHit && IsAlive) StartHitFlash(isCritical, Color.white);
        if (!IsAlive)
        {
            OnDeath();
            if (playerHit) GameManager.Instance?.OnPlayerDead();
        }
    }

    /// <summary>
    /// 체력이나 무적 상태와 무관한 기믹 패배용 처리.
    /// 즉사 기믹도 일반 사망과 같은 HP/UI/보드 정리 경로를 거치게 한다.
    /// </summary>
    public void DefeatInstantly()
    {
        if (deathStarted) return;
        bool lostHp = currentHp > 0;
        currentHp = 0;
        OnHpChanged();
        if (this is PlayerUnit && lostHp)
            GameManager.Instance?.RefreshCombatPressure();
        if (this is EnemyUnit && lostHp)
            EffectManager.Instance?.PlayEnemyHit(transform.position, new EnemyImpact(transform.position, true, true, null));
        OnDeath();
    }

    /// <summary>
    /// 체력을 회복하고 실제 회복량을 반환한다.
    /// 최대 체력에서는 불필요한 +0 팝업과 UI 갱신을 만들지 않는다.
    /// </summary>
    public virtual int Heal(int amount)
    {
        int before = currentHp;
        currentHp += amount;
        currentHp = Mathf.Min(maxHp, currentHp);
        int healed = currentHp - before;

        if (healed <= 0) return 0;

        EffectManager.Instance?.PlayHeal(transform.position);
        AudioManager.Instance?.PlaySFX("SFX_Heal");
        DamagePopup.Create(transform.position, healed, isHeal: true);
        OnHpChanged();
        if (this is PlayerUnit)
            GameManager.Instance?.RefreshCombatPressure();
        return healed;
    }

    private void StartHitFlash(bool critical, Color tint)
    {
        if (!isActiveAndEnabled) return;
        var renderer = GetComponent<SpriteRenderer>();
        Material material = renderer != null ? renderer.sharedMaterial : null;
        if (material == null || !material.HasProperty(SpriteTintId)) return;

        // 재피격은 진행 중인 색만 갱신한다. 원본 속성은 첫 피격 때의 값을 유지한다.
        if (hitFlashRenderer != renderer)
        {
            StopHitFlash();
            originalSpriteProperties ??= new MaterialPropertyBlock();
            hitFlashProperties ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(originalSpriteProperties);
            renderer.GetPropertyBlock(hitFlashProperties);
            originalSpriteTint = originalSpriteProperties.HasColor(SpriteTintId)
                ? originalSpriteProperties.GetColor(SpriteTintId)
                : material.GetColor(SpriteTintId);
            hitFlashRenderer = renderer;
        }

        Color impact = this is PlayerUnit
            ? new Color(1.15f, 0.35f, 0.38f)
            : Color.Lerp(tint, Color.white, critical ? .42f : .58f) * (critical ? 1.4f : 1.2f);
        impact.a = 1f;
        hitFlashTint = originalSpriteTint * impact;
        hitFlashStartedAt = Time.unscaledTimeAsDouble;
        hitFlashDuration = critical ? 0.22f : 0.15f;
        SetHitFlashTint(hitFlashTint);
    }

    private void SetHitFlashTint(Color tint)
    {
        // 이동·출현·순간이동 애니메이션의 위치, 크기, SpriteRenderer.color와 독립적인 셰이더 틴트다.
        hitFlashProperties.SetColor(SpriteTintId, tint);
        hitFlashRenderer.SetPropertyBlock(hitFlashProperties);
    }

    private void StopHitFlash()
    {
        if (hitFlashRenderer != null)
            hitFlashRenderer.SetPropertyBlock(originalSpriteProperties.isEmpty ? null : originalSpriteProperties);
        hitFlashRenderer = null;
    }

    protected virtual void OnHpChanged() { }
    private protected virtual void OnDamagePresented(EnemyImpact impact) { }
    private protected virtual Sprite[] EnemyReactionFrames => null;
    private protected virtual Sprite[] EnemyDefeatFrames => null;
    internal float EnemyDefeatPresentationEndAt { get; private set; }

    protected virtual void OnDeath()
    {
        if (deathStarted) return;
        deathStarted = true;
        StopAttackPose();
        CancelBoardMotion();
        StopHitFlash();
        if (this is PlayerUnit)
            transform.Find("PlayerCellLabel")?.gameObject.SetActive(false);
        GetComponent<StatusEffectHandler>()?.ClearStatusVisuals();
        if (this is PlayerUnit) AudioManager.Instance?.PlaySFX("SFX_Death");
        Debug.Log($"[Unit] {name} 사망");
        Tile tile = BoardManager.Instance?.GetTile(GridPos);
        if (tile != null && tile.OccupiedUnit == this) tile.ClearUnit();

        // 적과 플레이어를 분리한다. 플레이어는 결과 원화로 넘어가기 전에 보드 위에서
        // 짧은 패배 동작을 보여 주어 마지막 공격과 패배 원인이 이어져 보이게 한다.
        if (this is EnemyUnit && gameObject.activeInHierarchy)
            StartCoroutine(DeathAnimation());
        else if (this is PlayerUnit && gameObject.activeInHierarchy)
            StartCoroutine(PlayDefeatPresentation());
        else
            gameObject.SetActive(false);
    }

    private IEnumerator PlayDefeatPresentation()
    {
        yield return PlayerDeathAnimation();
        defeatPresentationFinished = true;
    }

    private IEnumerator PlayerDeathAnimation()
    {
        var hp = transform.Find("HPDisplay");
        if (hp != null) hp.gameObject.SetActive(false);

        var sr = GetComponent<SpriteRenderer>();
        if (sr == null)
        {
            gameObject.SetActive(false);
            yield break;
        }

        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 1;
        PlayerDefeatPresentation presentation =
            ResolvePlayerDefeatPresentation(stage, GameManager.LastKillerName);

        // 순서는 항상 보드 표시말 동작 → 전용 HP0 초상화 → 패배 결과 화면이다.
        // 일반 몬스터는 아래 네 가지 경량 상태 연출을 재사용하고, 보스만 전용 연출을 쓴다.
        if (IsLightweightDefeatPresentation(presentation))
        {
            yield return PlayLightweightDefeat(
                sr, presentation, stage, GameManager.LastKillerName);
            yield break;
        }

        if (presentation == PlayerDefeatPresentation.GoblinCarry)
        {
            yield return PlayGoblinCarryDefeat(sr);
            yield break;
        }
        if (presentation == PlayerDefeatPresentation.CentaurOverrun)
        {
            yield return PlayCentaurOverrunDefeat(sr, stage);
            yield break;
        }
        if (presentation == PlayerDefeatPresentation.GolemCrush)
        {
            yield return PlayGolemCrushDefeat(sr, stage);
            yield break;
        }
        if (presentation == PlayerDefeatPresentation.ArchmageDoll)
        {
            Sprite dollSprite = UnitSpriteCache.LoadSprite("Units/Stage3/Player_Stage3_Doll")
                             ?? UnitSpriteCache.LoadCircularTokenSprite("Units/Stage3/Player_Stage3A_Doll");
            if (dollSprite != null)
            {
                yield return PlayArchmageDollTransformation(sr, dollSprite);
                yield break;
            }

            Debug.LogWarning("[Unit] 대마법사 인형화 스프라이트가 없어 일반 패배 연출로 대체합니다.");
        }
        else if (presentation == PlayerDefeatPresentation.TrapBinding)
        {
            yield return PlayTrapBindingDefeat(sr);
            yield break;
        }
        else if (presentation == PlayerDefeatPresentation.StarMothHypnosis)
        {
            yield return PlayStarMothHypnosisDefeat(sr);
            yield break;
        }
        else if (presentation == PlayerDefeatPresentation.DoppelgangerReplacement)
        {
            yield return PlayDoppelgangerReplacementDefeat(sr);
            yield break;
        }

        EffectManager.Instance?.PlayPlayerDefeat(transform.position);
        Color startColor = sr.color;
        Vector3 startScale = transform.localScale;
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        float tilt = sr.flipX ? 13f : -13f;
        const float recoilDuration = 0.18f;
        const float collapseDuration = 0.48f;

        float elapsed = 0f;
        while (elapsed < recoilDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / recoilDuration);
            float pulse = Mathf.Sin(t * Mathf.PI);
            transform.position = startPosition + Vector3.up * pulse * 0.09f
                + (Vector3)(Random.insideUnitCircle * (1f - t) * 0.025f);
            transform.localScale = new Vector3(
                startScale.x * (1f + pulse * 0.12f),
                startScale.y * (1f - pulse * 0.10f), startScale.z);
            sr.color = Color.Lerp(startColor, new Color(0.92f, 0.72f, 1f, startColor.a), pulse);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < collapseDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / collapseDuration);
            float eased = t * t * (3f - 2f * t);
            transform.position = Vector3.Lerp(startPosition, startPosition + Vector3.down * 0.16f, eased);
            transform.rotation = startRotation * Quaternion.Euler(0f, 0f, tilt * eased);
            transform.localScale = new Vector3(
                startScale.x * Mathf.Lerp(1f, 1.08f, eased),
                startScale.y * Mathf.Lerp(1f, 0.34f, eased), startScale.z);
            float gray = (startColor.r + startColor.g + startColor.b) / 3f;
            Color drained = Color.Lerp(startColor, new Color(gray * 0.48f, gray * 0.42f, gray * 0.55f), eased);
            sr.color = new Color(drained.r, drained.g, drained.b, Mathf.Lerp(1f, 0.18f, eased));
            yield return null;
        }

        PortraitPanel.Instance?.ShowKillerDefeatPortrait(
            stage, GameManager.LastKillerName, currentHp);
        yield return new WaitForSecondsRealtime(0.28f);
        gameObject.SetActive(false);
    }

    private static bool IsLightweightDefeatPresentation(PlayerDefeatPresentation presentation)
    {
        return presentation == PlayerDefeatPresentation.LightImpact
            || presentation == PlayerDefeatPresentation.LightCapture
            || presentation == PlayerDefeatPresentation.LightHypnosis
            || presentation == PlayerDefeatPresentation.LightBinding;
    }

    /// <summary>
    /// 일반 몬스터 패배는 작은 표시말에서도 읽히는 최소 동작만 사용한다.
    /// 적 원화나 별도 토큰을 만들지 않고 충격·포획·최면·구속 네 종류를 재사용한다.
    /// </summary>
    private IEnumerator PlayLightweightDefeat(
        SpriteRenderer sr,
        PlayerDefeatPresentation presentation,
        int stage,
        string killerName)
    {
        Vector3 startPosition = transform.position;
        Vector3 startScale = transform.localScale;
        Quaternion startRotation = transform.rotation;
        Color startColor = sr.color;

        LineRenderer[] bindings = null;
        LineRenderer captureRing = null;
        Transform hypnosisSpiral = null;
        Color bindStart = stage == 1
            ? new Color(0.62f, 0.90f, 0.34f, 1f)
            : new Color(0.82f, 0.48f, 1f, 1f);
        Color bindEnd = stage == 1
            ? new Color(0.20f, 0.52f, 0.16f, 1f)
            : new Color(0.35f, 0.12f, 0.68f, 1f);

        switch (presentation)
        {
            case PlayerDefeatPresentation.LightCapture:
                EffectManager.Instance?.PlayWaterHit(startPosition);
                captureRing = CreateDefeatRing(sr.sortingOrder + 2);
                break;
            case PlayerDefeatPresentation.LightHypnosis:
                EffectManager.Instance?.PlayDoppelgangerTransform(startPosition);
                hypnosisSpiral = CreateHypnosisSpiral(sr.sortingOrder + 2);
                break;
            case PlayerDefeatPresentation.LightBinding:
                EffectManager.Instance?.PlayTrap(startPosition);
                bindings = CreateMagicBindings(sr.sortingOrder + 2);
                SetLineAlpha(bindings, 0f, bindStart, bindEnd);
                break;
            default:
                EffectManager.Instance?.PlayPlayerDefeat(startPosition);
                break;
        }

        const float motionDuration = 0.48f;
        float elapsed = 0f;
        while (elapsed < motionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / motionDuration);
            float eased = t * t * (3f - 2f * t);
            float wave = Mathf.Sin(t * Mathf.PI * 5f) * (1f - t);

            switch (presentation)
            {
                case PlayerDefeatPresentation.LightCapture:
                    transform.position = startPosition + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.055f;
                    transform.rotation = startRotation * Quaternion.Euler(0f, 0f, wave * 4f);
                    transform.localScale = new Vector3(
                        startScale.x * Mathf.Lerp(1f, 0.88f, eased),
                        startScale.y * Mathf.Lerp(1f, 0.82f, eased),
                        startScale.z);
                    sr.color = Color.Lerp(startColor, new Color(0.66f, 0.54f, 0.94f, 1f), eased * 0.68f);
                    if (captureRing != null)
                    {
                        captureRing.transform.localScale = Vector3.one * Mathf.Lerp(1.36f, 0.86f, eased);
                        captureRing.startColor = new Color(0.72f, 0.58f, 1f, eased * 0.88f);
                        captureRing.endColor = new Color(0.34f, 0.18f, 0.80f, eased * 0.64f);
                    }
                    break;
                case PlayerDefeatPresentation.LightHypnosis:
                    transform.position = startPosition + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.035f;
                    transform.rotation = startRotation * Quaternion.Euler(0f, 0f, wave * 7f + eased * 4f);
                    transform.localScale = startScale * Mathf.Lerp(1f, 0.94f, eased);
                    sr.color = Color.Lerp(startColor, new Color(0.72f, 0.58f, 1f, 1f), eased * 0.72f);
                    if (hypnosisSpiral != null)
                        hypnosisSpiral.localRotation = Quaternion.Euler(0f, 0f, -t * 330f);
                    break;
                case PlayerDefeatPresentation.LightBinding:
                    transform.position = startPosition + Vector3.up * eased * 0.08f
                        + Vector3.right * wave * 0.018f;
                    transform.rotation = startRotation * Quaternion.Euler(0f, 0f, wave * 3f);
                    transform.localScale = startScale * Mathf.Lerp(1f, 0.94f, eased);
                    sr.color = Color.Lerp(startColor, bindStart, eased * 0.42f);
                    SetLineAlpha(bindings, eased * 0.90f, bindStart, bindEnd);
                    break;
                default:
                    transform.position = startPosition
                        + Vector3.right * wave * 0.055f
                        + Vector3.down * eased * 0.07f;
                    transform.rotation = startRotation * Quaternion.Euler(0f, 0f, -wave * 7f + eased * -9f);
                    transform.localScale = new Vector3(
                        startScale.x * Mathf.Lerp(1f, 1.08f, eased),
                        startScale.y * Mathf.Lerp(1f, 0.72f, eased),
                        startScale.z);
                    sr.color = Color.Lerp(startColor, new Color(0.74f, 0.52f, 0.42f, 1f), eased * 0.58f);
                    break;
            }
            yield return null;
        }

        // 보드 동작을 먼저 끝낸 뒤 우측 HP0 전용 초상화를 공개한다.
        PortraitPanel.Instance?.ShowKillerDefeatPortrait(stage, killerName, currentHp);
        yield return new WaitForSecondsRealtime(0.30f);
    }

    private IEnumerator PlayArchmageDollTransformation(SpriteRenderer sr, Sprite dollSprite)
    {
        Color startColor = sr.color;
        Vector3 startScale = transform.localScale;
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;

        EffectManager.Instance?.PlayPlayerTransformation(startPosition);
        AudioManager.Instance?.PlaySFX("SFX_Player_DollTransform");
        GameUI.Instance?.ShowNotify("인형화 파동에 휩쓸려 양 인형이 되었다…", 1.25f);

        const float concealDuration = 0.19f;
        float elapsed = 0f;
        while (elapsed < concealDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / concealDuration);
            float pulse = Mathf.Sin(t * Mathf.PI * 0.5f);
            transform.position = startPosition
                + Vector3.up * pulse * 0.06f
                + (Vector3)(Random.insideUnitCircle * pulse * 0.025f);
            transform.localScale = startScale * Mathf.Lerp(1f, 0.88f, pulse);
            sr.color = Color.Lerp(startColor, new Color(0.82f, 0.62f, 1f, startColor.a), pulse);
            yield return null;
        }

        // 마법실이 내려와 몸에 닿는 순간 표시말과 토큰 받침을 교체한다.
        SetPlayerTokenBackplatesActive(false);
        sr.sprite = dollSprite;
        sr.color = Color.white;
        transform.position = startPosition + Vector3.up * 0.025f;
        transform.rotation = startRotation;
        transform.localScale = startScale * 0.68f;

        const float revealDuration = 0.48f;
        elapsed = 0f;
        while (elapsed < revealDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / revealDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float bounce = Mathf.Sin(t * Mathf.PI) * (1f - t) * 0.12f;
            transform.localScale = startScale * (Mathf.Lerp(0.68f, 0.88f, eased) + bounce);
            transform.position = startPosition + Vector3.up * (0.025f + bounce * 0.18f);
            transform.rotation = startRotation * Quaternion.Euler(0f, 0f, Mathf.Lerp(-5f, 4f, eased));
            yield return null;
        }

        transform.localScale = startScale * 0.88f;
        transform.position = startPosition + Vector3.up * 0.025f;
        transform.rotation = startRotation * Quaternion.Euler(0f, 0f, 4f);
        sr.color = Color.white;

        PortraitPanel.Instance?.ShowDefeatPortrait(PlayerDefeatPresentation.ArchmageDoll, currentHp);
        // 초상화가 바뀐 뒤 결과 원화가 열리기 전까지 변신 결과를 보드에 남긴다.
        yield return new WaitForSecondsRealtime(0.45f);
    }

    private void SetPlayerTokenBackplatesActive(bool active)
    {
        Transform outline = transform.Find("PlayerTokenOutline");
        if (outline != null) outline.gameObject.SetActive(active);
        Transform accent = transform.Find("PlayerTokenAccent");
        if (accent != null) accent.gameObject.SetActive(active);
    }

    private IEnumerator PlayGoblinCarryDefeat(SpriteRenderer sr)
    {
        Vector3 startPosition = transform.position;
        Vector3 startScale = transform.localScale;
        Quaternion startRotation = transform.rotation;
        Color startColor = sr.color;
        SpriteRenderer[] goblins = CreateGoblinVictoryCrowd(sr.sortingOrder);
        Vector3[] targetOffsets =
        {
            new Vector3(-0.38f, -0.07f, 0f),
            new Vector3(0.38f, -0.07f, 0f),
            new Vector3(0f, -0.30f, 0f)
        };

        EffectManager.Instance?.PlayPlayerDefeat(startPosition);
        AudioManager.Instance?.PlaySFX("SFX_Player_GoblinCarry");
        GameUI.Instance?.ShowNotify("고블린 무리에게 둘러싸여 전리품 신세가 되었다…", 1.2f);

        const float surroundDuration = 0.72f;
        float elapsed = 0f;
        while (elapsed < surroundDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / surroundDuration);
            float eased = t * t * (3f - 2f * t);
            float wobble = Mathf.Sin(t * Mathf.PI * 5f) * (1f - t);

            transform.position = startPosition + Vector3.up * eased * 0.10f
                + Vector3.right * wobble * 0.018f;
            transform.rotation = startRotation * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -7f, eased));
            transform.localScale = startScale * Mathf.Lerp(1f, 0.94f, eased);
            sr.color = Color.Lerp(startColor, new Color(0.82f, 0.72f, 0.58f, 1f), eased * 0.45f);

            for (int i = 0; i < goblins.Length && i < targetOffsets.Length; i++)
            {
                SpriteRenderer goblin = goblins[i];
                if (goblin == null) continue;
                goblin.transform.localPosition = Vector3.Lerp(targetOffsets[i] * 1.75f, targetOffsets[i], eased);
                goblin.transform.localScale = Vector3.one * Mathf.Lerp(0.08f, 0.34f, eased);
                Color color = goblin.color;
                goblin.color = new Color(color.r, color.g, color.b, eased * 0.96f);
            }

            yield return null;
        }

        transform.position = startPosition + Vector3.up * 0.10f;
        transform.rotation = startRotation * Quaternion.Euler(0f, 0f, -7f);
        transform.localScale = startScale * 0.94f;
        SetPlayerTokenBackplatesActive(false);
        PortraitPanel.Instance?.ShowDefeatPortrait(PlayerDefeatPresentation.GoblinCarry, currentHp);
        yield return new WaitForSecondsRealtime(0.42f);
    }

    private SpriteRenderer[] CreateGoblinVictoryCrowd(int playerSortingOrder)
    {
        Sprite goblinSprite = UnitSpriteCache.LoadSprite("Units/Stage1/Goblin_Stage1")
            ?? UnitSpriteCache.LoadSprite("Units/Stage1/Goblin");
        if (goblinSprite == null) return new SpriteRenderer[0];

        var result = new SpriteRenderer[3];
        for (int i = 0; i < result.Length; i++)
        {
            var goblinObject = new GameObject($"DefeatGoblin{i + 1}");
            goblinObject.transform.SetParent(transform, false);
            goblinObject.transform.localScale = Vector3.one * 0.08f;
            var goblinRenderer = goblinObject.AddComponent<SpriteRenderer>();
            goblinRenderer.sprite = goblinSprite;
            goblinRenderer.sortingOrder = i == 2 ? playerSortingOrder - 1 : playerSortingOrder + 1;
            goblinRenderer.flipX = i == 0;
            goblinRenderer.color = new Color(1f, 1f, 1f, 0f);
            result[i] = goblinRenderer;
        }
        return result;
    }

    private IEnumerator PlayCentaurOverrunDefeat(SpriteRenderer sr, int stage)
    {
        Vector3 startPosition = transform.position;
        Vector3 startScale = transform.localScale;
        Quaternion startRotation = transform.rotation;
        Color startColor = sr.color;
        float direction = GameManager.LastKillerUnit != null
            ? Mathf.Sign(startPosition.x - GameManager.LastKillerUnit.transform.position.x)
            : (sr.flipX ? -1f : 1f);
        if (Mathf.Approximately(direction, 0f)) direction = 1f;

        EffectManager.Instance?.PlayExplosion(startPosition);
        AudioManager.Instance?.PlaySFX("SFX_HeavyAttack");
        GameUI.Instance?.ShowNotify("켄타우로스의 돌진에 밀려 전투 자세가 무너졌다…", 1.15f);

        const float overrunDuration = 0.68f;
        float elapsed = 0f;
        while (elapsed < overrunDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / overrunDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float hop = Mathf.Sin(t * Mathf.PI) * 0.10f;
            float shake = Mathf.Sin(t * Mathf.PI * 8f) * (1f - t) * 0.025f;
            transform.position = startPosition
                + Vector3.right * direction * eased * 0.24f
                + Vector3.up * hop
                + Vector3.right * shake;
            transform.rotation = startRotation * Quaternion.Euler(
                0f, 0f, -direction * Mathf.Lerp(0f, 68f, eased));
            transform.localScale = new Vector3(
                startScale.x * Mathf.Lerp(1f, 1.08f, eased),
                startScale.y * Mathf.Lerp(1f, 0.62f, eased),
                startScale.z);
            sr.color = Color.Lerp(startColor, new Color(0.72f, 0.52f, 0.34f, 1f), eased * 0.58f);

            yield return null;
        }

        transform.position = startPosition + Vector3.right * direction * 0.24f;
        transform.rotation = startRotation * Quaternion.Euler(0f, 0f, -direction * 68f);
        transform.localScale = new Vector3(startScale.x * 1.08f, startScale.y * 0.62f, startScale.z);
        SetPlayerTokenBackplatesActive(false);
        PortraitPanel.Instance?.ShowKillerDefeatPortrait(
            stage, GameManager.LastKillerName, currentHp);
        yield return new WaitForSecondsRealtime(0.42f);
    }

    private IEnumerator PlayGolemCrushDefeat(SpriteRenderer sr, int stage)
    {
        Vector3 startPosition = transform.position;
        Vector3 startScale = transform.localScale;
        Quaternion startRotation = transform.rotation;
        Color startColor = sr.color;

        AudioManager.Instance?.PlaySFX("SFX_HeavyAttack");
        GameUI.Instance?.ShowNotify("골렘의 지면 충격에 짓눌려 움직일 수 없게 되었다…", 1.15f);

        const float rumbleDuration = 0.30f;
        float elapsed = 0f;
        while (elapsed < rumbleDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / rumbleDuration);
            float shake = Mathf.Sin(t * Mathf.PI * 12f) * Mathf.Lerp(0.008f, 0.045f, t);
            float brace = Mathf.Sin(t * Mathf.PI * 2f) * 0.035f;
            transform.position = startPosition + Vector3.right * shake;
            transform.localScale = new Vector3(
                startScale.x * (1f + brace),
                startScale.y * (1f - brace),
                startScale.z);
            sr.color = Color.Lerp(startColor, new Color(0.80f, 0.74f, 0.66f, 1f), t * 0.32f);
            yield return null;
        }

        EffectManager.Instance?.PlayExplosion(startPosition);

        const float crushDuration = 0.42f;
        elapsed = 0f;
        float tilt = sr.flipX ? 18f : -18f;
        while (elapsed < crushDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / crushDuration);
            float eased = t * t * (3f - 2f * t);
            transform.position = Vector3.Lerp(
                startPosition, startPosition + Vector3.down * 0.18f, eased);
            transform.rotation = startRotation * Quaternion.Euler(0f, 0f, tilt * eased);
            transform.localScale = new Vector3(
                startScale.x * Mathf.Lerp(1f, 1.24f, eased),
                startScale.y * Mathf.Lerp(1f, 0.28f, eased),
                startScale.z);
            sr.color = Color.Lerp(startColor, new Color(0.42f, 0.40f, 0.46f, 1f), eased * 0.72f);
            yield return null;
        }

        transform.position = startPosition + Vector3.down * 0.18f;
        transform.rotation = startRotation * Quaternion.Euler(0f, 0f, tilt);
        transform.localScale = new Vector3(startScale.x * 1.24f, startScale.y * 0.28f, startScale.z);
        SetPlayerTokenBackplatesActive(false);
        PortraitPanel.Instance?.ShowKillerDefeatPortrait(
            stage, GameManager.LastKillerName, currentHp);
        yield return new WaitForSecondsRealtime(0.38f);
    }

    private IEnumerator PlayTrapBindingDefeat(SpriteRenderer sr)
    {
        Vector3 startPosition = transform.position;
        Vector3 startScale = transform.localScale;
        Quaternion startRotation = transform.rotation;
        Color startColor = sr.color;
        LineRenderer[] bindings = CreateMagicBindings(sr.sortingOrder + 2);

        AudioManager.Instance?.PlaySFX("SFX_Player_TrapBind");
        GameUI.Instance?.ShowNotify("마력 줄에 얽혀 공중에 고정되었다…", 1.2f);

        const float bindDuration = 0.62f;
        float elapsed = 0f;
        while (elapsed < bindDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / bindDuration);
            float eased = t * t * (3f - 2f * t);
            float struggle = Mathf.Sin(t * Mathf.PI * 5f) * (1f - t);
            transform.position = Vector3.Lerp(startPosition, startPosition + Vector3.up * 0.22f, eased)
                + Vector3.right * struggle * 0.018f;
            transform.rotation = startRotation * Quaternion.Euler(0f, 0f, struggle * 3.5f);
            transform.localScale = startScale * Mathf.Lerp(1f, 0.92f, eased);
            sr.color = Color.Lerp(startColor, new Color(0.86f, 0.72f, 1f, 1f), eased);
            SetLineAlpha(bindings, eased * 0.95f);

            yield return null;
        }

        transform.position = startPosition + Vector3.up * 0.22f;
        transform.rotation = startRotation;
        transform.localScale = startScale * 0.92f;
        sr.color = new Color(0.86f, 0.72f, 1f, 1f);
        SetLineAlpha(bindings, 0.95f);
        SetPlayerTokenBackplatesActive(false);
        PortraitPanel.Instance?.ShowDefeatPortrait(PlayerDefeatPresentation.TrapBinding, currentHp);
        yield return new WaitForSecondsRealtime(0.43f);
    }

    private IEnumerator PlayStarMothHypnosisDefeat(SpriteRenderer sr)
    {
        Vector3 startPosition = transform.position;
        Vector3 startScale = transform.localScale;
        Quaternion startRotation = transform.rotation;
        Color startColor = sr.color;
        Transform spiral = CreateHypnosisSpiral(sr.sortingOrder + 2);

        EffectManager.Instance?.PlayDoppelgangerTransform(startPosition);
        AudioManager.Instance?.PlaySFX("SFX_Player_Hypnosis");
        GameUI.Instance?.ShowNotify("별나방의 빛에 사로잡혀 최면에 빠졌다…", 1.2f);

        const float tranceDuration = 0.78f;
        float elapsed = 0f;
        while (elapsed < tranceDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / tranceDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float sway = Mathf.Sin(t * Mathf.PI * 3.5f) * Mathf.Lerp(2f, 7f, eased);
            transform.position = startPosition + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.045f;
            transform.rotation = startRotation * Quaternion.Euler(0f, 0f, sway);
            transform.localScale = startScale * Mathf.Lerp(1f, 0.95f, eased);
            sr.color = Color.Lerp(startColor, new Color(0.74f, 0.58f, 1f, 1f), eased);
            if (spiral != null) spiral.localRotation = Quaternion.Euler(0f, 0f, -t * 420f);

            yield return null;
        }

        transform.position = startPosition;
        transform.rotation = startRotation * Quaternion.Euler(0f, 0f, 7f);
        transform.localScale = startScale * 0.95f;
        sr.color = new Color(0.74f, 0.58f, 1f, 1f);
        PortraitPanel.Instance?.ShowDefeatPortrait(PlayerDefeatPresentation.StarMothHypnosis, currentHp);
        yield return new WaitForSecondsRealtime(0.36f);
    }

    private IEnumerator PlayDoppelgangerReplacementDefeat(SpriteRenderer sr)
    {
        Vector3 startPosition = transform.position;
        Vector3 startScale = transform.localScale;
        Color startColor = sr.color;
        DoppelgangerUnit killer = FindActiveDoppelganger();

        EffectManager.Instance?.PlayDoppelgangerTransform(startPosition);
        AudioManager.Instance?.PlaySFX("SFX_Doppelganger_Transform");
        GameUI.Instance?.ShowNotify("도플갱어가 모습을 완전히 빼앗았다…", 1.25f);
        if (killer != null && this is PlayerUnit defeatedPlayer)
            killer.CompleteDefeatReplacement(defeatedPlayer);

        const float fadeDuration = 0.58f;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            float eased = t * t * (3f - 2f * t);
            transform.position = startPosition + Vector3.down * eased * 0.08f;
            transform.localScale = startScale * Mathf.Lerp(1f, 0.58f, eased);
            sr.color = new Color(startColor.r, startColor.g, startColor.b, 1f - eased);

            yield return null;
        }

        sr.enabled = false;
        SetPlayerTokenBackplatesActive(false);
        PortraitPanel.Instance?.ShowDefeatPortrait(
            PlayerDefeatPresentation.DoppelgangerReplacement, currentHp);
        yield return new WaitForSecondsRealtime(0.52f);
    }

    private DoppelgangerUnit FindActiveDoppelganger()
    {
        if (GameManager.LastKillerUnit is DoppelgangerUnit actualKiller && actualKiller.IsAlive)
            return actualKiller;
        if (EnemyManager.Instance == null) return null;
        foreach (EnemyUnit enemy in EnemyManager.Instance.GetActiveEnemies())
            if (enemy is DoppelgangerUnit doppelganger && doppelganger.IsAlive)
                return doppelganger;
        return null;
    }

    private LineRenderer[] CreateMagicBindings(int sortingOrder)
    {
        Vector3[][] paths =
        {
            new[] { new Vector3(-0.44f, 0.30f), new Vector3(-0.20f, 0.18f), new Vector3(0.04f, 0.10f), new Vector3(0.25f, 0.01f), new Vector3(0.45f, -0.12f) },
            new[] { new Vector3(-0.45f, -0.10f), new Vector3(-0.20f, -0.17f), new Vector3(0.06f, -0.21f), new Vector3(0.29f, -0.28f), new Vector3(0.44f, -0.35f) },
            new[] { new Vector3(-0.34f, 0.42f), new Vector3(-0.12f, 0.26f), new Vector3(0.08f, 0.06f), new Vector3(0.27f, -0.15f), new Vector3(0.37f, -0.39f) }
        };

        var result = new LineRenderer[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            var lineObject = new GameObject($"DefeatBinding{i + 1}");
            lineObject.transform.SetParent(transform, false);
            var line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = paths[i].Length;
            line.SetPositions(paths[i]);
            line.startWidth = 0.025f;
            line.endWidth = 0.025f;
            line.numCornerVertices = 3;
            line.numCapVertices = 3;
            line.sortingOrder = sortingOrder;
            line.sharedMaterial = GetDefeatLineMaterial();
            result[i] = line;
        }
        SetLineAlpha(result, 0f);
        return result;
    }

    private Transform CreateHypnosisSpiral(int sortingOrder)
    {
        var spiralObject = new GameObject("DefeatHypnosisSpiral");
        spiralObject.transform.SetParent(transform, false);
        var line = spiralObject.AddComponent<LineRenderer>();
        const int pointCount = 40;
        line.useWorldSpace = false;
        line.positionCount = pointCount;
        line.startWidth = 0.018f;
        line.endWidth = 0.010f;
        line.numCornerVertices = 3;
        line.sortingOrder = sortingOrder;
        line.sharedMaterial = GetDefeatLineMaterial();
        line.startColor = new Color(0.96f, 0.80f, 1f, 0.95f);
        line.endColor = new Color(0.42f, 0.20f, 1f, 0.08f);
        for (int i = 0; i < pointCount; i++)
        {
            float t = i / (float)(pointCount - 1);
            float angle = t * Mathf.PI * 4.5f;
            float radius = Mathf.Lerp(0.035f, 0.30f, t);
            line.SetPosition(i, new Vector3(
                Mathf.Cos(angle) * radius,
                0.24f + Mathf.Sin(angle) * radius * 0.45f,
                0f));
        }
        return spiralObject.transform;
    }

    private LineRenderer CreateDefeatRing(int sortingOrder)
    {
        var ringObject = new GameObject("DefeatCaptureRing");
        ringObject.transform.SetParent(transform, false);
        var line = ringObject.AddComponent<LineRenderer>();
        const int pointCount = 49;
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = pointCount;
        line.startWidth = 0.030f;
        line.endWidth = 0.030f;
        line.numCornerVertices = 4;
        line.numCapVertices = 4;
        line.sortingOrder = sortingOrder;
        line.sharedMaterial = GetDefeatLineMaterial();
        line.startColor = new Color(0.72f, 0.58f, 1f, 0f);
        line.endColor = new Color(0.34f, 0.18f, 0.80f, 0f);
        for (int i = 0; i < pointCount; i++)
        {
            float angle = i / (float)(pointCount - 1) * Mathf.PI * 2f;
            line.SetPosition(i, new Vector3(
                Mathf.Cos(angle) * 0.38f,
                Mathf.Sin(angle) * 0.46f,
                0f));
        }
        return line;
    }

    private static Material defeatLineMaterial;

    private static Material GetDefeatLineMaterial()
    {
        if (defeatLineMaterial != null) return defeatLineMaterial;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return null;
        defeatLineMaterial = new Material(shader) { name = "RuntimeDefeatLine" };
        return defeatLineMaterial;
    }

    private static void SetLineAlpha(LineRenderer[] lines, float alpha)
    {
        SetLineAlpha(
            lines,
            alpha,
            new Color(0.92f, 0.58f, 1f, 1f),
            new Color(0.44f, 0.16f, 1f, 1f));
    }

    private static void SetLineAlpha(
        LineRenderer[] lines, float alpha, Color startColor, Color endColor)
    {
        if (lines == null) return;
        foreach (LineRenderer line in lines)
        {
            if (line == null) continue;
            line.startColor = new Color(startColor.r, startColor.g, startColor.b, alpha);
            line.endColor = new Color(endColor.r, endColor.g, endColor.b, alpha * 0.82f);
        }
    }

    private IEnumerator DeathAnimation()
    {
        var sr = GetComponent<SpriteRenderer>();
        Sprite[] defeatFrames = EnemyDefeatFrames;
        if (sr != null && defeatFrames != null)
        {
            GetComponent<EnemyOutline>()?.HideForDefeat();
            const float defeatFps = 20f;
            float startedAt = Time.time;
            EnemyDefeatPresentationEndAt = startedAt + defeatFrames.Length / defeatFps;
            while (Time.time < EnemyDefeatPresentationEndAt)
            {
                int index = Mathf.FloorToInt((Time.time - startedAt) * defeatFps);
                sr.sprite = defeatFrames[Mathf.Min(index, defeatFrames.Length - 1)];
                yield return null;
            }
            gameObject.SetActive(false);
            yield break;
        }

        if (sr == null)
        {
            gameObject.SetActive(false);
            yield break;
        }

        Sprite[] frames = EnemyReactionFrames;
        if (frames?.Length >= 2)
        {
            sr.sprite = frames[0];
            yield return new WaitForSeconds(0.07f);
            sr.sprite = frames[1];

            Color poseColor = sr.color;
            float downAt = Time.time;
            while (Time.time - downAt < 0.20f)
            {
                float fade = Mathf.InverseLerp(0.09f, 0.20f, Time.time - downAt);
                sr.color = new Color(poseColor.r, poseColor.g, poseColor.b, poseColor.a * (1f - fade));
                yield return null;
            }
            gameObject.SetActive(false);
            yield break;
        }

        Color startColor = sr.color;
        Vector3 startScale = transform.localScale;
        Quaternion startRotation = transform.rotation;
        float tilt = Random.value < 0.5f ? -8f : 8f;
        const float duration = 0.28f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            transform.localScale = new Vector3(
                startScale.x * Mathf.Lerp(1f, 1.12f, eased),
                startScale.y * Mathf.Lerp(1f, 0.22f, eased),
                startScale.z);
            transform.rotation = startRotation * Quaternion.Euler(0f, 0f, tilt * eased);
            sr.color = new Color(startColor.r, startColor.g, startColor.b, 1f - eased);
            yield return null;
        }

        gameObject.SetActive(false);
    }

    // 기본 공격 (이펙트 포함)
    public virtual void Attack(Unit target)
    {
        if (target == null || !target.IsAlive) return;
        // 사거리 판정은 IsInAttackRange 하나로 통일 — 거리만 보던 예전 방식은
        // 벽 너머·시야 밖 타격을 허용해 예고 표시와 어긋났다.
        if (!IsInAttackRange(target)) return;

        bool heavy = attackDamage >= 2 || IsBoss;
        PresentAttack(target.transform.position, heavy);
        ResolveBasicAttack(target, heavy);
    }

    protected virtual void ResolveBasicAttack(Unit target, bool heavy) => target.TakeDamage(attackDamage);

    protected void PresentAttack(Vector3 target, bool heavy)
    {
        PlayAttackPose(target, heavy);
        OnAttackPresented(target, heavy);
    }

    protected virtual void OnSpawnPresented(Vector3 position) { }
    protected virtual void OnMovePresented(Vector3 from, Vector3 to) { }
    private protected virtual Sprite[] AttackPoseFrames => null;
    private protected virtual bool HasPendingAttackImpact => false;
    private protected virtual bool BoardArtworkFacesLeft => false;
    private protected bool ShouldFlipBoardSprite(bool facingLeft) => facingLeft != BoardArtworkFacesLeft;
    private protected bool IsPlayingAttackPose => attackPoseRoutine != null;
    private protected bool IsSpriteAttackWindingUp => attackSpriteRenderer != null && attackImpactAt < 0f;

    protected virtual void OnAttackPresented(Vector3 target, bool heavy)
    {
        EffectManager.Instance?.PlayAttackTrail(transform.position, target, false, heavy);
        AudioManager.Instance?.PlaySFX(heavy ? "SFX_HeavyAttack" : "SFX_Attack");
    }

    protected void PlayAttackPose(Vector3 target, bool heavy)
    {
        if (attackPoseRoutine != null || IsInBoardMotion || deathStarted || !isActiveAndEnabled) return;
        attackRestScale = transform.localScale;
        attackRestRotation = transform.rotation;
        AttackMotion motion = MotionProfile.GetAttack(heavy);
        Sprite[] frames = AttackPoseFrames;
        if (frames != null && TryGetComponent<SpriteRenderer>(out var renderer) && renderer.sprite != null)
        {
            attackSpriteRenderer = renderer;
            attackRestSprite = renderer.sprite;
            attackRestFlipX = renderer.flipX;
            attackImpactSprite = frames[1];
            attackImpactAt = -1f;
            float deltaX = target.x - transform.position.x;
            if (Mathf.Abs(deltaX) > 0.001f) renderer.flipX = ShouldFlipBoardSprite(deltaX < 0f);
            attackPoseRoutine = StartCoroutine(AttackSpritePose(frames[0], frames[2], motion.Duration, heavy));
            return;
        }
        attackPoseRoutine = StartCoroutine(AttackPose(target, motion));
    }

    private protected bool ShowAttackImpactFrame()
    {
        if (!IsSpriteAttackWindingUp) return false;
        attackSpriteRenderer.sprite = attackImpactSprite;
        attackImpactAt = Time.time;
        return true;
    }

    private IEnumerator AttackSpritePose(Sprite windup, Sprite followThrough, float duration, bool heavy)
    {
        float beganAt = Time.time;
        attackSpriteRenderer.sprite = windup;

        // Attack() registers its hit after starting the windup. The queue owns the contact time.
        yield return null;
        while (IsSpriteAttackWindingUp && HasPendingAttackImpact) yield return null;

        if (attackSpriteRenderer != null && attackImpactAt >= 0f)
        {
            float impactHold = heavy ? 0.06f : 0.04f;
            float recoveryEnd = Mathf.Max(impactHold + 0.05f, duration - (attackImpactAt - beganAt));
            while (Time.time - attackImpactAt < impactHold) yield return null;
            if (attackSpriteRenderer != null) attackSpriteRenderer.sprite = followThrough;
            while (Time.time - attackImpactAt < recoveryEnd) yield return null;
        }
        RestoreAttackPose();
    }

    private IEnumerator AttackPose(Vector3 targetPosition, AttackMotion motion)
    {
        float direction = targetPosition.x >= transform.position.x ? -1f : 1f;
        float motionScale = CombatPresentationSettings.MotionScale;
        float elapsed = 0f;

        while (elapsed < motion.Duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / motion.Duration);
            float pull = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / motion.Windup));
            float swing = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(motion.Windup, 1f, t));
            float pose = swing - 0.43f * pull;
            transform.localScale = new Vector3(
                attackRestScale.x * (1f + pose * motion.Width * motionScale),
                attackRestScale.y * (1f + pose * motion.Height * motionScale),
                attackRestScale.z);
            transform.rotation = attackRestRotation * Quaternion.Euler(0f, 0f,
                direction * pose * motion.Tilt * motionScale);
            yield return null;
        }
        RestoreAttackPose();
    }

    private void StopAttackPose()
    {
        if (attackPoseRoutine == null) return;
        StopCoroutine(attackPoseRoutine);
        RestoreAttackPose();
    }

    private void RestoreAttackPose()
    {
        if (attackSpriteRenderer != null)
        {
            attackSpriteRenderer.sprite = attackRestSprite;
            attackSpriteRenderer.flipX = attackRestFlipX;
        }
        attackSpriteRenderer = null;
        attackRestSprite = null;
        attackImpactSprite = null;
        transform.localScale = attackRestScale;
        transform.rotation = attackRestRotation;
        attackPoseRoutine = null;
    }

    /// <summary>
    /// 강제 즉시 이동 (넉백 전용) — 애니메이션·바닥오브젝트 트리거 없음
    /// </summary>
    public void ForceMove(Vector2Int pos)
    {
        if (deathStarted || !isActiveAndEnabled) return;
        StopAttackPose();
        CancelBoardMotion();
        SetBoardPosition(pos);
        transform.position = BoardManager.Instance.GridToWorld(pos);
    }

    /// <summary>
    /// 순간이동 전용 배치. 일반 PlaceOnBoard의 보간 이동을 사용하지 않고 논리 위치와
    /// 월드 위치를 즉시 맞춘 뒤 착지 오브젝트를 정상 발동한다.
    /// </summary>
    public void TeleportTo(Vector2Int pos)
    {
        if (deathStarted || !isActiveAndEnabled) return;
        ForceMove(pos);
        placed = true;

        // 공격 연출이 이미 표시말의 크기를 조절 중이면 순간이동 궤적만 사용한다.
        if (attackPoseRoutine == null)
            StartCoroutine(TeleportArrival(BeginBoardMotion()));
        ActivateLandingTile(pos);
    }

    private IEnumerator TeleportArrival(int motion)
    {
        var renderer = GetComponent<SpriteRenderer>();
        if (renderer == null)
        {
            CompleteBoardMotion(motion);
            yield break;
        }

        Vector3 finalScale = transform.localScale;
        Color finalColor = renderer.color;
        restoreBoardMotionPose = () =>
        {
            transform.localScale = finalScale;
            if (renderer != null) renderer.color = finalColor;
        };
        const float duration = 0.20f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (!OwnsBoardMotion(motion)) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float overshoot = Mathf.Sin(t * Mathf.PI) * 0.18f;
            transform.localScale = finalScale * (Mathf.Lerp(0.38f, 1f, eased) + overshoot);
            renderer.color = new Color(finalColor.r, finalColor.g, finalColor.b, Mathf.Clamp01(t * 2.4f));
            yield return null;
        }

        CompleteBoardMotion(motion);
    }

    /// <summary>
    /// 부드러운 넉백 애니메이션 — 경로를 따라 타일마다 Lerp 이동 후 onComplete 콜백
    /// </summary>
    public void StartSmoothKnockback(List<Vector2Int> path, System.Action onComplete)
    {
        if (deathStarted || !isActiveAndEnabled) return;
        StartCoroutine(SmoothKnockbackCoroutine(BeginBoardMotion(), path, onComplete));
    }

    private IEnumerator SmoothKnockbackCoroutine(int motion, List<Vector2Int> path, System.Action onComplete)
    {
        const float stepDuration = 0.07f; // 타일 1칸당 이동 시간
        foreach (var pos in path)
        {
            if (!OwnsBoardMotion(motion)) yield break;
            Vector3 startPos  = transform.position;
            Vector3 targetPos = BoardManager.Instance.GridToWorld(pos);

            // 그리드 위치 선점 (시각적 이동 전에 점유 처리)
            SetBoardPosition(pos);

            float elapsed = 0f;
            while (elapsed < stepDuration)
            {
                if (!OwnsBoardMotion(motion)) yield break;
                transform.position = Vector3.Lerp(startPos, targetPos, elapsed / stepDuration);
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!OwnsBoardMotion(motion)) yield break;
            transform.position = targetPos;
        }

        if (CompleteBoardMotion(motion))
            onComplete?.Invoke();
    }

    /// <summary>
    /// 공격 가능한 칸 목록 — 상하좌우 직선으로 attackRange칸까지.
    /// 벽에 막히면 그 너머는 제외하고, 유닛에 막히면 그 유닛까지만 포함한다.
    ///
    /// 공격 판정(IsInAttackRange)과 예고 표시(EnemyUnit.RefreshWarning)가
    /// 반드시 이 목록 하나만 보도록 해서 둘이 어긋나지 않게 한다.
    /// </summary>
    public List<Vector2Int> GetAttackableTiles(bool includeTilesBeyondPlayer = false)
    {
        var result = new List<Vector2Int>();
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        foreach (var dir in dirs)
        {
            for (int i = 1; i <= attackRange; i++)
            {
                Vector2Int pos  = GridPos + dir * i;
                Tile       tile = BoardManager.Instance.GetTile(pos);
                if (tile == null || tile.IsWall) break; // 보드 밖·벽 → 그 너머 불가

                result.Add(pos);
                if (tile.IsOccupied && !(includeTilesBeyondPlayer && tile.OccupiedUnit is PlayerUnit))
                    break;
            }
        }
        return result;
    }

    public bool IsInAttackRange(Unit target)
    {
        if (target == null) return false;
        return GetAttackableTiles().Contains(target.GridPos);
    }
}
