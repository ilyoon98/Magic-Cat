using UnityEngine;

/// <summary>
/// 3스테이지 — 비전마법사
/// 평타: 직선 방향 금빛 투사체 (TryAttackToward가 처리)
/// 스킬1 [Q]: 순간이동 — 최대 3칸, 충전 최대 2회 (플레이어 턴 2회마다 자동 충전)
/// 스킬2 [E]: 마나탄 — 직선 관통 2데미지
/// 연계: 순간이동 출발 지점에 공간 잔상을 남기고, 같은 턴 마나탄 사용 시
///       잔상에서도 직선 관통 1데미지 마나탄을 추가 발사
/// </summary>
public class ArcanePlayerUnit : PlayerUnit
{
    private bool spatialEchoActive;
    private Vector2Int spatialEchoPos;

    public bool HasSpatialEcho => spatialEchoActive;
    public Vector2Int SpatialEchoPos => spatialEchoPos;

    protected override Color AttackColor  => new Color(0.9f, 0.85f, 0.3f); // 금색
    protected override float AttackSpeed  => 14f;

    protected override void Awake()
    {
        base.Awake();
        attackRange = 999; // 사거리 무제한 (TryAttackToward가 방향 탐색 처리)
        skill1 = gameObject.AddComponent<Skill_Teleport>();
        skill2 = gameObject.AddComponent<Skill_ArcaneBlast>();
    }

    /// <summary>턴 시작: 순간이동 충전 회복 판정 (2턴마다 1회)</summary>
    public override void StartTurn()
    {
        base.StartTurn();
        spatialEchoActive = false;
        if (skill1 is Skill_Teleport teleport)
            teleport.OnPlayerTurnStart();
    }

    public void CreateSpatialEcho(Vector2Int origin)
    {
        spatialEchoPos = origin;
        spatialEchoActive = true;
    }

    public void ConsumeSpatialEcho()
    {
        spatialEchoActive = false;
    }

    public void RefillTeleportForNewMap()
    {
        if (skill1 is Skill_Teleport teleport)
            teleport.RefillForNewMap();
    }

    /// <summary>비전 평타 — 투사체는 TryAttackToward가 발사, 여기선 데미지만 처리</summary>
    public override void Attack(Unit target)
    {
        if (target == null || !target.IsAlive) return;
        target.TakeDamage(attackDamage);
    }
}
