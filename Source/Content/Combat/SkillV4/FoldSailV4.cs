using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FoldSailCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FoldSailV4
{
    internal static SpellRecipe Recipe { get; } = new(new SailShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = FoldTime,
        Duration = .01f,
        AfterTravel = LandingWindow + .96f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground, SpellEventKind.None),
        Effects = [new(SpellEventKind.Actor, Brake, SpellRepeat.OncePerPart, emits: SpellEventKind.Braked)],
    };

    private static void Brake(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.Brake(context, Kept(((WorldSpellCast)context.World).EffectScale));
            return;
        }
        var cast = (WorldSpellCast)context.World;
        Actor actor = cast.Caster;
        SpellEvent contact = context.Result;
        if (actor.id != contact.Target || !CanStart(actor)) return;
        float reduction = 0f;
        if (!cast.ConfirmEffect(context.Part,
                () => (reduction = ReduceSlide(actor, cast.EffectScale, false, out _)) > 0f)) return;
        var art = cast.Visuals.FindArt<SailArt>(context.Part.Step.Index);
        art.Reduced = reduction;
        context.Emit(new SpellEvent(SpellEventKind.Braked, contact.Point, actor.id, reduction, contact.Direction));
    }

    private sealed class SailShape : SpellShape, IWorldSpellLaunch, ISceneMotion, ISceneContacts, IWorldSpellSelfFollow, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part);
        }

        private static bool AtFeet(SpellInstance part) =>
            part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource;

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part);
            Vector3 foot = cast.Foot;
            Vector2 motion = Horizontal(cast.Caster);
            Vector2 axis = motion.sqrMagnitude > .0001f ? motion.normalized : part.Step.Forward;
            part.MoveOrigin(AtFeet(part) ? foot : part.Step.Origin, axis, foot);
        }

        public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned)
        {
            Vector3 foot = cast.Foot;
            if (AtFeet(part) && part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still) return foot;
            var step = new CastStep(part.Step.Origin, foot, part.Step.Forward, part.Step.Start, part.Step.Index,
                part.Step.TargetId, part.Step.Shape, part.IsFollowUp);
            return part.Recipe.Trajectory(step, Mathf.Min(age, part.Duration));
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .20f, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            SailArt art = Art(cast.Visuals, part);
            Actor actor = cast.Caster;
            Vector3 foot = cast.Foot;
            if (cast.LocalCaster is { } person)
            {
                if (!art.Released && Measure(next).SweepPoint(foot, foot, 0f, out _))
                {
                    art.Released = true;
                    art.Reduced = person.Velocity.magnitude;
                    if (art.Reduced > 0f)
                        contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, foot, person.Id,
                            direction: person.Velocity.normalized)));
                }
                else if (!art.CheckedLanding && art.Reduced > 0f && person.Velocity == Vector3.zero && foot.z <= 0f)
                {
                    art.CheckedLanding = true;
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, foot, person.Id,
                        art.Reduced, part.Step.Forward)));
                }
                return SpellEventKind.None;
            }
            if (!art.Released)
            {
                art.Released = true;
                SpellVolume area = Measure(next);
                if (CanStart(actor) && cast.Allows(foot) && area.SweepPoint(foot, foot, 0f, out _))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, foot, actor.id,
                        direction: Horizontal(actor).normalized)));
            }
            else if (!art.CheckedLanding && art.Reduced > 0f)
            {
                bool changedMotion = ConstructedActorImpulse.Owns(actor) || ActorActionControl.ControlsHeight(actor.id) ||
                    actor.isInAir() || actor.isInsideSomething();
                bool landed = actor.position_height <= 0f;
                art.CheckedLanding = changedMotion || landed || next.LandedAge >= LandingWindow ||
                    !actor.under_forces && !landed;
                if (landed && !changedMotion && cast.Allows(foot))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, (Vector2)foot,
                        actor.id, art.Reduced, part.Step.Forward)));
            }
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, frame.Progress);
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, 1f);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float load)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<SailArt>(frame.Seed) is { } art)
                art.Draw(frame, load);
        }

        private static SailArt Art(WorldSpellBrush world, SpellInstance part) =>
            world.UseArt(part.Step.Index, root => new SailArt(root, world.Cast, part));
    }

    private sealed class SailArt : IDisposable
    {
        private readonly WorldSpellCast cast;
        private readonly SpellAppearance appearance;
        private readonly FoldSailDrawing drawing;
        private readonly FoldSailGrandDrawing grand;
        internal bool Released, CheckedLanding;
        internal float Reduced;
        private readonly float size;

        internal SailArt(Transform root, WorldSpellCast cast, SpellInstance part)
        {
            this.cast = cast;
            appearance = new SpellAppearance(part.Recipe.ArtScale, part.Recipe.GrowthSeconds);
            if (appearance.Target > 1f) grand = new FoldSailGrandDrawing(root);
            else drawing = new FoldSailDrawing(root);
            size = Mathf.Clamp(cast.BodyHeight, .66f, 1.4f);
        }

        internal void Draw(in SpellFrame frame, float load)
        {
            Actor source = cast.Caster;
            Vector2 floor = (Vector2)frame.Position + (source?.shake_offset ?? Vector2.zero);
            Vector2 body = floor + (source?.move_jump_offset ?? Vector2.zero) + Vector2.up * frame.Position.z;
            Vector2 direction = source != null && Horizontal(source).sqrMagnitude > .0001f ? Horizontal(source).normalized : frame.Forward;
            float fade = Mathf.Clamp01(frame.LandedAge / (grand == null ? SettleTime : .96f));
            float growth = Mathf.InverseLerp(1f, appearance.Target,
                appearance.At(frame.Age + FoldTime, appearance.Seconds));
            float extent = Mathf.Lerp(Mathf.Lerp(1f, appearance.Target, .58f), appearance.Target, growth);
            drawing?.Draw(floor, body, frame.Position.z, direction, size, load, fade);
            grand?.Draw(floor, body, direction, extent, load, fade, Reduced > 0f);
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
