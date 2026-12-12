using Cultiway.Core.Skills;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>贴地陷阱只在脚点实际入圈时触发，伏烬与蛰雾各保留自己的画法和命中效果。</summary>
internal static class TrapV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<SpellInstance, EntryState> states = new();

    /// <summary>伏烬由真实脚点翻焰，基础作用为单次火伤。</summary>
    internal static SpellRecipe EmberSnare { get; } = Build(
        new TrapShape<EmberSnareDrawing>(EmberSnareCast.Radius,
            static (world, aim) => EmberSnareCast.CanPlace(world.Caster, Order(world, aim)),
            static (world, point) => EmberSnareCast.AllowsGround(World.world, point, world.Order),
            static (root, seed, _) => new EmberSnareDrawing(root, Vector2.zero, seed),
            static (art, point, size) => art.Place(point, size),
            static (art, fade, _) => art.DrawMound(fade),
            static (art, point, direction, age, _) => art.DrawStrike(point, direction, age),
            EmberSnareDrawing.FadeFor, EmberSnareDrawing.StrikeFor),
        EmberSnareCast.WaitFor, WorldSpellEffects.Damage(EmberSnareCast.BaseDamage, ElementComposition.Static.Fire));

    /// <summary>蛰雾由真实入圈脚点翻壳，基础作用沿用原状况的中毒。</summary>
    internal static SpellRecipe FumePod { get; } = Build(
        new TrapShape<FumePodDrawing>(FumePodCast.Radius,
            static (world, aim) => FumePodCast.CanPlace(world.Caster, Order(world, aim)),
            static (world, point) => FumePodCast.DryGround(World.world, point, world.Order),
            static (root, seed, radius) => new FumePodDrawing(root, Vector2.zero, seed, radius, default),
            static (art, point, size) => art.Place(point, size),
            static (art, fade, time) => art.Shell(fade, time),
            static (art, point, direction, age, time) => art.Open(point, direction, age / FumePodCast.PuffFor, time),
            FumePodCast.FoldFor, FumePodCast.PuffFor),
        FumePodCast.WaitFor,
        new EffectRule(SpellEventKind.Actor, SpellOperations.Bind(ApplyPoison, SpellOperations.Status("poison", FumePodCast.PoisonFor, FumePodCast.PoisonPerSecond)), SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied));

    /// <summary>基础陷阱在指定位置伏地，组合词条可给它别的起点、数量与路线。</summary>
    private static SpellRecipe Build(SpellShape shape, float seconds, EffectRule effect) => new(shape)
    {
        Duration = seconds,
        Contact = new ContactRule(Stops, Stops),
        Effects = [effect],
    };

    private static ActiveAbilityTarget Order(WorldSpellCast cast, Vector3 aim) =>
        new(null, aim, worldScope: cast.Order.WorldScope);

    /// <summary>沿用蛰雾对已有中毒和免疫的检查，以及原生毒伤倍率。</summary>
    private static void ApplyPoison(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !world.Allows(touch.Point) || actor.hasTrait(S_Trait.poison_immune) ||
            CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Poison, out _)) return;
        context.EmitStatus(CombatStatusEffects.ApplyContactStatusValues(actor, StatusEffects.Poison, FumePodCast.PoisonFor,
            world.Caster, world.Caster.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Stack, null,
            tickValue: FumePodCast.PoisonPerSecond * world.EffectScale, tickElement: ElementComposition.Static.Poison));
    }

    /// <summary>保存每拍接地脚点，用于区分一开始就在圈内和之后进入。</summary>
    private sealed class EntryState
    {
        internal readonly Dictionary<long, Vector3> Before = new();
        internal readonly Dictionary<long, Vector3> Now = new();
        internal bool Started;
    }

    /// <summary>用相对陷阱的两拍脚点求首次入圈。陷阱沿路线移动时仍使用实际相对位置。</summary>
    private static bool Enters(Vector2 before, Vector2 after, float radius, out float fraction)
    {
        fraction = 0f;
        Vector2 travel = after - before;
        float gap = before.sqrMagnitude - radius * radius;
        float closing = -Vector2.Dot(before, travel);
        if (gap <= 0f || closing <= 0f) return false;
        float crossing = closing * closing - travel.sqrMagnitude * gap;
        if (crossing <= 0f) return false;
        fraction = gap / (closing + Mathf.Sqrt(crossing));
        return fraction <= 1f;
    }

    /// <summary>脚点碰撞与旧炭床、旧雾壳的实际位置共用同一坐标。</summary>
    private sealed class TrapShape<T>(float radius, Func<WorldSpellCast, Vector3, bool> canPlace,
        Func<WorldSpellCast, Vector2, bool> dry, Func<Transform, int, float, T> create,
        Action<T, Vector3, Vector3> place, Action<T, float, float> cover,
        Action<T, Vector3, Vector2, float, float> trigger, float fadeTime, float strikeTime)
        : SpellShape, ISpellEntryContacts, IWorldSpellLaunch, IWorldSpellPlacement where T : class, IDisposable
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) => canPlace(world, step.Aim);

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            EntryState state = states.GetValue(part, static _ => new());
            if (state.Started) return;
            state.Started = true;
            ReadFeet(world, part.Frame.Position, part.Volume.Half.x, state.Before);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Vector3 position = next.Position;
            if (position.z <= .035f && !Dry(world, position))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, position)));
                return SpellEventKind.None;
            }

            EntryState state = states.GetValue(part, static _ => new());
            Vector2 beforeCentre = part.Frame.Position, centre = position;
            float reach = radius * WorldSpellEffects.GroundScale(next.Size);
            ReadFeet(world, position, reach, state.Now);
            if (position.z <= .035f && part.Frame.Position.z <= .035f)
            {
                long id = 0;
                Vector3 foot = default;
                float first = 1f;
                foreach (var footstep in state.Now)
                {
                    Vector3 after = footstep.Value;
                    float fraction = 1f;
                    if (state.Before.TryGetValue(footstep.Key, out Vector3 before))
                    {
                        if (!Enters((Vector2)before - beforeCentre, (Vector2)after - centre, reach, out fraction))
                            continue;
                        after = Vector3.Lerp(before, after, fraction);
                    }
                    else if (((Vector2)after - centre).sqrMagnitude > reach * reach) continue;
                    if (!Dry(world, after) || fraction > first || fraction == first && id != 0 && footstep.Key >= id)
                        continue;
                    id = footstep.Key;
                    foot = after;
                    first = fraction;
                }
                if (id != 0)
                {
                    Vector2 outward = (Vector2)foot - Vector2.Lerp(beforeCentre, centre, first);
                    contacts.Add(new SpellContact(first, new SpellEvent(SpellEventKind.Actor, foot, id,
                        direction: outward.sqrMagnitude > 1e-6f ? outward.normalized : next.Forward)));
                }
            }
            state.Before.Clear();
            foreach (var footstep in state.Now) state.Before.Add(footstep.Key, footstep.Value);
            return SpellEventKind.None;
        }

        private bool Dry(WorldSpellCast cast, Vector2 point) => cast.Local is { } scene
            ? !scene.Wet(Vector2Int.FloorToInt(point)) && !scene.Wall(Vector2Int.FloorToInt(point)) : dry(cast, point);

        private void ReadFeet(WorldSpellCast world, Vector3 centre, float reach, Dictionary<long, Vector3> feet)
        {
            feet.Clear();
            if (world.Local != null)
            {
                foreach (var target in world.LocalTargets(centre, reach + 2f))
                    if (target.Foot.z <= .001f && Dry(world, target.Foot)) feet[target.Id] = target.Foot;
                return;
            }
            var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom);
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, reach + 2f, enemies))
                if (!actor.asset.is_boat && !actor.isInAir() && !actor.isFlying() && actor.position_height <= .001f &&
                    !actor.isInsideSomething() && !actor.isAffectedByLiquid() && dry(world, actor.current_position))
                    feet[actor.id] = SpatialActorPose.Foot(actor);
        }

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, radius);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            T art = Art(world, frame);
            place(art, frame.Position, frame.Size);
            cover(art, 0f, frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Actor or SpellEventKind.Expired))
                return;
            T art = Art(world, frame);
            place(art, frame.Position, frame.Size);
            float clock = frame.Age;
            if (result.Kind == SpellEventKind.Expired)
            {
                world.KeepArt(frame.Seed, fadeTime, age => cover(art, age / fadeTime, clock + age));
                return;
            }
            Vector3 foot = result.Point;
            Vector2 direction = result.DirectionOr(frame.Forward);
            world.KeepArt(frame.Seed, strikeTime, age => trigger(art, foot, direction, age, clock + age));
        }

        private T Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            float reach = radius * WorldSpellEffects.GroundScale(frame.Size);
            return world.UseArt(frame.Seed, root => create(root, seed, reach));
        }
    }
}
