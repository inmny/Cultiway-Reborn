using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点名一名真正离地的敌人，合拢风面后送出一次下压力。</summary>
/// <param name="order">点选对象、攻击阵营和地块许可。</param>
/// <param name="drawPower">将空中目标向施术者身前卷近的强度。</param>
/// <param name="appearance">风面外观的倍率和展开时间。</param>
internal static class DowndraftCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.Downdraft", "skills/purification_wave",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>登记编号、灵力消耗和水平点选距离。</summary>
    internal const string AbilityId = "basic.downdraft";
    internal const float Cost = 5f, Range = 3.8f;

    /// <summary>合拢、收风和观察实际落地的世界秒数。</summary>
    internal const float Windup = .24f, Fade = .20f, LandingWatch = .45f;

    /// <summary>厚云压扁后留出的收风时间。</summary>
    internal const float BankFade = .46f;

    /// <summary>目标无抗力时追加的向下及卷近速度。</summary>
    private const float DownSpeed = 5f, DrawSpeed = 3.6f;

    /// <summary>支付前检查点选的敌意、脚高、范围和可受力条件。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">点选人物及本次许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && request.Object is Actor { data: not null } actor &&
        actor.position_height > 0f &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        SkillTargetRelationResolver.IsHostile(source, actor, request.AttackKingdom) &&
        Allows(World.world, request, actor.current_position) && CanReceiveForce(actor);

    internal static float PressDown(MapBox map, Actor source, Actor target, in ActiveAbilityTarget request, Vector3 foot,
        float drawPower, out Vector2 drawDirection)
    {
        drawDirection = Vector2.zero;
        float push = DownSpeed * Mathf.Clamp01(target.GetExtend().ForceResponseScale(source));
        if (!(push > 0f)) return 0f;
        Vector3 before = ConstructedActorImpulse.Velocity(target);
        if (target.asset.update_z && !ConstructedActorImpulse.Owns(target))
            before.z -= target.stats["mass"] * SimGlobals.m.gravity;
        Vector3 velocity = before;
        velocity.z = Mathf.Min(0f, before.z) - push;
        if (drawPower > 0f)
        {
            Vector2 towardSource = (Vector2)source.current_position - (Vector2)foot;
            Vector2 groundBias = towardSource.normalized;
            float speed = Mathf.Min(DrawSpeed * drawPower * (push / DownSpeed), towardSource.magnitude / LandingWatch);
            Vector2 expectedEnd = (Vector2)foot + groundBias * (speed * LandingWatch);
            if (Allows(map, request, expectedEnd))
            {
                velocity.x += groundBias.x * speed;
                velocity.y += groundBias.y * speed;
                drawDirection = speed > 0f ? groundBias : Vector2.zero;
            }
        }
        ConstructedActorImpulse.BeginDirected(target, velocity, 0f, ConstructedAbilityService.BodyTerrain);
        ConstructedAbilityService.NotifyActorChanged(target);
        return before.z - ConstructedActorImpulse.Velocity(target).z;
    }

    /// <summary>复用三维接触检查，找点名线段最先碰到的原版墙面。</summary>
    /// <param name="from">施术者的起点。</param>
    /// <param name="to">目标脚点或距离上限。</param>
    /// <param name="point">落在第一面墙上的实际接触点。</param>
    internal static bool FirstWall(MapBox map, Vector3 from, Vector3 to, out Vector3 point)
    {
        Vector3 low = Vector3.Min(from, to), high = Vector3.Max(from, to);
        var ray = new AbilityCapsule(0, from, to, 0f, null);
        float nearest = float.PositiveInfinity;
        point = default;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            if (map.GetTile(column, row)?.Type is not { block: true, block_height: > 0f } material) continue;
            float half = material.block_height * .5f;
            Vector3 center = new(column + .5f, row + .5f, half);
            var wall = new AbilityCapsule(0, center, center, 0f, null, halfExtents: new Vector3(.5f, .5f, half));
            if (!AbilityPairSweep.RayEntry(ray, wall, out float distance, out Vector3 touch, out _) ||
                distance >= nearest) continue;
            nearest = distance;
            point = touch;
        }
        return nearest < float.PositiveInfinity;
    }

    /// <summary>可接续普通腾空受力，仍由原有运动维护已经受承托或被其他动作控制的人物。</summary>
    /// <param name="actor">当前点选对象。</param>
    internal static bool CanReceiveForce(Actor actor) =>
        actor.asset.can_be_moved_by_powers && !actor.isImmovable() &&
        actor.stats["mass"] * SimGlobals.m.gravity > 0f && !ActorActionControl.ControlsHeight(actor.id) &&
        !ConstructedActorImpulse.TryBody(actor.id, out _) && !ConstructedActorImpulse.TryGetSurface(actor, out _) &&
        !ConstructedActorImpulse.TryRadialFoot(actor.id, World.world.getCurWorldTime(), out _);

    /// <summary>只允许在当前世界和本次授权的地块上结算。</summary>
    /// <param name="map">本次施放所属世界。</param>
    /// <param name="request">携带地块许可的点选。</param>
    /// <param name="point">需要核对的地面位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && request.WorldScope?.IsValid() != false && request.WorldScope?.Allows(AbilityId, tile) != false;
    }
}
