using System.Collections.Generic;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用原版身位和原版地块的当前状态寻找霜锥第一个真实触面。</summary>
internal sealed partial class FrostAwlCast
{
    /// <summary>前后两帧人物边界，保留移动和离地的原版身位。</summary>
    private Dictionary<long, AbilityCapsule> bodies = new(), previousBodies = new();

    /// <summary>从路径附近的原版地图分区采集实际身体；敌友都会挡住实体冰锥。</summary>
    private void CaptureBodies()
    {
        (bodies, previousBodies) = (previousBodies, bodies);
        CaptureBodies(Map, foot, casterId, bodies);
    }

    internal static void CaptureBodies(MapBox map, Vector2 centre, long source, Dictionary<long, AbilityCapsule> output)
    {
        output.Clear();
        WorldTile tile = WallSparkContact.TileAt(map, centre);
        if (tile == null) return;
        foreach (Actor actor in Finder.getUnitsFromChunk(tile, 2))
        {
            if (actor == null || actor.id == source || actor.isRekt() || !actor.isAlive() ||
                actor.isInsideSomething() || actor.isInMagnet()) continue;
            output[actor.id] = ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor),
                Vector3.zero);
        }
    }

    /// <summary>同一时间窗内墙与地面优先于同刻到达的身体，重合的人物按原版编号排序。</summary>
    /// <param name="start">这一段实际从哪里开始推进。</param>
    /// <param name="end">推进到当前时间或真实地面，以先到者为准。</param>
    /// <param name="elapsed">当前实际世界时点，用于配对同时移动的人物边界。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        Vector3 from = TipAt(start), to = TipAt(end);
        var first = new AbilityCapsule(0, from, from, 0f, null, prism: Crystal(from, forward, pitch, shape));
        var last = new AbilityCapsule(0, to, to, 0f, null, prism: Crystal(to, forward, pitch, shape));
        Bounds area = AbilityContactIndex.Swept(first, last);
        float limit = end >= landAt ? 1f : float.PositiveInfinity;
        Vector3 point = to;
        WorldTile tile = WallSparkContact.TileAt(Map, to);
        bool blocked = FirstWall(Map, order.WorldScope, first, last, area,
            ref limit, ref point, ref tile, out bool physicalWall);
        float before = Mathf.InverseLerp(time, elapsed, start), after = Mathf.InverseLerp(time, elapsed, end);
        long target = FirstBody(first, last, area, bodies, previousBodies, before, after, limit,
            out float nearest, ref point);
        if (target != 0)
        {
            Shatter(Vector3.Lerp(from, to, nearest), point, Mathf.Lerp(start, end, nearest),
                "霜锥触身", EffectEventKind.Contact, target);
            Actor victim = Map.units.get(target);
            if (enemies.Matches(victim) && order.WorldScope?.Allows(AbilityId, victim.current_tile) != false)
                Strike(target);
            else if (victim != null && SourceAlive &&
                SkillTargetRelationResolver.IsFriendly(Source, victim, order.AttackKingdom))
                Note("霜锥友军拦截", point, impactAt, EffectEventKind.Clash, target);
        }
        else if (limit <= 1f)
        {
            wallHit = blocked;
            string phase = physicalWall ? "霜锥撞墙" : blocked ? "霜锥止于地界" :
                tile?.is_liquid == true ? "霜锥触水" : "霜锥触地";
            Shatter(Vector3.Lerp(from, to, limit), point, Mathf.Lerp(start, end, limit),
                phase, blocked ? EffectEventKind.Clash : EffectEventKind.Contact, tile?.tile_id ?? 0);
            if (!blocked && tile is { is_liquid: false })
                ReportResult(SpellResultKind.GroundContact, point, forward, tile.tile_id);
        }
    }

    internal static long FirstBody(in AbilityCapsule first, in AbilityCapsule last, Bounds area,
        Dictionary<long, AbilityCapsule> bodies, Dictionary<long, AbilityCapsule> previousBodies, float before,
        float after, float limit, out float nearest, ref Vector3 point)
    {
        nearest = 1f;
        long target = 0;
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Value;
            if (!previousBodies.TryGetValue(body.Key, out AbilityCapsule previous)) previous = current;
            AbilityCapsule bodyFrom = previous.At(current, before), bodyTo = previous.At(current, after);
            if (!area.Intersects(AbilityContactIndex.Swept(bodyFrom, bodyTo)) ||
                !AbilityPairSweep.FindWithin(first, last, bodyFrom, bodyTo, 0f, nearest, limit,
                    out float at, out Vector3 contact, out _) ||
                at == nearest && target != 0 && body.Key >= target) continue;
            nearest = at;
            point = contact;
            target = body.Key;
        }
        return target;
    }

    /// <summary>在冰锥扫过的格子内按原版挡路高度找实际墙面，保留最早的触点。</summary>
    /// <param name="first">冰锥开始边界。</param>
    /// <param name="last">冰锥末端边界。</param>
    /// <param name="area">两端合起来的扫掠范围。</param>
    /// <param name="limit">目前最早的阻挡比例。</param>
    /// <param name="point">实际挡面位置。</param>
    /// <param name="tile">实际挡格。</param>
    /// <param name="physical">最先挡路的格子是否为原版固体。</param>
    internal static bool FirstWall(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, Bounds area,
        ref float limit, ref Vector3 point, ref WorldTile tile, out bool physical)
    {
        physical = false;
        bool blocked = false;
        Vector3 low = area.min, high = area.max;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile cell = map.GetTile(column, row);
            float height = Mathf.Max(BlockHeight(cell?.main_type), BlockHeight(cell?.top_type));
            bool outside = cell == null || scope?.Allows(AbilityId, cell) == false;
            if (outside) height = high.z + .1f;
            if (height <= 0f) continue;

            Vector3 centre = new(column + .5f, row + .5f, height * .5f);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, height * .5f));
            if (!area.Intersects(AbilityContactIndex.Swept(wall, wall)) ||
                !AbilityPairSweep.Find(wall, wall, first, last, out float at, out Vector3 surface, out _) ||
                at > limit || blocked && at == limit) continue;
            blocked = true;
            physical = !outside;
            limit = at;
            point = surface;
            tile = cell;
        }
        return blocked;
    }

    /// <summary>真实墙高来自原版格子类型，普通地面单独按零高度结算。</summary>
    /// <param name="type">原版地块的底层或覆盖层。</param>
    private static float BlockHeight(TileTypeBase type) =>
        type is { block: true } or { wall: true } or { mountains: true } ? type.block_height : 0f;
}
