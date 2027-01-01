using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CrossFallCast;
using static Cultiway.Content.Combat.BasicSpells.CrossFallFootprint;

namespace Cultiway.Content.Combat.SkillV4;

internal static class CrossFallV4
{
    private const SpellEventKind Stops = SpellEventKind.Ground | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    internal static SpellRecipe Recipe { get; } = new(new FallShape())
    {
        Origin = AboveBand,
        Trajectory = Drop,
        Windup = ReleaseAt,
        Duration = DropFor,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents = [new(SpellEventKind.Ground, TouchFeet, emits: SpellEventKind.Actor)],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Water)],
    };

    private static CrossFallFootprint Band(Vector2 point, Vector2 direction, Vector3 scale) =>
        new(point - direction, point, direction.x >= 0f, WorldSpellEffects.GroundScale(scale));

    private static Vector3 AboveBand(in CastAim aim, Vector3 slot)
    {
        CrossFallFootprint band = Band(slot, aim.Forward, Vector3.one);
        float floor = Floor(slot);
        float surface = band.Surface(band.Capture(World.world), floor, out _);
        return new Vector3(slot.x, slot.y, Mathf.Max(floor + DropHeight, surface + WallClearance));
    }

    private static Vector3 Drop(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / DropFor);
        return new Vector3(step.Origin.x, step.Origin.y, Mathf.Lerp(step.Origin.z, Floor(step.Origin), progress * progress));
    }

    private static void TouchFeet(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Vector3 contact = context.Result.Point;
        var footprint = Band(contact, context.Result.Direction, context.Part.Frame.Size);
        Vector2 start = context.Part.Recipe.Origin == (OriginRule)AboveBand ? cast.Foot : context.Part.Step.Origin;
        long nearest = 0;
        Vector3 point = default;
        float squared = float.PositiveInfinity;
        foreach (var target in cast.Opponents(contact, Reach * footprint.Scale))
        {
            Vector2 foot = target.Foot;
            float distance = (foot - (Vector2)contact).sqrMagnitude;
            if (distance > squared || distance == squared && nearest != 0 && nearest <= target.Id ||
                !footprint.Contains(foot) || context.Result.Ground is { } area && !WorldSpellEffects.IncludesGround(area, foot) ||
                !cast.Allows(foot)) continue;
            if (cast.Local != null ? target.Foot.z > .01f || !cast.DryFoot(foot, false) || !cast.Local.ClearPath(start, foot) :
                !WallSparkContact.IsGrounded(World.world, target.Person) || target.Person.move_jump_offset.y > 0f ||
                target.Person.isAffectedByLiquid() || !GroundLineOpen(World.world, start, foot)) continue;
            squared = distance;
            nearest = target.Id;
            point = target.Foot;
        }
        if (nearest != 0)
            context.Emit(new SpellEvent(SpellEventKind.Actor, point, nearest,
                direction: footprint.Forward, ground: context.Result.Ground));
    }

    private sealed class FallShape : SpellShape, IInkRim, ISpellShadowArt, IWorldSpellContacts, IWorldSpellPlacement, IWorldSpellLaunch
    {
        public void Trace(WorldSpellCast cast,in SpellFrame frame,bool preparing,InkPath path)
        {
            var band=Band(frame.Position,frame.Forward,frame.ContactSize);
            float height=Mathf.Max(0,frame.Position.z-Floor(frame.Position));
            float open=preparing ? PixelFx.PixelMotion.EaseOut(
                Mathf.InverseLerp(.055f,ReleaseAt,frame.Progress*ReleaseAt)) : 1;
            if(open<=0)return;
            for(int i=0;i<CrossFallFootprint.FoldCount;i++)
            {
                var xy=band.Point(i,0,Mathf.Lerp(.28f,1,open));
                path.Push(new Vector3(xy.x,xy.y,height));
            }
        }

        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            CanReceive(WallSparkContact.TileAt(World.world, step.Aim)) &&
            ReadSurface(cast, Band(step.Aim, step.Forward, new Vector3(volume.Half.x / .23f, volume.Half.y / Reach, 1f)),
                out _, out _);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            FallArt art = Art(cast.Visuals, part.Step.Index);
            art.Direction = part.Step.Forward;
            if (part.Recipe.Origin != (OriginRule)AboveBand) return;
            var band = Band(part.Step.Origin, part.Step.Forward, part.Recipe.Size);
            if (!ReadSurface(cast, band, out float surface, out _)) return;
            Vector3 origin = part.Step.Origin;
            origin.z = Mathf.Max(Floor(origin) + DropHeight, surface + WallClearance);
            part.MoveOrigin(origin, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(frame.Size, new Vector3(.23f, Reach, .05f)), frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            FallArt art = Art(cast.Visuals, part.Step.Index);
            Vector3 previous = part.Frame.Position;
            CrossFallFootprint band = Band(next.Position, art.Direction, next.Size);
            if (!ReadSurface(cast, band, out float surface, out var wall))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return SpellEventKind.None;
            }
            if (next.Position.z > surface + .0001f || next.Position.z > previous.z) return SpellEventKind.None;
            float at = Mathf.InverseLerp(previous.z, next.Position.z, surface);
            Vector2 centre = Vector2.Lerp(previous, next.Position, at);
            if (wall == null && !CanReceive(WallSparkContact.TileAt(World.world, centre)))
            {
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Interrupted, centre)));
                return SpellEventKind.None;
            }
            Vector2 foot = wall?.Point ?? centre;
            art.TouchBand = wall.HasValue ? band : Band(centre, art.Direction, next.Size);
            art.TouchHeight = wall is { } hit ? CrossFallDrawing.WallRoofHeight(World.world, hit.Tile, hit.Point) : 0f;
            SpellGroundFootprint? ground = null;
            if (wall == null)
            {
                var cells = new HashSet<Vector2Int>();
                Vector2 start = part.Recipe.Origin == (OriginRule)AboveBand ? cast.Caster.current_position : (Vector2)part.Step.Origin;
                foreach (var (tile, point) in art.TouchBand.Capture(World.world))
                    if (CanReceive(tile) && cast.Allows(point) && GroundLineOpen(World.world, start, point)) cells.Add(tile.pos);
                var shape = new SpellVolume(centre, new Vector3(.75f, HalfDepth + .08f, .04f) * band.Scale, band.Forward, false);
                ground = new SpellGroundFootprint(shape, centre, cells: cells);
            }
            contacts.Add(new SpellContact(at, new SpellEvent(wall.HasValue ? SpellEventKind.Obstacle : SpellEventKind.Ground,
                new Vector3(foot.x, foot.y, surface), direction: art.Direction, ground: ground)));
            return SpellEventKind.None;
        }

        private static bool ReadSurface(WorldSpellCast cast, CrossFallFootprint band, out float surface,
            out (WorldTile Tile, Vector2 Point)? wall)
        {
            MapBox map = World.world;
            var cells = band.Capture(map);
            surface = 0f;
            wall = null;
            if (WallSparkContact.TileAt(map, band.Centre) == null || !cast.Allows(band.Centre)) return false;
            foreach (var cell in cells)
                if (cell.Tile == null || cast.Order.WorldScope?.Allows(cast.WorldAbility, cell.Tile) == false) return false;
            surface = band.Surface(cells, Floor(band.Centre), out wall);
            return true;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Progress * ReleaseAt);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, ReleaseAt + frame.Progress * DropFor);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Ground or SpellEventKind.Obstacle))
                return;
            FallArt art = Art(world, frame.Seed);
            art.Use(frame, art.TouchBand);
            float at = ReleaseAt + frame.Progress * DropFor;
            Vector2 point = result.Point;
            bool blocked = result.Kind == SpellEventKind.Obstacle;
            world.KeepArt(frame.Seed, RecoverFor, time => art.Picture.Impact(time, at, point, art.TouchHeight, blocked));
        }

        private static FallArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new FallArt(root, unchecked((int)world.Cast.Id - index), index % 3 - 1));
    }

    private sealed class FallArt(Transform root, int seed, int lane) : IDisposable
    {
        internal Vector2 Direction;
        internal CrossFallFootprint TouchBand;
        internal float TouchHeight;
        internal CrossFallDrawing Picture { get; private set; }

        internal void Use(in SpellFrame frame, CrossFallFootprint band)
        {
            Picture ??= new CrossFallDrawing(root, band, seed, new SpellAppearance(frame.DetailScale, 0f), lane);
            Picture.Place(band);
        }

        internal void Draw(in SpellFrame frame, float time)
        {
            CrossFallFootprint band = Band(frame.Position, Direction, frame.ContactSize);
            Use(frame, band);
            Picture.Fall(time, Mathf.Max(0f, frame.Position.z - Floor(frame.Position)));
        }

        public void Dispose() => Picture?.Dispose();
    }
}
