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

    protected virtual void Awake()
    {
        currentHp = maxHp;
    }

    public virtual void PlaceOnBoard(Vector2Int pos)
    {
        Tile oldTile = BoardManager.Instance.GetTile(GridPos);
        oldTile?.ClearUnit();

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
        float duration = 0.15f;
        Vector3 start = transform.position;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            Vector3 arc = Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.075f);
            transform.position = Vector3.Lerp(start, target, eased) + arc;
            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.position = target;
        // 이동 완료 후 바닥 오브젝트 발동
        FloorObjectManager.Instance?.OnUnitEnterTile(this, gridPos);
    }

    private IEnumerator SpawnAnimation()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr == null) yield break;

        Vector3 finalScale = transform.localScale;
        Color finalColor = sr.color;
        transform.localScale = finalScale * 0.56f;
        sr.color = new Color(finalColor.r, finalColor.g, finalColor.b, 0f);

        const float duration = 0.26f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (deathStarted) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float p = t - 1f;
            float back = 1f + 2.70158f * p * p * p + 1.70158f * p * p;
            transform.localScale = finalScale * Mathf.LerpUnclamped(0.56f, 1f, back);
            sr.color = new Color(finalColor.r, finalColor.g, finalColor.b, Mathf.Clamp01(t * 1.8f));
            yield return null;
        }

        transform.localScale = finalScale;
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
        AudioManager.Instance?.PlaySFX("SFX_Hit");

        // 피격 이펙트
        if (this is PlayerUnit)
            EffectManager.Instance?.PlayPlayerHit(transform.position);
        else
            EffectManager.Instance?.PlayBlood(transform.position);

        // 데미지 팝업
        DamagePopup.Create(transform.position, amount, isHeal: false, isCritical: isCritical);

        OnHpChanged();
        if (IsAlive)
            StartCoroutine(HitFlash());
        else
            OnDeath();
    }

    public virtual void Heal(int amount)
    {
        int before = currentHp;
        currentHp += amount;
        currentHp = Mathf.Min(maxHp, currentHp);
        int healed = currentHp - before;

        if (healed > 0)
        {
            EffectManager.Instance?.PlayHeal(transform.position);
            AudioManager.Instance?.PlaySFX("SFX_Heal");
        }

        DamagePopup.Create(transform.position, healed, isHeal: true);
        OnHpChanged();
    }

    private IEnumerator HitFlash()
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr == null) yield break;
        Color original = sr.color;
        Vector3 originalScale = transform.localScale;

        sr.color = Color.Lerp(original, new Color(1f, 0.32f, 0.28f, original.a), 0.72f);
        transform.localScale = new Vector3(originalScale.x * 1.12f, originalScale.y * 0.86f, originalScale.z);
        yield return new WaitForSeconds(0.065f);

        sr.color = Color.Lerp(original, Color.white, 0.55f);
        transform.localScale = new Vector3(originalScale.x * 0.94f, originalScale.y * 1.08f, originalScale.z);
        yield return new WaitForSeconds(0.065f);

        sr.color = original;
        transform.localScale = originalScale;
    }

    protected virtual void OnHpChanged() { }

    protected virtual void OnDeath()
    {
        if (deathStarted) return;
        deathStarted = true;
        AudioManager.Instance?.PlaySFX("SFX_Death");
        Debug.Log($"[Unit] {name} 사망");
        BoardManager.Instance.GetTile(GridPos)?.ClearUnit();

        // 적은 짧게 무너져 사라지고, 플레이어는 게임오버 연출이 즉시 이어지도록 유지한다.
        if (this is EnemyUnit && gameObject.activeInHierarchy)
            StartCoroutine(DeathAnimation());
        else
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
        int dist = Mathf.Abs(GridPos.x - target.GridPos.x) + Mathf.Abs(GridPos.y - target.GridPos.y);
        if (dist > attackRange) return;

        EffectManager.Instance?.PlayAttack(target.transform.position);
        AudioManager.Instance?.PlaySFX("SFX_Attack");
        target.TakeDamage(attackDamage);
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

    public bool IsInAttackRange(Unit target)
    {
        int dist = Mathf.Abs(GridPos.x - target.GridPos.x) + Mathf.Abs(GridPos.y - target.GridPos.y);
        if (dist > attackRange) return false;
        // 같은 행/열이면 벽 관통 여부 확인 (땅 원소 벽 등)
        return GridUtil.HasClearLine(GridPos, target.GridPos);
    }
}
