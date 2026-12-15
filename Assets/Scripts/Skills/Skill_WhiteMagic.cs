using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// E — 백마법
///   백모드 전환 + 마우스 위치를 중심으로 +자 5칸에 신성 지역 생성 (거리 무관)
///   강화 (게이지 100 = 완전 백) : +자 각 방향 2칸 확장 — 최대 9칸
///   쿨타임: 2턴  /  PreviewType: Point (마우스 위치 십자 미리보기 → 클릭 확정)
///   게이지: 백 방향 +25 (중립 50에서 2회면 강화 준비)
///
/// 신성 지역(HolyGround):
///   플레이어가 밟으면 HP +1 회복 후 소멸
///   적이 밟으면 데미지 1 후 소멸
/// </summary>
public class Skill_WhiteMagic : SkillBase
{
    // Point → 마우스로 위치를 선택한 뒤 클릭으로 확정 (십자 미리보기)
    public override SkillPreviewType PreviewType => SkillPreviewType.Point;
    private bool empoweredCast;

    protected override void ApplyCooldown()
    {
        if (!empoweredCast) base.ApplyCooldown();
    }

    private static readonly Vector2Int[] CardinalDirs =
    {
        Vector2Int.up, Vector2Int.down,
        Vector2Int.left, Vector2Int.right,
    };

    private void Awake()
    {
        skillName   = "백마법";
        description = "마우스 위치 중심 +자 5칸 신성 지역 생성 (강화 시 9칸)";
        maxCooldown = 2;
    }

    protected override bool OnUse(PlayerUnit caster, Vector2Int targetPos)
    {
        if (!(caster is BlackWhitePlayerUnit bw)) return false;

        // 1. 강화 여부 확인
        bool empowered = bw.WhiteEmpowered;

        // 2. targetPos 중심 +자 설치 (벽·범위 밖·기존 오브젝트 칸은 건너뜀)
        int placed = 0;
        foreach (var tile in GetPlacementTiles(targetPos, empowered))
            Place(tile, targetPos, ref placed, empowered);

        if (placed == 0)
        {
            // 실패 — 모드 전환·게이지·행동 소모 모두 없음
            GameUI.Instance?.ShowNotify("설치할 공간이 없습니다.", 0.8f);
            return false;
        }

        // 3. 설치 성공이 확정된 뒤에 백마법 모드 전환
        bw.SetMode(BlackWhitePlayerUnit.Mode.White);
        empoweredCast = empowered;

        if (empowered)
        {
            GameUI.Instance?.ShowNotify($"⬜ 백마법 강화 — 신성 지역 {placed}칸!", 1.5f);
            bw.OnEmpoweredSkillUsed(BlackWhitePlayerUnit.Mode.White);
        }
        else
        {
            GameUI.Instance?.ShowNotify($"⬜ 백마법 — 신성 지역 {placed}칸!", 1.0f);
            bw.AddGauge(BlackWhitePlayerUnit.Mode.White, BlackWhitePlayerUnit.GaugeStep);
        }

        return true;
    }

    public static IEnumerable<Tile> GetPlacementTiles(Vector2Int center, bool empowered)
    {
        Tile primary = GetPlacementTile(center);
        if (primary != null) yield return primary;

        int armLen = empowered ? 2 : 1;
        foreach (var dir in CardinalDirs)
        for (int step = 1; step <= armLen; step++)
        {
            Tile tile = GetPlacementTile(center + dir * step);
            if (tile != null) yield return tile;
        }
    }

    private static Tile GetPlacementTile(Vector2Int pos)
    {
        Tile tile = BoardManager.Instance.GetTile(pos);
        return tile != null && !tile.IsWall && FloorObjectManager.Instance?.GetAt(pos) == null ? tile : null;
    }

    private static void Place(Tile tile, Vector2Int center, ref int placed, bool empowered)
    {
        Vector2Int pos = tile.GridPos;
        FloorObject holy = FloorObjectManager.Instance?.Spawn(FloorObject.ObjectType.HolyGround, pos);
        if (holy == null) return;   // 매니저 부재·스폰 실패 — 설치 수에 포함하지 않음
        placed++;

        // 설치 시점에 이미 적이 있으면 즉시 발동 (밟은 것과 동일)
        if (tile.OccupiedUnit is EnemyUnit enemy && enemy.IsAlive)
            holy.TryActivate(enemy);
        else
        {
            int radius = Mathf.Abs(pos.x - center.x) + Mathf.Abs(pos.y - center.y);
            EffectManager.Instance?.PlayHolyGroundPlacement(holy, radius, empowered);
        }
    }
}
