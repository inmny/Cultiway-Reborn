using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将近身风翎送到一名离地敌人的身前，接触时接续一次原版横向受力。</summary>
/// <param name="order">本次点选的人物、阵营与地块许可。</param>
/// <param name="brake">折翎抵住来势，最多抵消一份原术作用量。</param>
/// <param name="appearance">巨翎张开的大小及所需时间。</param>
internal static class NudgeFeatherCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.NudgeFeather", "skills/purification_wave",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记编号、灵力消耗和水平点选距离。</summary>
    internal const string AbilityId = "basic.nudge_feather";
    internal const float Cost = 4f, Range = 3.4f;

    /// <summary>送翎、卷边的世界秒数，以及一次追加的水平世界速度。</summary>
    internal const float Travel = .19f, Fade = .19f, NudgeSpeed = 2.25f;
    internal const float GrandFade = .42f;

    /// <summary>支付前检查选敌、距离、地块及仍由原版推动的离地状态。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">人物及本次地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && request.Object is Actor { data: not null } actor &&
        InRange(source, actor) && SkillTargetRelationResolver.IsHostile(source, actor, request.AttackKingdom) &&
        Allows(World.world, request, actor.current_position) && CanNudge(actor);

    internal static Vector3 ReadOrigin(Actor source, Vector2 direction, float distance) =>
        SpatialActorPose.Hand(source, direction, Mathf.Min(.32f, distance * .3f));

    internal static Vector3 FlightPoint(Vector3 origin, Vector3 touch, float progress)
    {
        Vector3 point = Vector3.Lerp(origin, touch, progress * (2f - progress));
        point.z = Mathf.Lerp(origin.z, touch.z, Mathf.SmoothStep(0f, 1f, progress));
        return point;
    }

    internal static float Nudge(MapBox map, Actor target, Vector2 direction, bool brake, out Vector2 nudged, out bool blocked)
    {
        nudged = direction;
        blocked = false;
        Vector2 before = (Vector2)target.velocity * target.velocity_speed;
        Vector2 nudge = direction * NudgeSpeed;
        if (brake)
        {
            if (before.sqrMagnitude < .01f) return 0f;
            nudge = -Vector2.ClampMagnitude(before, NudgeSpeed);
        }
        Vector2 after = before + nudge;
        blocked = WouldSkipWall(map, target, after);
        if (blocked) return 0f;

        if (target.velocity_speed == 0f) target.velocity_speed = 1f;
        target.velocity.x = after.x / target.velocity_speed;
        target.velocity.y = after.y / target.velocity_speed;
        Vector2 change = (Vector2)target.velocity * target.velocity_speed - before;
        if (brake) nudged = nudge.normalized;
        return Vector2.Dot(change, nudged);
    }

    /// <summary>检查下一原版受力步会不会越过一面墙。落点仍在阻挡格内时交给原版反弹。</summary>
    /// <param name="speed">拟叠加后的水平世界速度。</param>
    private static bool WouldSkipWall(MapBox map, Actor target, Vector2 speed)
    {
        Vector2 start = target.current_position;
        float step = map.fixed_delta_time;
        Vector2 end = start + speed * step;
        WorldTile current = target.current_tile, next = Toolbox.getTileAt(end.x, end.y);
        if (current == next) return false;
        if (next == null) return true;

        float gravity = target.stats["mass"] * SimGlobals.m.gravity;
        float height = target.getHeight() + target.velocity.z * step * Mathf.Min(gravity, 20f);
        if (target.asset.update_z) height -= Mathf.Min(target.position_height, gravity * map.elapsed);
        if (NativeBlocks(current, next, height)) return false;

        return FirstWall(map, new Vector3(start.x, start.y, height), new Vector3(end.x, end.y, height),
            out _, current);
    }

    /// <summary>复用三维接触检查，找到风翎或原版受力步最先碰到的墙面。</summary>
    /// <param name="from">上一实际位置。</param>
    /// <param name="to">本拍拟到达的位置。</param>
    /// <param name="wall">第一处墙面交点。</param>
    /// <param name="nativeFrom">检查人物位移时使用的原版起始格；风翎也会被脚下的实墙阻挡。</param>
    internal static bool FirstWall(MapBox map, Vector3 from, Vector3 to, out Vector3 wall, WorldTile nativeFrom = null)
    {
        Vector3 low = Vector3.Min(from, to), high = Vector3.Max(from, to);
        var ray = new AbilityCapsule(0, from, to, 0f, null);
        float nearest = float.PositiveInfinity;
        wall = default;
        for (int row = Mathf.FloorToInt(low.y); row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.FloorToInt(low.x); column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is not { block: true, block_height: > 0f } type ||
                nativeFrom != null && !NativeBlocks(nativeFrom, tile, from.z)) continue;
            float half = type.block_height * .5f;
            var center = new Vector3(column + .5f, row + .5f, half);
            var box = new AbilityCapsule(0, center, center, 0f, null, halfExtents: new Vector3(.5f, .5f, half));
            if (!AbilityPairSweep.RayEntry(ray, box, out float distance, out Vector3 point, out _) ||
                distance >= nearest) continue;
            nearest = distance;
            wall = point;
        }
        return nearest < float.PositiveInfinity;
    }

    /// <summary>沿用原版人物受力时的墙高和从墙格出发的例外。</summary>
    /// <param name="current">原版起始格。</param>
    /// <param name="next">检查中的地块。</param>
    /// <param name="height">下一步原版用于过墙的高度。</param>
    private static bool NativeBlocks(WorldTile current, WorldTile next, float height) =>
        current != next && next.Type.block && height <= next.Type.block_height &&
        (!current.Type.block || current.Type.mountains && !next.Type.mountains);

    /// <summary>已有地面或模组承托的人物均视为接地。</summary>
    /// <param name="actor">实际点选的人物。</param>
    private static bool OnGround(Actor actor) =>
        actor.position_height <= 0f || ConstructedActorImpulse.TryGetSurface(actor, out _);

    /// <summary>只接续原版正在推进的腾空，保留其他能力已经接管的动作。</summary>
    /// <param name="actor">实际点选的人物。</param>
    internal static bool CanNudge(Actor actor) =>
        !OnGround(actor) && actor.under_forces && actor.asset is { can_be_moved_by_powers: true, is_boat: false } &&
        !actor.isImmovable() && !ConstructedActorImpulse.Owns(actor) && !ActorActionControl.ControlsHeight(actor.id);

    /// <summary>以当前两人的地图距离判断近身。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="actor">实际点选的人物。</param>
    private static bool InRange(Actor source, Actor actor) =>
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>核对脚下真实地块及本次世界许可。</summary>
    /// <param name="map">施放所属世界。</param>
    /// <param name="request">携带许可的请求。</param>
    /// <param name="point">对象的实际水平位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.IsValid() != false && request.WorldScope?.Allows(AbilityId, tile) != false;
}
