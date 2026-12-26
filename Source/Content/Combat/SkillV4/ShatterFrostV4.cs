using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ShatterFrostCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ShatterFrostV4
{
    private const SpellEventKind Stops = SpellEventKind.Expired | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new FrostShape())
    {
        Origin = AtFoot,
        Windup = BreakAt,
        Duration = .01f,
        AfterTravel = RecoverAfter + .015f,
        Contact = new ContactRule(SpellEventKind.Actor | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;
    private static float Reach(Vector3 size) => size.y / Mathf.Sqrt(size.x);

    private sealed class FrostShape : SpellShape, IInkBody, ISpellShadowArt, ISceneBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            var wave = cast.StartMotion(part.Step.Index, new FrostWave(cast) { Axis = part.Step.Forward });
            ActorActionControl stance = null;
            if (cast.Local == null && !part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)AtFoot)
            {
                if (!CanStart(actor)) return null;
                stance = ActorActionControl.TryStart(actor.id);
                if (stance == null) return null;
                actor.stopMovement();
                if (actor.asset.can_flip && Mathf.Abs(part.Step.Forward.x) > .01f) actor.setFlip(part.Step.Forward.x > 0f);
            }
            return new FrostControl(cast, part, wave, stance, cast.Foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            cast.Motion<FrostWave>(part.Step.Index).Axis = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtFoot)
                part.MoveOrigin((Vector2)cast.Foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.49f, .44f, .22f), frame.Size), frame.Forward, false);

        private static readonly SpellSkin Skin = SpellSkin.For(SpellV4Decorations.Ice);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                world.Paint(InkPatterns.Gather, new(InkPose.Project(frame.Position), frame.Forward, frame.Side,
                    frame.Age, frame.Progress, frame.DetailScale, world.Seed + frame.Seed), Skin.Color);
        }

        /// <summary>从真实碎面取前后两条边。脚下不可通行的部分不画冰，离体碎片只在收势出现。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.Cast.Motion<FrostWave>(frame.Seed) is not { Planted: true } wave) return;
            float t = Mathf.Clamp01(wave.Clock / FrontFor);
            float spread = frame.Size.x, depth = Reach(frame.Size);
            Vector2 axis = wave.Axis, side = Vector2.Perpendicular(axis);
            int n = Mathf.Clamp(Mathf.CeilToInt(spread * 5), 5, 17);
            for (int i = 0; i < n; i++)
            {
                float lane = (i + .5f) * 2f / n - 1;
                Vector2 front = FacePoint(t, lane, 1), rear = FacePoint(t, lane, 0);
                Vector2 tip = wave.Origin + axis * (front.x * depth) + side * (front.y * spread);
                if (!wave.Open(tip)) continue;
                Vector2 root = wave.Origin + axis * (rear.x * depth) + side * (rear.y * spread);
                Vector2 lift = Vector2.up * (Top(t) + .11f * Mathf.Sin(i * 2.4f));
                var pose = new InkPose((root + tip + lift) * .5f, (tip - root + lift) * .5f,
                    side * (spread * .82f / n), wave.Clock, 1, spread, world.Seed + i);
                world.Paint(InkPatterns.Shard, pose, Skin.Color);
            }
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Expired || brush is not WorldSpellBrush world ||
                world.Cast.Motion<FrostWave>(frame.Seed) is not { Planted: true } wave) return;
            Vector2 tip = wave.Origin + wave.Axis * (FacePoint(1, 0, 1).x * Reach(frame.Size));
            if (wave.Open(tip))
                world.After(Skin.Scatter, new(tip, wave.Axis, frame.Side, 0, 0, frame.DetailScale,
                    world.Seed + frame.Seed), Skin.Color, FinishAfter - RecoverAfter);
        }
    }

    private sealed class FrostControl(WorldSpellCast cast, SpellInstance part, FrostWave wave, ActorActionControl stance,
        Vector2 foot) : IWorldSpellControl
    {
        public bool CanRelease() =>
            (stance == null || stance.IsHeld && CanStart(cast.Caster) &&
                (cast.Caster.current_position - foot).sqrMagnitude <= .20f * .20f) &&
            cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.LandedAge < 0f) return;
            if (!wave.Planted && (next.Position.z > .035f || !wave.Open(next.Position)))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            wave.Advance(next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class FrostWave(WorldSpellCast cast)
    {
        internal Vector2 Axis;
        internal bool Planted;
        internal float Clock;
        internal Vector2 Origin => origin;
        private Vector2 origin;
        private Vector2 Side => new(-Axis.y, Axis.x);
        private readonly HashSet<long> touched = new();
        private Dictionary<long, Vector3> previous = new(), current = new();
        internal bool Open(Vector2 point) => cast.Local is { } scene
            ? !scene.Wall(Vector2Int.FloorToInt(point)) && !scene.Wet(Vector2Int.FloorToInt(point))
            : IsLand(TileAt(World.world, point)) && cast.Allows(point);

        internal void Advance(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (!Planted)
            {
                Planted = true;
                origin = frame.Position;
            }
            if (Clock < FrontFor) Sweep(frame, contacts);
            Clock = frame.LandedAge;
            if (Clock >= RecoverAfter)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, origin, direction: Axis)));
        }

        private void Sweep(in SpellFrame frame, List<SpellContact> contacts)
        {
            float end = Mathf.Min(frame.LandedAge, FrontFor);
            float fraction = Mathf.InverseLerp(Clock, frame.LandedAge, end);
            float reach = Reach(frame.Size), spread = frame.Size.x;
            current.Clear();
            foreach (var (id, foot) in cast.GroundTargets(origin, ShatterFrostCast.Range *
                         Mathf.Max(1f, Mathf.Max(reach, spread)) + 2f, true))
            {
                if (touched.Contains(id)) continue;
                current[id] = foot;
                if (!previous.TryGetValue(id, out Vector3 before)) before = foot;
                Vector3 after = Vector3.Lerp(before, foot, fraction);
                if (!Overlap(Local(before, reach, spread), Local(after, reach, spread), Clock / FrontFor, end / FrontFor,
                        out float enter, out float leave) ||
                    !FindGround(before, after, ref enter, leave, Open, out Vector3 touch)) continue;
                touched.Add(id);
                contacts.Add(new SpellContact(fraction * enter,
                    new SpellEvent(SpellEventKind.Actor, touch, id, direction: Axis)));
            }
            (previous, current) = (current, previous);
        }

        private Vector3 Local(Vector3 point, float reach, float spread)
        {
            Vector2 offset = (Vector2)point - origin;
            return new Vector3(Vector2.Dot(offset, Axis) / reach, Vector2.Dot(offset, Side) / spread, point.z);
        }
    }
}
