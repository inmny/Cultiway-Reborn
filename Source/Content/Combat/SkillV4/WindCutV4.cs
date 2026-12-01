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
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, EdgeState>> shapes = new();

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

    /// <summary>保存本份锋线的时点，供旧风面读取走过的路径和上一步原版身体位置。</summary>
    private sealed class EdgeState
    {
        internal SpellInstance Part { get; set; }
        internal Vector3 Size { get; set; }
        internal readonly Dictionary<long, AbilityCapsule> Previous = new();
        internal readonly HashSet<long> Touched = new();
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();

        internal Edge At(float visualClock)
        {
            float progress = Mathf.InverseLerp(ReleaseAt, RecoverAt, visualClock);
            float time = Part.Recipe.Duration * progress;
            CastStep step = Part.Step;
            TrajectoryRule route = Part.Recipe.Trajectory;
            Vector3 tip = route(step, time);
            Vector2 sweep = route(step, Mathf.Min(Part.Recipe.Duration, time + .002f)) -
                route(step, Mathf.Max(0f, time - .002f));
            return BuildEdge(tip, sweep.sqrMagnitude > 1e-8f ? sweep.normalized : step.Forward, Size, visualClock);
        }
    }

    /// <summary>使用原游戏身体边界及原三段风刃。</summary>
    private sealed class BladeShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) => State(cast, part.Step.Index).Part = part;

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            WindCutDrawing.PaintGesture(caster, renderer, forward, elapsed);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            EdgeState state = State(cast, part.Step.Index);
            SpellFrame previous = part.Frame;
            Edge first = BuildEdge(previous.Position, previous.Forward, previous.Size, Clock(previous.Progress));
            Edge last = BuildEdge(next.Position, next.Forward, next.Size, Clock(next.Progress));
            Bounds area = first.WorldBounds();
            area.Encapsulate(last.WorldBounds());
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            CombatTargeting.CaptureBodies(area.center, area.extents.magnitude + 1f, enemies, state.Touched, state.Bodies);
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
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            Bounds bounds = BuildEdge(frame.Position, frame.Forward, frame.Size, Clock(frame.Progress)).WorldBounds();
            return new SpellVolume(bounds.center, bounds.extents, Vector2.right, false);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) DrawAt(world, frame, ReleaseAt * frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) DrawAt(world, frame, Clock(frame.Progress));
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Expired || brush is not WorldSpellBrush world) return;
            WindCutDrawing art = Art(world, frame.Seed);
            SpellFrame end = frame;
            EdgeState state = State(world.Cast, frame.Seed);
            state.Size = frame.Size;
            Vector2 origin = state.Part.Step.Origin;
            world.KeepArt(frame.Seed, EndAt, age =>
                art.DrawFrame(RecoverAt + age, origin, end.Forward, end.Position.z, world.Cast.Facts,
                    World.world.getCurWorldTime(), end.Position));
        }

        private static float Clock(float progress) => ReleaseAt + Flight * Mathf.Clamp01(progress);

        private static EdgeState State(WorldSpellCast world, int part)
        {
            var parts = shapes.GetValue(world, static _ => new());
            if (!parts.TryGetValue(part, out EdgeState state)) parts.Add(part, state = new EdgeState());
            return state;
        }

        private static void DrawAt(WorldSpellBrush world, in SpellFrame frame, float clock)
        {
            EdgeState state = State(world.Cast, frame.Seed);
            state.Size = frame.Size;
            Art(world, frame.Seed).DrawFrame(clock, state.Part.Step.Origin, frame.Forward, frame.Position.z,
                world.Cast.Facts, World.world.getCurWorldTime(), frame.Position);
        }

        private static WindCutDrawing Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            string damage = $"V4 Damage · {part}", blocked = $"V4 Blocked · {part}";
            return world.UseArt(part, root => new WindCutDrawing(root, seed, default,
                world.Cast.Allows, State(world.Cast, part).At, static time => time,
                fact => fact.Phase == damage || fact.Phase == blocked));
        }
    }
}
