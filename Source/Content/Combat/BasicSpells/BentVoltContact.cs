using System.Collections.Generic;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>按发生顺序扫过实际折线，并和原版墙格、屏障及目标身位比较。</summary>
internal static partial class BentVoltCast
{

    internal static long FirstBody(in AbilityCapsule first, in AbilityCapsule last,
        List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previousBodies,
        float frameStart, float frameEnd, float limit, out float earliest, out Vector3 contact)
    {
        earliest = 1f;
        contact = default;
        long victim = 0;
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out var previous)) previous = current;
            if (!AbilityPairSweep.FindWithin(first, last, previous.At(current, frameStart), previous.At(current, frameEnd),
                    0f, earliest, limit, out float fraction, out Vector3 point, out _) ||
                fraction == earliest && victim != 0 && body.Id >= victim) continue;
            earliest = fraction;
            victim = body.Id;
            contact = point;
        }
        return victim;
    }
}
