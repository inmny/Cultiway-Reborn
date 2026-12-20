using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.PillarFlakeCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class PillarFlakeV4
{
    internal static SpellRecipe Recipe { get; } = new(new FlakeShape())
    {
        Origin = AtTile,
        Windup = Windup,
        Duration = RiseFor,
        ContactEvents =
        [
            new(SpellEventKind.Expired, StrikeDryTile, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, TouchFeet, emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    private static Vector3 AtTile(in CastAim aim, Vector3 slot) => TileAt(World.world, slot)?.posV3 ?? slot;

    private static void StrikeDryTile(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null } world)
        {
            if (context.Result.Point.z <= .01f && world.DryFoot(context.Result.Point, false) &&
                world.Local.ClearPath(world.Foot, context.Result.Point)) SpellOperations.AtGround(context);
            return;
        }
        if (context.Result.Point.z > .01f) return;
        var cast = (WorldSpellCast)context.World;
        WorldTile tile = TileAt(World.world, context.Result.Point);
        if (!IsDry(tile, cast.Order) || !cast.Allows(tile.posV3)) return;
        Vector3 origin = context.Part.Step.Origin;
        Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
        if (origin.z <= .01f && (origin - tile.posV3).sqrMagnitude < .01f &&
            !IsExposed(World.world, cast.Foot, tile.posV3, cast.Order, kingdom, cast.Caster.id))
            return;
        context.Emit(new SpellEvent(SpellEventKind.Ground, tile.posV3, direction: context.Part.Frame.Forward));
    }

    private static void TouchFeet(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Vector2 centre = context.Result.Point;
        foreach (var actor in cast.Opponents(centre, context.Part.Volume.Half.x))
        {
            Vector3 foot = actor.Foot;
            if (cast.Local != null ? foot.z <= .01f && cast.DryFoot(foot, false) && cast.Local.ClearPath(centre, foot) :
                HasFooting(actor.Person, GroundHeight(actor.Person, foot)) && IsDry(TileAt(World.world, foot), cast.Order) &&
                IsExposed(World.world, centre, foot, cast.Order, cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id))
                context.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.Id, direction: context.Part.Frame.Forward));
        }
    }

    private sealed class FlakeShape : SpellShape, IWorldSpellPlacement
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            IsDry(TileAt(World.world, step.Aim), cast.Order);

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress, 0f);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, 1f, frame.Progress);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Ground)
            {
                FlakePicture picture = Art(world, frame, result.Point);
                Vector2 size = Size(frame);
                float hold = Mathf.Max(size.x, size.y) > 1f ? .32f : HoldFor;
                float fall = Mathf.Max(size.x, size.y) > 1f ? .58f : FallFor;
                world.KeepArt(frame.Seed, hold + fall, age =>
                    picture.Drawing.Draw(1f, 1f, age < hold ? -1f : (age - hold) / fall, world.Clock, picture.Hits));
            }
            if (result.Kind == SpellEventKind.Damage)
                world.FindArt<FlakePicture>(frame.Seed)?.Hits.Add((result.Point, world.Clock));
        }

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float load, float rise)
        {
            if (brush is not WorldSpellBrush world) return;
            FlakePicture picture = Art(world, frame, frame.Position);
            picture.Drawing.Draw(load, rise, -1f, world.Clock, picture.Hits);
        }

        private static Vector2 Size(in SpellFrame frame) => new(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        private static FlakePicture Art(WorldSpellBrush world, in SpellFrame frame, Vector3 location)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            bool right = Mathf.Abs(frame.Forward.x) > .12f ? frame.Forward.x > 0f : !(world.Cast.Caster?.flip ?? false);
            FlakePicture picture = world.UseArt(frame.Seed, root =>
                new FlakePicture(new PillarFlakeDrawing(root, Vector2.zero, right, seed, default, Radius)));
            picture.Drawing.Place(location, right);
            picture.Drawing.Fit(Size(frame));
            return picture;
        }
    }

    private sealed class FlakePicture(PillarFlakeDrawing drawing) : IDisposable
    {
        internal PillarFlakeDrawing Drawing { get; } = drawing;
        internal List<(Vector2 Point, float At)> Hits { get; } = new();
        public void Dispose() => Drawing.Dispose();
    }
}
