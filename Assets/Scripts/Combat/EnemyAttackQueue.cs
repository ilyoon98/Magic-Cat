using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>턴 진행이 기다리는 적의 타격. 전장을 떠난 적의 보류된 타격도 함께 정리한다.</summary>
internal static class EnemyAttackQueue
{
    private sealed class Impact
    {
        internal readonly EnemyUnit Owner;
        internal Impact(EnemyUnit owner) => Owner = owner;
    }

    private static readonly HashSet<Impact> Pending = new();
    internal static bool HasPending => Pending.Count > 0;

    internal static bool HasPendingFor(EnemyUnit owner)
    {
        foreach (Impact impact in Pending)
            if (impact.Owner == owner) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void CancelAll() => Pending.Clear();

    internal static void Cancel(EnemyUnit owner) => Pending.RemoveWhere(impact => impact.Owner == owner);

    internal static void Schedule(EnemyUnit owner, Unit target, int amount, float delay, Vector3? origin)
    {
        if (target == null || !target.IsAlive) return;
        Schedule(owner, delay, () =>
        {
            if (target == null || !target.IsAlive) return;
            owner.PresentQueuedAttackImpact(target.transform.position);
            if (target is PlayerUnit)
                target.TakeImpact(amount, new CombatHitSource(owner, origin: origin));
            else
                target.TakeDamage(amount);
        });
    }

    internal static void Schedule(EnemyUnit owner, float delay, Action resolve)
    {
        if (!owner.isActiveAndEnabled) return;
        var impact = new Impact(owner);
        Pending.Add(impact);
        owner.StartCoroutine(Resolve(impact, delay, resolve));
    }

    private static IEnumerator Resolve(Impact impact, float delay, Action resolve)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (Pending.Remove(impact)) resolve();
    }
}
