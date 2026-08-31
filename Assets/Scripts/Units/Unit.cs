using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public abstract class Unit : MonoBehaviour
{
    [Header("Stats")]
    public int maxHp = 3;
    public int currentHp;
    public int attackDamage = 1;
    public int attackRange = 1;

    public Vector2Int GridPos { get; protected set; }
    public bool IsAlive => currentHp > 0;
    public bool IsBoss { get; private set; }
    public void SetAsBoss() { IsBoss = true; }

    private bool placed = false;
    private bool deathStarted = false;
    private Coroutine attackPoseRoutine;
    private static int pendingAttackImpacts;

    public static bool HasPendingAttackImpacts => pendingAttackImpacts > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPendingAttackState() => pendingAttackImpacts = 0;

    public static void CancelPendingAttackImpacts() => pendingAttackImpacts = 0;

    protected virtual void Awake()
    {
        currentHp = maxHp;
    }

    public virtual void PlaceOnBoard(Vector2Int pos)
    {
        // 최초 배치 시 GridPos는 (0,0) 기본값이므로, 내가 점유한 타일일 때만 해제한다.
        // (무조건 해제하면 (0,0)에 있던 다른 유닛의 타일 등록이 지워져 보드가 어긋난다)
        Tile oldTile = BoardManager.Instance.GetTile(GridPos);
        if (oldTile != null && oldTile.OccupiedUnit == this) oldTile.ClearUnit();

        GridPos = pos;
        Vector3 targetPos = BoardManager.Instance.GridToWorld(pos);

        Tile newTile = BoardManager.Instance.GetTile(pos);
        newTile?.SetUnit(this);

        if (!placed)
        {
            transform.position = targetPos;
            placed = true;
            if (this is EnemyUnit)
                StartCoroutine(SpawnAnimation());
            // 초기 배치 시에도 바닥 오브젝트 체크
            FloorObjectManager.Instance?.OnUnitEnterTile(this, pos);
        }
        else
        {
            StartCoroutine(SmoothMoveAndCheck(targetPos, pos));
        }
    }

    private IEnumerator SmoothMoveAndCheck(Vector3 target, Vector2Int gridPos)
    {
        Vector3 start = transform.position;
        float duration = 0.15f;
        float arcHeight = 0.075f;
        EnemyUnit movingEnemy = this as EnemyUnit;
        EffectManager.EnemyAttackVisual moveVisual = EffectManager.EnemyAttackVisual.Generic;
        if (movingEnemy != null)
        {
            moveVisual = EffectManager.ResolveEnemyVisual(movingEnemy);
            if (movingEnemy is GoblinUnit) { duration = 0.12f; arcHeight = 0.13f; }
            else if (movingEnemy is ShadowHandUnit) { duration = 0.10f; arcHeight = 0.01f; }
            else if (movingEnemy is StarMothUnit) { duration = 0.11f; arcHeight = 0.17f; }
            else if (movingEnemy is GolemUnit) { duration = 0.22f; arcHeight = 0.025f; }
            if (!(movingEnemy is GolemUnit))
                EffectManager.Instance?.PlayEnemyMoveVisual(moveVisual, start, target);
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            // 이동 중 사망·파괴될 수 있다 (화상 틱, 바닥 함정 등)
            if (this == null || !gameObject.activeInHierarchy) yield break;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            Vector3 arc = Vector3.up * (Mathf.Sin(t * Mathf.PI) * arcHeight);
            transform.position = Vector3.Lerp(start, target, eased) + arc;
            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.position = target;
        if (movingEnemy is GolemUnit)
            EffectManager.Instance?.PlayEnemyMoveVisual(moveVisual, start, target);
        // 이동 완료 후 바닥 오브젝트 발동
        FloorObjectManager.Instance?.OnUnitEnterTile(this, gridPos);
    }

    private IEnumerator SpawnAnimation()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr == null) yield break;

        Vector3 finalScale = transform.localScale;
        Color finalColor = sr.color;
        Vector3 finalPosition = transform.position;
        Quaternion finalRotation = transform.rotation;
        float startScale = 0.56f;
        float duration = 0.26f;
        float verticalOffset = 0f;
        float startTilt = 0f;

        if (this is EnemyUnit enemy)
        {
            EffectManager.EnemyAttackVisual visual = EffectManager.ResolveEnemyVisual(enemy);
            EffectManager.Instance?.PlayEnemySpawnVisual(visual, finalPosition);
            if (enemy is GoblinUnit) { startScale = 0.42f; duration = 0.24f; verticalOffset = 0.18f; startTilt = -8f; }
            else if (enemy is ShadowHandUnit) { startScale = 0.68f; duration = 0.30f; verticalOffset = -0.22f; }
            else if (enemy is StarMothUnit) { startScale = 0.72f; duration = 0.34f; verticalOffset = 0.34f; startTilt = 10f; }
            else if (enemy is DoppelgangerUnit) { startScale = 0.34f; duration = 0.36f; verticalOffset = -0.08f; }
            else if (enemy is GolemUnit) { startScale = 1.18f; duration = 0.38f; verticalOffset = 0.30f; }
            else if (enemy is CentaurusUnit) { startScale = 0.50f; duration = 0.34f; verticalOffset = 0.18f; startTilt = -6f; }
            else if (enemy is ArchmageUnit) { startScale = 0.62f; duration = 0.48f; verticalOffset = 0.12f; startTilt = 14f; }
        }

        transform.localScale = finalScale * startScale;
        transform.position = finalPosition + Vector3.up * verticalOffset;
        transform.rotation = finalRotation * Quaternion.Euler(0f, 0f, startTilt);
        sr.color = new Color(finalColor.r, finalColor.g, finalColor.b, 0f);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (deathStarted) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float p = t - 1f;
            float back = 1f + 2.70158f * p * p * p + 1.70158f * p * p;
            float settle = Mathf.LerpUnclamped(startScale, 1f, back);
            if (this is DoppelgangerUnit)
            {
                float squash = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * 0.24f;
                transform.localScale = new Vector3(
                    finalScale.x * (settle + squash),
                    finalScale.y * (settle - squash * 0.65f), finalScale.z);
            }
            else
            {
                transform.localScale = finalScale * settle;
            }
            transform.position = Vector3.Lerp(finalPosition + Vector3.up * verticalOffset, finalPosition, back);
            transform.rotation = Quaternion.Lerp(
                finalRotation * Quaternion.Euler(0f, 0f, startTilt), finalRotation, t);
            sr.color = new Color(finalColor.r, finalColor.g, finalColor.b, Mathf.Clamp01(t * 1.8f));
            yield return null;
        }

        transform.localScale = finalScale;
        transform.position = finalPosition;
        transform.rotation = finalRotation;
        sr.color = finalColor;
    }

    public virtual void TakeDamage(int amount, bool isCritical = false)
    {
        if (deathStarted) return;

        // 치트: 무적 (플레이어만)
        if (this is PlayerUnit &&
            CheatManager.Instance != null && CheatManager.Instance.Invincible)
        {
            DamagePopup.Create(transform.position, 0, isHeal: false);
            return;
        }

        currentHp -= amount;
        currentHp = Mathf.Max(0, currentHp);
        AudioManager.Instance?.PlaySFX(isCritical ? "SFX_Critical" : "SFX_Hit");

        // 피격 이펙트
        if (this is PlayerUnit)
            EffectManager.Instance?.PlayPlayerHit(transform.position);
        else if (isCritical)
            EffectManager.Instance?.PlayCritical(transform.position);
        else
            EffectManager.Instance?.PlayBlood(transform.position);

        // 데미지 팝업
        DamagePopup.Create(transform.position, amount, isHeal: false, isCritical: isCritical);

        OnHpChanged();
        if (IsAlive)
            StartCoroutine(HitFlash(isCritical));
        else
            OnDeath();
    }

    /// <summary>
    /// 체력이나 무적 상태와 무관한 기믹 패배용 처리.
    /// 즉사 기믹도 일반 사망과 같은 HP/UI/보드 정리 경로를 거치게 한다.
    /// </summary>
    public void DefeatInstantly()
    {
        if (deathStarted) return;
        currentHp = 0;
        OnHpChanged();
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
        return healed;
    }

    private IEnumerator HitFlash(bool critical)
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr == null) yield break;
        Color original = sr.color;
        Vector3 originalScale = transform.localScale;
        Vector3 originalPosition = transform.position;
        float duration = critical ? 0.22f : 0.15f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float kick = 1f - t;
            float wave = Mathf.Sin(t * Mathf.PI * (critical ? 4f : 3f));
            sr.color = t < 0.28f
                ? Color.Lerp(Color.white, new Color(1f, 0.28f, 0.22f, original.a), t / 0.28f)
                : Color.Lerp(new Color(1f, 0.28f, 0.22f, original.a), original, (t - 0.28f) / 0.72f);
            transform.localScale = new Vector3(
                originalScale.x * (1f + wave * 0.12f * kick),
                originalScale.y * (1f - wave * 0.10f * kick),
                originalScale.z);
            float jitter = (critical ? 0.055f : 0.030f) * kick;
            transform.position = originalPosition + (Vector3)(Random.insideUnitCircle * jitter);
            yield return null;
        }

        sr.color = original;
        transform.localScale = originalScale;
        transform.position = originalPosition;
    }

    protected virtual void OnHpChanged() { }

    protected virtual void OnDeath()
    {
        if (deathStarted) return;
        deathStarted = true;
        AudioManager.Instance?.PlaySFX("SFX_Death");
        Debug.Log($"[Unit] {name} 사망");
        BoardManager.Instance.GetTile(GridPos)?.ClearUnit();

        // 적과 플레이어를 분리한다. 플레이어는 결과 원화로 넘어가기 전에 보드 위에서
        // 짧은 패배 동작을 보여 주어 마지막 공격과 패배 원인이 이어져 보이게 한다.
        if (this is EnemyUnit && gameObject.activeInHierarchy)
            StartCoroutine(DeathAnimation());
        else if (this is PlayerUnit && gameObject.activeInHierarchy)
            StartCoroutine(PlayerDeathAnimation());
        else
            gameObject.SetActive(false);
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

        gameObject.SetActive(false);
    }

    private IEnumerator DeathAnimation()
    {
        var hp = transform.Find("HPDisplay");
        if (hp != null) hp.gameObject.SetActive(false);

        var sr = GetComponent<SpriteRenderer>();
        if (sr == null)
        {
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

        bool hostile = this is EnemyUnit;
        bool heavy = attackDamage >= 2 || IsBoss;
        EffectManager.Instance?.PlayAttackTrail(transform.position, target.transform.position, hostile, heavy);
        if (attackPoseRoutine == null && gameObject.activeInHierarchy)
            attackPoseRoutine = StartCoroutine(AttackPose(target.transform.position, heavy));
        AudioManager.Instance?.PlaySFX(heavy ? "SFX_HeavyAttack" : "SFX_Attack");

        // 플레이어 투사체는 이 메서드가 착탄 콜백에서 호출되므로 즉시 판정한다.
        // 적의 근접 공격만 타격 모션의 정점까지 짧게 기다린 뒤 피해를 적용한다.
        if (this is EnemyUnit)
            QueueAttackDamage(target, attackDamage, heavy ? 0.14f : 0.10f);
        else
            target.TakeDamage(attackDamage);
    }

    /// <summary>
    /// 공격 연출 이후 피해를 적용하고 TurnManager가 명중 완료까지 기다릴 수 있게 추적한다.
    /// 특수 광역 공격도 같은 경로를 사용해 다음 턴이 먼저 열리지 않게 한다.
    /// </summary>
    protected void QueueAttackDamage(Unit target, int amount, float delay,
        System.Action beforeImpact = null)
    {
        if (target == null || !target.IsAlive) return;
        pendingAttackImpacts++;
        StartCoroutine(ResolveQueuedAttack(target, amount, Mathf.Max(0f, delay), beforeImpact));
    }

    private IEnumerator ResolveQueuedAttack(Unit target, int amount, float delay,
        System.Action beforeImpact)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        if (target != null && target.IsAlive)
        {
            OnBeforeAttackImpact(target);
            beforeImpact?.Invoke();
            target.TakeDamage(amount);
        }
        pendingAttackImpacts = Mathf.Max(0, pendingAttackImpacts - 1);
    }

    protected virtual void OnBeforeAttackImpact(Unit target) { }

    private IEnumerator AttackPose(Vector3 targetPosition, bool heavy)
    {
        Vector3 baseScale = transform.localScale;
        Quaternion baseRotation = transform.rotation;
        float direction = targetPosition.x >= transform.position.x ? -1f : 1f;
        float duration = heavy ? 0.24f : 0.18f;
        float elapsed = 0f;

        while (elapsed < duration && !deathStarted)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float strike = Mathf.Sin(t * Mathf.PI);
            float overshoot = Mathf.Sin(Mathf.Clamp01(t * 1.6f) * Mathf.PI);
            transform.localScale = new Vector3(
                baseScale.x * (1f + strike * (heavy ? 0.16f : 0.10f)),
                baseScale.y * (1f - strike * (heavy ? 0.12f : 0.07f)),
                baseScale.z);
            transform.rotation = baseRotation * Quaternion.Euler(0f, 0f,
                direction * overshoot * (heavy ? 7f : 4f));
            yield return null;
        }

        if (!deathStarted)
        {
            transform.localScale = baseScale;
            transform.rotation = baseRotation;
        }
        attackPoseRoutine = null;
    }

    /// <summary>
    /// 강제 즉시 이동 (넉백 전용) — 애니메이션·바닥오브젝트 트리거 없음
    /// </summary>
    public void ForceMove(Vector2Int pos)
    {
        BoardManager.Instance.GetTile(GridPos)?.ClearUnit();
        GridPos = pos;
        transform.position = BoardManager.Instance.GridToWorld(pos);
        BoardManager.Instance.GetTile(pos)?.SetUnit(this);
    }

    /// <summary>
    /// 순간이동 전용 배치. 일반 PlaceOnBoard의 보간 이동을 사용하지 않고 논리 위치와
    /// 월드 위치를 즉시 맞춘 뒤 착지 오브젝트를 정상 발동한다.
    /// </summary>
    public void TeleportTo(Vector2Int pos)
    {
        BoardManager.Instance.GetTile(GridPos)?.ClearUnit();
        GridPos = pos;
        transform.position = BoardManager.Instance.GridToWorld(pos);
        BoardManager.Instance.GetTile(pos)?.SetUnit(this);
        placed = true;

        if (gameObject.activeInHierarchy)
            StartCoroutine(TeleportArrival());
        FloorObjectManager.Instance?.OnUnitEnterTile(this, pos);
    }

    private IEnumerator TeleportArrival()
    {
        var renderer = GetComponent<SpriteRenderer>();
        if (renderer == null) yield break;

        Vector3 finalScale = transform.localScale;
        Color finalColor = renderer.color;
        const float duration = 0.20f;
        float elapsed = 0f;
        while (elapsed < duration && !deathStarted)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float overshoot = Mathf.Sin(t * Mathf.PI) * 0.18f;
            transform.localScale = finalScale * (Mathf.Lerp(0.38f, 1f, eased) + overshoot);
            renderer.color = new Color(finalColor.r, finalColor.g, finalColor.b, Mathf.Clamp01(t * 2.4f));
            yield return null;
        }

        if (!deathStarted)
        {
            transform.localScale = finalScale;
            renderer.color = finalColor;
        }
    }

    /// <summary>
    /// 부드러운 넉백 애니메이션 — 경로를 따라 타일마다 Lerp 이동 후 onComplete 콜백
    /// </summary>
    public void StartSmoothKnockback(List<Vector2Int> path, System.Action onComplete)
    {
        StartCoroutine(SmoothKnockbackCoroutine(path, onComplete));
    }

    private IEnumerator SmoothKnockbackCoroutine(List<Vector2Int> path, System.Action onComplete)
    {
        const float stepDuration = 0.07f; // 타일 1칸당 이동 시간
        foreach (var pos in path)
        {
            Vector3 startPos  = transform.position;
            Vector3 targetPos = BoardManager.Instance.GridToWorld(pos);

            // 그리드 위치 선점 (시각적 이동 전에 점유 처리)
            BoardManager.Instance.GetTile(GridPos)?.ClearUnit();
            GridPos = pos;
            BoardManager.Instance.GetTile(pos)?.SetUnit(this);

            float elapsed = 0f;
            while (elapsed < stepDuration)
            {
                if (this == null || !gameObject.activeInHierarchy) yield break;
                transform.position = Vector3.Lerp(startPos, targetPos, elapsed / stepDuration);
                elapsed += Time.deltaTime;
                yield return null;
            }
            transform.position = targetPos;
        }
        onComplete?.Invoke();
    }

    /// <summary>
    /// 공격 가능한 칸 목록 — 상하좌우 직선으로 attackRange칸까지.
    /// 벽에 막히면 그 너머는 제외하고, 유닛에 막히면 그 유닛까지만 포함한다.
    ///
    /// 공격 판정(IsInAttackRange)과 예고 표시(EnemyUnit.RefreshWarning)가
    /// 반드시 이 목록 하나만 보도록 해서 둘이 어긋나지 않게 한다.
    /// </summary>
    public List<Vector2Int> GetAttackableTiles()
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
                if (tile.IsOccupied) break;            // 유닛에 막힘 → 그 너머 불가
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
