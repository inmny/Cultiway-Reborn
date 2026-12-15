using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Combat;
using System;
using System.Collections;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>从真实落点向外传播，冲击半径独立于飞行时的碰撞轮廓。</summary>
internal interface IRadialLanding
{
    float Radius { get; }
}

/// <summary>基础术可以独立选用的脚点检测与受击结算。</summary>
internal static class WorldSpellEffects
{
    /// <summary>以横纵两轴中较大的一轴缩放圆形范围。</summary>
    internal static float GroundScale(Vector3 size) => SpellScale.Horizontal(size);

    internal static Actor NativeTarget(in CastStep step) =>
        step.World is WorldSpellCast { Local: not null } ? null : World.world.units.get(step.TargetId);

    internal static Actor ActorAtSlot(in CastStep step, Predicate<Actor> eligible)
    {
        const float reach = .60f;
        Actor named = World.world.units.get(step.TargetId);
        if (named?.data != null && (named.current_position - (Vector2)step.Aim).sqrMagnitude <= reach * reach)
            return eligible(named) ? named : null;

        float nearest = float.PositiveInfinity;
        Actor chosen = null;
        foreach (Actor candidate in CombatTargeting.CandidateChunks(step.Aim, reach))
        {
            if (candidate?.data == null) continue;
            float distance = (candidate.current_position - (Vector2)step.Aim).sqrMagnitude;
            if (distance > reach * reach || distance > nearest ||
                (distance == nearest && candidate.id >= chosen.id) || !eligible(candidate)) continue;
            chosen = candidate;
            nearest = distance;
        }
        return chosen;
    }

    /// <summary>在轨迹结束后，仅将贴地终点作为真正触地。</summary>
    internal static void TouchGroundAtEnd(SpellEffectContext context)
    {
        Vector3 point = context.Result.Point;
        if (point.z > .01f || !((WorldSpellCast)context.World).Allows(point)) return;
        point.z = 0f;
        Vector2 forward = context.Part.Frame.Forward;
        context.Emit(new SpellEvent(SpellEventKind.Ground, point, direction: forward,
            ground: LandingFootprint(context.Part, point, forward)));
    }

    /// <summary>只在剑尖向下落到有效地面时确认冲击，折返和水面耗尽仍走飞行收势。</summary>
    internal static bool LandsAtEnd(WorldSpellCast world, SpellInstance part, Vector3 point)
    {
        if (point.z > .01f || part.Frame.Velocity.z >= 0f || Returns(part.Recipe) ||
            !world.Allows(point, part.Step.FollowPermission)) return false;
        if (world.Local == null) return HangingBladeContact.IsOpenGround(World.world, point);
        var cell = Vector2Int.FloorToInt(point);
        return !world.Local.Wall(cell) && !world.Local.Wet(cell);
    }

    internal static bool Returns(SpellRecipe recipe) => recipe.Swarm is { Path.Length: > 0 } swarm
        ? swarm.Path[^1] == SpellFlightRoute.Return : recipe.FlightRoute == SpellFlightRoute.Return;

    /// <summary>离身法体到达目标点后可转为一次落地冲击，飞行中直接命中时不再补打。</summary>
    internal static void LandProjectile(SpellEffectContext context)
    {
        if (LandsAtEnd((WorldSpellCast)context.World, context.Part, context.Result.Point))
            TouchGroundAtEnd(context);
    }

    /// <summary>让整阵、后招和脚点查询共享实际可达的圆形落区，空中拦截仍按原器身测量。</summary>
    internal static SpellGroundFootprint? LandingFootprint(SpellInstance part, Vector2 point, Vector2 forward)
    {
        if (part.Recipe.Shape is IRadialLanding landing)
        {
            return RadialArea((WorldSpellCast)part.Step.World, point, part.Frame.ImpactRadius(landing.Radius),
                forward, part.Step.FollowPermission);
        }
        return part.Recipe.Shape is IWorldSpellGroundBurst or GroundBurstV4.Placed
            ? SpellGroundFootprint.Circle(point, part.Volume.Half.x, forward) : null;
    }

    internal static SpellGroundFootprint RadialArea(WorldSpellCast world, Vector2 point, float radius,
        Vector2 forward, string permission = null)
    {
        var circle = SpellGroundFootprint.Circle(point, radius, forward);
        var field = new GroundCoverageV4.Field(circle, tile => world.Allows(tile, permission),
            GroundCoverageV4.Surface.Ground, world.Local, includeRim: true);
        field.Refresh();
        return field.Footprint;
    }

    /// <summary>冲击只沿地表扩散，目标按实际脚点到落点的方向受击。</summary>
    internal static void RadialImpact(SpellEffectContext context) =>
        ContactGroundCircle(context, .15f * context.Part.Frame.ContactSize.z,
            skipSwimming: true, preferSelected: false, accepts: static actor => !actor.isInAir() &&
                !actor.asset.is_boat && !actor.isInsideSomething());

    internal static void TouchCasterAndGround(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Vector3 point = context.Result.Point;
        Vector2 direction = context.Part.Frame.Forward;
        if (!cast.Allows(point)) return;
        if (point.z <= .01f && GroundCoverageV4.OpenGround(World.world.GetTile(Mathf.FloorToInt(point.x),
                Mathf.FloorToInt(point.y))))
            context.Emit(new SpellEvent(SpellEventKind.Ground, (Vector2)point, direction: direction));
        Actor caster = cast.Caster;
        if (caster?.data == null || !caster.isAlive()) return;
        Vector3 foot = SpatialActorPose.Foot(caster);
        float radius = context.Part.Volume.Half.x;
        if ((foot - point).sqrMagnitude <= radius * radius && cast.Allows(foot))
            context.Emit(new SpellEvent(SpellEventKind.Actor, foot, caster.id, direction: direction));
    }

    internal static bool FriendlyWithin(WorldSpellCast cast, Actor actor, float range) =>
        actor?.data != null && actor.isAlive() && !actor.isRekt() &&
        (actor == cast.Caster || SkillTargetRelationResolver.IsFriendly(cast.Caster, actor, cast.AttackKingdom)) &&
        (actor.current_position - cast.Caster.current_position).sqrMagnitude <= range * range &&
        cast.Allows(actor.current_position);

    internal static void TouchClosestFriend(SpellEffectContext context, float range, Predicate<Actor> ready)
    {
        var cast = (WorldSpellCast)context.World;
        Vector3 point = context.Result.Point;
        if (!cast.Allows(point)) return;
        float reach = context.Part.Volume.Half.x;
        float nearest = reach * reach;
        Actor chosen = null;
        foreach (Actor actor in CombatTargeting.CandidateChunks(point, reach))
        {
            if (!FriendlyWithin(cast, actor, range) || !ready(actor)) continue;
            float gap = (SpatialActorPose.Foot(actor) - point).sqrMagnitude;
            if (gap > nearest || gap == nearest && chosen != null && actor.id >= chosen.id) continue;
            chosen = actor;
            nearest = gap;
        }
        if (chosen != null)
            context.Emit(new SpellEvent(SpellEventKind.Actor, SpatialActorPose.Foot(chosen), chosen.id,
                direction: context.Part.Frame.Forward));
    }

    internal static IEnumerator ConfirmSlide(MapBox map, WorldSpellCast cast, Actor target, Vector2 start,
        Vector2 direction, float slideTime, float finish, float minimum, bool reportBlocked, Action<SpellEvent> confirm)
    {
        ActorData identity = target.data;
        double began = map.getCurWorldTime();
        while (map == World.world && !cast.Ended && target.data == identity && target.isAlive() &&
            map.getCurWorldTime() - began < finish &&
            (map.getCurWorldTime() - began < slideTime || ConstructedActorImpulse.Owns(target)))
            yield return null;
        if (map != World.world || cast.Ended || target.data != identity || !target.isAlive() || target.under_forces)
        {
            confirm(default);
            yield break;
        }
        Vector3 foot = SpatialActorPose.Foot(target);
        float moved = Vector2.Dot((Vector2)foot - start, direction);
        SpellEventKind kind = moved >= minimum ? SpellEventKind.Arrived :
            reportBlocked ? SpellEventKind.Blocked : SpellEventKind.None;
        confirm(new SpellEvent(kind, foot, target.id, moved, direction));
    }

    /// <summary>给只在触地时作用的形体提供实际落区。</summary>
    internal static SpellVolume GroundVolume(in SpellFrame frame, float radius)
    {
        float reach = radius * GroundScale(frame.Size);
        return new SpellVolume(frame.Position + Vector3.forward * .025f,
            new Vector3(reach, reach, .025f), frame.Forward, true);
    }

    /// <summary>从实际地面触点查找对应范围内的敌人。</summary>
    internal static void ContactGroundCircle(SpellEffectContext context, float footHeight,
        bool skipSwimming = false, bool preferSelected = true, Predicate<Actor> accepts = null,
        bool relativeHeight = false)
    {
        var world = (WorldSpellCast)context.World;
        Vector3 point = context.Result.Point;
        if (!world.Allows(point)) return;
        SpellGroundFootprint ground = context.Result.Ground ??
            SpellGroundFootprint.Circle(point, context.Part.Volume.Half.x, context.Part.Frame.Forward);
        float radius = context.Part.Recipe.Shape is IRadialLanding ? ground.Volume.Half.x : context.Part.Volume.Half.x;
        ground = ConfirmGround(context, ground);
        // 环流和风暴由持续的实际扫面触地，落击已有独立触地事件。
        if (context.Result.Kind is SpellEventKind.Pulse or SpellEventKind.Released &&
            context.Part.Frame.Age >= context.Part.NextSurfaceAt)
        {
            WorldInfluence.Contact(context, ground);
            context.Part.NextSurfaceAt = context.Part.Frame.Age + .4f;
        }
        if (world.Local != null)
        {
            foreach (var target in world.LocalTargets(point, radius))
            {
                var foot = target.Foot;
                if ((relativeHeight ? Mathf.Abs(foot.z - point.z) : foot.z) > footHeight || !IncludesGround(ground, foot)) continue;
                Vector2 away = foot - point;
                context.Emit(new SpellEvent(SpellEventKind.Actor, foot, target.Id,
                    direction: away.sqrMagnitude > 1e-6f ? away.normalized : context.Part.Frame.Forward,
                    ground: ground, recipientFoot: foot));
            }
            return;
        }
        var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom,
            preferSelected ? context.Part.Step.TargetId : 0L);
        foreach (Actor actor in CombatTargeting.EnemiesAround(point, radius, enemies))
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            float difference = relativeHeight ? Mathf.Abs(foot.z - context.Result.Point.z) : foot.z;
            if (difference > footHeight || (skipSwimming && actor.isAffectedByLiquid()) ||
                accepts?.Invoke(actor) == false || !world.Allows(foot) || !IncludesGround(ground, foot)) continue;
            Vector2 outward = (Vector2)(foot - point);
            context.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id,
                direction: outward.sqrMagnitude > 1e-6f ? outward.normalized : context.Part.Frame.Forward,
                ground: ground, recipientFoot: foot));
        }
    }

    /// <summary>将本次真正生效的地格交给整阵，包括没有人物的阵位。</summary>
    internal static SpellGroundFootprint ConfirmGround(SpellEffectContext effect, in SpellGroundFootprint area)
    {
        if (!effect.RecordsFormationGround) return area;
        if (area.Cells != null && effect.Part.Recipe.Shape is IRadialLanding)
        {
            effect.RecordGround(area);
            return area;
        }
        var field = new GroundCoverageV4.Field((WorldSpellCast)effect.World, area, effect.Part.Step.FollowPermission);
        field.Refresh();
        var actual = field.Footprint;
        effect.RecordGround(actual);
        return actual;
    }

    internal static bool IncludesGround(in SpellGroundFootprint area, Vector2 point) => area.Cells switch
    {
        HashSet<Vector2Int> cells => cells.Contains(Vector2Int.FloorToInt(point)),
        _ => true,
    };

    /// <summary>复用原有抗性、护盾和伤害处理，实际结算后才发出伤害或格挡事件。</summary>
    internal static EffectRule Damage(float amount, ElementComposition element, bool scaleWithShape = false,
        SpellRepeat repeat = SpellRepeat.OncePerTarget) =>
        new(SpellEventKind.Actor, context =>
            ApplyDamage(context, scaleWithShape ? amount * GroundScale(context.Part.Frame.ContactSize) : amount, element),
            repeat, emits: SpellEventKind.Damage | SpellEventKind.Blocked) { ConfirmsDirectHit = true };

    /// <summary>把实际接触位置、方向和伤害结果一起送给后续词条。</summary>
    internal static void ApplyDamage(SpellEffectContext context, float amount, ElementComposition element)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        if (!world.Allows(touch.Point)) return;
        amount *= context.Part.Recipe.Potency;
        if (world.Local != null)
        {
            world.QueueLocal(context, amount, element);
            return;
        }
        var hit = CombatDamageEffects.PrepareDamage(world.Caster, amount * world.EffectScale * context.Part.RemainingForce, element,
            damageOrigin: world.OriginFor(context.Part));
        Vector2 direction = touch.DirectionOr(context.Part.Frame.Forward);
        context.AwaitImpact(confirm => CombatDamageEffects.QueueContact(hit, touch.Target, touch.Point, 1f, report =>
        {
            Actor actor = World.world.units.get(touch.Target);
            Vector2? foot = actor?.data == null ? touch.RecipientFoot : (Vector2)SpatialActorPose.Foot(actor);
            confirm(DamageResult(touch, direction, report, foot));
        }));
    }

    /// <summary>穿行与接续共用已经确认的生命差和护盾吸收量。</summary>
    internal static SpellEvent DamageResult(SpellEvent touch, Vector2 forward, DamageSettlement report, Vector2? foot)
    {
        Vector2 direction = touch.DirectionOr(forward);
        return report.HealthLost > 0
            ? new SpellEvent(SpellEventKind.Damage, touch.Point, touch.Target, report.HealthLost, direction,
                ground: touch.Ground, recipientFoot: foot)
            : report.ShieldAbsorbed > 0f
                ? new SpellEvent(SpellEventKind.Blocked, touch.Point, touch.Target, report.ShieldAbsorbed, direction,
                    SpellSubject.Actor, ground: touch.Ground, recipientFoot: foot)
                : default;
    }

    internal static void Restore(SpellEffectContext context, float fraction)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent contact = context.Result;
        if (world.Local is { } local)
        {
            var recipient = local.Find(contact.Target);
            int added = recipient.Heal(recipient.Maximum * fraction * world.EffectScale, local.Time);
            if (added > 0) context.Emit(new SpellEvent(SpellEventKind.Healed, contact.Point, contact.Target, added,
                contact.Direction, ground: contact.Ground));
            return;
        }
        Actor target = World.world.units.get(contact.Target);
        if (target?.data == null || !target.isAlive() || !world.Allows(contact.Point)) return;
        var before = SpringHealCast.ReadLife(target);
        float asked = Mathf.Min(before.Maximum * fraction * world.EffectScale, before.Maximum - before.Current);
        if (!(asked > 0f)) return;
        CombatResourceEffects.RestoreHealth(target, asked);
        float restored = SpringHealCast.ReadLife(target).Current - before.Current;
        if (restored > 0f)
            context.Emit(new SpellEvent(SpellEventKind.Healed, contact.Point, contact.Target, restored, contact.Direction, ground: contact.Ground));
    }

}
