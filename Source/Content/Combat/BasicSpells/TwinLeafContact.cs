using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class TwinLeafCast
{
    /// <summary>记录一枚叶真实停下的位置及原因，按原因保留相应的画面余势。</summary>
    /// <param name="time">从受理到停下的世界秒数。</param>
    /// <param name="point">触点或射程末端，包含离地高度。</param>
    /// <param name="kind">触敌、撞墙或飞完。</param>
    /// <param name="target">触敌时的人物编号。</param>
    internal readonly struct Meeting(float time, Vector3 point, EffectEventKind kind, long target = 0)
    {
        /// <summary>停下的时间、位置、原因和人物编号。</summary>
        internal readonly float Time = time;
        internal readonly Vector3 Point = point;
        internal readonly EffectEventKind Kind = kind;
        internal readonly long Target = target;

        /// <summary>真触点留木屑，飞尽仅短暂卷叶。</summary>
        internal float Fade => Kind == EffectEventKind.Recovering ? .085f : .20f;
    }

    internal static (float Fraction, long Target, Vector3 Point) FindContact(in AbilityCapsule before, in AbilityCapsule after,
        Vector2 forward, MapBox map, Kingdom kingdom, long caster, ConstructionWorldScope scope,
        List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previousBodies, float head = 0f, float tail = 1f)
    {
        Bounds area = AbilityContactIndex.Swept(before, after);
        float nearest = FirstWall(before, after, area, forward, map, kingdom, caster, scope, out Vector3 point);
        long target = 0;
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var bodyStart = previous.At(current, head);
            var bodyEnd = previous.At(current, tail);
            if (!area.Intersects(AbilityContactIndex.Swept(bodyStart, bodyEnd)) ||
                !AbilityPairSweep.Find(before, after, bodyStart, bodyEnd, out float at, out Vector3 touch, out _) ||
                at > nearest || at == nearest && (target == 0 || body.Id >= target)) continue;

            Vector3 bodyCentre = Vector3.Lerp(bodyStart.A, bodyEnd.A, at);
            bodyCentre.z = touch.z;
            var surface = new AbilityCapsule(0, touch, touch, 0f, null);
            var bodyAxis = new AbilityCapsule(0, bodyCentre, bodyCentre, 0f, null);
            if (FirstWall(surface, bodyAxis, AbilityContactIndex.Swept(surface, bodyAxis), forward, map, kingdom, caster,
                scope, out _) <= 1f) continue;
            nearest = at;
            point = touch;
            target = body.Id;
        }

        return (nearest, target, point);
    }

    internal static AbilityCapsule Shape(Vector3 centre, Vector2 forward, float scale)
    {
        Vector3 axis = forward * ((HalfLength - Radius) * scale);
        return new AbilityCapsule(0, centre - axis, centre + axis, Radius * scale, null);
    }

    /// <summary>只在本段实际扫过的地图格及当前屏障中寻找第一个表面。</summary>
    /// <param name="before">扫过这段的开始形状。</param>
    /// <param name="after">扫过这段的结束形状。</param>
    /// <param name="area">这段扫过的外框。</param>
    /// <param name="point">选出的挡面位置。</param>
    private static float FirstWall(in AbilityCapsule before, in AbilityCapsule after, Bounds area, Vector2 forward,
        MapBox map, Kingdom kingdom, long caster, ConstructionWorldScope scope, out Vector3 point)
    {
        float nearest = ConstructedAbilityService.TryClipTwinLeaf(before, after, kingdom, caster,
            out float barrierAt, out point) ? barrierAt : float.PositiveInfinity;
        Vector3 min = area.min, max = area.max;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false, mountains: false } &&
                tile.top_type is not ({ block: true } or { wall: true }) && tile.building?.isAlive() != true &&
                scope?.Allows(AbilityId, tile) != false) continue;

            Vector3 centre = new(column + .5f, row + .5f, area.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
            if (!AbilityPairSweep.Find(before, after, cell, cell, out float at, out _, out _) ||
                at >= nearest) continue;

            AbilityBoxContact.Distance(before, after, cell, cell, at, out _, out point);
            if (point.x > column && point.x < column + 1f && point.y > row && point.y < row + 1f)
            {
                float alongX = forward.x == 0f ? float.PositiveInfinity :
                    (point.x - column - (forward.x < 0f ? 1f : 0f)) / forward.x;
                float alongY = forward.y == 0f ? float.PositiveInfinity :
                    (point.y - row - (forward.y < 0f ? 1f : 0f)) / forward.y;
                point -= (Vector3)(forward * Mathf.Min(alongX, alongY));
            }
            nearest = at;
        }
        return nearest;
    }
}
