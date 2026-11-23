using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>独占施放所产生的数值路径。制作完成后由主线程按原顺序登记。</summary>
internal sealed class AbilityPredictionPaths
{
    // 仅在形状增减或重排时按编号查找。工作任务不共用这份可写索引。
    [ThreadStatic] private static Dictionary<(int Node, int Shape), int> previousShapes;

    internal readonly List<Path> Paths = new();

    internal void Capture(AbilityCast cast, List<AbilityCapsule> before, List<AbilityCapsule> after)
    {
        Paths.Clear();
        bool indexed = false, transfer = false, destinationOnly = false;
        int currentNode = int.MinValue;
        Matrix4x4 departure = default;
        for (int i = 0; i < after.Count; i++)
        {
            AbilityCapsule shape = after[i];
            bool continuous = ReadStart(before, i, shape, ref indexed, out AbilityCapsule from);
            if (currentNode != shape.Node)
            {
                currentNode = shape.Node;
                transfer = cast.TryTransferDeparture(currentNode, out departure);
                destinationOnly = cast.ContactAtDestination(currentNode);
            }
            if (transfer)
            {
                if (continuous) Paths.Add(new Path(cast, from, AtDeparture(shape, departure), true));
                continuous = false;
            }
            if (destinationOnly) continuous = false;
            Paths.Add(new Path(cast, continuous ? from : shape, shape, continuous));
        }
    }

    /// <summary>同位置同编号先配对；只有增减或重排时才为这个施放登记原编号。</summary>
    internal static bool ReadStart(List<AbilityCapsule> before, int slot, in AbilityCapsule shape, ref bool indexed,
        out AbilityCapsule from)
    {
        if (before.Count == 1) slot = 0;
        if (slot < before.Count)
        {
            from = before[slot];
            if (from.Node == shape.Node && from.Shape == shape.Shape) return true;
        }

        if (before.Count > 1)
        {
            if (!indexed)
            {
                previousShapes ??= new();
                previousShapes.Clear();
                for (int i = 0; i < before.Count; i++)
                {
                    AbilityCapsule prior = before[i];
                    previousShapes.Add((prior.Node, prior.Shape), i);
                }
                indexed = true;
            }
            if (previousShapes.TryGetValue((shape.Node, shape.Shape), out int index))
            {
                from = before[index];
                return true;
            }
        }

        from = default;
        return false;
    }

    /// <summary>只把末态映回离开前的位置，转移间隙不形成作用面。</summary>
    private static AbilityCapsule AtDeparture(in AbilityCapsule shape, in Matrix4x4 departure)
    {
        Vector3 half = shape.HalfExtents;
        Vector3 departedHalf = new(
            Mathf.Abs(departure.m00) * half.x + Mathf.Abs(departure.m01) * half.y + Mathf.Abs(departure.m02) * half.z,
            Mathf.Abs(departure.m10) * half.x + Mathf.Abs(departure.m11) * half.y + Mathf.Abs(departure.m12) * half.z,
            Mathf.Abs(departure.m20) * half.x + Mathf.Abs(departure.m21) * half.y + Mathf.Abs(departure.m22) * half.z);
        return new AbilityCapsule(shape.Node, departure.MultiplyPoint3x4(shape.A), departure.MultiplyPoint3x4(shape.B),
            shape.Radius, shape.Matter, shape.Shape, shape.Revision, shape.Material, departedHalf, .99999994f,
            shape.Prism?.Move(departure), shape.SweepPose?.Move(departure));
    }

    internal readonly struct Path
    {
        internal readonly AbilityCapsule From, To;
        internal readonly bool Continuous;
        internal readonly Bounds Bounds;
        internal readonly float Speed;
        internal readonly AbilitySweepRange Range;

        internal Path(AbilityCast cast, in AbilityCapsule from, in AbilityCapsule to, bool continuous)
        {
            From = from;
            To = to;
            Continuous = continuous;
            bool retainRange = to.Node >= 0 && (continuous || cast.AffectsActors(to.Node));
            Bounds = AbilityContactIndex.MeasurePath(from, to, retainRange, out Speed, out Range);
        }
    }
}
