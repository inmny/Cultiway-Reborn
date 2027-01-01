using System;
using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FissureRidgeCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FissureRidgeV4
{
    private const SpellEventKind Stops = SpellEventKind.Obstacle | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new RidgeShape())
    {
        Origin = FromFoot,
        Windup = SendAt,
        Duration = .01f,
        AfterTravel = FirstLead + (SectionCount - 1) * Beat + .01f,
        Contact = new ContactRule(Stops | SpellEventKind.Actor | SpellEventKind.Ground, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    private static Vector3 FromFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private sealed class RidgeShape : SpellShape, IWorldSpellLaunch, ISceneContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Forward = part.Step.Forward;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Forward = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromFoot)
                part.MoveOrigin((Vector2)cast.Foot, part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            RidgeArt art = Art(cast.Visuals, part.Step.Index);
            if (!art.Placed && (next.Position.z > .035f || !art.Open(next.Position)))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return SpellEventKind.None;
            }
            art.Advance(next, contacts);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(HalfWidth, .42f, .30f), frame.Size), frame.Forward, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Obstacle or SpellEventKind.Expired))
                return;
            RidgeArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            float keep = frame.DetailScale > 1f ? .78f : RidgeLife;
            world.KeepArt(frame.Seed, keep, age => art.Draw(stopped, age));
        }

        private static RidgeArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new RidgeArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class RidgeArt(Transform root, WorldSpellCast cast, int seed) : IInkPieces
    {
        internal bool Placed;
        internal Vector2 Forward;
        private Vector2 origin, obstruction;
        private readonly List<Ridge> ridges = new(SectionCount);
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private FissureRidgeDrawing drawing;
        private float current, segmentStart, segmentEnd = FirstLead, guide, front, blockedAt = -1f;
        private float reach, width, visual;
        private bool ended;

        private Vector2 Across => new(-Forward.y, Forward.x);
        private Vector2 At(float distance) => origin + Forward * distance;

        internal bool Open(Vector2 point)
        {
            var cell = Vector2Int.FloorToInt(point);
            if (cast.Local == null) return OpenTile(World.world.GetTile(cell.x, cell.y), scope);
            return cast.Local.Contains(point) && !cast.Local.Wall(cell) && !cast.Local.Wet(cell);
        }

        private bool OpenOrFlying(Vector2 point) => !Placed || Open(point);

        internal void Advance(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (!Placed)
            {
                origin = frame.Position;
                Placed = true;
            }
            float elapsed = frame.LandedAge;
            float length = FissureRidgeCast.Range * frame.Size.y, halfWidth = HalfWidth * frame.Size.x;
            while (!ended)
            {
                float planned = length * (ridges.Count + 1) / SectionCount;
                float wanted = Mathf.Lerp(guide, planned, Mathf.InverseLerp(segmentStart, segmentEnd, elapsed));
                bool hit = FirstBlock(Open, origin, Forward, halfWidth, wanted, out front, out Vector2 point);
                if (!hit && elapsed < segmentEnd) break;
                float when = hit ? Mathf.Lerp(segmentStart, segmentEnd, Mathf.InverseLerp(guide, planned, front)) : segmentEnd;
                float fraction = Mathf.InverseLerp(current, elapsed, when);
                float from = Mathf.Max(guide, FootGap);
                if (front - from >= MinimumRidge)
                {
                    Ridge ridge = new(from, front, when);
                    ridges.Add(ridge);
                    Raise(ridge, halfWidth, fraction, contacts);
                    guide = front;
                }
                if (hit)
                {
                    blockedAt = when;
                    obstruction = point;
                    contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Obstacle, point, direction: Forward)));
                }
                ended = hit || ridges.Count == SectionCount;
                segmentStart = segmentEnd;
                segmentEnd += Beat;
            }
            current = elapsed;
        }

        private void Raise(in Ridge ridge, float halfWidth, float fraction, List<SpellContact> contacts)
        {
            float halfLength = (ridge.To - ridge.From) * .5f;
            float radius = Mathf.Sqrt(halfLength * halfLength + halfWidth * halfWidth);
            Vector2 centre = At((ridge.From + ridge.To) * .5f);
            var strip = SpellGroundFootprint.Strip(At(ridge.From), At(ridge.To), halfWidth);
            var ground = GroundCoverageV4.Resolve(cast, strip, surface: GroundCoverageV4.Surface.Ground, accepts: Open);
            contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Ground, centre,
                direction: Forward, ground: ground)));
            foreach (var actor in cast.Opponents(centre, radius, cast.Order.Object?.getID() ?? 0L))
            {
                Vector2 foot = actor.Foot, offset = foot - origin;
                float distance = Vector2.Dot(offset, Forward);
                if ((cast.Local == null ? !Grounded(actor.Person) : actor.Foot.z > .0001f) || distance < ridge.From || distance > ridge.To ||
                    Mathf.Abs(Vector2.Dot(offset, Across)) > halfWidth || !Open(foot) || !WorldSpellEffects.IncludesGround(ground, foot)) continue;
                contacts.Add(new SpellContact(fraction,
                    new SpellEvent(SpellEventKind.Actor, foot, actor.Id, direction: Forward, ground: ground)));
            }
        }

        internal void Draw(in SpellFrame frame, float after = 0f)
        {
            Vector2 anchor = Placed ? origin : frame.Position;
            float size = frame.DetailScale;
            float length = FissureRidgeCast.Range * frame.ContactSize.y, halfWidth = HalfWidth * frame.ContactSize.x;
            if (drawing == null || Mathf.Abs(visual - size) > .025f || Mathf.Abs(reach - length) > .025f ||
                Mathf.Abs(width - halfWidth) > .025f)
            {
                drawing?.Dispose();
                visual = size;
                reach = length;
                width = halfWidth;
                drawing = new FissureRidgeDrawing(root, anchor, Forward, Across, OpenOrFlying, seed,
                    length, halfWidth, new SpellAppearance(visual, 0f));
            }
            drawing.Place(anchor, Placed ? 0f : frame.Position.z);
            drawing.Draw(current + after, ridges, guide, Placed ? front : .54f, blockedAt, obstruction,
                size > 1f ? .42f : FallAfter, size > 1f ? .78f : RidgeLife);
        }

        /// <summary>只给已经抬起、还未倒回地里的岩脊取面。每段沿用自己的起落时刻。</summary>
        public void Sample(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink)
        {
            if(!Placed)return;
            bool high=frame.DetailScale>1;
            float fall=high?.42f:FallAfter, life=high?.78f:RidgeLife;
            float r=HalfWidth*frame.ContactSize.x;
            for(int i=0;i<ridges.Count;i++)
            {
                var ridge=ridges[i];
                float age=current-ridge.RaisedAt;
                if(age<0||age>=life)continue;
                var start=At(ridge.From);
                var pose=new InkPose(start,Forward,Across,current,age/life,r,frame.Seed,
                    new Vector2(fall,life),actionAge:age,working:1-Mathf.InverseLerp(fall,life,age),
                    section:At(ridge.To)-start,contents:i,tension:frame.Tension);
                brush.Paint(pattern,pose,ink,r*3+ridge.To-ridge.From);
            }
        }

        public void Dispose() => drawing?.Dispose();
    }
}
