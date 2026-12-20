using Cultiway.Content.Components;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

internal static partial class ArtifactSpatialAttackExecution
{
    /// <summary>真实器身和投影沿用同一条入射、平飞、抬升曲线。</summary>
    internal static ArtifactBladePassage Passage(in SpellFlightSegment path, Vector2 center, Vector2 direction,
        Vector2 departureVelocity, Vector2 target, float height, float now, float duration)
    {
        float contact = Vector2.Dot(target - (Vector2)path.From, direction) /
            Mathf.Max(.01f, Vector2.Distance(path.From, path.To));
        return new ArtifactBladePassage
        {
            Path = path, Center = center, Direction = direction, DepartureVelocity = departureVelocity,
            Started = now, Duration = duration, ContactHeight = height,
            Approach = Mathf.Clamp(contact, .04f, .18f), Departure = Mathf.Clamp(contact, .78f, .95f),
        };
    }

    internal static void ReleasePassage(Entity flight, ArtifactBladePassage path, long source, long target)
    {
        flight.GetComponent<SkillHitMemory>().TargetIds.Clear();
        flight.AddComponent(path);
        ArtifactCombatDrawing.ReleaseBlade(flight, path.Direction, source: source, target: target, newPassage: true);
    }

    internal static void WritePassagePose(Entity flight, in ArtifactFlightGeometry geometry, Vector3 position,
        float size, float opacity, float deltaTime, bool active, bool closing, bool resting,
        ref Vector2 direction, ref float pitch)
    {
        Vector3 previous = flight.GetComponent<Position>().value;
        Vector3 change = position - previous;
        Vector2 goal = closing ? ArtifactSpatialMotionTools.DirectionTo(previous, position, direction) : active
            ? ArtifactSpatialMotionTools.DirectionTo(previous, position, flight.GetComponent<ArtifactBladePassage>().Direction)
            : Vector2.down;
        direction = (Vector2)Vector3.RotateTowards(direction, goal, 1120f * Mathf.Deg2Rad * deltaTime, 0f);
        float slope = Mathf.Atan2(change.z, Mathf.Max(.015f, ((Vector2)change).magnitude)) * Mathf.Rad2Deg;
        float desiredPitch = resting && !closing ? -16f : Mathf.Clamp(slope, -52f, 52f);
        pitch = Mathf.MoveTowards(pitch, desiredPitch, 480f * deltaTime);
        WriteProjectedBlade(flight, geometry, position, direction, pitch, size, opacity, active);
    }

    /// <summary>有界直穿的路线可以随阵心移动，近端接住离手速度，远端恢复到接剑高度。</summary>
    internal static Vector3 AdvancePassage(ref ArtifactBladePassage flight, Vector3 anchor, float now)
    {
        float progress = Mathf.Clamp01((now - flight.Started) / flight.Duration);
        if (flight.Returning)
        {
            Vector3 returning = Vector3.LerpUnclamped(flight.Origin, anchor, Mathf.SmoothStep(0f, 1f, progress));
            returning.z += Mathf.Sin(progress * Mathf.PI) * .58f;
            flight.EndOfSweep = progress >= 1f;
            return returning;
        }

        Vector2 translation = (Vector2)anchor - flight.Center;
        Vector2 lineVelocity = (flight.Destination - flight.Origin) / flight.Duration;
        Vector2 point = (Vector2)flight.Path.At(progress) + translation;
        float blend = Mathf.Min(.14f, flight.Approach * .8f) * flight.Duration;
        point = SpellFlight.Carry(point, flight.DepartureVelocity - lineVelocity * .52f,
            progress * flight.Duration, blend);
        float height = progress < flight.Approach
            ? Mathf.SmoothStep(flight.Origin.z, flight.ContactHeight, progress / flight.Approach)
            : Mathf.SmoothStep(flight.ContactHeight, anchor.z, (progress - flight.Departure) / (1f - flight.Departure));
        flight.EndOfSweep = progress >= 1f;
        return new Vector3(point.x, point.y, height);
    }

    /// <summary>自然飞完从对侧回阵，被挡以后从挡点附近回阵。</summary>
    internal static Vector2 PassageArrival(in ArtifactBladePassage flight) => flight.Returning
        ? ArtifactSpatialMotionTools.DirectionTo(flight.Center, flight.Origin, -flight.Direction)
        : ArtifactSpatialMotionTools.DirectionTo(flight.Center, flight.Destination, flight.Direction);

    internal static ArtifactBladePassage Returning(Vector3 stop, Vector2 center, Vector2 direction, float now) => new()
    {
        Path = new SpellFlightSegment(stop, center), Center = center, Direction = direction,
        Started = now, Duration = .32f, Returning = true,
    };

    private static void ReturnPassage(Entity execution, Vector3 stop, Vector2 center, Vector2 direction)
    {
        execution.GetComponent<ArtifactBladePassage>() = Returning(stop, center, direction, (float)World.world.getCurWorldTime());
        execution.GetComponent<ColliderConfig>().Enabled = false;
        execution.GetComponent<ArtifactSpatialProjection>().LeavesWake = false;
    }
}
