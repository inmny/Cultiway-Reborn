using Cultiway.Content.Visuals.PixelFx;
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

    private sealed class BranchShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, IInkBody, ISpellShadowArt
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
            var frozen=Freeze(world,frame,pose,time,result.Kind==SpellEventKind.Actor?1:-1,result.Point);
            world.After(Brushwork.ForkedLimb,frozen,Pigment.WildBough,
                frame.DetailScale>1f?GrandRecover:Recover,PoseSpan(frozen),world.FeedbackAge);
        }

        private static float PoseSpan(in InkPose pose)=>pose.Section.magnitude+pose.Scale*1.63f+1.21f;

        /// <summary>枝根、节、肘、梢直接取本次接触折线。折断的余势沿用停下来的姿态。</summary>
        private static InkPose Freeze(WorldSpellBrush world,in SpellFrame frame,in BranchPose pose,float time,
            int state=0,Vector3 contact=default)
        {
            var limb=world.Spine(frame.Seed);
            limb.Begin();
            for(int j=0;j<4;j++)limb.Push(pose.Point(j));
            var at=InkPose.Project(pose.Root);
            return new(at,frame.Forward,frame.Side,time,frame.Progress,Mathf.Clamp(Mathf.Sqrt(frame.DetailScale),.8f,3),
                world.Seed+frame.Seed,new(frame.ContactSize.x,frame.DetailScale),actionAge:time-Windup,ground:pose.Root.y,
                working:time<Windup?Mathf.SmoothStep(0,1,time/Windup):1,section:InkPose.Project(pose.Tip)-at,
                path:limb,contents:state,tension:frame.Tension,stroke:InkPose.Project(contact)-at);
        }

        private static void DrawAt(in SpellFrame frame,ISpellBrush brush,float time)
        {
            if(brush is not WorldSpellBrush world)return;
            var pose=Freeze(world,frame,ShapeAt(frame.Position,frame.Forward,frame.ContactSize,time),time);
            world.Paint(Brushwork.ForkedLimb,pose,Pigment.WildBough,PoseSpan(pose));
        }
    }
}
