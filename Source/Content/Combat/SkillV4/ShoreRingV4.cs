using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ShoreRingCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ShoreRingV4
{
    private const float Press = .01f;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, RingPass>> rings = new();

    internal static SpellRecipe Recipe { get; } = new(new RingShape())
    {
        Windup = PressAt - Press,
        Duration = Press,
        AfterTravel = Travel + Drain,
        Contact = new ContactRule(SpellEventKind.Ground | SpellEventKind.Actor | SpellEventKind.Obstacle,
            SpellEventKind.None),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Water)],
    };

    private static bool CanPress(WorldSpellCast cast, Vector2 point) =>
        cast.Allows(point) && ShoreRingGround.Allows(World.world, point, cast.Order);

    private sealed class RingShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) => CanPress(cast, step.Aim);

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f || part.Frame.LandedAge >= Travel) return SpellEventKind.None;
            Dictionary<int, RingPass> casts = rings.GetValue(cast, static _ => new());
            Vector3 centre = next.Position;
            float reach = part.VolumeAt(next).Half.x;
            if (!casts.TryGetValue(part.Step.Index, out RingPass ring))
            {
                ShoreRingGround ground = centre.z <= .01f && CanPress(cast, centre)
                    ? new ShoreRingGround(World.world, centre, cast.Order, reach)
                    : null;
                casts.Add(part.Step.Index, ring = new RingPass(ground, reach));
                if (ground != null)
                {
                    float fraction = Mathf.InverseLerp(part.Frame.Age, next.Age, part.Duration);
                    contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Ground,
                        (Vector2)centre, direction: next.Forward)));
                }
            }
            if (ring.Ground != null)
                ring.Sweep(cast, centre, reach, PressAt + part.Frame.Age - part.Duration,
                    PressAt + next.LandedAge, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, PressAt * frame.Progress);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.LandedAge >= 0f ? PressAt + frame.LandedAge : PressAt * frame.Progress);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Actor or SpellEventKind.Obstacle)) return;
            RingArt art = Art(world, frame.Seed);
            bool wall = result.Kind == SpellEventKind.Obstacle;
            Vector2 point = (Vector2)result.Point - (wall ? result.Direction * .08f : Vector2.zero);
            art.Splashes.Add((point, result.Direction, result.Amount, wall));
        }

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float beat)
        {
            if (brush is not WorldSpellBrush world) return;
            RingPass ring = null;
            if (rings.TryGetValue(world.Cast, out var casts)) casts.TryGetValue(frame.Seed, out ring);
            if (ring is { Ground: null }) return;
            RingArt art = Art(world, frame.Seed);
            float reach = Radius * WorldSpellEffects.GroundScale(frame.Size);
            art.Draw(world.Cast, frame.Position, reach, frame.Size.z, beat, ring);
        }

        private static RingArt Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new RingArt(new ShoreRingDrawing(root, Vector2.zero, seed, Radius, default)));
        }
    }

    private sealed class RingPass(ShoreRingGround ground, float reach)
    {
        private Dictionary<long, (Vector3 Point, bool Grounded)> feet = new(), nextFeet = new();
        internal ShoreRingGround Ground { get; private set; } = ground;
        internal float Reach { get; private set; } = reach;

        internal void Sweep(WorldSpellCast cast, Vector2 centre, float radius, float previous, float time,
            List<SpellContact> contacts)
        {
            if (Mathf.Abs(radius - Reach) > .025f)
            {
                Reach = radius;
                Ground = new ShoreRingGround(World.world, centre, cast.Order, Reach);
            }
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            nextFeet.Clear();
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, Reach + 1f, enemies))
            {
                Vector3 foot = SpatialActorPose.Foot(actor);
                bool grounded = HasFooting(actor, foot);
                nextFeet[actor.id] = (foot, grounded);
                if (!feet.TryGetValue(actor.id, out var last)) last = (foot, grounded);
                if (!grounded || !last.Grounded || !TrySweepFoot(centre, Reach, last.Point, foot, previous, time,
                    out Vector3 point, out float at) || !Ground.Reaches(point) || !CanPress(cast, point)) continue;
                Add(SpellEventKind.Actor, point, actor.id, at);
            }
            (feet, nextFeet) = (nextFeet, feet);

            foreach (Vector2 face in Ground.IronFaces)
            {
                float at = Arrival(Vector2.Distance(face, centre), Reach);
                if (at > previous && at <= time) Add(SpellEventKind.Obstacle, face, 0L, at);
            }

            void Add(SpellEventKind kind, Vector3 point, long target, float at) =>
                contacts.Add(new SpellContact(Mathf.InverseLerp(previous, time, at),
                    new SpellEvent(kind, point, target, at, ((Vector2)point - centre).normalized)));
        }
    }

    private sealed class RingArt(ShoreRingDrawing drawing) : IDisposable
    {
        private ShoreRingGround terrain;
        private Vector2 centre;
        private float radius;
        internal List<(Vector2 Point, Vector2 Axis, float Time, bool Wall)> Splashes { get; } = new();

        internal void Draw(WorldSpellCast cast, Vector3 point, float reach, float height, float beat, RingPass ring)
        {
            drawing.Fit(point, reach, height);
            if (ring != null && Mathf.Abs(reach - ring.Reach) <= .025f)
            {
                if (terrain != ring.Ground) drawing.ReadGround(terrain = ring.Ground);
            }
            else if (terrain == null || centre != (Vector2)point || Mathf.Abs(reach - radius) > .025f)
            {
                centre = point;
                radius = reach;
                drawing.ReadGround(terrain = new ShoreRingGround(World.world, centre, cast.Order, radius));
            }
            drawing.Draw(beat, beat, Splashes);
        }

        public void Dispose() => drawing.Dispose();
    }
}
