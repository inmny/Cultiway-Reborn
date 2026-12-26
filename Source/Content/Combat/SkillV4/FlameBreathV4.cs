using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlameBreathCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FlameBreathV4
{
    internal static SpellRecipe Recipe { get; } = new(new BreathShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = FinishAt - ReleaseAt,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Interrupted, SpellEventKind.Interrupted),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private sealed class BreathShape : SpellShape, IInkBody, ISceneBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            bool atCaster = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource;
            ActorActionControl stance = null;
            if (cast.Local == null && atCaster && part.Recipe.Count == 1)
            {
                stance = ActorActionControl.TryStart(actor.id);
                if (stance == null) return null;
                actor.stopMovement();
            }
            float elevation = Mathf.Clamp(cast.BodyHeight * .73f, .20f, 1.25f);
            return new BreathControl(cast, part, part.Step.Forward, elevation, stance, cast.Foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.31f, .28f, .16f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress * ReleaseAt);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.LandedAge >= 0f ? ReleaseAt + frame.LandedAge : ReleaseAt - .001f);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float age)
        {
            if (brush is not WorldSpellBrush world ||
                world.Cast.Motion<BreathControl>(frame.Seed) is not { } flow) return;
            Vector2 mouth = InkPose.Project(flow.Mouth(frame.Position));
            int seed = world.Seed + frame.Seed;
            float size = WorldSpellEffects.GroundScale(frame.ContactSize);
            if (age < ReleaseAt)
            {
                world.Paint(InkPatterns.Gather, new(mouth, flow.Axis, frame.Side,
                    age, age / ReleaseAt, size, seed), Pigment.Flame);
                return;
            }
            float fade = Mathf.InverseLerp(CoolAt, FinishAt, age);
            for (int i = 0; i < Tongues.Length; i++)
            {
                var (reach, spread, depth) = TongueAxes(i, age, flow.Axis, 1f, size);
                var outline = Tongues[i].Outline;
                // 按棱柱尖端和中段的截面取样，避免用外接框替代实际扫过的扇面。
                Vector2 path = InkPose.Project(reach * outline[3].x + spread * outline[3].y);
                Vector2 side = InkPose.Project(spread * ((outline[4].y - outline[2].y) * .5f));
                var pose = new InkPose(mouth, path, side, age - ReleaseAt, fade, size, seed + i * 191);
                world.Paint(InkPatterns.Plume, pose, Pigment.Flame, .45f + depth);
            }
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && result.Kind == SpellEventKind.Damage)
                world.After(InkPatterns.Sparks, new(InkPose.Project(result.Point), frame.Forward, frame.Side,
                    0, 0, frame.DetailScale, world.Seed + frame.Seed), Pigment.Flame, .18f);
        }
    }

    /// <summary>身体控制器持有火舌上一拍的扫掠和去重资料，关掉画面仍然正常结算。</summary>
    private sealed class BreathControl(WorldSpellCast cast, SpellInstance part, Vector2 axis, float elevation,
        ActorActionControl stance, Vector3 atStart) : IWorldSpellControl
    {
        internal Vector2 Axis => axis;
        private bool SameFoot => stance == null || stance.IsHeld &&
            (cast.Foot - atStart).sqrMagnitude <= .0225f;

        public bool CanRelease() => SameFoot && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.LandedAge < 0f) return;
            float age = next.LandedAge + ReleaseAt;
            if (!cast.Allows(next.Position) || age < BodyUntil && !SameFoot)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            if (age >= BodyUntil) stance?.Dispose();
            Sweep(next, age, contacts);
        }

        public void Dispose() => stance?.Dispose();

        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> touched = new();
        private readonly (AbilityCapsule Before, AbilityCapsule After, Bounds Bounds)[] sweeps =
            new (AbilityCapsule, AbilityCapsule, Bounds)[Tongues.Length];
        private readonly List<(long Target, float Time, Vector3 Point)> hits = new();
        private float time = ReleaseAt;

        internal Vector3 Mouth(Vector3 foot) =>
            foot + (Vector3)(axis * MouthOffset) + Vector3.forward * elevation;

        internal void Sweep(in SpellFrame frame, float age, List<SpellContact> contacts)
        {
            if (time >= CoolAt || age <= time) return;
            Vector3 mouth = Mouth(frame.Position);
            float size = WorldSpellEffects.GroundScale(frame.ContactSize);
            cast.CaptureBodies(frame.Position, FlameBreathCast.Range * size, touched, bodies);
            for (int index = 1; index < FlameBreathCast.Motion.Length; index++)
            {
                float first = FlameBreathCast.Motion[index - 1].Time, last = FlameBreathCast.Motion[index].Time;
                if (age < first || time >= last) continue;
                SweepTongues((tongue, when) => TongueAt(tongue, when, mouth, axis, 1f, size), time,
                    Mathf.Max(time, first), Mathf.Min(age, last), age, bodies, touched, previous, cast.Allows, sweeps, hits);
                foreach (var hit in hits)
                {
                    touched.Add(hit.Target);
                    Vector2 outward = ((Vector2)(hit.Point - mouth)).normalized;
                    contacts.Add(new SpellContact(Mathf.InverseLerp(time, age, hit.Time),
                        new SpellEvent(SpellEventKind.Actor, hit.Point, hit.Target,
                            direction: outward == Vector2.zero ? axis : outward)));
                }
            }
            previous.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previous[body.Id] = body.Boundary;
            time = age;
        }
    }
}
