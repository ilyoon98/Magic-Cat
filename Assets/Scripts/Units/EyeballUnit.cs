using UnityEngine;

/// <summary>
/// 아이볼 (레인저) — INDEX 7
///
/// 원거리 AI. attackRange는 Enemy.csv의 ATTackRange 값을 따른다 (현재 4).
///
/// [AI 행동 우선순위]
///   1. 공격 준비 완료 → 공격 실행
///   2. 플레이어가 attackRange 안 + 시야(직선) 확보 → 공격 준비
///   3. 플레이어가 사거리 밖 → BFS 1칸 이동
///
/// 기본 EnemyUnit AI와 동일하지만,
/// IsInAttackRange(→ Unit.GetAttackableTiles)가 상하좌우 직선 + 벽·유닛 차단을
/// 모두 처리하므로 그대로 상속.
/// </summary>
public class EyeballUnit : EnemyUnit
{
    protected override void Awake() { base.Awake(); }

    // 기본 ExecuteNormalTurn 그대로 사용
    // attackRange=3이 CSV에서 설정되므로 별도 override 불필요
}
