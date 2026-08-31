using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 마나탄 — 마우스 방향을 4방향으로 스냅 후 직선 관통 발사.
/// 본체 탄환은 2데미지, 같은 턴에 순간이동했다면 출발 지점의 공간 잔상에서
/// 1데미지 관통탄을 추가 발사한다. 두 경로가 겹치면 같은 적에게 총 3데미지.
/// </summary>
public class Skill_ArcaneBlast : SkillBase
{
    public override SkillPreviewType PreviewType => SkillPreviewType.Directional;

    private void Awake()
    {
        skillName   = "마나탄";
        description = "직선 관통 2데미지. 순간이동 직후에는 공간 잔상에서 1데미지 탄환을 추가 발사합니다.";
        maxCooldown = 0;
    }

    protected override bool OnUse(PlayerUnit caster, Vector2Int targetPos)
    {
        Vector2Int dir = GridUtil.SnapToCardinal(targetPos - caster.GridPos);
        FirePenetratingLine(caster.GridPos, dir, caster.attackDamage * 2,
            new Color(0.95f, 0.82f, 0.22f), 16f, true);

        if (caster is ArcanePlayerUnit arcane && arcane.HasSpatialEcho)
        {
            FirePenetratingLine(arcane.SpatialEchoPos, dir, caster.attackDamage,
                new Color(0.50f, 0.82f, 1.00f), 18f, false);
            arcane.ConsumeSpatialEcho();
            GameUI.Instance?.ShowNotify("공간 잔상 연계 — 마나탄 추가 발사!", 1.1f);
        }

        return true;
    }

    private static void FirePenetratingLine(
        Vector2Int origin, Vector2Int dir, int damage, Color color, float speed, bool critical)
    {
        Vector3 from = BoardManager.Instance.GridToWorld(origin);
        Vector2Int edge = GridUtil.GetFarEdge(origin, dir);
        Vector3 to = BoardManager.Instance.GridToWorld(edge);
        List<EnemyUnit> targets = CollectEnemiesInLine(origin, dir);

        SkillProjectile.Fire(from, to, color, speed, onHit: () =>
        {
            if (targets.Count == 0)
                EffectManager.Instance?.PlayArcaneImpact(to, echo: !critical);
            foreach (EnemyUnit target in targets)
            {
                if (target == null || !target.IsAlive) continue;
                target.TakeDamage(damage, isCritical: critical);
                EffectManager.Instance?.PlayArcaneImpact(target.transform.position, echo: !critical);
            }
        });
    }

    private static List<EnemyUnit> CollectEnemiesInLine(Vector2Int origin, Vector2Int dir)
    {
        var targets = new List<EnemyUnit>();
        Vector2Int pos = origin + dir;

        while (BoardManager.Instance.IsInBounds(pos))
        {
            Tile tile = BoardManager.Instance.GetTile(pos);
            if (tile == null || tile.IsWall) break;
            if (tile.OccupiedUnit is EnemyUnit enemy)
                targets.Add(enemy);
            pos += dir;
        }

        return targets;
    }
}
