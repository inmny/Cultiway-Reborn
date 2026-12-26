using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Visuals.PixelFx;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FrostFanCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FrostFanV4
{
    private const SpellEventKind Stops = SpellEventKind.Expired | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new FanShape())
    {
        Origin = FromFoot,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = FrontUntil - ReleaseAt + .015f,
        Contact = new ContactRule(SpellEventKind.Actor | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    private static Vector3 FromFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private sealed class FanShape : SpellShape, IWorldSpellLaunch, IWorldSpellBody, ISpellPartArt, ISceneSweep, IInkBody
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Forward = part.Step.Forward;
        }

        public void SweepLocal(WorldSpellCast cast, SpellInstance part, in SpellFrame frame, List<SpellContact> contacts)
        {
            if (frame.LandedAge >= 0f) Art(cast.Visuals, part.Step.Index).Advance(frame, contacts);
        }

        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor caster = cast.Caster;
            ActorActionControl stance = null;
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)FromFoot)
            {
                if (!CanStart(caster)) return null;
                stance = ActorActionControl.TryStart(caster.id);
                if (stance == null) return null;
                caster.stopMovement();
            }
            return new FanControl(cast, part, Art(cast.Visuals, part.Step.Index), stance);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Forward = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromFoot)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.42f, StartDepth, .08f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Preview(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            FanArt art = Art(world, frame.Seed);
            if (art.Planted) art.Drawing(frame).Draw(art.Clock);
            else art.Preview(frame, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Expired or SpellEventKind.Actor))
                return;
            FanArt art = Art(world, frame.Seed);
            if (!art.Planted) return;
            if (result.Kind == SpellEventKind.Actor)
            {
                var pose = new InkPose(InkPose.Project(result.Point), frame.Forward * .36f, frame.Side,
                    0, 0, .48f, world.Seed + frame.Seed);
                world.After(InkPatterns.Shatter, pose, SpellSkin.For(SpellV4Decorations.Ice).Color, .21f, 1.5f);
                return;
            }
            FrostFanDrawing picture = art.Drawing(frame);
            world.KeepArt(frame.Seed, picture.Finish - art.Clock, age => picture.Draw(art.Clock + age));
        }

        private static FanArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            _ => new FanArt(world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class FanControl(WorldSpellCast cast, SpellInstance part, FanArt art, ActorActionControl stance)
        : IWorldSpellControl
    {
        public bool CanRelease() =>
            (stance == null || stance.IsHeld && CanStart(cast.Caster)) &&
            cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.Age >= PoseUntil - ReleaseAt) stance?.Dispose();
            if (next.LandedAge < 0f) return;
            if (!art.Planted && (next.Position.z > .035f || !art.Open(next.Position)))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            art.Advance(next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class FanArt(WorldSpellCast cast, int seed) : IDisposable
    {
        internal Vector2 Forward;
        internal bool Planted;
        internal float Clock = ReleaseAt;
        private Vector2 origin, previewOrigin;
        private Vector2 Side => new(-Forward.y, Forward.x);
        private readonly HashSet<long> touched = new();
        private Dictionary<long, Vector2> previous = new(), current = new();
        private FrostFanDrawing preview, drawing;

        internal bool Open(Vector2 point) => cast.Local == null
            ? IsLand(TileAt(World.world, point)) && cast.Allows(point)
            : !cast.Local.Wall(Vector2Int.FloorToInt(point)) && !cast.Local.Wet(Vector2Int.FloorToInt(point));

        internal void Advance(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (!Planted)
            {
                origin = frame.Position;
                Planted = true;
                preview?.Dispose();
                preview = null;
            }
            float end = ReleaseAt + frame.LandedAge;
            float finish = Mathf.Min(end, FrontUntil);
            float fraction = Mathf.InverseLerp(Clock, end, finish);
            float scale = WorldSpellEffects.GroundScale(frame.Size);
            float near = FrontAt(Clock), far = FrontAt(finish);
            current.Clear();
            float range = FrostFanCast.Range * scale + 2f;
            if (cast.Local != null)
            {
                foreach (var actor in cast.LocalTargets(origin, range))
                    if (actor.Foot.z <= GroundHeight) Check(actor.Id, actor.Foot);
            }
            else
            {
                var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
                foreach (Actor actor in CombatTargeting.EnemiesAround(origin, range, enemies))
                    if (IsLow(actor)) Check(actor.id, actor.current_position);
            }

            void Check(long id, Vector2 foot)
            {
                if (touched.Contains(id)) return;
                current[id] = foot;
                if (!previous.TryGetValue(id, out Vector2 before)) before = foot;
                Vector2 after = Vector2.Lerp(before, foot, fraction);
                Vector2 localStart = Local(before, scale), localEnd = Local(after, scale);
                float earliest = float.PositiveInfinity;
                for (int wing = -1; wing <= 1; wing += 2)
                    if (Overlap(localStart, localEnd, near, far, wing, out float enter, out float leave))
                        earliest = Mathf.Min(earliest, FirstAllowed(before, after, enter, leave, Open));
                if (float.IsPositiveInfinity(earliest)) return;
                contacts.Add(new SpellContact(fraction * earliest, new SpellEvent(SpellEventKind.Actor,
                    Vector2.Lerp(before, after, earliest), id, direction: Forward), () => touched.Add(id)));
            }
            (previous, current) = (current, previous);
            Clock = finish;
            if (finish >= FrontUntil)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired,
                    origin + Forward * (FrostFanCast.Range * scale), direction: Forward)));
        }

        private Vector2 Local(Vector2 point, float scale) =>
            new Vector2(Vector2.Dot(point - origin, Forward), Vector2.Dot(point - origin, Side)) / scale;

        internal FrostFanDrawing Drawing(in SpellFrame frame) => drawing ??= Make(origin, frame, Open);

        internal void Preview(in SpellFrame frame, float charge)
        {
            Vector2 point = (Vector2)frame.Position + Vector2.up * frame.Position.z;
            if (preview == null)
            {
                previewOrigin = point;
                preview = Make(point, frame, static _ => true);
            }
            preview.Offset(point - previewOrigin);
            preview.Draw(Mathf.Min(ReleaseAt - .001f, charge * ReleaseAt));
        }

        private FrostFanDrawing Make(Vector2 point, in SpellFrame frame, Func<Vector2, bool> allows) =>
            new(cast.Visuals, point, Forward, Side, seed, allows, WorldSpellEffects.GroundScale(frame.ContactSize),
                frame.DetailScale);

        public void Dispose()
        {
            preview?.Dispose();
            drawing?.Dispose();
        }
    }
}
