using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.TwinLeafCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class TwinLeafV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle;
    internal static SpellRecipe Recipe { get; } = new(new LeafShape())
    {
        Count = 2,
        Interval = SecondRelease - FirstRelease,
        Origin = AtHand,
        Trajectory = SpellTrajectories.Advance(Speed),
        Windup = FirstRelease,
        Duration = FlightTime,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wood)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * LaunchLead + Vector3.forward * .44f;

    private sealed class LeafShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand)
            {
                Vector3 foot = SpatialActorPose.Foot(cast.Caster);
                foot.z += Mathf.Clamp(SpatialActorPose.Height(cast.Caster) * .54f, .25f, .82f);
                part.MoveOrigin(foot + (Vector3)part.Step.Forward * LaunchLead, part.Step.Forward);
            }
            Art(cast.Visuals, part.Step.Index).Launch = part.Step.Origin;
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed)
        {
            if (elapsed >= FirstRelease + .11f) return false;
            bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : caster.flip;
            return PaintPose(renderer, forward, right, elapsed, false);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(HalfLength, Radius, Radius), frame.Size), frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Art(cast.Visuals, part.Step.Index).Find(part.Frame, next, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, (frame.Progress - 1f) * FirstRelease);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            LeafArt art = Art(world, frame.Seed);
            Vector2 axis = result.DirectionOr(frame.Forward);
            var kind = result.Kind == SpellEventKind.Actor ? EffectEventKind.Contact :
                result.Kind == SpellEventKind.Obstacle ? EffectEventKind.Clash : EffectEventKind.Recovering;
            Vector3 end = result.Point;
            if (kind == EffectEventKind.Recovering)
                end += (Vector3)axis * (HalfLength * WorldSpellEffects.GroundScale(frame.ContactSize));
            var contact = new Meeting(frame.Age, end, kind, result.Target);
            float linger = contact.Fade + (frame.Size.z > frame.ContactSize.z ? .14f : 0f);
            SpellFrame stopped = frame;
            world.KeepArt(frame.Seed, linger, age => art.Draw(stopped, contact.Time + age, contact));
        }

        private static LeafArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new LeafArt(root, world.Cast, unchecked((int)world.Cast.Id), index % 2 != 0));
    }

    private sealed class LeafArt(Transform root, WorldSpellCast cast, int seed, bool rear) : IDisposable
    {
        internal Vector3 Launch;
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> excluded = new();
        private TwinLeafDrawing drawing;

        internal void Find(in SpellFrame first, in SpellFrame last, List<SpellContact> contacts)
        {
            Vector2 axis = last.Forward;
            float size = WorldSpellEffects.GroundScale(last.ContactSize);
            var from = Shape(first.Position, first.Forward, size);
            var to = Shape(last.Position, axis, size);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            CombatTargeting.CaptureBodies(last.Position, HalfLength * size + 2.4f,
                new CombatTargeting.CastEnemies(cast.Caster.id, kingdom), excluded, bodies);
            var hit = FindContact(from, to, axis, World.world, kingdom, cast.Caster.id, scope, bodies, previous);
            if (hit.Fraction <= 1f)
                contacts.Add(new SpellContact(hit.Fraction, new SpellEvent(
                    hit.Target == 0 ? SpellEventKind.Obstacle : SpellEventKind.Actor, hit.Point, hit.Target, direction: axis)));
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        internal void Draw(in SpellFrame frame, float age, Meeting? stop = null)
        {
            Vector2 axis = frame.Forward;
            bool right = Mathf.Abs(axis.x) > .01f ? axis.x > 0f : cast.Caster.flip;
            float visual = frame.Size.z / frame.ContactSize.z;
            drawing ??= new TwinLeafDrawing(root, Launch - (Vector3)axis * LaunchLead, Launch, axis, right,
                seed, new SpellAppearance(visual, .22f), WorldSpellEffects.GroundScale(frame.ContactSize));
            drawing.FaceAlong(axis, right);
            drawing.Clear();
            drawing.DrawBeat(rear, frame.Position, age, stop);
            drawing.Publish();
        }

        public void Dispose() => drawing?.Dispose();
    }
}
