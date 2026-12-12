using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ChannelRippleCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ChannelRippleV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.WaterReached |
        SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<SpellInstance, WetFront> fronts = new();

    internal static SpellRecipe Recipe { get; } = new(new RippleShape())
    {
        Origin = SpellOrigins.AtSource,
        Duration = .01f,
        AfterTravel = ChannelRippleCast.Range / Speed,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Water)],
    };

    private sealed class WetFront
    {
        internal ChannelRipplePath Path;
        internal Dictionary<long, Vector3> Previous = new(), Next = new();
        internal float Distance;
        internal bool ReachedEdge;

        internal void Capture(WorldSpellCast cast, Vector2 point, Dictionary<long, Vector3> feet)
        {
            feet.Clear();
            if (cast.Local != null)
            {
                foreach (var actor in cast.LocalTargets(point, ChannelRippleCast.Range + 1f))
                    if (cast.Local.Wet(Vector2Int.FloorToInt(actor.Foot))) feet[actor.Id] = actor.Foot;
                return;
            }
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            foreach (Actor actor in CombatTargeting.EnemiesAround(point, ChannelRippleCast.Range + 1f, enemies))
                if (HasFeet(actor) && cast.Allows(actor.current_position)) feet[actor.id] = WetFoot(actor);
        }
    }

    private sealed class RippleShape : SpellShape, IWorldSpellLaunch, ISceneContacts, IWaterRoute, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            var front = fronts.GetValue(part, static _ => new());
            front.Path = new ChannelRipplePath(null, null, part.Step.Origin, part.Step.Forward, cast.Local);
            front.Capture(cast, part.Step.Aim, front.Previous);
            Art(cast.Visuals, part.Step.Index).Front = front;
        }

        public void PrepareWater(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector2 start, Vector2 aim) =>
            scene.Channel(start, aim, false);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(WetFoot(cast.Caster), part.Step.Forward);
            WetFront front = fronts.GetValue(part, static _ => new());
            front.Capture(cast, part.Step.Aim, front.Previous);
            Art(cast.Visuals, part.Step.Index).Front = front;
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            WetFront front = fronts.GetValue(part, static _ => new());
            if (front.Path == null)
            {
                if (next.Position.z > ChannelRipplePath.FootHeight ||
                    ChannelRipplePath.Boundary(ChannelRipplePath.TileAt(World.world, next.Position),
                        cast.Order.WorldScope) != ChannelRipplePath.Edge.None)
                {
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                    return SpellEventKind.None;
                }
                front.Path = new ChannelRipplePath(World.world, cast.Order.WorldScope, next.Position, next.Forward);
                front.Capture(cast, next.Position, front.Previous);
            }

            ChannelRipplePath path = front.Path;
            float wanted = Mathf.Min(ChannelRippleCast.Range, next.LandedAge * Speed);
            float travel = Mathf.Max(0f, wanted - front.Distance);
            ChannelRipplePath.Edge edge = path.FirstEdge(path.At(front.Distance), path.At(wanted), out float last);
            front.Capture(cast, path.Origin, front.Next);
            Vector2 hitFoot = default;
            long target = 0L;
            foreach (var foot in front.Next)
            {
                Vector3 before = front.Previous.TryGetValue(foot.Key, out Vector3 held) ? held : foot.Value;
                if (!path.TryTouch(before, foot.Value, front.Distance, travel, last, out float at) ||
                    at == last && (target == 0 ? edge != ChannelRipplePath.Edge.None : foot.Key >= target)) continue;
                target = foot.Key;
                last = at;
                hitFoot = Vector3.Lerp(before, foot.Value, at);
            }
            front.Distance += travel * last;
            (front.Previous, front.Next) = (front.Next, front.Previous);
            if (target != 0)
                contacts.Add(new SpellContact(last, new SpellEvent(SpellEventKind.Actor, hitFoot, target,
                    direction: path.Direction)));
            else if (edge != ChannelRipplePath.Edge.None)
            {
                front.ReachedEdge = true;
                Vector2 tip = path.At(front.Distance);
                Vector2 wet = path.At(Mathf.Max(0f, front.Distance - .01f));
                bool bank = edge == ChannelRipplePath.Edge.Bank && front.Distance > 0f && cast.Allows(wet) &&
                    path.BoundaryAt(wet) == ChannelRipplePath.Edge.None;
                contacts.Add(new SpellContact(last, new SpellEvent(bank ? SpellEventKind.WaterReached : SpellEventKind.Obstacle,
                    bank ? wet : tip, amount: front.Distance, direction: path.Direction)));
            }
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float distance = Mathf.Max(0f, frame.LandedAge) * Speed;
            return new SpellVolume(frame.Position + (Vector3)(frame.Forward * distance),
                new Vector3(ChannelRipplePath.HalfWidth, ChannelRipplePath.FrontDepth, ChannelRipplePath.FootHeight),
                frame.Forward, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(world.Cast, frame, -1f, default, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            RippleArt art = Art(world, frame.Seed);
            if (art.Front?.Path == null) return;
            SpellFrame stopped = frame;
            Vector2 point = result.Kind == SpellEventKind.Expired
                ? art.Front.Path.At(art.Front.Distance) : result.Point;
            bool hit = result.Kind == SpellEventKind.Actor;
            float duration = frame.Size.z > 1f ? ChannelRippleGrandDrawing.Fade : Fade;
            world.KeepArt(frame.Seed, duration, age => art.Draw(world.Cast, stopped, age, point, hit));
        }

        private static RippleArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new RippleArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class RippleArt(Transform root, int seed) : IDisposable
    {
        internal WetFront Front;
        private ChannelRippleDrawing drawing;
        private ChannelRippleGrandDrawing grand;
        private float size;

        internal void Draw(WorldSpellCast cast, in SpellFrame frame, float after, Vector2 stop, bool hit)
        {
            ChannelRipplePath path = Front?.Path ??
                new ChannelRipplePath(World.world, cast.Order.WorldScope, frame.Position, frame.Forward);
            if (drawing == null || Mathf.Abs(size - frame.Size.z) > .025f)
            {
                Dispose();
                size = frame.Size.z;
                drawing = new ChannelRippleDrawing(root, path, seed);
                if (size > 1f) grand = new ChannelRippleGrandDrawing(root, path, new SpellAppearance(size, 0f));
            }
            float height = Front?.Path == null ? frame.Position.z : 0f;
            float distance = Front?.Path == null ? .18f : Front.Distance;
            float elapsed = Mathf.Max(0f, frame.LandedAge) + Mathf.Max(0f, after);
            bool edge = Front?.ReachedEdge == true;
            drawing.Place(path, height);
            drawing.Draw(distance, elapsed, after, stop, edge, hit);
            grand?.SetPath(path);
            grand?.Draw(distance, elapsed, after, stop, hit || edge, height);
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
            drawing = null;
            grand = null;
        }
    }
}
