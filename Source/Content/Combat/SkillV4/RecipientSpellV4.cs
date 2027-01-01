using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>指人的法术共用实际触身判断，各自保留画法、路线和效果。</summary>
internal static partial class RecipientSpellV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Recipient>> targets = new();

    internal static SpellRecipe Mana { get; } = Build(new ManaShape(), ManaDewCast.GatherTime, ManaDewCast.TravelTime,
        FlyMana, RestoreMana, RecipientChange.Restore("mana", ManaDewCast.ManaGain));
    internal static SpellRecipe Nourish { get; } = Build(new NourishShape(), NourishDewCast.GatherTime,
        NourishDewCast.TravelTime, FlyNourish, RestoreNourishment, RecipientChange.Restore("food", NourishDewCast.MaxNutritionGain));

    private static SpellRecipe Build(SpellShape shape, float windup, float travel, TrajectoryRule trajectory,
        Func<WorldSpellCast, Actor, float> restore, RecipientChange change, OriginRule origin = null, Func<CastStep, float> duration = null,
        SpellEventKind extraStops = SpellEventKind.None) =>
        WithEffect(shape, windup, travel, trajectory, change.Rule(contact => Apply(contact, restore)), origin, duration, extraStops);

    private static SpellRecipe WithEffect(SpellShape shape, float windup, float travel, TrajectoryRule trajectory,
        EffectRule effect, OriginRule origin, Func<CastStep, float> duration = null,
        SpellEventKind extraStops = SpellEventKind.None, float pursuitSpeed = 0f) => new(shape)
    {
        Origin = origin ?? AtHand,
        Windup = windup,
        Trajectory = trajectory,
        Duration = travel,
        DurationByStep = duration,
        PursuitSpeed = pursuitSpeed,
        Contact = new ContactRule(Stops | extraStops, Stops | extraStops),
        Effects = [effect],
        NeedsMotion = (effect.Emits & SpellEventKind.Arrived) != 0,
    };

    private static void Apply(SpellEffectContext context, Func<WorldSpellCast, Actor, float> restore)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        if (!world.Allows(touch.Point) || World.world.units.get(touch.Target) is not { data: not null } actor) return;
        float added = restore(world, actor);
        if (added > 0)
            context.Emit(new SpellEvent(SpellEventKind.ResourceRestored, touch.Point, actor.id, added, touch.Direction));
    }

    private static float RestoreMana(WorldSpellCast world, Actor actor)
    {
        int before = actor.getMana();
        int added = Mathf.Min(ManaDewCast.ManaGain, actor.getMaxMana() - before);
        if (added > 0) actor.setMana(before + added);
        return actor.getMana() - before;
    }

    private static float RestoreNourishment(WorldSpellCast world, Actor actor)
    {
        if (!actor.needsFood()) return 0;
        int before = actor.getNutrition();
        int amount = Mathf.Max(1, Mathf.RoundToInt(NourishDewCast.MaxNutritionGain * world.EffectScale));
        int added = Mathf.Min(amount, actor.getMaxNutrition() - before);
        if (added > 0) actor.setNutrition(before + added);
        return actor.getNutrition() - before;
    }

    private static bool IsLocal(in CastStep step) => step.World is WorldSpellCast { Local: not null };
    private static Actor NativeTarget(in CastStep step) => WorldSpellEffects.NativeTarget(step);

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .48f;
    private static Vector2 Offset(Actor actor) => actor.move_jump_offset + actor.shake_offset;

    private static AbilityCapsule Chest(Actor actor) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);

    private static AbilityCapsule Feet(Actor actor)
    {
        Vector3 foot = SpatialActorPose.Foot(actor);
        return new AbilityCapsule(0, foot, foot, .10f, null);
    }

    private static Vector3 FlyMana(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        if (actor?.data == null && !IsLocal(step)) return step.Origin;
        AbilityCapsule chest = IsLocal(step) ? ActorHitBoundary.Create(step.Aim, 1f, Vector3.zero) : Chest(actor);
        float travel = Mathf.Clamp01(age / ManaDewCast.TravelTime);
        float advance = travel * (.75f + .25f * travel);
        return Vector3.Lerp(step.Origin, (chest.A + chest.B) * .5f, advance) +
               Vector3.forward * (2.6f * travel * (1f - travel));
    }

    private static Vector3 FlyNourish(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        if (actor?.data == null && !IsLocal(step)) return step.Origin;
        float travel = Mathf.Clamp01(age / NourishDewCast.TravelTime);
        return Vector3.Lerp(step.Origin, IsLocal(step) ? step.Aim : SpatialActorPose.Foot(actor), travel) + Vector3.forward * (.92f * travel * (1f - travel));
    }

    private sealed class Recipient(Actor actor, AbilityCapsule body)
    {
        private readonly ActorData identity = actor.data;
        internal Actor Actor { get; } = actor;
        internal AbilityCapsule Previous = body;
        internal Vector2 SourceOffset;
        internal SpellInstance Part;
        internal bool StillHere => Actor.data == identity && Actor.isAlive() && !Actor.isRekt();
    }

    /// <summary>人物的当前身份、碰撞和释放点独立于是否生成画面。</summary>
    private abstract class ContactShape(float lead, TrajectoryRule path, bool settleAtEnd, OriginRule origin = null,
        bool chooseAtSlot = false)
        : SpellShape, IWorldSpellLaunch, IWorldSpellPlacement, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume)
        {
            if (chooseAtSlot)
            {
                Recipient target = Track(world, step);
                return target == null || target.StillHere && CanReach(world, target.Actor);
            }
            Actor actor = NativeTarget(step);
            return actor?.data != null && CanReach(world, actor);
        }

        private bool CanReach(WorldSpellCast world, Actor actor) =>
            Eligible(world.Caster, actor, new ActiveAbilityTarget(actor, actor.current_position,
                attackKingdom: world.AttackKingdom, worldScope: world.Order.WorldScope));

        private Recipient Track(WorldSpellCast world, in CastStep step)
        {
            var parts = targets.GetValue(world, static _ => new());
            if (parts.TryGetValue(step.Index, out var tracked)) return tracked;
            Actor actor = chooseAtSlot ? WorldSpellEffects.ActorAtSlot(step, candidate => CanReach(world, candidate)) :
                NativeTarget(step);
            if (actor?.data == null) return null;
            var recipient = new Recipient(actor, Boundary(actor));
            parts.Add(step.Index, recipient);
            return recipient;
        }

        public virtual void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            Recipient receiver = Track(world, part.Step);
            if (receiver == null)
            {
                if (chooseAtSlot) part.MoveOrigin(part.Step.Origin, part.Step.Forward, targetId: 0L);
                return;
            }
            if (!receiver.StillHere) return;
            Actor actor = receiver.Actor;
            receiver.Part = part;
            receiver.Previous = Boundary(actor);
            if (part.IsFollowUp || part.Recipe.Origin != (origin ?? AtHand))
            {
                if (chooseAtSlot) part.MoveOrigin(part.Step.Origin, part.Step.Forward, targetId: actor.id);
                return;
            }
            Vector2 delta = actor.current_position - world.Caster.current_position;
            Vector2 direction = delta.sqrMagnitude > .0001f ? delta.normalized : part.Step.Forward;
            Vector3 start = ReadOrigin(world.Caster, actor, direction, Mathf.Min(.26f, delta.magnitude * lead));
            Vector3? aim = part.Recipe.Trajectory == path ? ReadAim(actor) : null;
            part.MoveOrigin(start, direction, aim, actor.id);
            receiver.SourceOffset = Offset(world.Caster);
        }

        public virtual SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            targets.GetValue(world, static _ => new()).TryGetValue(part.Step.Index, out var receiver);
            if (receiver == null ? !chooseAtSlot : !receiver.StillHere || !CanReach(world, receiver.Actor))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            AbilityCapsule from = Tip(part.Frame, part.Step.Origin), to = Tip(next, part.Step.Origin);
            SpellContact? blocker = FindObstacle(world, part, from, to, next.Forward);
            if (blocker is { } obstruction) contacts.Add(obstruction);
            if (receiver == null) return SpellEventKind.None;
            AbilityCapsule current = Boundary(receiver.Actor);
            if (settleAtEnd && part.Recipe.Trajectory == path)
            {
                if (next.Progress >= 1f && CanTouch(receiver.Actor) &&
                    AbilityPairSweep.Find(to, to, current, current, out _, out _, out _))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, next.Position,
                        receiver.Actor.id, direction: next.Forward)));
            }
            else if (AbilityPairSweep.FindWithin(from, to, receiver.Previous, current,
                         0f, 1f, blocker?.Fraction ?? float.PositiveInfinity, out float at, out Vector3 touch, out _))
            {
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, touch,
                    receiver.Actor.id, direction: next.Forward)));
            }
            receiver.Previous = current;
            return SpellEventKind.None;
        }

        protected virtual AbilityCapsule Tip(in SpellFrame frame, Vector3 origin) =>
            new(0, frame.Position, frame.Position, Radius * WorldSpellEffects.GroundScale(frame.Size), null);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (Mathf.Max(.15f, Radius) * WorldSpellEffects.GroundScale(frame.Size)),
                frame.Forward, true);

        protected static Vector2 VisualOffset(WorldSpellCast cast, int seed, float progress) =>
            targets.GetValue(cast, static _ => new()).TryGetValue(seed, out var receiver) && receiver.StillHere
                ? Vector2.Lerp(receiver.SourceOffset, Offset(receiver.Actor), progress) : Vector2.zero;

        protected virtual float Radius => .04f;
        protected virtual Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Hand(caster, direction, reach);
        protected virtual Vector3? ReadAim(Actor receiver) => null;
        protected virtual SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward) => null;
        protected virtual bool CanTouch(Actor actor) => true;
        protected abstract bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target);
        protected abstract AbilityCapsule Boundary(Actor actor);
    }

    private abstract class RecipientShape<T>(float lead, TrajectoryRule path, bool settleAtEnd, OriginRule origin = null,
        bool chooseAtSlot = false)
        : ContactShape(lead,path,settleAtEnd,origin,chooseAtSlot) where T : class, IDisposable
    {
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Flight(Art(world, frame), frame, VisualOffset(world.Cast, frame.Seed, 0f), frame.Progress, 0f, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Flight(Art(world, frame), frame, VisualOffset(world.Cast, frame.Seed, frame.Progress), 1f, frame.Progress, 0f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.Expired | Success | SpellEventKind.Intercepted | SpellEventKind.Obstacle)) == 0 ||
                brush is not WorldSpellBrush world) return;
            T art = Art(world, frame);
            float progress = frame.Progress;
            SpellFrame end = new(result.Point, frame.Forward, frame.Size, frame.Age, progress, frame.Seed, frame.Velocity);
            Vector2 offset = VisualOffset(world.Cast, frame.Seed, result.Kind == Success ? 1f : progress);
            if (result.Kind == Success)
            {
                float tail = TailLength(end);
                world.KeepArt(frame.Seed, tail, age => Settle(art, end, offset, age, age / tail));
            }
            else
                world.KeepArt(frame.Seed, Fade, age => Flight(art, end, offset, 1f, progress, age / Fade));
        }

        private T Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            T art = world.UseArt(frame.Seed, root => Create(root, seed));
            if (targets.GetValue(world.Cast, static _ => new()).TryGetValue(frame.Seed, out var receiver) &&
                receiver.StillHere) FitArt(art, receiver.Actor, receiver.Part);
            return art;
        }

        protected abstract float Tail { get; }
        protected virtual float TailLength(in SpellFrame frame) => Tail;
        protected abstract float Fade { get; }
        protected virtual SpellEventKind Success => SpellEventKind.ResourceRestored;
        protected virtual void FitArt(T art, Actor receiver, SpellInstance part) { }
        protected abstract T Create(Transform root, int seed);
        protected abstract void Flight(T art, in SpellFrame frame, Vector2 offset, float gather, float travel, float fade);
        protected abstract void Settle(T art, in SpellFrame frame, Vector2 offset, float age, float progress);
    }

    private sealed class ManaShape() : RecipientShape<ManaDewDrawing>(.28f, FlyMana, false)
    {
        protected override float Tail => ManaDewCast.FilmTime;
        protected override float Fade => ManaDewCast.FadeTime;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            ManaDewCast.CanReachBody(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override ManaDewDrawing Create(Transform root, int seed) => new(root, false);
        protected override void Flight(ManaDewDrawing art, in SpellFrame frame, Vector2 offset, float gather, float travel, float fade)
        {
            Vector2 heading = new(frame.Velocity.x, -frame.Velocity.y - frame.Velocity.z);
            if (heading == Vector2.zero) heading = new Vector2(frame.Forward.x, -frame.Forward.y);
            art.DrawDew(frame.Position, Project(frame.Position, offset), heading.normalized, gather, travel, fade,
                WorldSpellEffects.GroundScale(frame.Size));
        }
        protected override void Settle(ManaDewDrawing art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.DrawContact(Project(frame.Position, offset), frame.Forward.x < 0f ? -1f : 1f, progress);
        private static Vector2 Project(Vector3 point, Vector2 offset) => (Vector2)point + offset + Vector2.up * point.z;
    }

    private sealed class NourishShape() : RecipientShape<NourishDewDrawing>(.30f, FlyNourish, true)
    {
        protected override float Tail => NourishDewCast.SplashTime;
        protected override float Fade => NourishDewCast.FadeTime;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            NourishDewCast.CanReach(caster, actor, caster.current_position, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override NourishDewDrawing Create(Transform root, int seed) => new(root, seed);
        protected override void Flight(NourishDewDrawing art, in SpellFrame frame, Vector2 offset, float gather, float travel, float fade)
        {
            art.PlaceSize(frame.Size);
            art.DrawDew(frame.Position, offset, frame.Forward, gather, travel, fade);
        }
        protected override void Settle(NourishDewDrawing art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.DrawContact(frame.Position, offset, frame.Forward, age, progress, false);
    }
}
