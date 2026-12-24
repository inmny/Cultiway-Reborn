using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>渡冰用原来的短时可走冰面，真正生效的地块才延续到融化。</summary>
internal static class FrostFootingV4
{
    internal static SpellRecipe Recipe { get; } = new(new IceShape())
    {
        Origin = TileWorkV4.AtCell,
        Windup = FrostFootingCast.GatherTime,
        Duration = .01f,
        ContactEvents = TileWorkV4.TrackContact(Eligible),
        Effects = [new(SpellEventKind.TileContact, Form, SpellRepeat.OncePerPart, emits: SpellEventKind.TileChanged) { Meaning = new("Crossing") }],
    };

    private static bool Eligible(WorldSpellCast world, WorldTile tile) =>
        FrostFootingCast.CanTarget(world.Caster, TileWorkV4.TileOrder(world, tile));

    private static void Form(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: { } scene })
        {
            if (!scene.Frozen.Add(scene.Site(context.Result.Point))) return;
            scene.Changes++;
            context.Emit(new SpellEvent(SpellEventKind.TileChanged, context.Result.Point, context.Result.Target));
            return;
        }
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        WorldTile tile = World.world.GetTile(Mathf.FloorToInt(touch.Point.x), Mathf.FloorToInt(touch.Point.y));
        if (tile?.tile_id != touch.Target || !world.Allows(touch.Point) || !Eligible(world, tile)) return;
        IceArt art = IceShape.Picture(world.Visuals, context.Part.Frame);
        if (FrostFootingSurface.TryForm(World.world, tile) is not { } surface) return;
        art.Surface = surface;
        context.Emit(new SpellEvent(SpellEventKind.TileChanged, touch.Point, touch.Target, 1f, touch.Direction));
    }

    private sealed class IceShape : SpellShape
    {
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.5f, .5f, .025f), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            IceArt art = Picture(world, frame);
            art.Picture.Place(frame.Position, frame.Size);
            art.Picture.DrawGather(frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            IceArt art = Picture(world, frame);
            art.Picture.Place(frame.Position, frame.Size);
            art.Picture.DrawGather(1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.TileChanged || brush is not WorldSpellBrush world ||
                world.FindArt<IceArt>(frame.Seed) is not { } art) return;
            art.Picture.Place(result.Point, frame.Size);
            world.KeepArt(frame.Seed, FrostFootingCast.Lifetime, art.Draw);
        }

        internal static IceArt Picture(WorldSpellBrush world, in SpellFrame frame)
        {
            Vector2 direction = frame.Forward;
            return world.UseArt(frame.Seed, root => new IceArt(new FrostFootingDrawing(root, Vector2.zero, direction)));
        }
    }

    private sealed class IceArt(FrostFootingDrawing picture) : IWorldSpellSurface
    {
        internal FrostFootingDrawing Picture { get; } = picture;
        internal FrostFootingSurface Surface { get; set; }
        public bool IsPresent => Surface?.IsPresent == true;

        internal void Draw(float age)
        {
            if (IsPresent) Picture.DrawIce(age, FrostFootingCast.Lifetime - age);
            else
            {
                Surface?.Dispose();
                Surface = null;
                Picture.Clear();
            }
        }

        public void Dispose()
        {
            Surface?.Dispose();
            Picture.Dispose();
        }
    }
}
