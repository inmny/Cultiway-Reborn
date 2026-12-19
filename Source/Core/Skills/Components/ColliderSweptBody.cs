using Cultiway.Core.Skills;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.Skills.Components;

/// <summary>记录器物的前后姿态，用真实刃面或旧器身的双端范围确认扫掠。</summary>
internal struct ColliderSweptBody(Vector3 start, Vector3 end, float radius, AbilityMeshSurface surface,
    in SpatialVisualMeshInstance pose) : IComponent
{
    private Vector3 previousStart = start, previousEnd = end;
    private Vector3 currentStart = start, currentEnd = end;
    private float previousRadius = radius, currentRadius = radius;
    private SpatialVisualMeshInstance previousPose = pose, currentPose = pose;
    private readonly AbilityMeshSurface surface = surface;

    internal readonly SpatialVisualMeshInstance? StoppedPose => stopped ? currentPose : null;
    private bool stopped;

    internal void Move(in ColliderSweptBody next)
    {
        stopped = false;
        previousStart = currentStart;
        previousEnd = currentEnd;
        previousRadius = currentRadius;
        previousPose = currentPose;
        currentStart = next.currentStart;
        currentEnd = next.currentEnd;
        currentRadius = next.currentRadius;
        currentPose = next.currentPose;
    }

    private readonly AbilitySweepTurn Turn => new(new AbilitySweepPose(previousPose.Position, previousPose.Rotation),
        new AbilitySweepPose(currentPose.Position, currentPose.Rotation));

    /// <summary>地形、屏障、实际挡点与器身投影使用同一条旋转路径。</summary>
    internal readonly Vector3 PointAt(float along, float fraction) => Turn.Point(
        Vector3.Lerp(previousStart, previousEnd, along), Vector3.Lerp(currentStart, currentEnd, along), fraction);

    internal readonly int ArcSteps(float radius)
    {
        var turn = Turn;
        if (!turn.Active) return 1;
        turn.Measure(previousStart, currentStart, out _, out float a);
        turn.Measure(previousEnd, currentEnd, out _, out float b);
        return Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(a, b) / Mathf.Max(.005f, radius * .1f))), 1, 32);
    }

    /// <summary>沿接触时的转角停下，显示端与后续回程从该姿态继续。</summary>
    internal SpatialVisualMeshInstance StopAt(float fraction, Vector3 offset)
    {
        var rotation = Quaternion.Slerp(previousPose.Rotation, currentPose.Rotation, fraction);
        var position = Vector3.Lerp(previousPose.Position, currentPose.Position, fraction) + offset;
        currentStart = PointAt(0, fraction) + offset;
        currentEnd = Turn.Point(previousEnd, currentEnd, fraction) + offset;
        currentRadius = Mathf.Lerp(previousRadius, currentRadius, fraction);
        currentPose = currentPose.At(position, rotation, Vector3.Lerp(previousPose.Scale, currentPose.Scale, fraction));
        stopped = true;
        return currentPose;
    }

    internal readonly AbilityCapsule Before(float scale) => new(0, previousStart, previousEnd, previousRadius * scale, null);
    internal readonly AbilityCapsule After(float scale) => new(0, currentStart, currentEnd, currentRadius * scale, null);
    internal readonly AbilityMeshSweep Sweep(AbilityHeightField terrain = null) =>
        surface == null ? default : new AbilityMeshSweep(surface, previousPose, currentPose, terrain);
}
