using UnityEngine;

/// <summary>
/// 플레이어 유닛 베이스
///
/// [턴 구조] 턴당 최대 2행동 — 이동 / 평타 / 스킬 각 1회씩 사용 가능
///   · 2행동 소진 → 원소변경을 제외한 전투 행동 종료
///   · 1행동 후 Space → 수동 턴 종료
/// </summary>
public abstract class PlayerUnit : Unit
{
    protected SkillBase skill1;
    protected SkillBase skill2;
    private int visualStage = 1;

    /// <summary>첫 턴 자동 갱신 직전의 자원으로, 재도전에서 새 플레이어에게 적용한다.</summary>
    internal sealed class MapEntryResources
    {
        private readonly System.Type playerType;
        private readonly (int Current, int Maximum) health;
        private readonly (int Q, int E) skillCooldowns;
        private readonly (int BurnDamage, int BurnTurns, bool Conductive) effects;
        private readonly System.Action<PlayerUnit> restoreCharacterResources;

        internal MapEntryResources(PlayerUnit player)
        {
            playerType = player.GetType();
            health = (player.currentHp, player.maxHp);
            skillCooldowns = (player.skill1?.currentCooldown ?? 0, player.skill2?.currentCooldown ?? 0);
            effects = player.GetComponent<StatusEffectHandler>()?.CaptureMapEntryEffects() ?? default;
            restoreCharacterResources = player.CaptureCharacterResources();
        }

        internal void ApplyTo(PlayerUnit player)
        {
            if (player.GetType() != playerType)
                throw new System.ArgumentException("Map entry resources belong to a different player class.", nameof(player));

            player.maxHp = health.Maximum;
            player.currentHp = health.Current;
            player.skill1?.RestoreMapEntryCooldown(skillCooldowns.Q);
            player.skill2?.RestoreMapEntryCooldown(skillCooldowns.E);
            restoreCharacterResources?.Invoke(player);
            player.GetComponent<StatusEffectHandler>()?.RestoreMapEntryEffects(effects);
            player.RefreshBoardSprite();
        }
    }

    internal MapEntryResources CaptureMapEntryResources() => new MapEntryResources(this);

    internal void RestoreMapEntryResources(MapEntryResources resources) => resources.ApplyTo(this);

    protected virtual System.Action<PlayerUnit> CaptureCharacterResources() => null;

    protected override void Awake()
    {
        base.Awake();
        attackRange = 2;
    }

    // ── 턴 행동 추적 ─────────────────────────────────────────────────────
    protected bool hasMovedThisTurn     = false;
    protected bool hasAttackedThisTurn  = false;
    protected bool hasUsedSkillThisTurn = false;

    /// <summary>이번 턴에 사용한 행동 수 (0~2)</summary>
    public int  ActionsUsed { get; protected set; } = 0;

    /// <summary>2행동 모두 소진. 자유 스킬과 턴 종료는 별도로 처리한다.</summary>
    public bool HasActedThisTurn  => ActionsUsed >= 2;

    public bool CanMove     => !hasMovedThisTurn     && ActionsUsed < 2;
    public bool CanAttack   => !hasAttackedThisTurn  && ActionsUsed < 2;
    internal bool HasMovedThisTurn => hasMovedThisTurn;
    internal bool HasAttackedThisTurn => hasAttackedThisTurn;
    internal bool HasUsedSkillThisTurn => hasUsedSkillThisTurn;
    public bool CanUseSkill => !hasUsedSkillThisTurn && ActionsUsed < 2;

    /// <summary>스킬이 요구하는 행동 슬롯이 이번 턴에 남아 있는지 확인.</summary>
    public bool CanUseActionForSkill(SkillBase skill)
    {
        if (skill == null) return false;
        if (skill.IsFree) return true;
        return skill.UsesMoveAction ? CanMove : CanUseSkill;
    }

    /// <summary>투사체 색상 — 캐릭터별 오버라이드</summary>
    protected virtual Color AttackColor => Color.white;
    protected virtual float AttackSpeed => 12f;
    protected virtual System.Action<Unit> CaptureBasicAttackImpact() => Attack;
    protected virtual Sprite[] BasicProjectileFrames => null;

    /// <summary>평타 도달 거리. 0 = 방향 직선 무제한, 1 = 인접 1칸 등</summary>
    public virtual int AttackReach => 0;

    // ── 턴 시작 시 행동 초기화 + 쿨타임 1 감소 ────────────────────────────
    public virtual void StartTurn()
    {
        hasMovedThisTurn     = false;
        hasAttackedThisTurn  = false;
        hasUsedSkillThisTurn = false;
        ActionsUsed          = 0;

        // 쿨타임은 행동이 아닌 턴 단위로 감소
        skill1?.ReduceCooldown(1);
        skill2?.ReduceCooldown(1);
    }

    // ── 이동 ─────────────────────────────────────────────────────────────
    public bool TryMove(Vector2Int direction)
    {
        if (!CanMove || GameManager.IsResolvingVictory || !IsAlive) return false;
        if (Mathf.Abs(direction.x) + Mathf.Abs(direction.y) != 1) return false;

        Vector2Int target = GridPos + direction;
        Tile targetTile = BoardManager.Instance.GetTile(target);
        if (targetTile == null || targetTile.IsOccupied || targetTile.IsWall) return false;

        PlaceOnBoard(target);
        hasMovedThisTurn = true;
        ActionsUsed++;
        AudioManager.Instance?.PlaySFX("SFX_Move");
        return true;
    }

    public EnemyUnit GetDirectionalAttackTarget(Vector2Int direction) =>
        GridUtil.FindFirstEnemyInDir(GridPos, direction, AttackReach);

    public bool TryAttackToward(Vector2Int targetPos)
    {
        if (!CanAttack || GameManager.IsResolvingVictory || !IsAlive || targetPos == GridPos) return false;
        if (!LaunchBasicAttack(targetPos)) return false;
        hasAttackedThisTurn = true;
        ActionsUsed++;
        OnBasicAttackCommitted();
        return true;
    }

    protected virtual void OnBasicAttackCommitted() { }

    protected virtual bool LaunchBasicAttack(Vector2Int targetPos)
    {
        Vector2Int dir = GridUtil.SnapToCardinal(targetPos - GridPos);
        EnemyUnit enemy = GetDirectionalAttackTarget(dir);
        if (enemy == null) return false;

        Vector3 from = BoardManager.Instance.GridToWorld(GridPos);
        Vector3 to = BoardManager.Instance.GridToWorld(enemy.GridPos);
        var applyImpact = CaptureBasicAttackImpact();

        Color color = AttackColor;
        SkillProjectile.Fire(from, to, color, AttackSpeed, onHit: () =>
        {
            if (enemy != null && enemy.IsAlive)
                applyImpact(enemy);
            else
                EffectManager.Instance?.PlayProjectileFade(to, color);
        }, frames: BasicProjectileFrames);

        return true;
    }

    // ── 스킬 ─────────────────────────────────────────────────────────────
    public bool TryUseSkill(int skillIndex, Vector2Int targetPos)
    {
        if (GameManager.IsResolvingVictory || !IsAlive) return false;
        SkillBase skill = skillIndex == 1 ? skill1 : skill2;
        if (skill == null || !skill.CanUse()) return false;

        // 자유 스킬(E 원소변경 등): 행동 슬롯 소모 없이 즉시 사용
        if (skill.IsFree)
        {
            bool freeSuccess = skill.Use(this, targetPos);
            if (freeSuccess) PresentSkillUse(skill, skillIndex);
            return freeSuccess;
        }

        if (!CanUseActionForSkill(skill)) return false;

        // OnUse가 false 반환(타겟 무효 등)이면 행동 소모 없이 실패
        bool success = skill.Use(this, targetPos);
        if (!success) return false;

        PresentSkillUse(skill, skillIndex);
        if (skill.UsesMoveAction)
            hasMovedThisTurn = true;
        else
            hasUsedSkillThisTurn = true;
        ActionsUsed++;
        return true;
    }

    protected void PresentSkillUse(SkillBase skill, int skillIndex)
    {
        string cue = skill switch
        {
            Skill_ElementPlace when this is ElementalPlayerUnit elemental => $"SFX_Cast_{elemental.CurrentElement}",
            Skill_ElementChange when this is ElementalPlayerUnit elemental => $"SFX_Attune_{elemental.CurrentElement}",
            Skill_BlackMagic => "SFX_Cast_BlackMagic",
            Skill_WhiteMagic => "SFX_Cast_WhiteMagic",
            Skill_Teleport => "SFX_Cast_Teleport",
            Skill_ArcaneBlast => "SFX_Cast_ArcaneBlast",
            _ => skillIndex == 1 ? "SFX_Skill_Q" : "SFX_Skill_E"
        };
        AudioManager.Instance?.PlaySFX(cue);
        if (skill is not (Skill_ElementPlace or Skill_ElementChange))
            EffectManager.Instance?.PlaySkillCast(transform.position, skill);
    }

    public SkillBase GetSkill(int index) => index == 1 ? skill1 : skill2;

    public void SetVisualStage(int stage)
    {
        visualStage = Mathf.Max(1, stage);
        RefreshBoardSprite();
    }

    private void RefreshBoardSprite()
    {
        UnitSpriteCache.ConfigurePlayerBoardVisual(gameObject, visualStage, currentHp);
    }

    protected override void OnHpChanged()
    {
        RefreshBoardSprite();
        GameUI.Instance?.Refresh();
    }
}
