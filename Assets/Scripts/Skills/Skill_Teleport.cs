using UnityEngine;

/// <summary>
/// 순간이동 — 최대 3칸 내 빈 칸으로 순간이동
/// 충전 기반: 최대 2회, 플레이어 턴 2회마다 1회 자동 충전
/// </summary>
public class Skill_Teleport : SkillBase
{
    public int maxCharges    = 2;
    internal const int DefaultRange = 3;
    public int teleportRange = DefaultRange;
    public int rechargeEveryNTurns = 2;

    private int charges;
    private int turnsSinceLastRecharge;

    internal (int Charges, int RechargeTurns) CaptureMapEntryCharges() => (charges, turnsSinceLastRecharge);

    internal void RestoreMapEntryCharges((int Charges, int RechargeTurns) state)
    {
        charges = state.Charges;
        turnsSinceLastRecharge = state.RechargeTurns;
    }

    public int Charges => charges;

    public override SkillPreviewType PreviewType => SkillPreviewType.Teleport;
    public override bool UsesMoveAction => true;

    private void Awake()
    {
        skillName   = "순간이동";
        description = $"최대 {teleportRange}칸 내 빈 칸으로 순간이동 (최대 {maxCharges}회, 턴 {rechargeEveryNTurns}회마다 자동 충전)";
        maxCooldown = 0; // 충전 방식 — cooldown 미사용
        charges     = maxCharges;
    }

    // 충전 방식이므로 CanUse는 charges 기준
    public override bool CanUse()
    {
        if (CheatManager.Instance != null && CheatManager.Instance.ZeroCooldown) return true;
        return charges > 0;
    }

    public override string GetTargetError(PlayerUnit caster, Tile tile)
    {
        if (tile == null) return "이동 불가한 타일입니다";
        int dist = Mathf.Abs(caster.GridPos.x - tile.GridPos.x)
                 + Mathf.Abs(caster.GridPos.y - tile.GridPos.y);

        if (dist == 0 || dist > teleportRange) return "순간이동 범위 밖입니다";
        return tile.IsOccupied || tile.IsWall ? "이동 불가한 타일입니다" : null;
    }

    protected override bool OnUse(PlayerUnit caster, Vector2Int targetPos)
    {
        string error = GetTargetError(caster, BoardManager.Instance.GetTile(targetPos));
        if (error != null)
        {
            GameUI.Instance?.ShowNotify(error, 0.7f);
            return false;
        }

        Vector2Int origin = caster.GridPos;
        Vector3 originWorld = BoardManager.Instance.GridToWorld(origin);
        Vector3 destinationWorld = BoardManager.Instance.GridToWorld(targetPos);
        var sourceRenderer = caster.GetComponent<SpriteRenderer>();
        // TeleportTo starts the arrival animation immediately, shrinking the caster on its first frame.
        Vector3 departureScale = caster.transform.localScale;
        EffectManager.Instance?.PlayTeleport(
            originWorld, destinationWorld, sourceRenderer, departureScale);

        var sparks = GameUI.Instance?.particles;
        if (sparks != null)
        {
            sparks.World(originWorld + Vector3.down * .32f,StarLayout.Tints[1],20,true);
            for (int i=1;i<6;i++)
                sparks.World(Vector3.Lerp(originWorld,destinationWorld,i/6f),StarLayout.Tints[2],4,false,i*.021f);
            sparks.World(destinationWorld + Vector3.down * .32f,StarLayout.Mint,22,true,.12f);
        }
        charges--;
        caster.TeleportTo(targetPos);

        if (caster.IsAlive && caster is ArcanePlayerUnit arcane)
            arcane.CreateSpatialEcho(origin, departureScale);

        return true;
    }

    /// <summary>
    /// 턴 시작 시 ArcanePlayerUnit.StartTurn()에서 호출.
    /// 플레이어 턴 rechargeEveryNTurns회마다 충전 1회를 회복한다.
    /// </summary>
    public void OnPlayerTurnStart()
    {
        if (charges >= maxCharges) return;

        turnsSinceLastRecharge++;
        if (turnsSinceLastRecharge < rechargeEveryNTurns) return;

        turnsSinceLastRecharge = 0;
        charges++;
        Debug.Log($"[순간이동] 충전 {charges}/{maxCharges}");
    }

    // currentCooldown은 항상 0으로 유지 (PortraitPanel 쿨타임 표시 우회)
    public int GetDisplayCharges() => charges;

    /// <summary>
    /// 새 맵에 진입할 때 충전을 최대치로 되돌린다.
    /// 같은 스테이지의 다음 맵에서는 플레이어 오브젝트를 재사용하므로 Awake만으로는
    /// 기획상의 "맵 시작 시 완전 충전"을 보장할 수 없다.
    /// </summary>
    public void RefillForNewMap()
    {
        charges = maxCharges;
        turnsSinceLastRecharge = 0;
    }
}
