using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.HeavyDewCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>沉露保留干地落击与原版水叶画法，最近敌人的接触独立于衰弱。</summary>
internal static class HeavyDewV4
{
    private const float Height = .94f, Flight = LandAt - ReleaseAt;
    private const SpellEventKind Stops = SpellEventKind.Ground | SpellEventKind.Obstacle;

    /// <summary>默认从脚边向前送露团，触地才检查圈里的实际脚位。</summary>
    internal static SpellRecipe Recipe { get; } = new(new DewShape())
    {
        Origin = AtFront,
        Trajectory = Drop,
        Windup = ReleaseAt,
        Duration = Flight,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, ContactNearest, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects = [new(SpellEventKind.Actor, Weaken, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied)],
    };

    /// <summary>原露团从脚前抬起，每份保留它自己的起点和瞄点。</summary>
    private static Vector3 AtFront(in CastAim aim, Vector3 slot)
    {
        float length = Vector2.Distance(aim.Source, slot);
        return (Vector3)((Vector2)aim.Source + aim.Forward * Mathf.Min(.34f, length)) + Vector3.forward * Height;
    }

    /// <summary>原位移水平匀速，露团的底部向地面越落越快。</summary>
    private static Vector3 Drop(in CastStep step, float age)
    {
        float time = Mathf.Clamp01(age / Flight);
        Vector3 point = Vector3.Lerp(step.Origin, step.Aim, time);
        point.z = Mathf.Lerp(step.Origin.z, step.Aim.z, time * time);
        return point;
    }

    /// <summary>按原选敌规则只认落点附近最近且真正贴地的人物。</summary>
    private static void ContactNearest(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Vector3 centre = context.Result.Point;
        if (!AllowsGround(World.world, centre, world.Order)) return;
        var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom);
        Actor nearest = null;
        float best = float.PositiveInfinity;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, context.Part.Volume.Half.x, enemies))
        {
            if (!WallSparkContact.IsGrounded(World.world, actor) || actor.position_height > 0f ||
                actor.move_jump_offset.y > 0f || actor.isAffectedByLiquid() ||
                !AllowsGround(World.world, actor.current_position, world.Order)) continue;
            float distance = (actor.current_position - (Vector2)centre).sqrMagnitude;
            if (distance > best || distance == best && nearest != null && actor.id >= nearest.id) continue;
            best = distance;
            nearest = actor;
        }
        if (nearest != null)
            context.Emit(new SpellEvent(SpellEventKind.Actor, SpatialActorPose.Foot(nearest), nearest.id,
                direction: context.Part.Frame.Forward));
    }

    /// <summary>调用原来可刷新的衰弱，只把实际成功的状态交给接续。</summary>
    private static void Weaken(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !world.Allows(touch.Point)) return;
        float power = world.Caster.GetExtend().GetPowerLevel();
        var active = CombatStatusEffects.ApplyContactStatus(actor, StatusEffects.Weaken, WeakenTime, world.Caster,
            power, ConstructionStatusApplication.Refresh, new BaseStats { [strings.S.multiplier_damage] = DamageMultiplierDelta });
        if (!active.IsNull)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, touch.Point, touch.Target,
                CombatStatusEffects.GetStatusRemaining(actor, StatusEffects.Weaken), touch.Direction));
    }

    /// <summary>同一滴露团用原画布，从结算过程中更新靠近人物脚边的亮痕。</summary>
    private sealed class DewPicture(HeavyDewDrawing art) : IDisposable
    {
        internal HeavyDewDrawing Art { get; } = art;
        internal Vector2? Foot, Affected;
        public void Dispose() => Art.Dispose();
    }

    /// <summary>复用原露团扁盒、落地圆、挡面碎水与余滴。</summary>
    private sealed class DewShape : SpellShape, IWorldSpellContacts, IWorldSpellPlacement
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            CanPlaceAt(world.Caster, step.Aim, new ActiveAbilityTarget(null, step.Aim, worldScope: world.Order.WorldScope));

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Vector3 from = part.Frame.Position, to = next.Position;
            from.z += GroundAt(from);
            to.z += GroundAt(to);
            if (TryObstruction(World.world, world.Order, from, to, next.Size, out Vector3 touch, out _, out float at))
            {
                touch.z -= GroundAt(touch);
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, touch)));
            }
            return part.Queries & ~SpellEventKind.Obstacle;
        }

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Picture(world, frame).Art.Flight(frame.Position, frame.Position.z, 0f, frame.Progress, ReleaseAt * frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Picture(world, frame).Art.Flight(frame.Position, frame.Position.z, frame.Progress, 1f, ReleaseAt + frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                (result.Kind & (Stops | SpellEventKind.Actor | SpellEventKind.StatusApplied)) == 0) return;
            DewPicture picture = Picture(world, frame);
            if (result.Kind == SpellEventKind.Actor) { picture.Foot = result.Point; return; }
            if (result.Kind == SpellEventKind.StatusApplied) { picture.Affected = result.Point; return; }
            Vector3 point = result.Point;
            float clock = ReleaseAt + frame.Age;
            if (result.Kind == SpellEventKind.Obstacle)
            {
                world.KeepArt(frame.Seed, BlockedTail, age => picture.Art.Block(point, point.z, age, BlockedTail, clock));
                return;
            }
            if (!AllowsGround(World.world, point, world.Cast.Order)) return;
            picture.Art.PlaceLanding(point);
            world.KeepArt(frame.Seed, GroundTail, age => picture.Art.Land(age, picture.Foot, picture.Affected, clock));
        }

        private static DewPicture Picture(WorldSpellBrush world, in SpellFrame frame)
        {
            Vector2 aim = frame.Aim, forward = frame.Forward;
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            float radius = Radius * WorldSpellEffects.GroundScale(frame.Size);
            return world.UseArt(frame.Seed, root => new DewPicture(new HeavyDewDrawing(root, aim, forward,
                seed, radius, default, Vector2.Distance(world.Cast.Caster.current_position, aim))));
        }
    }
}
