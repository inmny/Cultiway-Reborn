using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚边滚出一块重砾，在第一处挡面或接地敌人前收住。</summary>
/// <param name="order">本次施放的阵营与地块许可。</param>
/// <param name="size">石体的大小。厚砾翻得慢，能走的中心距离也较短。</param>
/// <param name="appearance">远景岩层的外观大小和生长时间。</param>
internal static partial class RollingCobbleCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RollingCobble", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>供基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.rolling_cobble";

    /// <summary>建议灵力消耗及从脚点量到砾石前缘的最大距离。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>砾石半径、每世界秒的行程及判定接地的余量。</summary>
    internal const float Radius = .43f, Speed = 3.9f, FootTolerance = .015f;

    /// <summary>推出和人物收身的时点，单位为世界秒。</summary>
    internal const float ReleaseAt = .12f, RecoverAt = .32f;

    /// <summary>平地短推的行程、世界秒数及停在挡面前的余量。</summary>
    internal const float PushDistance = .43f, SlideTime = .11f, StopGap = .012f;

    /// <summary>选点用来定向，施术者须立足于干地，可以朝阻挡格瞄准。</summary>
    /// <param name="source">本次实际施术者。</param>
    /// <param name="target">选点及此次地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !Grounded(source) ||
            source.under_forces || target.Object != null || target.WorldScope?.IsValid() == false) return false;

        Vector2 foot = source.current_position;
        float squared = ((Vector2)target.Position - foot).sqrMagnitude;
        WorldTile aimed = TileAt(map, target.Position);
        return squared > .000001f && squared <= Range * Range && aimed != null &&
            target.WorldScope?.Allows(AbilityId, aimed) != false && IsDry(TileAt(map, foot), target.WorldScope);
    }

    internal static Actor FirstBody(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, List<CombatTargeting.TargetBody> bodies, Dictionary<long, AbilityCapsule> previousBodies,
        float frameFrom, float frameTo, float blocked, out float earliest, out Vector3 touch)
    {
        earliest = float.PositiveInfinity;
        Actor target = null;
        touch = default;
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var before = previous.At(current, frameFrom);
            var after = previous.At(current, frameTo);
            if (!AbilityPairSweep.FindWithin(first, last, before, after, 0f, 1f, blocked,
                    out float fraction, out Vector3 point, out _) ||
                fraction > earliest || fraction == earliest && target != null && body.Id >= target.id) continue;

            Actor actor = map.units.get(body.Id);
            AbilityCapsule atTouch = before.At(after, fraction);
            if (actor == null || !Grounded(actor) || atTouch.A.z - atTouch.Radius > FootTolerance ||
                FirstBlock(map, scope, GroundPoint(point), GroundPoint(atTouch.A), out _) <= 1f ||
                FirstBlock(map, scope, GroundPoint(point), GroundPoint(actor.current_position), out _) <= 1f) continue;
            earliest = fraction;
            target = actor;
            touch = point;
        }
        return target;
    }

    internal static float FirstBlock(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, out Vector3 point)
    {
        Bounds swept = AbilityContactIndex.Swept(first, last);
        Vector3 min = swept.min, max = swept.max;
        float nearest = float.PositiveInfinity;
        point = default;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            if (IsDry(map.GetTile(column, row), scope)) continue;
            Vector3 centre = new(column + .5f, row + .5f, .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(cell, cell, first, last, out float fraction, out Vector3 face, out _) ||
                fraction >= nearest) continue;

            if (fraction == 0f && first.Radius == 0f)
            {
                var inside = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.4999f, .4999f, .5f));
                if (!AbilityPairSweep.Find(inside, inside, first, last, out _, out _, out _)) continue;
            }

            nearest = fraction;
            point = face;
        }
        return nearest;
    }

    /// <summary>把实际位置压到地面，供脚点之间的挡面检查使用。</summary>
    /// <param name="point">实际地图坐标。</param>
    private static AbilityCapsule GroundPoint(Vector2 point) => new(0, point, point, 0f, null);

    internal static bool Push(MapBox map, ConstructionWorldScope scope, Actor target, Vector2 forward, out Vector2 start)
    {
        start = target.current_position;
        if (target.under_forces || !target.asset.can_be_moved_by_powers || target.isImmovable() ||
            BodyControlState.IsBusy(target.id, BodyOccupancy.Stance) || !IsDry(TileAt(map, start), scope)) return false;

        Vector2 goal = start + forward * PushDistance;
        float block = FirstBlock(map, scope, GroundPoint(start), GroundPoint(goal), out _);
        float distance = block <= 1f ? block * PushDistance - StopGap : PushDistance;
        if (distance <= 0f) return false;

        ConstructedActorImpulse.BeginDirected(target, forward * (distance / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        return true;
    }

    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        if (!Grounded(actor) || actor.under_forces || renderer.sprite == null || time >= RecoverAt)
            return false;

        float brace = Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / ReleaseAt));
        float push = Mathf.InverseLerp(.085f, .155f, time) * (1f - Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(.155f, RecoverAt, time)));
        Vector3 lean = (Vector3)forward * (.22f * push - .08f * brace) - Vector3.forward * (.07f * brace);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .64f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>排除实际离地、乘船或藏身的人物。</summary>
    /// <param name="actor">当前读取脚点的原版人物。</param>
    internal static bool Grounded(Actor actor) => !actor.isInAir() && actor.position_height <= FootTolerance &&
        !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    /// <summary>按足下真实坐标读原版格子。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">实际地图位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>墙、建筑、液体以及许可外的格子都不承载滚砾。</summary>
    /// <param name="tile">当前实际地块。</param>
    /// <param name="scope">本次受理的可选地块许可。</param>
    internal static bool IsDry(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, wall: false, block: false, mountains: false, liquid: false, lava: false } &&
        tile.top_type is not ({ wall: true } or { block: true } or { liquid: true } or { lava: true }) &&
        tile.building?.isAlive() != true && scope?.Allows(AbilityId, tile) != false;
}
