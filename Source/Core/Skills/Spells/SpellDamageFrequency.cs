using System.Collections.Generic;

namespace Cultiway.Core.Skills.Spells;

internal enum SpellDamageFrequency { Legacy, First, FirstPerTarget, Every }

/// <summary>一轮前招共用的实伤记录。先确认事件资格，再尝试接招。</summary>
internal sealed class SpellDamageGate(SpellDamageFrequency frequency)
{
    private bool seen;
    private HashSet<(SpellSubject Subject, long Target)> targets;

    internal bool Accept(in SpellEvent result)
    {
        if (!IsDamage(result)) return false;
        if (frequency == SpellDamageFrequency.FirstPerTarget)
            return (targets ??= new()).Add((result.Subject, result.Target));
        if (frequency == SpellDamageFrequency.Every || !seen)
        {
            seen = true;
            return true;
        }
        return false;
    }

    /// <summary>首伤与逐目标首伤保持已经消费的额度，逐笔触发无需恢复计数。</summary>
    internal void Capture(System.Func<SpellFlightArchive.Trigger> add, System.Func<long, long> identity)
    {
        if (frequency == SpellDamageFrequency.First && seen) add().Hit = true;
        if (targets == null) return;
        foreach (var pair in targets)
        {
            var record = add();
            record.Hit = true;
            record.Subject = pair.Subject;
            record.Target = pair.Subject == SpellSubject.Actor ? identity(pair.Target) : pair.Target;
        }
    }

    internal void Restore(SpellFlightArchive.Trigger item, System.Func<long, long> resolve)
    {
        seen = true;
        if (frequency == SpellDamageFrequency.FirstPerTarget)
            (targets ??= new()).Add((item.Subject, item.Subject == SpellSubject.Actor ? resolve(item.Target) : item.Target));
    }

    internal static bool IsDamage(SpellEvent result) => result.Kind == SpellEventKind.Damage &&
        result.Amount > 0f && result.Target > 0 && result.Subject is SpellSubject.Actor or SpellSubject.Object;
}
