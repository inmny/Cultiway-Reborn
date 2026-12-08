using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>雷路的时钟。每轮分配四个时间片，某片可以同时走过多条支路。</summary>
internal static class GroundCadenceV4
{
    internal const float Interval = .16f;
    internal const int BeatsPerSweep = 4, Sweeps = 4, Branches = 12;
    private const float TargetInterval = .45f;

    internal static int Beat(float at) => Mathf.FloorToInt((at + .0001f) / Interval);

    internal static float Time(int beat) => beat * Interval;

    internal static int Section(int beat) => beat % BeatsPerSweep;

    internal static bool InBudget(int beat) => beat < BeatsPerSweep * Sweeps;

    internal static bool CanStrike(int beat, int last, int count) => count == 0 || count < Sweeps &&
        beat / BeatsPerSweep != last / BeatsPerSweep && Time(beat - last) >= TargetInterval;

    /// <summary>同一时钟可以沿狭带推进，也可以从落点向四周推进。</summary>
    internal static int Section(in SpellVolume area, Vector2 point)
    {
        Vector2 delta = point - (Vector2)area.Centre;
        float along = Vector2.Dot(delta, area.Forward) / area.Half.y;
        float progress;
        if (area.Round)
        {
            float side = Vector2.Dot(delta, Vector2.Perpendicular(area.Forward)) / area.Half.x;
            progress = Mathf.Sqrt(along * along + side * side);
        }
        else progress = .5f + .5f * along;
        return Mathf.Clamp(Mathf.FloorToInt(progress * BeatsPerSweep), 0, BeatsPerSweep - 1);
    }
}
