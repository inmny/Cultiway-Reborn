using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SplitFrostCast
{
    /// <summary>把本帧截在该片的行程内，比较墙面和同时移动的人体，只保留最早的接触。</summary>
    /// <param name="flight">正在扫过的冰叶或裂片。</param>
    /// <param name="elapsed">本帧相对于受理的实际时点。</param>
    private Meeting? FindStop(Flight flight, float elapsed)
    {
        if (!flight.Flying) return null;
        float start = Mathf.Max(time, flight.StartAt), end = Mathf.Min(elapsed, flight.ReachAt);
        var first = flight.Boundary(start);
        var last = flight.Boundary(end);
        float nearest = FirstBlock(first, last, flight.Direction, out Vector3 point, out bool wall);
        float from = Mathf.InverseLerp(time, elapsed, start), to = Mathf.InverseLerp(time, elapsed, end);
        long target = 0;
        foreach (var body in bodies)
        {
            var present = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out var previous)) previous = present;
            var before = previous.At(present, from);
            var after = previous.At(present, to);
            if (!AbilityPairSweep.Find(first, last, before, after, out float fraction, out Vector3 touch, out _) ||
                fraction > nearest || fraction == nearest && (target == 0 || body.Id >= target)) continue;

            Vector3 foot = Vector3.Lerp(before.A, after.A, fraction);
            foot.z = touch.z;
            var touchPoint = new AbilityCapsule(0, touch, touch, 0f, null);
            var footPoint = new AbilityCapsule(0, foot, foot, 0f, null);
            if (FirstBlock(touchPoint, footPoint, flight.Direction, out _, out _) <= 1f) continue;
            nearest = fraction;
            point = touch;
            target = body.Id;
        }

        if (nearest <= 1f)
            return new Meeting(flight, Mathf.Lerp(start, end, nearest), point, target,
                target != 0 ? EffectEventKind.Contact : wall ? EffectEventKind.Clash : EffectEventKind.Recovering);
        return flight.Side != 0 && elapsed >= flight.ReachAt
            ? new Meeting(flight, end, flight.At(end), 0, EffectEventKind.Recovering)
            : null;
    }

    /// <summary>用实际格面与已站稳的屏障求最早阻挡，同时尊重地图和任务边界。</summary>
    /// <param name="first">飞行实体的前态。</param>
    /// <param name="last">飞行实体的后态。</param>
    /// <param name="direction">来向，供刚好从墙内起算时找迎面边缘。</param>
    /// <param name="point">最早相碰的表面位置。</param>
    /// <param name="wall">阻挡是否来自实际墙体。</param>
    private float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, Vector2 direction,
        out Vector3 point, out bool wall) => FirstBlock(first, last, direction, Map,
            tile => order.WorldScope?.Allows(AbilityId, tile) != false, kingdom, casterId, out point, out wall);

    internal static float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, Vector2 direction,
        MapBox map, Func<WorldTile, bool> allowed, Kingdom kingdom, long casterId,
        out Vector3 point, out bool wall)
    {
        wall = ConstructedAbilityService.FindSplitFrostBarrier(first, last, kingdom, casterId, out float nearest, out point);
        float radius = first.Radius;
        Vector3 min = Vector3.Min(Vector3.Min(first.A, first.B), Vector3.Min(last.A, last.B));
        Vector3 max = Vector3.Max(Vector3.Max(first.A, first.B), Vector3.Max(last.A, last.B));
        int leftEdge = Mathf.CeilToInt(min.x - radius) - 1, rightEdge = Mathf.FloorToInt(max.x + radius);
        int bottom = Mathf.CeilToInt(min.y - radius) - 1, top = Mathf.FloorToInt(max.y + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = leftEdge; column <= rightEdge; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool solid = tile?.Type.block == true || tile?.Type.wall == true || tile?.top_type?.wall == true;
            if (!solid && tile != null && allowed(tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction > nearest || fraction == nearest && (wall || !solid)) continue;

            AbilityBoxContact.Distance(first, last, cell, cell, fraction, out _, out point);
            if (fraction == 0f && point.x > column && point.x < column + 1f && point.y > row && point.y < row + 1f)
            {
                float backX = direction.x == 0f ? float.PositiveInfinity :
                    (point.x - column - (direction.x < 0f ? 1f : 0f)) / direction.x;
                float backY = direction.y == 0f ? float.PositiveInfinity :
                    (point.y - row - (direction.y < 0f ? 1f : 0f)) / direction.y;
                point -= (Vector3)(direction * Mathf.Min(backX, backY));
            }
            nearest = fraction;
            wall = solid;
        }
        return nearest;
    }
}
