using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BranchSnapCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class BranchSnapV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, HeldTree>> trees = new();

    internal static SpellRecipe Recipe { get; } = new(new BranchShape())
    {
        Origin = AtTree,
        Windup = Windup,
        Duration = Swing,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(Damage, ElementComposition.Static.Wood)],
    };

    private static Vector3 AtTree(in CastAim aim, Vector3 slot) => slot;

    private static BranchPose ShapeAt(Vector3 origin, Vector2 facing, Vector3 size, float at) =>
        Sample(origin, facing, BranchSide(facing), WorldSpellEffects.GroundScale(size), at);

    private sealed class HeldTree(Building tree)
    {
        private readonly BuildingData identity = tree.data;
        private readonly WorldTile tile = tree.current_tile;
        internal Vector3 Point => tile.posV3;
        internal Dictionary<long, AbilityCapsule> Previous = new(), Next = new();
        internal BranchPose? StopPose;

        internal bool Exists(WorldSpellCast cast) => tree.data == identity && tree.current_tile == tile &&
            CanBorrow(cast.Caster, tree, cast.Order.WorldScope) && cast.Allows(Point);
    }

    private sealed class BranchShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            var roots = trees.GetValue(cast, static _ => new());
            if (!roots.TryGetValue(step.Index, out HeldTree root))
            {
                Building tree = FindTree(cast.Caster, new ActiveAbilityTarget(null, step.Aim,
                    worldScope: cast.Order.WorldScope));
                if (tree == null) return false;
                roots.Add(step.Index, root = new HeldTree(tree));
            }
            return root.Exists(cast) && ClearBorrow(cast, root.Point);
        }

        private static bool ClearBorrow(WorldSpellCast cast, Vector3 root)
        {
            Vector3 foot = cast.Caster.current_position;
            return !TryTerrain(World.world, cast.Order.WorldScope, new AbilityCapsule(0, foot, foot, 0f, null),
                new AbilityCapsule(0, root, root, 0f, null), out _, out _);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            HeldTree root = trees.GetValue(cast, static _ => new())[part.Step.Index];
            if (part.Recipe.Origin == (OriginRule)AtTree)
            {
                Vector2 direction = (Vector2)root.Point - cast.Caster.current_position;
                part.MoveOrigin(root.Point, direction.normalized);
            }
            ReadBodies(cast, part.Frame, root.Previous);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            HeldTree tree = trees.GetValue(cast, static _ => new())[part.Step.Index];
            if (!tree.Exists(cast) || !ClearBorrow(cast, tree.Point))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }

            SpellFrame current = part.Frame;
            ReadBodies(cast, next, tree.Next);
            float elapsed = next.Age - current.Age;
            int steps = Mathf.Max(1, Mathf.CeilToInt(elapsed / Step));
            BranchPose before = ShapeAt(current.Position, current.Forward, current.Size,
                Windup + current.Progress * Swing);
            for (int index = 1; index <= steps; index++)
            {
                float start = (index - 1) / (float)steps, end = index / (float)steps;
                BranchPose after = ShapeAt(Vector3.Lerp(current.Position, next.Position, end),
                    Vector2.Lerp(current.Forward, next.Forward, end).normalized, Vector3.Lerp(current.Size, next.Size, end),
                    Windup + Mathf.Lerp(current.Progress, next.Progress, end) * Swing);
                var hit = FirstTouch(World.world, cast.Order.WorldScope, before, after, true, start, end,
                    tree.Previous, tree.Next);
                if (hit.Segment != 0)
                {
                    BranchPose contactPose = before.At(after, hit.Fraction);
                    tree.StopPose = hit.Target == 0 ? contactPose.Clip(hit.Segment, hit.Point) : contactPose;
                    SpellEventKind kind = hit.Target == 0 ? SpellEventKind.Obstacle : SpellEventKind.Actor;
                    contacts.Add(new SpellContact(Mathf.Lerp(start, end, hit.Fraction),
                        new SpellEvent(kind, hit.Point, hit.Target, direction: next.Forward)));
                    return SpellEventKind.None;
                }
                before = after;
            }
            (tree.Previous, tree.Next) = (tree.Next, tree.Previous);
            return SpellEventKind.None;
        }

        private static void ReadBodies(WorldSpellCast cast, in SpellFrame frame, Dictionary<long, AbilityCapsule> bodies)
        {
            bodies.Clear();
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            float reach = Reach * WorldSpellEffects.GroundScale(frame.Size) + 1.5f;
            foreach (Actor actor in CombatTargeting.EnemiesAround(frame.Position, reach, enemies))
                if (WallSparkContact.IsGrounded(World.world, actor) && cast.Allows(actor.current_position))
                    bodies[actor.id] = ActorHitBoundary.Create(SpatialActorPose.Foot(actor),
                        SpatialActorPose.Height(actor), Vector3.zero);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, Reach);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress * Windup);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, Windup + frame.Progress * Swing);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            float time = Windup + frame.Progress * Swing;
            trees.GetValue(world.Cast, static _ => new()).TryGetValue(frame.Seed, out var tree);
            BranchPose pose = tree?.StopPose ?? ShapeAt(frame.Position, frame.Forward, frame.ContactSize, time);
            Vector3 point = result.Point;
            bool struck = result.Kind == SpellEventKind.Actor;
            float scale = frame.Size.z;
            float tail = scale > 1f ? GrandRecover : Recover;
            BranchArt art = Art(world, frame.Seed);
            world.KeepArt(frame.Seed, tail, age => art.Draw(pose, time, age, scale, struck, point));
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float time)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(ShapeAt(frame.Position, frame.Forward, frame.ContactSize, time),
                    time, -1f, frame.Size.z, false, default);
        }

        private static BranchArt Art(WorldSpellBrush world, int part) =>
            world.UseArt(part, root => new BranchArt(root));
    }

    private sealed class BranchArt(Transform root) : IDisposable
    {
        private BranchSnapDrawing drawing;
        private BranchSnapGrandDrawing grand;

        internal void Draw(in BranchPose pose, float time, float age, float scale, bool struck, Vector3 point)
        {
            drawing ??= new BranchSnapDrawing(root, pose.Root);
            drawing.Place(pose.Root);
            drawing.Draw(pose, time, age, struck, point);
            if (scale <= 1f) return;
            grand ??= new BranchSnapGrandDrawing(root, pose.Root);
            grand.Place(pose.Root);
            grand.Draw(pose, time, age * (Recover / GrandRecover), scale, struck, point);
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
