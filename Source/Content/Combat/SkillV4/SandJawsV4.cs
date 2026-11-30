using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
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

    private sealed class JawsShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) =>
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

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed, frame.ContactSize.x).Draw(frame, -1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind != SpellEventKind.Expired) return;
            JawsArt art = Art(world, frame.Seed, frame.ContactSize.x);
            SpellFrame closed = frame;
            float fade = frame.Size.z > frame.ContactSize.z ? GrandCrumble : Crumble;
            world.KeepArt(frame.Seed, fade, age => art.Draw(closed, age));
        }

        private static JawsArt Art(WorldSpellBrush world, int index, float width) => world.UseArt(index,
            root => new JawsArt(root, world.Cast, unchecked((int)world.Cast.Id - index), width));
    }

    private sealed class JawsArt(Transform root, WorldSpellCast cast, int seed, float width) : IDisposable
    {
        internal bool Rooted;
        internal Vector2 Forward;
        private readonly Board[] boards = [new(FirstStroke, width), new(SecondStroke, width)];
        private Dictionary<long, Vector2> before = new(), after = new();
        private Vector2 slot;
        private float time, visual;
        private int arrived;
        private JawTouch touch;
        private SandJawsDrawing drawing;

        internal bool Open(Vector2 point) => OpenAt(World.world, cast.Order.WorldScope, cast.WorldAbility, point);

        private void Place(Vector2 pivot)
        {
            slot = pivot;
            Vector2 across = new(-Forward.y, Forward.x);
            boards[0].Set(slot, Forward, -across);
            boards[1].Set(slot, -Forward, across);
        }

        internal void Advance(Vector2 pivot, float elapsed, List<SpellContact> contacts)
        {
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            if (!Rooted)
            {
                Place(pivot);
                Rooted = true;
                ReadFeet(slot, width, enemies, before);
                foreach (Board board in boards) Sweep(board, 0f, 0f, elapsed, contacts);
            }
            if (touch.Target == 0) ReadFeet(slot, width, enemies, after);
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
            MapBox map = World.world;
            var scope = cast.Order.WorldScope;
            string ability = cast.WorldAbility;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            float block = FirstBlock(map, scope, ability, kingdom, cast.Caster.id, board, board.Shape(start),
                board.Shape(end), out Vector2 point, out Vector2 away, out long tile, out string phase);
            JawTouch result = touch.Target != 0 || to <= board.Release ? default :
                FirstFoot(map, scope, ability, board, start, end, from, to, Mathf.InverseLerp(time, elapsed, from),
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

        internal void Draw(in SpellFrame frame, float after)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (!Rooted) Place(frame.Position);
            if (drawing == null || Mathf.Abs(visual - scale) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new SandJawsDrawing(root, slot, boards, seed, new SpellAppearance(scale, 0f), Open);
            }
            if (touch.Target != 0) drawing.Touch(touch.Board, touch.Point, touch.Time);
            float clock = Rooted ? time + Mathf.Max(0f, after) : FirstStroke;
            drawing.Draw(clock, slot, Rooted ? 0f : frame.Position.z);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
