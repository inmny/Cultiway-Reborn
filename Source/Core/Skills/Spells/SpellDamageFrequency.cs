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

    internal static bool IsDamage(SpellEvent result) => result.Kind == SpellEventKind.Damage &&
        result.Amount > 0f && result.Target > 0 && result.Subject is SpellSubject.Actor or SpellSubject.Object;
}
