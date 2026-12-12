using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WingSweepCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class WingSweepV4 : SpellShape, IWorldSpellBody, ISpellPartArt
{
    public void Bind(WorldSpellCast cast, SpellInstance part)
    {
        cast.Visuals.UseArt(part.Step.Index, root => new Wing(root, cast, part, null, part.Step.Origin, true));
    }

    internal static SpellRecipe Recipe { get; } = new(new WingSweepV4())
    {
        Origin = SpellOrigins.AtSource,
        Trajectory = SpellTrajectories.Still,
        Windup = ReleaseAt,
        Duration = SweepEnd - ReleaseAt,
        AfterTravel = FinishAt - SweepEnd,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Interrupted, SpellEventKind.Interrupted),
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(Push, SpellOperations.Move(1.6f)), SpellRepeat.OncePerTarget,
            emits: SpellEventKind.Arrived | SpellEventKind.Blocked)],
    };

    private static ConstructionWorldScope Scope(WorldSpellCast cast)
    {
        var scope = cast.Order.WorldScope;
        return scope == null ? null : new ConstructionWorldScope(scope.IsValid, (_, tile) => scope.Allows(cast.WorldAbility, tile));
    }

    private static void Push(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        MapBox map = World.world;
        Actor actor = map.units.get(context.Result.Target);
        if (actor?.data == null || !actor.isAlive() || !Grounded(actor) || actor.under_forces ||
            ConstructedActorImpulse.Owns(actor) || actor.isImmovable() || !actor.asset.can_be_moved_by_powers ||
            ActorActionControl.IsBusy(actor.id)) return;
        Vector2 start = actor.current_position;
        Vector2 axis = context.Result.DirectionOr(context.Part.Frame.Forward);
        float request = PushDistance * Mathf.Clamp01(actor.GetExtend().ForceResponseScale(cast.Caster));
        if (request < StopGap) return;
        float distance = OpenDistance(actor, map, start, axis, request, Scope(cast));
        if (distance < StopGap)
        {
            context.Emit(new SpellEvent(SpellEventKind.Blocked, start, actor.id, direction: axis));
            return;
        }

        ConstructedActorImpulse.BeginDirected(actor, axis * (distance / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        context.AwaitResult(confirm =>
        {
            map.StartCoroutine(WorldSpellEffects.ConfirmSlide(map, cast, actor, start, axis, SlideTime, .30f,
                StopGap, true, result =>
                {
                    if (result.Kind == SpellEventKind.Arrived && Grounded(actor) && result.Amount < request - StopGap)
                        context.Emit(new SpellEvent(SpellEventKind.Blocked, result.Point, result.Target, result.Amount, axis));
                    confirm(result.Kind != SpellEventKind.Arrived || Grounded(actor) ? result : default);
                }));
            return true;
        });
    }

    public bool CanSchedule(SpellRecipe recipe) => true;

    public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
    {
        Actor actor = cast.Caster;
        bool local = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource && part.Recipe.Count == 1;
        Vector2 foot = actor.current_position;
        Vector2 aim = part.Step.Forward;
        bool right = Mathf.Abs(aim.x) > .01f ? aim.x > 0f : actor.flip;
        ActorActionControl stance = null;
        if (local)
        {
            stance = ActorActionControl.TryStart(actor.id);
            if (stance == null) return null;
            actor.stopMovement();
            if (actor.asset.can_flip) actor.setFlip(right);
            part.MoveOrigin(foot, aim);
        }
        return cast.Visuals.UseArt(part.Step.Index, root => new Wing(root, cast, part, stance, foot, right));
    }

    public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Outer);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<Wing>(frame.Seed) is { } art)
            art.Draw(frame.Progress * ReleaseAt);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<Wing>(frame.Seed) is { } art)
            art.Draw(ReleaseAt + frame.Age);
    }

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.FindArt<Wing>(frame.Seed) is { } art)
            art.Note(result);
    }

    private sealed class Wing(Transform root, WorldSpellCast cast, SpellInstance part, ActorActionControl stance,
        Vector2 foot, bool right) : IWorldSpellControl
    {
        private readonly Actor caster = cast.Caster;
        private readonly MapBox map = World.world;
        private readonly ConstructionWorldScope scope = Scope(cast);
        private readonly float half = BaseHalfSweep * WorldSpellEffects.GroundScale(part.Frame.ContactSize);
        private readonly float[] reaches = new float[Mathf.FloorToInt(2f * BaseHalfSweep *
            WorldSpellEffects.GroundScale(part.Frame.ContactSize) / AngleStep) + 1];
        private readonly List<PixelWorldFact> facts = new();
        private WingSweepDrawing drawing;
        private int reached;
        private float swept, tip;
        private bool cleared;
        private Vector2 pivot = part.Step.Origin;
        private Vector2 Aim => part.Step.Forward;
        private bool SameFoot => stance == null || stance.IsHeld && WindStepCast.CanStartGroundStep(caster) &&
            (caster.current_position - foot).sqrMagnitude <= StopGap * StopGap;

        public bool CanRelease() => SameFoot && cast.Allows(part.Step.Origin) && Mathf.Abs(part.Step.Origin.z) <= .05f &&
            WindStepCast.GroundStepPathIsOpen(caster, map, pivot, pivot, scope, AbilityId);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.Age + ReleaseAt >= RecoverAt && stance?.IsHeld == true) stance.Dispose();
            if (next.Age + ReleaseAt < RecoverAt && !SameFoot ||
                !WindStepCast.GroundStepPathIsOpen(caster, map, pivot, next.Position, scope, AbilityId) ||
                Mathf.Abs(next.Position.z) > .05f)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, pivot)));
                return;
            }
            if (swept >= 2f * half) return;
            pivot = next.Position;
            float angle = Mathf.SmoothStep(0f, 2f * half, next.Progress);
            while (reached < reaches.Length && reached * AngleStep <= angle)
            {
                reaches[reached] = OpenDistance(caster, map, pivot, Axis(Aim, half, reached * AngleStep), Outer, scope);
                reached++;
            }
            tip = OpenDistance(caster, map, pivot, Axis(Aim, half, angle), Outer, scope);
            var enemies = new CombatTargeting.CastEnemies(caster.id, cast.AttackKingdom ?? caster.kingdom);
            foreach (Actor actor in CombatTargeting.EnemiesAround(pivot, Outer, enemies))
            {
                Vector2 offset = actor.current_position - pivot;
                if (offset.sqrMagnitude < Inner * Inner || !Grounded(actor)) continue;
                float at = half - Vector2.SignedAngle(Aim, offset);
                if (at < swept || at > angle ||
                    !WindStepCast.GroundStepPathIsOpen(caster, map, pivot, actor.current_position, scope, AbilityId)) continue;
                contacts.Add(new SpellContact(Mathf.InverseLerp(swept, angle, at),
                    new SpellEvent(SpellEventKind.Actor, actor.current_position, actor.id, direction: Tangent(offset.normalized))));
            }
            swept = angle;
        }

        internal void Note(in SpellEvent result)
        {
            if (result.Kind is not (SpellEventKind.Actor or SpellEventKind.Blocked)) return;
            facts.Add(new PixelWorldFact(result.Kind == SpellEventKind.Actor ? "拂翼触身" : "拂翼受阻",
                cast.Visuals.Clock - part.Step.Start + ReleaseAt, map.getCurWorldTime(), result.Target, result.Point, 0, 0f,
                result.Point.z, result.Amount));
        }

        internal void Draw(float at)
        {
            drawing ??= new WingSweepDrawing(root, pivot, Aim, half, reaches,
                new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds), unchecked((int)cast.Id + part.Step.Index));
            if (cast.Local != null)
            {
                swept = Mathf.SmoothStep(0f, 2f * half, part.Frame.Progress);
                while (reached < reaches.Length && reached * AngleStep <= swept)
                {
                    var axis = Axis(Aim, half, reached * AngleStep);
                    tip = 0;
                    for (float distance = .1f; distance <= Outer; distance += .1f)
                    {
                        if (cast.Local.Wall(Vector2Int.FloorToInt(pivot + axis * distance))) break;
                        tip = distance;
                    }
                    reaches[reached++] = tip;
                }
            }
            float front = reached != 0 ? tip : OpenDistance(caster, map, pivot, Axis(Aim, half, 0f), Outer, scope);
            drawing.Draw(pivot, at, swept, front, reached, facts);
        }

        public void Dispose()
        {
            if (cleared) return;
            cleared = true;
            stance?.Dispose();
            drawing?.Dispose();
        }
    }
}
