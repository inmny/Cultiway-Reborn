using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ShadowSiphonCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ShadowSiphonV4
{
    internal static SpellRecipe Recipe { get; } = new(new ShadowShape(false))
    {
        Origin = NearFoot,
        Trajectory = Reach,
        Windup = GatherTime,
        Duration = ReachTime,
        AfterTravel = .025f,
        Contact = new ContactRule(SpellEventKind.Actor, SpellEventKind.None),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Neg),
            new(SpellEventKind.Damage, SpellOperations.Bind(SendReturn, SpellOperations.DrainLife), SpellRepeat.OncePerPart)],
    };

    private static Vector3 NearFoot(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .08f;

    private static Vector3 Reach(in CastStep step, float age) =>
        Vector3.Lerp(step.Origin, step.Aim, ReachProgress(age));

    private static float ReachProgress(float age)
    {
        float progress = Mathf.Clamp01(age / ReachTime);
        return progress * (.76f + .24f * progress);
    }

    private static void SendReturn(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Actor source = cast.Caster;
        if (source?.data == null || !source.isAlive()) return;
        ActorData identity = source.data;
        SpellEvent hit = context.Result;
        Vector3 receiver = ReturnPoint(source);
        Vector2 outward = hit.DirectionOr(context.Part.Frame.Forward);
        float seconds = Mathf.Clamp(Vector2.Distance(hit.Point, receiver) / 14f, .16f, .28f);
        float restore = Mathf.Min(MaxRestore, hit.Amount);
        context.Spawn(new SpellRecipe(new ShadowShape(true))
        {
            Origin = SpellOrigins.AtSource,
            Trajectory = (in CastStep step, float age) =>
                ReturnPath(step.Origin, source.data == identity ? ReturnPoint(source) : receiver, outward,
                    Mathf.Clamp01(age / seconds)),
            Windup = CondenseTime,
            Duration = seconds,
            VisualScale = context.Part.Recipe.VisualScale,
            GrowthSeconds = context.Part.Recipe.GrowthSeconds,
            Effects = [new(SpellEventKind.Expired, effect =>
            {
                if (source.data != identity || !source.isAlive() || !cast.Allows(effect.Result.Point)) return;
                float before = SpringHealCast.ReadLife(source).Current;
                CombatResourceEffects.RestoreHealth(source, restore);
                float gained = SpringHealCast.ReadLife(source).Current - before;
                if (gained > 0f) effect.Emit(new SpellEvent(SpellEventKind.Healed, effect.Result.Point, source.id,
                    gained, effect.Part.Frame.Forward));
            }, emits: SpellEventKind.Healed)],
        }, new CastAim(hit.Point, receiver, -outward, source.id));
    }

    private sealed class ShadowShape(bool returning) : SpellShape, IWorldSpellLaunch, IWorldSpellMotion, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            var art = Art(cast.Visuals, part.Step.Index, part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
            art.Launch = part.Step.Origin;
            art.Axis = part.Step.Forward;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            ShadowArt art = Art(cast.Visuals, part.Step.Index, part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
            if (!returning && !part.IsFollowUp && part.Recipe.Origin == (OriginRule)NearFoot)
            {
                Vector2 delta = (Vector2)part.Step.Aim - cast.Caster.current_position;
                part.MoveOrigin(LaunchPoint(cast.Caster, part.Step.Forward, delta.magnitude), part.Step.Forward);
            }
            art.Launch = part.Step.Origin;
            art.Axis = part.Step.Forward;
        }

        public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned)
        {
            if (returning || part.Recipe.Count != 1 || part.Recipe.Trajectory != (TrajectoryRule)Reach ||
                !CanTouch(cast, World.world.units.get(part.Step.TargetId), out Actor target)) return planned;
            Vector2 delta = target.current_position - cast.Caster.current_position;
            return Vector3.Lerp(part.Step.Origin, TouchPoint(target, part.Step.Forward, delta.magnitude), ReachProgress(age));
        }

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position,
            Vector3.Scale(new Vector3(.28f, .28f, .42f), frame.Size), frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (returning || next.LandedAge < 0f) return SpellEventKind.None;
            ShadowArt art = Art(cast.Visuals, next.Seed, part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
            if (art.Spent) return SpellEventKind.None;
            art.Spent = true;
            Actor target = part.Recipe.Count == 1 && part.Recipe.Trajectory == (TrajectoryRule)Reach
                ? World.world.units.get(part.Step.TargetId)
                : WorldSpellEffects.ActorAtSlot(part.Step, actor => CanTouch(cast, actor, out _));
            if (!CanTouch(cast, target, out _)) return SpellEventKind.None;
            Vector3 touch = TouchPoint(target, art.Axis, Vector2.Distance(art.Launch, target.current_position));
            SpellVolume volume = Measure(next);
            if (!volume.SweepPoint(touch, touch, 0f, out _) || !cast.Allows(touch)) return SpellEventKind.None;
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, touch, target.id, direction: art.Axis)));
            return SpellEventKind.None;
        }

        private static bool CanTouch(WorldSpellCast cast, Actor actor, out Actor target)
        {
            target = actor;
            return actor?.data != null && actor.isAlive() &&
                SkillTargetRelationResolver.IsHostile(cast.Caster, actor, cast.AttackKingdom) &&
                (actor.current_position - cast.Caster.current_position).sqrMagnitude <= ShadowSiphonCast.Range * ShadowSiphonCast.Range &&
                cast.Allows(actor.current_position);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        private void Paint(in SpellFrame frame, ISpellBrush brush, bool gather)
        {
            if (brush is not WorldSpellBrush world || world.ContinueArt<ShadowArt>(frame.Seed) is not { } art) return;
            ShadowSiphonDrawing picture = art.Picture;
            picture.BeginFrame(frame.Position);
            float scale = art.Appearance.At(gather ? frame.Progress * GatherTime : GatherTime + frame.Age, art.Appearance.Seconds);
            float open = gather && !returning ? frame.Progress * .87f : 1f;
            if (scale > 1f) picture.GrandFold(art.Launch, frame.Position, frame.Forward,
                gather && !returning ? Mathf.Max(scale, 1f + frame.Progress * 3f) : scale,
                open, returning && !gather ? frame.Progress * .24f : 0f, returning);
            if (returning)
            {
                picture.Contact(art.Launch, -art.Axis, gather ? frame.Progress * .5f : .5f + frame.Age / .10f, true);
                picture.Return(frame.Position, frame.Forward, gather ? frame.Progress : 1f, gather ? 0f : frame.Progress);
            }
            else if (gather) picture.Gather(frame.Position, frame.Forward, frame.Progress);
            else if (!art.Spent) picture.Reach(frame.Position, art.Launch, frame.Forward, frame.Progress);
            picture.Publish();
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.FindArt<ShadowArt>(frame.Seed) is not { } art) return;
            if (result.Kind == SpellEventKind.Healed) art.Recovered = true;
            if (result.Kind == SpellEventKind.Damage) art.Returned = true;
            if (result.Kind != SpellEventKind.Expired) return;
            Vector3 point = result.Point;
            Vector2 axis = frame.Forward;
            float fade = art.Appearance.Target > 1f ? .74f : FadeTime;
            world.KeepArt(frame.Seed, fade, age =>
            {
                art.Picture.BeginFrame(point);
                if (returning || !art.Returned)
                {
                    if (art.Appearance.Target > 1f)
                        art.Picture.GrandFold(point, point, axis, art.Appearance.Target, 1f, age / fade, art.Recovered);
                    art.Picture.Contact(point, axis, Mathf.Clamp01(age / FadeTime), art.Recovered);
                }
                art.Picture.Publish();
            });
        }

        private static ShadowArt Art(WorldSpellBrush world, int seed, float scale, float growth) =>
            world.UseArt(seed, root => new ShadowArt(new ShadowSiphonDrawing(root, scale > 1f), new SpellAppearance(scale, growth)));
    }

    private sealed class ShadowArt(ShadowSiphonDrawing picture, SpellAppearance appearance) : IDisposable
    {
        internal readonly ShadowSiphonDrawing Picture = picture;
        internal readonly SpellAppearance Appearance = appearance;
        internal Vector3 Launch;
        internal Vector2 Axis;
        internal bool Spent, Recovered, Returned;
        public void Dispose() => Picture.Dispose();
    }
}
