using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.DouseMistCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>息火用真实水幕落点取着火地块，灭火效果可独立替换。</summary>
internal static class DouseMistV4
{
    private const float DropHeight = .98f;

    /// <summary>照原样从上向下拍水，落地后只处理当时仍着火的地格。</summary>
    internal static SpellRecipe Recipe { get; } = new(new SheetShape())
    {
        Origin = SpellOrigins.AboveSlot(DropHeight),
        Trajectory = Drop,
        Duration = DropTime,
        Contact = new ContactRule(SpellEventKind.Ground, SpellEventKind.Ground),
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, ContactFire, emits: SpellEventKind.TileContact),
        ],
        Effects = [new(SpellEventKind.TileContact, Extinguish, SpellRepeat.OncePerTarget, emits: SpellEventKind.Extinguished)],
    };

    /// <summary>保留水幕从缓到快下压的原节奏。</summary>
    private static Vector3 Drop(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / DropTime);
        return Vector3.Lerp(step.Origin, step.Aim, progress * progress);
    }

    /// <summary>遍历这次落水的实际作用圈，只报告仍在燃烧且允许处理的地块。</summary>
    private static void ContactFire(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Vector2 centre = context.Result.Point;
        float radius = context.Part.Volume.Half.x;
        int left = Mathf.FloorToInt(centre.x - radius), right = Mathf.FloorToInt(centre.x + radius);
        int bottom = Mathf.FloorToInt(centre.y - radius), top = Mathf.FloorToInt(centre.y + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            var point = new Vector2(column + .5f, row + .5f);
            if ((point - centre).sqrMagnitude > radius * radius || !world.Allows(point)) continue;
            if (TryFire(world, point, false, out int id))
                context.Emit(new SpellEvent(SpellEventKind.TileContact, point, id, subject: SpellSubject.Tile));
        }
    }

    /// <summary>检查或清除本场的明火，原版格同时处理余火记录。</summary>
    private static bool TryFire(WorldSpellCast world, Vector2 point, bool clear, out int id)
    {
        if (world.Local is { } scene)
        {
            id = scene.Site(point);
            if (!clear) return scene.Burning.Contains(id);
            if (!scene.Burning.Remove(id)) return false;
            scene.Changes++;
            return true;
        }
        WorldTile tile = World.world.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        id = tile.tile_id;
        if (!clear) return tile.isOnFire() || WorldInfluence.Burning(tile);
        if (!WorldInfluence.Quench(tile) && !tile.isOnFire()) return false;
        tile.stopFire();
        return !tile.isOnFire();
    }

    /// <summary>通过原版入口灭火，回读原版状态后才产生蒸汽和接续事件。</summary>
    private static void Extinguish(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Vector2 point = context.Result.Point;
        if (world.Allows(point) && TryFire(world, point, true, out int id))
            context.Emit(new SpellEvent(SpellEventKind.Extinguished, point, id, 1f, context.Part.Frame.Forward, SpellSubject.Tile));
    }

    /// <summary>水幕、贴地水花和灭火蒸汽使用原来那一份画稿。</summary>
    private sealed class SheetPicture(DouseMistDrawing art) : IDisposable
    {
        internal DouseMistDrawing Art { get; } = art;
        internal List<Vector2> Extinguished { get; } = new();
        public void Dispose() => Art.Dispose();
    }

    /// <summary>按四代实际位置摆放原水幕，在灭火之后留住原来的蒸汽。</summary>
    private sealed class SheetShape : SpellShape
    {
        /// <summary>用水幕真正覆盖的地面圆确定落水作用区。</summary>
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        /// <summary>画原画稿下压的进程，选择其他路线时水幕随路线移动。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            SheetPicture picture = Picture(world, frame.Seed);
            float progress = frame.Progress;
            picture.Art.Place(frame.Position, frame.Position.z - DropHeight * (1f - progress * progress),
                WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
            picture.Art.Draw(progress, -1f, picture.Extinguished);
        }

        /// <summary>在实际落下的位置拍出旧水花，把确认灭火的格子交给旧蒸汽画法。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Extinguished)
            {
                Picture(world, frame.Seed).Extinguished.Add(result.Point);
                return;
            }
            if (result.Kind != SpellEventKind.Ground) return;
            SheetPicture picture = Picture(world, frame.Seed);
            picture.Art.Place(result.Point, 0f, WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
            world.KeepArt(frame.Seed, AfterTime, age => picture.Art.Draw(1f, age, picture.Extinguished));
        }

        /// <summary>一份水幕拥有它原来的两层画布及固定飞沫种子。</summary>
        private static SheetPicture Picture(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new SheetPicture(new DouseMistDrawing(root, Vector2.zero, seed, Radius, default)));
        }
    }
}
