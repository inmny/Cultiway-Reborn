using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ThornPierceCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ThornPierceV4
{
    internal static SpellRecipe Recipe { get; } = new(new ThornShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = Windup,
        Duration = .01f,
        AfterTravel = Grow + Hold + Scatter,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle, SpellEventKind.None),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wood)],
    };

    private sealed class ThornShape : SpellShape, IWorldSpellLaunch, ISceneContacts, IInkBody, ISpellShadowArt
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(PointHalfWidth, PointHalfWidth, Lift), frame.Size),
                frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge >= 0f)
            {
                int slot=part.Step.Index;
                var growth=cast.Motion<Growth>(slot) ?? cast.StartMotion(slot,new Growth(cast,part));
                growth.GrowTo(next,contacts);
            }
            return SpellEventKind.None;
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if(brush is not WorldSpellBrush world || world.Cast.Motion<Growth>(frame.Seed) is not { } branch)return;
            branch.Paint(world,frame);
        }
    }

    private sealed class Growth
    {
        private readonly WorldSpellCast cast;
        private readonly Vector2 axis, side;
        private readonly float size, reach;
        private readonly HashSet<long> touched = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly List<SpellContact> nearby = new();
        private Vector3 foot;
        private float front = RootAt, stoppedAt = -1f;
        private bool blocked;

        internal Growth(WorldSpellCast cast, SpellInstance part)
        {
            this.cast = cast;
            axis = part.Step.Forward;
            side = new Vector2(-axis.y, axis.x);
            size = WorldSpellEffects.GroundScale(part.Recipe.Size);
            reach = ThornPierceCast.Range * part.Recipe.Size.y;
        }

        internal void GrowTo(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (stoppedAt >= 0f) return;
            foot = frame.Position;
            float age = Windup + frame.LandedAge;
            float wanted = Mathf.Lerp(RootAt, reach, frame.LandedAge / Grow);
            blocked=cast.SweepDryGround(Cross(RootAt,HalfWidth),Cross(wanted,HalfWidth),out float blockAt,out Vector3 hit);
            float limit = blocked ? Mathf.Lerp(RootAt, wanted, blockAt) : wanted;
            if (touched.Count < MaxHits && limit >= front)
                GatherHits(wanted, limit, contacts);
            if (blocked)
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Obstacle, hit, direction: axis)));
            }
            if (blocked || frame.LandedAge >= Grow) stoppedAt = age;
            front = limit;
        }

        private void GatherHits(float wanted, float limit, List<SpellContact> contacts)
        {
            cast.CaptureBodies(foot, reach, touched, bodies);
            nearby.Clear();
            AbilityCapsule from = Cross(front, PointHalfWidth), to = Cross(wanted, PointHalfWidth);
            foreach (var body in bodies)
            {
                AbilityCapsule last = body.Boundary;
                AbilityCapsule first = previous.TryGetValue(body.Id, out AbilityCapsule old) ? old : last;
                if (!AbilityPairSweep.Find(from, to, first, last, out float at, out Vector3 point, out _)) continue;
                Vector3 feet = Vector3.Lerp(first.A, last.A, at) -
                    Vector3.forward * Mathf.Lerp(first.Radius, last.Radius, at);
                float depth = Vector2.Dot((Vector2)(feet - foot), axis);
                if (depth < RootAt || blocked && Mathf.Max(depth, Mathf.Lerp(front, wanted, at)) >= limit - .00001f ||
                    !cast.DryFoot(feet,true)) continue;
                nearby.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, body.Id, direction: axis)));
            }
            nearby.Sort(static (left, right) => left.Fraction != right.Fraction
                ? left.Fraction.CompareTo(right.Fraction) : left.Result.Target.CompareTo(right.Result.Target));
            foreach (SpellContact contact in nearby)
            {
                touched.Add(contact.Result.Target);
                contacts.Add(contact);
                if (touched.Count == MaxHits) break;
            }
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        private AbilityCapsule Cross(float distance, float width)
        {
            Vector3 point = foot + (Vector3)(axis * distance) + Vector3.forward * Lift;
            Vector3 edge = side * (width * size);
            return new AbilityCapsule(0, point - edge, point + edge, 0f, null);
        }

        /// <summary>绘图只读伸出的实长和第一次受阻时刻，枝尖和判定停在同一点。</summary>
        internal void Paint(WorldSpellBrush brush,in SpellFrame frame)
        {
            float span=front-RootAt;
            if(span<.015f)return;
            float fold=stoppedAt<0?0:Mathf.Clamp01((Windup+frame.LandedAge-stoppedAt-Hold)/Scatter);
            Vector2 root=(Vector2)foot+axis*RootAt;
            var pose=new InkPose(root,axis,side,frame.LandedAge,fold,size,brush.Seed+frame.Seed,
                new(HalfWidth*size,frame.DetailScale),actionAge:frame.LandedAge,ground:root.y,working:1-fold*fold,
                section:axis*span,contents:blocked?1:0,tension:frame.Tension);
            brush.Paint(Brushwork.GrowingBriar,pose,Pigment.WildBough,span+size);
        }
    }
}
