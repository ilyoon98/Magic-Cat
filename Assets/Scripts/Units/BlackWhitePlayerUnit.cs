using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 2스테이지 — 흑백마법사 (토끼 수인)
///
/// [모드 시스템]
///   Q → 흑마법 모드 전환 + 직선 관통 데미지 (강화: 흑 게이지 100%)
///   E → 백마법 모드 전환 + 신성 지역 생성  (강화: 백 게이지 100%)
///
/// [평타 모드별 효과]
///   기본 : 무제한 사거리 단일 타격 (PlayerUnit 기본값, AttackReach=0)
///   흑모드: 처치 시 인접한 적에게 데미지 튕김 (ChainKill)
///   백모드: 클릭한 적 단일 타격 (방향/장애물 무시)
///
/// [흑백 게이지] — 단일 축 (0 = 완전 흑 / 50 = 중립 / 100 = 완전 백), 초기 50
///   이동 : Q 사용 or 흑모드 평타 → Gauge -25   /   E 사용 or 백모드 평타 → Gauge +25
///   양 끝 : Gauge<=0 → 흑 강화 준비, Gauge>=100 → 백 강화 준비 (중립에서 2회 소요)
///   강화 후: 양쪽 쿨타임 초기화 + 게이지 50 리셋
/// </summary>
public class BlackWhitePlayerUnit : PlayerUnit
{
    public enum Mode { None, Black, White }

    // ── 모드 & 게이지 ─────────────────────────────────────────────────────
    public Mode CurrentMode { get; private set; } = Mode.None;

    /// <summary>0 = 완전 흑 (BlackEmpowered), 100 = 완전 백 (WhiteEmpowered), 초기 50</summary>
    public float Gauge { get; private set; } = 50f;

    protected override System.Action<PlayerUnit> CaptureCharacterResources()
    {
        Mode mode = CurrentMode;
        float gauge = Gauge;
        return player =>
        {
            var blackWhite = (BlackWhitePlayerUnit)player;
            blackWhite.CurrentMode = mode;
            blackWhite.Gauge = gauge;
        };
    }

    /// <summary>스킬·평타 1회당 게이지 이동량. 중립(50)에서 양 끝까지 2회가 걸린다.</summary>
    public const float GaugeStep = 25f;

    public bool BlackEmpowered => Gauge <= 0f;
    public bool WhiteEmpowered => Gauge >= 100f;

    /// <summary>투사체 비행 중 — true 동안 PlayerInputController가 행동 입력을 차단</summary>
    public bool IsProjectilePending { get; private set; } = false;

    // ── 공격 색상 ─────────────────────────────────────────────────────────
    protected override Color AttackColor => CurrentMode switch
    {
        Mode.Black => new Color(0.5f, 0.2f, 0.9f),  // 보라
        Mode.White => new Color(0.9f, 0.9f, 1.0f),  // 흰빛
        _          => new Color(0.7f, 0.7f, 0.8f),  // 회색(기본)
    };

    protected override void Awake()
    {
        base.Awake();
        skill1 = gameObject.AddComponent<Skill_BlackMagic>();
        skill2 = gameObject.AddComponent<Skill_WhiteMagic>();
    }

    public override void StartTurn()
    {
        base.StartTurn();
        // 발사체 코루틴이 착탄 전에 소멸하면 onHit가 호출되지 않아 플래그가 남는다.
        // 턴 시작마다 해제해 입력이 영구 차단되는 것을 막는다.
        IsProjectilePending = false;
    }

    // ── 평타 오버라이드 ──────────────────────────────────────────────────
    protected override bool LaunchBasicAttack(Vector2Int targetPos) => CurrentMode switch
        {
            Mode.Black => AttackBlackMode(targetPos),
            Mode.White => AttackWhiteMode(targetPos),
            _          => AttackDefaultMode(targetPos),
        };

    protected override void OnBasicAttackCommitted() => GameUI.Instance?.Refresh();

    // ── 기본 평타: 무제한 사거리 단일 타격 ──────────────────────────────
    private bool AttackDefaultMode(Vector2Int targetPos)
    {
        Vector2Int dir   = GridUtil.SnapToCardinal(targetPos - GridPos);
        EnemyUnit  enemy = GetDirectionalAttackTarget(dir);
        if (enemy == null) return false;

        Vector3 from = BoardManager.Instance.GridToWorld(GridPos);
        Vector3 to   = BoardManager.Instance.GridToWorld(enemy.GridPos);

        EnemyUnit captured = enemy;
        BlackWhitePlayerUnit self = this;
        IsProjectilePending = true;
        SkillProjectile.Fire(from, to, AttackColor, AttackSpeed, onHit: () =>
        {
            self.IsProjectilePending = false;
            if (captured == null || !captured.IsAlive) return;
            // Unit.Attack() 의 거리 체크(attackRange=1)를 우회, 직접 데미지
            captured.TakeDamage(self.attackDamage);
        }, frames: EffectManager.EclipseProjectile(Mode.None));
        return true;
    }

    // ── 흑마법 평타: 처치 시 인접 적에게 튕김 ───────────────────────────
    private bool AttackBlackMode(Vector2Int targetPos)
    {
        Vector2Int dir   = GridUtil.SnapToCardinal(targetPos - GridPos);
        EnemyUnit  enemy = GetDirectionalAttackTarget(dir);
        if (enemy == null) return false;

        Vector3 from = BoardManager.Instance.GridToWorld(GridPos);
        Vector3 to   = BoardManager.Instance.GridToWorld(enemy.GridPos);

        EnemyUnit captured = enemy;
        BlackWhitePlayerUnit self = this;

        IsProjectilePending = true;
        SkillProjectile.Fire(from, to, AttackColor, AttackSpeed, onHit: () =>
        {
            self.IsProjectilePending = false;
            if (captured == null || !captured.IsAlive) return;

            // 체인 순서 보장: OnDeath의 즉시 분열을 억제하고 체인 이후 분열
            EffectManager.Instance?.PlayEclipseImpact(to, dark: true);
            captured.PrepareForChainKill();
            captured.TakeDamage(self.attackDamage);

            if (!captured.IsAlive)
            {
                // 처치 시 인접 적에게 튕김 → 이후 분열 (SmallSlime이 체인에 맞지 않음)
                self.ChainKillSplash(captured.GridPos);
                captured.OnAfterChainKill();
            }
            else
            {
                captured.CancelChainKillPrep(); // 생존 시 플래그 롤백
            }
        }, frames: EffectManager.EclipseProjectile(Mode.Black));

        // 게이지 이동 (흑 방향)
        AddGauge(Mode.Black, GaugeStep);
        return true;
    }

    /// <summary>처치한 위치 주변 4칸의 살아있는 적에게 평타 데미지 (연쇄 1회만)</summary>
    private void ChainKillSplash(Vector2Int origin)
    {
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        bool splashed = false;
        foreach (var dir in dirs)
        {
            var tile = BoardManager.Instance.GetTile(origin + dir);
            if (tile == null) continue;
            if (tile.OccupiedUnit is EnemyUnit adj && adj.IsAlive)
            {
                EffectManager.Instance?.PlayEclipseChain(BoardManager.Instance.GridToWorld(origin),
                    BoardManager.Instance.GridToWorld(origin + dir));
                adj.TakeDamage(attackDamage); // 원본 평타 데미지와 동일, 추가 연쇄 없음
                splashed = true;
            }
        }
        if (splashed)
        {
            AudioManager.Instance?.PlaySFX("SFX_MoonChain");
            GameUI.Instance?.ShowNotify("⛓ 흑마법 처치 — 연쇄!", 1.0f);
        }
    }

    // ── 백마법 평타: 지정한 적 단일 타격 (장애물 무시, 거리 무관) ──────────
    private bool AttackWhiteMode(Vector2Int targetPos)
    {
        var tile = BoardManager.Instance.GetTile(targetPos);
        if (tile == null) return false;

        // 입력 레이어(PlayerInputController)가 적 타일만 선택하게 막고 있다.
        // 여기서도 같은 계약을 지켜, 빈 칸 발사로 행동을 낭비하지 않게 한다.
        if (!(tile.OccupiedUnit is EnemyUnit target) || !target.IsAlive) return false;

        Vector3 from = BoardManager.Instance.GridToWorld(GridPos);
        Vector3 to   = BoardManager.Instance.GridToWorld(targetPos);

        EffectManager.Instance?.MarkWhiteTarget(to, Vector3.Distance(from, to) / AttackSpeed);
        EnemyUnit captured = target;
        BlackWhitePlayerUnit self = this;

        IsProjectilePending = true;
        SkillProjectile.Fire(from, to, AttackColor, AttackSpeed, onHit: () =>
        {
            self.IsProjectilePending = false;
            if (captured == null || !captured.IsAlive) return;
            // Unit.Attack() 의 거리 체크(attackRange=1)를 우회, 직접 데미지 (백마법은 거리 무제한)
            EffectManager.Instance?.PlayEclipseImpact(to, dark: false);
            captured.TakeDamage(self.attackDamage);
        }, frames: EffectManager.EclipseProjectile(Mode.White));

        // 게이지 이동 (백 방향)
        AddGauge(Mode.White, GaugeStep);
        return true;
    }

    // ── 모드 전환 ────────────────────────────────────────────────────────
    public void SetMode(Mode mode)
    {
        CurrentMode = mode;
        GameUI.Instance?.Refresh();
        Debug.Log($"[흑백마법사] 모드 → {mode}");
    }

    // ── 게이지 관리 ──────────────────────────────────────────────────────
    /// <summary>
    /// 흑 모드 → Gauge 감소 (0 방향), 백 모드 → Gauge 증가 (100 방향).
    /// 0 이하: 흑 강화 준비, 100 이상: 백 강화 준비.
    /// </summary>
    public void AddGauge(Mode mode, float amount)
    {
        if (mode == Mode.Black)
        {
            Gauge = Mathf.Max(0f, Gauge - amount);
            if (Gauge <= 0f)
                GameUI.Instance?.ShowNotify("흑마법 강화 준비  ·  최대 3줄 관통", 1.2f);
        }
        else if (mode == Mode.White)
        {
            Gauge = Mathf.Min(100f, Gauge + amount);
            if (Gauge >= 100f)
                GameUI.Instance?.ShowNotify("백마법 강화 준비  ·  신성 지역 최대 9칸", 1.2f);
        }
        GameUI.Instance?.Refresh();
    }

    /// <summary>강화 스킬 사용 후 게이지 리셋 + 양쪽 스킬 쿨타임 초기화.</summary>
    public void OnEmpoweredSkillUsed(Mode empoweredMode)
    {
        Gauge = 50f;

        skill1?.ReduceCooldown(99); // 강제 0으로
        skill2?.ReduceCooldown(99);

        GameUI.Instance?.Refresh();
        Debug.Log($"[흑백마법사] 강화 발동 ({empoweredMode}) — 게이지·쿨타임 리셋");
    }

}
