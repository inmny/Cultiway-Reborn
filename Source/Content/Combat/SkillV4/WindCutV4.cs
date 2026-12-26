using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WindCutCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>风切的三段锋线围绕四代的真实位移展开，同一锋线供原画稿和扫掠使用。</summary>
internal static class WindCutV4
{
    private const float Flight = RecoverAt - ReleaseAt;
    private const float EndAt = FinishAt - RecoverAt;

    /// <summary>保留原低位推出、张刃和减速路径，触及人物后的效果可替换。</summary>
    internal static SpellRecipe Recipe { get; } = new(new BladeShape())
    {
        Origin = FromCaster,
        Trajectory = TravelBlade,
        Windup = ReleaseAt,
        Duration = Flight,
        Contact = new ContactRule(SpellEventKind.Actor, SpellEventKind.None),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wind)],
    };

    /// <summary>原推出距离和高度随每个阵位独立分配。</summary>
    private static Vector3 FromCaster(in CastAim aim, Vector3 slot) => aim.Source + (slot - aim.Target) +
        (Vector3)(aim.Forward * DistanceAt(ReleaseAt)) + Vector3.forward * .55f;

    /// <summary>沿用原速度表，从第一拍锋线位置继续走到实际最远端。</summary>
    private static Vector3 TravelBlade(in CastStep step, float age) =>
        step.Origin + (Vector3)(step.Forward *
            (DistanceAt(Mathf.Min(RecoverAt, ReleaseAt + age)) - DistanceAt(ReleaseAt)));

    /// <summary>保存上一拍身体位置及已触及的人物。</summary>
    private sealed class EdgeState
    {
        internal readonly Dictionary<long, AbilityCapsule> Previous = new();
        internal readonly HashSet<long> Touched = new();
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();

    }

    /// <summary>使用原游戏身体边界及原三段风刃。</summary>
    private sealed class BladeShape : SpellShape, ISpellShadowArt, IWorldSpellLaunch, ISceneContacts, IWorldSpellDirectionalFollow, IInkBody
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) => State(cast, part.Step.Index);

        private static EdgeState State(WorldSpellCast cast, int slot) =>
            cast.Motion<EdgeState>(slot) ?? cast.StartMotion(slot, new EdgeState());

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            EdgeState state = State(cast, part.Step.Index);
            SpellFrame previous = part.Frame;
            Edge first = BuildEdge(previous.Position, previous.Forward, previous.Size, Clock(previous.Progress));
            Edge last = BuildEdge(next.Position, next.Forward, next.Size, Clock(next.Progress));
            Bounds area = first.WorldBounds();
            area.Encapsulate(last.WorldBounds());
            cast.CaptureBodies(area.center, area.extents.magnitude + 1f, state.Touched, state.Bodies, part.Step.TargetId);
            foreach (var body in state.Bodies)
            {
                AbilityCapsule to = body.Boundary;
                if (!state.Previous.TryGetValue(body.Id, out AbilityCapsule from)) from = to;
                float fraction = float.PositiveInfinity;
                Vector3 contact = default;
                for (int segment = 0; segment < 3; segment++)
                {
                    if (!AbilityPairSweep.Find(first.Segment(segment), last.Segment(segment), from, to,
                            out float at, out Vector3 point, out _) || at >= fraction) continue;
                    if (!cast.Allows(Vector3.Lerp(from.A, to.A, at)) || !cast.Allows(point)) continue;
                    fraction = at;
                    contact = point;
                }
                if (!float.IsPositiveInfinity(fraction))
                {
                    contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Actor, contact, body.Id,
                        direction: next.Forward)));
                    state.Touched.Add(body.Id);
                }
            }
            state.Previous.Clear();
            foreach (var body in state.Bodies)
                if (!state.Touched.Contains(body.Id)) state.Previous[body.Id] = body.Boundary;
            return part.Queries & (SpellEventKind.Obstacle | SpellEventKind.Blocked);
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            Bounds bounds = BuildEdge(frame.Position, frame.Forward, frame.Size, Clock(frame.Progress)).WorldBounds();
            return new SpellVolume(bounds.center, bounds.extents, Vector2.up, false);
        }

        private static float Clock(float progress) => ReleaseAt + Flight * Mathf.Clamp01(progress);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(brush, frame, ReleaseAt * frame.Progress, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(brush, frame, Clock(frame.Progress), false);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind == SpellEventKind.Expired) Paint(brush, frame, RecoverAt, true);
        }

        /// <summary>逐段沿真实风刃取样，收势留在最后一段锋线。</summary>
        private static void Paint(ISpellBrush brush, in SpellFrame frame, float clock, bool ending)
        {
            if (brush is not WorldSpellBrush world) return;
            var edge = BuildEdge(frame.Position, frame.Forward, frame.Size, clock);
            var ink = SpellSkin.For(SpellV4Decorations.Wind).Color;
            for (int i = 0; i < 3; i++)
            {
                var segment = edge.Segment(i);
                Vector2 a = InkPose.Project(segment.A), b = InkPose.Project(segment.B);
                var pose = new InkPose(a, b - a, frame.Forward * segment.Radius, clock, 0,
                    frame.DetailScale, world.Seed + frame.Seed);
                if (ending) world.After(InkPatterns.Ribbon, pose, ink, EndAt);
                else if (world.Paint(InkPatterns.Ribbon, pose, ink) && Config.shadows_active)
                    world.Shade.ShadowEdge(segment.A, segment.B, segment.Radius, .42f, true);
            }
        }
    }
}
