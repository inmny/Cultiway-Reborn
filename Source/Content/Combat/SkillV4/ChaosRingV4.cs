using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ChaosRingCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ChaosRingV4
{
    private const float RingTime = BaseSweepEnd - ReleaseAt + FadeTime;
    internal static SpellRecipe Recipe { get; } = new(new RingShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = RingTime,
        Contact = new ContactRule(SpellEventKind.Actor, SpellEventKind.None),
        Effects = [WorldSpellEffects.Damage(BaseDamage, new ElementComposition(entropy: 1f))],
    };

    private sealed class RingShape : SpellShape, IWorldSpellContacts, IWorldSpellLaunch, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
            Art(cast.Visuals, part);
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            ChaosRingDrawing.PaintPose(renderer, elapsed);

        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, Radius);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge >= 0f && next.Position.z <= .035f) Art(cast.Visuals, part).Sweep(next, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Draw(frame, brush, frame.Progress * ReleaseAt);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Draw(frame, brush, frame.LandedAge >= 0f ? ReleaseAt + frame.LandedAge : ReleaseAt - .001f);

        private static void Draw(in SpellFrame frame, ISpellBrush brush, float age)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<RingArt>(frame.Seed) is { } art)
                art.Draw((Vector2)frame.Position + Vector2.up * frame.Position.z, age);
        }

        private static RingArt Art(WorldSpellBrush world, SpellInstance part) =>
            world.UseArt(part.Step.Index, root => new RingArt(root, world.Cast, part));
    }

    private sealed class RingArt : IDisposable
    {
        private readonly ChaosRingDrawing drawing;
        private readonly WorldSpellCast cast;
        private readonly float radius, slowRadius;
        private Dictionary<long, Vector3> previous = new(), current = new();
        private readonly HashSet<long> touched = new();
        private float time = ReleaseAt;

        internal RingArt(Transform root, WorldSpellCast cast, SpellInstance part)
        {
            this.cast = cast;
            float size = WorldSpellEffects.GroundScale(part.Recipe.Size);
            radius = Radius * size;
            slowRadius = SlowRadius * Mathf.Min(size, 1f);
            drawing = new ChaosRingDrawing(root, unchecked((int)cast.Id + part.Step.Index), radius,
                new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds), cast.Allows);
        }

        private float Front(float at) => FrontAt(at, radius, slowRadius, BaseSweepEnd);

        internal void Draw(Vector2 centre, float at) =>
            drawing.Draw(centre, at, Front(at), slowRadius, BaseSweepEnd, BaseSweepEnd + FadeTime);

        internal void Sweep(in SpellFrame frame, List<SpellContact> contacts)
        {
            float elapsed = ReleaseAt + frame.LandedAge;
            if (time >= BaseSweepEnd || time >= elapsed) return;
            float end = Mathf.Min(BaseSweepEnd, elapsed);
            Vector2 centre = frame.Position;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            current.Clear();
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius + 3f, enemies))
            {
                if (actor.isInAir() || touched.Contains(actor.id)) continue;
                Vector3 foot = new(actor.current_position.x, actor.current_position.y, actor.position_height);
                Vector3 old = previous.TryGetValue(actor.id, out Vector3 prior) ? prior : foot;
                if (time < SlowAt && Touch(actor.id, centre, old, foot, time, Mathf.Min(end, SlowAt), elapsed, contacts) ||
                    end > SlowAt && Touch(actor.id, centre, old, foot, Mathf.Max(time, SlowAt), end, elapsed, contacts))
                    touched.Add(actor.id);
                else current[actor.id] = foot;
            }
            (previous, current) = (current, previous);
            time = end;
        }

        private bool Touch(long actor, Vector2 centre, Vector3 old, Vector3 latest, float start, float end,
            float elapsed, List<SpellContact> contacts)
        {
            Vector3 from = Vector3.Lerp(old, latest, Mathf.InverseLerp(time, elapsed, start));
            Vector3 to = Vector3.Lerp(old, latest, Mathf.InverseLerp(time, elapsed, end));
            if (Mathf.Min(from.z, to.z) > GroundReach) return false;
            float enter = from.z > GroundReach ? Mathf.InverseLerp(from.z, to.z, GroundReach) : 0f;
            float leave = to.z > GroundReach ? Mathf.InverseLerp(from.z, to.z, GroundReach) : 1f;
            Vector3 step = Vector3.Lerp(from, to, leave) - Vector3.Lerp(from, to, enter);
            Vector3 first = Vector3.Lerp(from, to, enter);
            var (early, late) = Crossings((Vector2)first - centre, step,
                Front(Mathf.Lerp(start, end, enter)), Front(Mathf.Lerp(start, end, leave)));
            return Report(early) || Report(late);

            bool Report(double fraction)
            {
                if (fraction < -.0000001d || fraction > 1.0000001d) return false;
                Vector3 point = first + step * (float)fraction;
                if (!cast.Allows(point)) return false;
                float sample = Mathf.Lerp(start, end, Mathf.Lerp(enter, leave, (float)fraction));
                contacts.Add(new SpellContact(Mathf.InverseLerp(time, elapsed, sample),
                    new SpellEvent(SpellEventKind.Actor, point, actor, direction: ((Vector2)point - centre).normalized)));
                return true;
            }
        }

        public void Dispose() => drawing.Dispose();
    }
}
