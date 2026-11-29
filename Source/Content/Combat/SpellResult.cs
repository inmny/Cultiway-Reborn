using System;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>可用于接续的实际战斗结果。</summary>
public enum SpellResultKind
{
    Damage, GroundContact, PullFinished, WaterReached, Arrived, Healed, Intercepted, StatusCleared, SpiritDrained, Frozen
}

internal enum SpellFrontContact { Waiting, Reached, Blocked }

/// <summary>一次已确认的战斗结果及其发生位置。</summary>
internal readonly struct SpellResult(SpellResultKind kind, Vector2 point, Vector2 direction, double time,
    int group, long target, float amount, Func<Vector2, SpellFrontContact> frontContact, float height)
{
    internal readonly SpellResultKind Kind = kind;
    internal readonly Vector2 Point = point, Direction = direction;
    internal readonly double Time = time;
    internal readonly int Group = group;
    internal readonly long Target = target;
    internal readonly float Amount = amount;
    internal readonly float Height = height;
    internal readonly Func<Vector2, SpellFrontContact> FrontContact = frontContact;
}
