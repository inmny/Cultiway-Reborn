using System;
using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SandJawsCast;
using JawTouch = Cultiway.Content.Combat.BasicSpells.SandJawsCast.Touch;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SandJawsV4
{
    private const SpellEventKind Contacts = SpellEventKind.Actor | SpellEventKind.Ground | SpellEventKind.Obstacle |
        SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new JawsShape())
    {
        Origin = SpellOrigins.AtSlot,
        Duration = .01f,
        AfterTravel = SecondStroke + Stroke + .01f,
        Contact = new ContactRule(Contacts, SpellEventKind.Interrupted),
        Effects = [WorldSpellEffects.Damage(SandJawsCast.Damage, ElementComposition.Static.Earth)],
    };

    private sealed class JawsShape : SpellShape, IInkBody, ISpellShadowArt, IWorldSpellLaunch, ISceneContacts, ISpellPartArt
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) => Bind(cast, part);

        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            Art(cast.Visuals, part.Step.Index, part.Frame.Size.x).Forward = part.Step.Forward;

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            JawsArt art = Art(cast.Visuals, part.Step.Index, next.Size.x);
            if (!art.Rooted && (next.Position.z > .03f || !art.Open(next.Position)))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return SpellEventKind.None;
            }
            art.Advance(next.Position, next.LandedAge, contacts);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(Outside + Nose, .84f, .20f), frame.Size), frame.Forward, false);

        // 投送的砂核未接地时只有一粒翻滚的砂石，落地后才出现独立运动的板齿。
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && frame.LandedAge<0)
                world.RollingRock(frame,Mathf.Max(.12f,frame.Age*2),.26f*frame.ContactSize.x,Pigment.Rock);
        }

        private static JawsArt Art(WorldSpellBrush world, int index, float width) => world.UseArt(index,
            _ => new JawsArt(world.Cast, unchecked((int)world.Cast.Id - index), width));
    }

    private sealed class JawsArt(WorldSpellCast cast, int seed, float width) : IInkRemains
    {
        internal bool Rooted;
        internal Vector2 Forward;
        private readonly Board[] boards = [new(FirstStroke, width), new(SecondStroke, width)];
        private Dictionary<long, Vector2> before = new(), after = new();
        private Vector2 slot;
        private float time;
        private int arrived;
        private JawTouch touch;

        internal bool Open(Vector2 point) => cast.DryFoot(point, true);

        private void Place(Vector2 pivot)
        {
            slot = pivot;
            Vector2 across = new(-Forward.y, Forward.x);
            boards[0].Set(slot, Forward, -across);
            boards[1].Set(slot, -Forward, across);
        }

        internal void Advance(Vector2 pivot, float elapsed, List<SpellContact> contacts)
        {
            if (!Rooted)
            {
                Place(pivot);
                Rooted = true;
                ReadFeet(slot, width, cast, before);
                foreach (Board board in boards) Sweep(board, 0f, 0f, elapsed, contacts);
            }
            if (touch.Target == 0) ReadFeet(slot, width, cast, after);
            JawTouch first = default;
            foreach (Board board in boards)
            {
                if (board.Stopped >= 0f) continue;
                if (time < board.Release)
                {
                    Sweep(board, time, Mathf.Min(elapsed, board.Release), elapsed, contacts);
                    if (board.Stopped >= 0f || elapsed < board.Release) continue;
                }
                JawTouch hit = Sweep(board, Mathf.Max(time, board.Release), Mathf.Min(elapsed, board.End), elapsed, contacts);
                if (hit.Precedes(first)) first = hit;
                if (board.Stopped >= 0f || elapsed < board.End) continue;
                board.Stopped = board.End;
                if (++arrived == boards.Length && Open(slot))
                    contacts.Add(new SpellContact(Mathf.InverseLerp(time, elapsed, board.End),
                        new SpellEvent(SpellEventKind.Ground, slot, direction: Forward)));
            }
            if (first.Target != 0)
            {
                JawTouch actual = first;
                contacts.Add(new SpellContact(Mathf.InverseLerp(time, elapsed, first.Time),
                    new SpellEvent(SpellEventKind.Actor, first.Point, first.Target, direction: first.Board.Inward),
                    () => touch = actual));
            }
            time = elapsed;
            (before, after) = (after, before);
        }

        private JawTouch Sweep(Board board, float from, float to, float elapsed, List<SpellContact> contacts)
        {
            Vector2 start = board.Position;
            float reach = Mathf.Lerp(Outside, Inside, Mathf.InverseLerp(board.Release, board.End, to));
            Vector2 end = slot - board.Inward * reach;
            float block = FirstBlock(cast, board, board.Shape(start),
                board.Shape(end), out Vector2 point, out Vector2 away, out long tile, out string phase);
            JawTouch result = touch.Target != 0 || to <= board.Release ? default :
                FirstFoot(cast, board, start, end, from, to, Mathf.InverseLerp(time, elapsed, from),
                    Mathf.InverseLerp(time, elapsed, to), to == elapsed, before, after, block);
            board.Position = Vector2.Lerp(start, end, Mathf.Min(1f, block));
            if (phase == null) return result;
            board.Stopped = Mathf.Lerp(from, to, block);
            board.BlockPoint = point;
            board.Away = away;
            board.NeverFormed = to == 0f;
            contacts.Add(new SpellContact(Mathf.InverseLerp(time, elapsed, board.Stopped),
                new SpellEvent(SpellEventKind.Obstacle, point, tile, direction: away)));
            return result;
        }

        public void Sample(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink) =>
            Picture(brush,frame,pattern,ink,false);

        public void Scatter(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink) =>
            Picture(brush,frame,pattern,ink,true);

        // 半边撞墙独自碎落。余势固定在最后一个真实位置，收住的砂板不会穿过墙继续合拢。
        private void Picture(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink,bool scatter)
        {
            if (!Rooted) return;
            float fade=frame.DetailScale>1f?GrandCrumble:Crumble;
            for (int i=0;i<boards.Length;i++)
            {
                var board=boards[i];
                if (board.NeverFormed || board.Stopped>=0 && time>=board.Stopped+fade) continue;
                var pose=new InkPose(board.Position,board.Inward,board.Along,time,0,
                    board.Width,seed+i,new(Nose,board.Stopped),section:new(board.Release,fade),
                    working:frame.DetailScale,contents:i,tension:frame.Tension,stroke:new(board.End-board.Release,0));
                float reach=board.Width+3;
                if (scatter) brush.After(pattern,pose,ink,fade,reach,brush.FeedbackAge);
                else brush.Paint(pattern,pose,ink,reach);
            }
        }

        public void Dispose() { }
    }
}
