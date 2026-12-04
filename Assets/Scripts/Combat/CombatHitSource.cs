using UnityEngine;

internal readonly struct CombatHitSource
{
    internal EnemyUnit Attacker { get; }
    internal Vector3? Origin { get; }
    internal string Key { get; }
    internal string Label => GetDisplayName(Key);

    internal static string GetEnemyName(EnemyUnit enemy) => enemy.EnemyIndex == 5 ? "작은 슬라임"
        : GetDisplayName(Unit.NormalizePlayerKillerKey(enemy.name));

    internal CombatHitSource(EnemyUnit attacker, string key = null, Vector3? origin = null)
    {
        Attacker = attacker;
        Origin = origin ?? (attacker != null ? attacker.transform.position : (Vector3?)null);
        Key = Unit.NormalizePlayerKillerKey(key ?? (attacker != null ? attacker.name : null));
    }

    internal static string GetDisplayName(string key) => key switch
    {
        "Goblin" => "고블린",
        "Orc" => "오크",
        "Centaur" => "켄타우로스",
        "BriarHound" => "가시 사냥개",
        "Slime" => "슬라임",
        "Eyeball" => "아이볼",
        "ShadowHand" => "그림자 손",
        "Golem" => "골렘",
        "EclipseMarten" => "월식 담비",
        "StarMoth" => "별나방",
        "Doppelganger" => "도플갱어",
        "Archmage" => "대마법사",
        "ChronoOwl" => "시계 부엉이",
        "Trap" => "함정",
        "Burn" => "화상",
        "WallLaunch" => "벽 충돌",
        null or "" => "원인 미상",
        _ => key
    };
}
