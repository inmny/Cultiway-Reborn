using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Components;

/// <summary>一次有固定路线的出剑。阵体只安排起点、路线和回到哪个阵位。</summary>
public struct ArtifactBladePassage : IComponent
{
    internal SpellFlightSegment Path;
    internal Vector2 Center;
    internal Vector2 Direction;
    internal Vector2 DepartureVelocity;
    internal float Started, Duration, Approach, Departure, ContactHeight;
    internal bool Returning, EndOfSweep;

    public readonly Vector3 Origin => Path.From;
    public readonly Vector3 Destination => Path.To;
}
