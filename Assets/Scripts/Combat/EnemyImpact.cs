using UnityEngine;

/// <summary>피해 판정이 끝난 뒤, 숫자·표시말·효과음이 공유하는 한 번의 적중 정보.</summary>
internal readonly struct EnemyImpact
{
    internal enum Tier { Light, Heavy, Finish }
    internal readonly Tier Strength;
    internal readonly Color Tint;
    internal readonly Vector2 Direction;
    internal bool Heavy => Strength != Tier.Light;
    internal bool Lethal => Strength == Tier.Finish;
    internal float Stop => Lethal ? .110f : Heavy ? .080f : .025f;
    // 시안에서 한 칸은 96px, 화면 높이는 360px.
    internal float Recoil => (Lethal ? 26f : Heavy ? 20f : 8f) / 96f;
    internal float Shake => (Lethal ? 5f : Heavy ? 4f : 1f) / 360f;
    internal string Cue => Lethal ? "SFX_Impact_Finish" : Heavy ? "SFX_Impact_Heavy" : "SFX_Impact_Light";

    internal EnemyImpact(Vector3 position, bool heavy, bool lethal, ElementalPlayerUnit.Element? element)
    {
        Strength = lethal ? Tier.Finish : heavy ? Tier.Heavy : Tier.Light;
        Tint = element.HasValue ? ElementalPlayerUnit.ElementColor(element.Value)
            : heavy || lethal ? new Color32(255, 186, 72, 255) : new Color32(85, 255, 217, 255);
        var player = TurnManager.Instance?.GetPlayer();
        Vector2 delta = player != null ? position - player.transform.position : Vector3.right;
        Direction = delta.sqrMagnitude > .001f ? delta.normalized : Vector2.right;
    }
}
