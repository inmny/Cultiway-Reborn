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
using static Cultiway.Content.Combat.BasicSpells.RisingPrismCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RisingPrismV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle;
    internal static SpellRecipe Recipe { get; } = new(new PrismShape())
    {
        Origin = AtHand,
        Trajectory = Rise,
        Windup = Windup,
        Duration = .58f,
        DurationByStep = static step => TravelTime(step),
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * .28f + Vector3.forward * .45f;

    private static float TravelTime(in CastStep step) =>
        Mathf.Lerp(.26f, .58f, Vector2.Distance(step.Origin, step.Aim) / RisingPrismCast.Range);

    private static Vector3 Rise(in CastStep step, float time)
    {
        float progress = Mathf.Clamp01(time / TravelTime(step));
        Vector3 position = Vector3.Lerp(step.Origin, step.Aim, progress);
        position.z = Mathf.Lerp(step.Origin.z, step.Aim.z, progress * (.28f + .72f * progress));
        return position;
    }

    private static float Floor(Vector2 point) => CombatTerrain.BodyTerrain?.Sample(point.x, point.y) ?? 0f;

    private sealed class PrismShape : SpellShape, ISpellShadowArt, IWorldSpellBody, IWorldSpellLaunch, IInkBody
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            ActorActionControl stance = null;
            if (UsesHand(part) && part.Recipe.Count == 1)
            {
                stance = ActorActionControl.TryStart(cast.Caster.id);
                if (stance == null) return null;
                cast.Caster.stopMovement();
            }
            return new PrismControl(cast, part, stance);
        }

        private static bool UsesHand(SpellInstance part) =>
            !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            float height = cast.BodyHeight;
            Vector3 origin = UsesHand(part)
                ? Hand(cast.Caster, part.Step.Forward, part.Step.Aim, Mathf.Clamp(height, .55f, 1.15f), 1f)
                : part.Step.Origin;
            Vector3 aim = part.Step.Aim;
            if (part.Recipe.Trajectory == (TrajectoryRule)Rise)
                aim.z = Mathf.Max(origin.z + Floor(origin) - Floor(aim) + .65f * height, 1.65f * height);
            part.MoveOrigin(origin, part.Step.Forward, aim);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.24f, .53f, .30f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        /// <summary>与扫掠共用棱柱六个顶点，洞天没有主图地形高度偏移。</summary>
        private void Paint(in SpellFrame frame, ISpellBrush brush, bool gathering)
        {
            if (brush is not WorldSpellBrush world) return;
            var control = world.Cast.Motion<PrismControl>(frame.Seed);
            float size = control?.BodyScale ?? Mathf.Clamp(world.Cast.BodyHeight, .55f, 1.15f);
            float growth = gathering ? .26f + .74f * frame.Progress : 1f;
            var form = Form(frame, frame.Position, growth * size).Prism.Pose;
            var a = InkPose.Project(form.Vertex(0));
            var pose = new InkPose(a, InkPose.Project(form.Vertex(1)) - a, InkPose.Project(form.Vertex(2)) - a,
                frame.Age, frame.Progress, frame.DetailScale, world.Seed + frame.Seed, InkPose.Project(form.Vertex(3)) - a);
            if (world.Paint(InkPatterns.Prism, pose, SpellSkin.For(SpellV4Decorations.Ice).Color) && Config.shadows_active)
                world.Shade.Shadow(frame.Position, Measure(frame).Half.y * growth, Measure(frame).Half.x * growth, .66f, frame.Forward);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && result.Kind == SpellEventKind.Expired)
                world.After(InkPatterns.Shatter, new(InkPose.Project(frame.Position), frame.Forward, frame.Side,
                    0, 0, frame.DetailScale, world.Seed + frame.Seed), SpellSkin.For(SpellV4Decorations.Ice).Color, Fade);
        }
    }

    /// <summary>以当前中心和真实速度构成棱柱，作用尺寸只乘一次。</summary>
    private static AbilityCapsule Form(in SpellFrame frame, Vector3 position, float size)
    {
        Vector3 axis = frame.Velocity.sqrMagnitude > .0001f ? frame.Velocity :
            (Vector3)frame.Forward + Vector3.forward * .20f;
        return Prism(position, axis, size * WorldSpellEffects.GroundScale(frame.ContactSize), frame.ContactSize.x);
    }

    private sealed class PrismControl(WorldSpellCast cast, SpellInstance part, ActorActionControl stance) : IWorldSpellControl
    {
        internal readonly float BodyScale = Mathf.Clamp(cast.BodyHeight, .55f, 1.15f);
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> excluded = new();
        private readonly List<int> faces = new();

        public bool CanRelease() => stance?.IsHeld != false && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.Age >= Recovery) stance?.Dispose();
            var first = part.Frame;
            var from = Form(first, first.Position + Vector3.forward * Floor(first.Position), BodyScale);
            var to = Form(next, next.Position + Vector3.forward * Floor(next.Position), BodyScale);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(next.Position, 3f, enemies, excluded, bodies);
            var touch = new RisingPrismCast.Touch(float.PositiveInfinity, default, default, null);
            FindObstruction(from, to, kingdom, cast.Caster.id, CombatTerrain.BodyTerrain, faces, ref touch);
            FindAirBody(from, to, 0f, 1f, bodies, previous, Floor, cast.Allows, ref touch);
            if (touch.Phase != null)
            {
                Vector3 point = touch.Point;
                point.z -= Floor(point);
                contacts.Add(new SpellContact(touch.Fraction, new SpellEvent(
                    touch.Target == 0 ? SpellEventKind.Obstacle : SpellEventKind.Actor, point, touch.Target,
                    direction: next.Forward)));
            }
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        public void Dispose() => stance?.Dispose();
    }
}
