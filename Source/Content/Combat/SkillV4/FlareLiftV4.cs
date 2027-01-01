using Cultiway.Content.Visuals.PixelFx;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlareLiftCast;
using FlareTouch = Cultiway.Content.Combat.BasicSpells.FlareLiftCast.Touch;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FlareLiftV4
{
    private const float Plant = .01f;
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;
    private static readonly ConditionalWeakTable<SpellInstance, FlareSweep> paths = new();

    internal static SpellRecipe Recipe { get; } = new(new FlareShape())
    {
        Windup = Windup,
        Duration = Plant,
        AfterTravel = Rise,
        Contact = new ContactRule(Stops | SpellEventKind.Ground, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private static AbilityHeightField Terrain => CombatTerrain.BodyTerrain;
    private static Vector2 Across(Vector2 forward) => new(-forward.y, forward.x);

    private sealed class FlareSweep
    {
        internal readonly HashSet<long> Excluded = new();
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Previous = new();
        internal readonly List<int> Faces = new();
        internal Func<WorldTile, bool> Allows;
    }

    private sealed class FlareShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts, IInkBody, ISpellShadowArt
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            CanRaiseAt(cast.Caster, step.Aim, cast.Order) && cast.Allows(step.Aim);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.48f * frame.Size.x, .42f * frame.Size.y, .38f * frame.Size.z),
                frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.Age <= part.Frame.Age) return SpellEventKind.None;
            var sweep = paths.GetValue(part, static _ => new());
            sweep.Allows ??= tile => tile != null && cast.Allows(tile.posV3);
            Vector3 root = next.Position;
            Vector2 forward = part.Step.Forward;
            float scale = next.Size.z;
            AbilityHeightField terrain = Terrain;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            bool settling = next.LandedAge >= 0f;
            if (part.Frame.LandedAge < 0f)
            {
                var first = new AbilityCapsule(0, part.Frame.Position, part.Frame.Position, .045f, null);
                var last = new AbilityCapsule(0, root, root, .045f, null);
                var blocked = new FlareTouch(float.PositiveInfinity, default, EndKind.Flying, 0);
                FindBlock(World.world, terrain, kingdom, cast.Caster.id, sweep.Faces, sweep.Allows, first, last, ref blocked);
                if (blocked.Fraction <= 1f)
                {
                    contacts.Add(new SpellContact(blocked.Fraction,
                        new SpellEvent(SpellEventKind.Obstacle, blocked.Point, blocked.Id, direction: forward)));
                    return SpellEventKind.None;
                }
                if (settling && ValidRoot(cast, root, terrain))
                    contacts.Add(new SpellContact(Mathf.InverseLerp(part.Frame.Age, next.Age, part.Duration),
                        new SpellEvent(SpellEventKind.Ground,
                            new Vector3(root.x, root.y, Floor(terrain, root)), direction: forward)));
            }
            if (!settling || !ValidRoot(cast, root, terrain)) return SpellEventKind.None;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(root, Mathf.Max(1.5f, .93f / scale + .57f), enemies, sweep.Excluded, sweep.Bodies);
            float startAge = Mathf.Max(part.Duration, part.Frame.Age);
            AbilityCapsule before = Tip(terrain, root, forward, scale, (startAge - part.Duration) / Rise);
            for (float start = startAge; start < next.Age;)
            {
                float end = Mathf.Min(next.Age, start + SweepStep);
                AbilityCapsule after = Tip(terrain, root, forward, scale, (end - part.Duration) / Rise);
                var hit = new FlareTouch(float.PositiveInfinity, default, EndKind.Flying, 0);
                FindBlock(World.world, terrain, kingdom, cast.Caster.id, sweep.Faces, sweep.Allows, before, after, ref hit);
                if (WorldSpellCast.FindBarrier(cast.Caster, cast.Caster.id, kingdom, before.A, after.A, after.Radius,
                    out var ward) && ward.Fraction < hit.Fraction)
                    hit = new FlareTouch(ward.Fraction, ward.Point, EndKind.Block, 0);
                float from = Mathf.InverseLerp(part.Frame.Age, next.Age, start);
                float to = Mathf.InverseLerp(part.Frame.Age, next.Age, end);
                FindEnemy(World.world, terrain, sweep.Bodies, sweep.Previous, sweep.Allows, null,
                    before, after, from, to, ref hit);
                if (hit.Kind != EndKind.Flying)
                {
                    SpellEventKind kind = hit.Kind == EndKind.Hit ? SpellEventKind.Actor : SpellEventKind.Obstacle;
                    contacts.Add(new SpellContact(Mathf.Lerp(from, to, hit.Fraction),
                        new SpellEvent(kind, hit.Point, hit.Id, hit.Foot.z, forward)));
                    break;
                }
                before = after;
                start = end;
            }
            sweep.Previous.Clear();
            foreach (var target in sweep.Bodies) sweep.Previous[target.Id] = target.Boundary;
            return SpellEventKind.None;
        }

        private static bool ValidRoot(WorldSpellCast cast, Vector3 root, AbilityHeightField terrain) =>
            root.z - Floor(terrain, root) <= .03f && cast.Allows(root) && DryGround(World.world, root, cast.Order);

        private static AbilityCapsule Tip(AbilityHeightField terrain, Vector2 root, Vector2 forward, float scale, float progress)
        {
            Vector3 point = FlareLiftCast.Path(root, forward, Across(forward), progress, scale);
            point.z += Floor(terrain, point);
            return new AbilityCapsule(0, point, point, Mathf.Lerp(.045f, TipRadius, progress), null);
        }

        public override void DrawPreparation(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,true);
        public override void Draw(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,false);

        private static void Paint(in SpellFrame frame,ISpellBrush brush,bool prep)
        {
            if(brush is not WorldSpellBrush world)return;
            if(!prep&&world.Cast.Local==null&&!ValidRoot(world.Cast,frame.Position,Terrain))return;
            var pose=Lift(world,frame,prep);
            world.Paint(Brushwork.FireWhip,pose,Pigment.Flame,pose.Section.magnitude+pose.Scale*2);
        }

        /// <summary>火舌贴地处细、回挑处粗。用实测弯道和尖端离地高度限制巨相，不再额外乘一遍火柱高度。</summary>
        private static InkPose Lift(WorldSpellBrush world,in SpellFrame frame,bool prep,int end=0,Vector3? contact=null)
        {
            float u=prep?0:Mathf.Clamp01(frame.LandedAge/Rise);
            float physical=Mathf.Max(.125f,frame.ContactSize.z);
            var ground=frame.Position;
            var line=world.Spine(frame.Seed);
            line.Begin();
            for(int j=0;j<=6;j++)
            {
                Vector3 at=FlareLiftCast.Path(ground,frame.Forward,frame.Side,u*j/6,physical);
                at.z+=ground.z;
                line.Push(at);
            }
            if(contact.HasValue)
            {
                Vector3 hit=contact.Value;
                float cut=Mathf.Min(1,(hit.z-ground.z)/Mathf.Max(.001f,line[6].z-ground.z));
                line.Begin();
                for(int j=0;j<6;j++)
                {
                    var at=FlareLiftCast.Path(ground,frame.Forward,frame.Side,Mathf.Max(0,cut)*u*j/6,physical);
                    at.z+=ground.z;
                    line.Push(at);
                }
                line.Push(hit);
            }
            var start=InkPose.Project(ground);
            return new(start,frame.Forward,frame.Side,frame.Age,prep?frame.Progress:u,
                Mathf.Clamp(Mathf.Sqrt(frame.DetailScale),.81f,2.93f),world.Seed+frame.Seed,
                new(u,physical),actionAge:prep?-1:frame.Age,ground:ground.y,working:prep?frame.Progress:1,
                section:InkPose.Project(line[6])-start,path:line,contents:end,tension:frame.Tension);
        }

        public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
        {
            if(brush is not WorldSpellBrush world||(result.Kind&(Stops|SpellEventKind.Expired))==0)return;
            var pose=Lift(world,frame,false,result.Kind==SpellEventKind.Actor?1:-1,
                (result.Kind&Stops)!=0?result.Point:null);
            world.After(Brushwork.FireWhip,pose,Pigment.Flame,frame.DetailScale>1?.73f:Fade,
                pose.Section.magnitude+2.64f*pose.Scale,world.FeedbackAge);
        }
    }
}
