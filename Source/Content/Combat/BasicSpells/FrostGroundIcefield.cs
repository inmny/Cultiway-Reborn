using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>铺霜向外推进，在确实冻结的土面上长出成片的宽冰脊。</summary>
internal sealed class FrostGroundIcefield : IDisposable
{
    /// <summary>短促巨相沿用原画法，长节拍以世界秒控制逐格铺冻。</summary>
    internal static bool Uses(SpellAppearance appearance) => appearance.Target > 1f && appearance.Seconds >= .65f;

    /// <summary>铺冻半径上限、横向比例、长成停留和收棱用时。</summary>
    private const float MaxRadius = 16f, Width = .72f, Hold = .88f, Fade = .74f, Rise = .48f;

    /// <summary>画布以世界像素绘制，暗根、厚侧面和迎光面用清楚的色块分开。</summary>
    private const int Density = 8;
    private const string Shadow = "#203C55", Blue = "#41698C", Body = "#6299B8",
        Ice = "#9DCEE2", Light = "#D7EDF0", Snow = "#E9F7F4";

    /// <summary>从霜心向远处错开安排的冰脊根，坐标按冰原长宽比例取样。</summary>
    private static readonly Vector2[] RidgeRoots =
    [
        new(-.12f, .12f), new(.19f, -.23f), new(-.32f, -.36f), new(.37f, .29f),
        new(-.41f, .43f), new(.04f, .59f), new(.56f, -.15f), new(-.68f, .09f),
        new(.25f, -.68f), new(.70f, .40f), new(-.43f, -.69f), new(.86f, -.27f),
    ];

    /// <summary>地面凝霜、离地冰脊、逐格推进的顺序和确认过的地块。</summary>
    private readonly PixelWorldCanvas ground, ridges;
    private readonly List<Cell> cells = new();
    private readonly Dictionary<int, FrozenCell> frozen = new();
    private readonly Vector2 centre, middle;
    private readonly float radius, growth, volume;
    private readonly int seed;
    private readonly WorldTile[] anchors;
    private int next;

    /// <summary>铺冻结束、冰脊开始回落与冰脊完全散尽的世界秒数。</summary>
    internal float GrowthTime => growth;
    internal float CrestAt => growth + Rise;
    private float RetreatAt => CrestAt + Hold;
    internal float EndTime => RetreatAt + Fade;

    /// <summary>本次确认冻结的格数和最远的结晶位置。</summary>
    internal int FrozenCount => frozen.Count;
    internal float GroundRadius { get; private set; }

    /// <summary>从真实瞄准方向安排椭圆铺冻，地图边界之外没有阵位。</summary>
    internal FrostGroundIcefield(MapBox map, Transform root, Vector2 centre, Vector2 forward, int seed,
        SpellAppearance appearance, float effectRadius)
    {
        this.centre = centre;
        this.seed = seed;
        growth = Clamp(appearance.Seconds, .65f, 2.4f);
        radius = Min(effectRadius * 4f, MaxRadius);
        volume = Lerp(.60f, 1f, InverseLerp(1f, 4f, appearance.Target));
        Vector2 side = new(-forward.y, forward.x);
        int extent = CeilToInt(radius);
        int size = 2 * (extent + 10) * Density;
        middle = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(root, "霜地 · 冰原霜面", RenderSortingLayerNames.Objects_4, -94, size, size, Density);
        ridges = new PixelWorldCanvas(root, "霜地 · 冰原冰脊", RenderSortingLayerNames.EffectsTop_5, 0, size, size, Density);
        ground.Place(centre, false);
        ridges.Place(centre, false);

        for (int row = Max(0, FloorToInt(centre.y) - extent); row <= Min(MapBox.height - 1, FloorToInt(centre.y) + extent); row++)
        for (int column = Max(0, FloorToInt(centre.x) - extent); column <= Min(MapBox.width - 1, FloorToInt(centre.x) + extent); column++)
        {
            Vector2 point = new(column + .5f, row + .5f);
            Vector2 offset = point - centre;
            float along = Vector2.Dot(offset, forward), across = Vector2.Dot(offset, side) / Width;
            float distance = Sqrt(along * along + across * across);
            if (distance <= radius && map.GetTileSimple(column, row) is { } tile)
                cells.Add(new Cell(tile, point, distance));
        }
        cells.Sort((first, second) => first.Distance.CompareTo(second.Distance));

        anchors = new WorldTile[RidgeRoots.Length];
        for (int index = 0; index < RidgeRoots.Length; index++)
        {
            Vector2 offset = RidgeRoots[index];
            Vector2 point = centre + radius * (offset.x * forward + offset.y * Width * side);
            Vector2Int cell = Vector2Int.FloorToInt(point);
            if (cell.x >= 0 && cell.y >= 0 && cell.x < MapBox.width && cell.y < MapBox.height)
                anchors[index] = map.GetTileSimple(cell.x, cell.y);
        }
    }

    /// <summary>只从已确认的原版冻层取得冰脊支点；冻结前逐格复查地表和许可。</summary>
    internal float Draw(float after, Func<WorldTile, bool> allows, Action<Vector2, int> onFrozen)
    {
        float reach = after < 0f ? 0f : radius * Wave(after / growth);
        ground.Clear();
        ridges.Clear();
        if (after >= 0f)
        {
            while (next < cells.Count && cells[next].Distance <= reach)
            {
                Cell cell = cells[next++];
                if (!allows(cell.Tile) || Surface(cell.Tile) is not { } expected ||
                    !cell.Tile.freeze() || !cell.Tile.isTemporaryFrozen() || cell.Tile.Type != expected) continue;
                frozen.Add(cell.Tile.tile_id, new FrozenCell(cell, expected, after));
                GroundRadius = Max(GroundRadius, Vector2.Distance(centre, cell.Point));
                onFrozen?.Invoke(cell.Point, cell.Tile.tile_id);
            }
        }

        float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(RetreatAt, EndTime, after));
        if (alpha <= 0f)
        {
            ground.Publish();
            ridges.Publish();
            return 0f;
        }

        for (int index = next; index < cells.Count && cells[index].Distance <= reach + 2.6f; index++)
        {
            Cell cell = cells[index];
            if (!allows(cell.Tile) || Surface(cell.Tile) == null) continue;
            Vector2 pixel = Pixel(cell.Point) - Vector2.one * (Density * .5f);
            float light = Clamp01((reach + 2.6f - cell.Distance) / 2.6f);
            ground.Box(pixel.x + 1f, pixel.y + 1f, Density - 2f, Density - 2f, Blue, .25f * alpha * light);
        }

        foreach (FrozenCell mark in frozen.Values)
        {
            float age = after - mark.At;
            if (age > .32f || !mark.Active) continue;
            Vector2 pixel = Pixel(mark.Cell.Point) - Vector2.one * (Density * .5f);
            ground.Box(pixel.x, pixel.y, Density, Density, Light, .74f * alpha * (1f - age / .32f));
        }

        float highest = 0f;
        for (int index = 0; index < anchors.Length; index++)
        {
            WorldTile anchor = anchors[index];
            if (anchor == null || !frozen.TryGetValue(anchor.tile_id, out FrozenCell mark) || !mark.Active)
                continue;
            float noise = PixelMotion.Noise(seed, index);
            float rise = SmoothStep(0f, 1f, InverseLerp(.04f + .06f * noise, Rise, after - mark.At));
            if (rise <= 0f) continue;
            float height = Lerp(4.5f, 6.8f, noise) * volume * rise * Lerp(.36f, 1f, alpha);
            highest = Max(highest, height);
            DrawRidge(Pixel(mark.Cell.Point), height * Density, Density * volume * Lerp(1.35f, 2.05f, noise),
                index % 2 == 0 ? 1f : -1f, rise, alpha);
        }
        ground.Publish();
        ridges.Publish();
        return highest;
    }

    /// <summary>退场后只留下原版仍未解冻的地块。</summary>
    internal int CountRemaining()
    {
        int remaining = 0;
        foreach (FrozenCell mark in frozen.Values)
            if (mark.Active) remaining++;
        return remaining;
    }

    /// <summary>退场先露出厚蓝侧面，再把前后两块亮冰逐步压回各自根部。</summary>
    private void DrawRidge(Vector2 foot, float height, float halfWidth, float turn, float rise, float alpha)
    {
        float width = halfWidth * Lerp(.42f, 1f, rise);
        ground.Disc(foot + Vector2.down * 2f, width * 1.36f, width * .44f, Shadow, .48f * alpha);
        DrawSlab(foot - new Vector2(width * .67f * turn, 2f), width * .69f, height * .60f, -turn, alpha);
        DrawSlab(foot, width, height, turn, alpha);
        DrawSlab(foot + new Vector2(width * .69f * turn, width * .23f), width * .47f, height * .41f, turn, alpha);
    }

    /// <summary>截平的冰顶、厚侧面与内部折棱都有实色面积。</summary>
    private void DrawSlab(Vector2 foot, float width, float height, float turn, float alpha)
    {
        Vector2 left = foot + new Vector2(-width, 0f), right = foot + new Vector2(width, 0f);
        Vector2 baseEdge = foot + new Vector2(width * .14f * turn, width * .39f);
        Vector2 cap = foot + new Vector2(width * .55f * turn, -height);
        Vector2 topLeft = cap + new Vector2(-width * .53f, height * .13f);
        Vector2 topRight = cap + new Vector2(width * .34f, 0f);
        Vector2 corner = cap + new Vector2(width * .12f, height * .27f);
        Vector2 shoulder = Vector2.Lerp(right, topRight, .37f) + Vector2.right * (width * .15f);
        ridges.Poly(Shadow, alpha, left, topLeft, topRight, shoulder, right, baseEdge);
        ridges.Poly(Body, alpha, left, topLeft, corner, baseEdge);
        ridges.Poly(Blue, alpha, baseEdge, corner, topRight, shoulder, right);
        ridges.Poly(Light, alpha, topLeft, topRight, corner);
        ridges.Poly(Ice, alpha, topLeft, corner, Vector2.Lerp(baseEdge, corner, .29f),
            Vector2.Lerp(left, topLeft, .39f));
        ridges.Bar(topLeft, corner, 1.05f, Snow, alpha);
        ridges.Bar(corner, Vector2.Lerp(baseEdge, corner, .40f), .8f, Light, .66f * alpha);
    }

    /// <summary>起步可读，中段推进最快，前缘靠近外沿后放慢。</summary>
    private static float Wave(float progress) => Lerp(Clamp01(progress), SmoothStep(0f, 1f, progress), .55f);

    /// <summary>换算向下为正的画布坐标。</summary>
    private Vector2 Pixel(Vector2 point) => middle + Vector2.Scale(point - centre, new Vector2(Density, -Density));

    /// <summary>只冻普通土和相配草皮，排除会向邻格自行传递冻结的材质。</summary>
    private static TopTileType Surface(WorldTile tile)
    {
        if (tile.main_type is not { soil: true, ground: true, can_be_frozen: true } ||
            tile.hasBuilding() || !tile.canBeFrozen() ||
            tile.Type is not { ground: true, liquid: false, lava: false, block: false, fast_freeze: false }) return null;
        TopTileType surface;
        if (tile.main_type == TileLibrary.soil_low && (tile.top_type == null || tile.top_type == TopTileLibrary.grass_low))
            surface = TopTileLibrary.frozen_low;
        else if (tile.main_type == TileLibrary.soil_high && (tile.top_type == null || tile.top_type == TopTileLibrary.grass_high))
            surface = TopTileLibrary.frozen_high;
        else return null;
        return surface is { ground: true, can_be_unfrozen: true, forever_frozen: false } &&
               tile.main_type.freeze_to_id == surface.id ? surface : null;
    }

    /// <summary>冰脊与短亮霜面随施放回收，原版负责解冻。</summary>
    public void Dispose()
    {
        ground.Dispose();
        ridges.Dispose();
    }

    /// <summary>一格的原版对象、格心和沿椭圆波前的路程。</summary>
    private readonly struct Cell(WorldTile tile, Vector2 point, float distance)
    {
        internal readonly WorldTile Tile = tile;
        internal readonly Vector2 Point = point;
        internal readonly float Distance = distance;
    }

    /// <summary>原版确认的冻层和结晶时点。</summary>
    private readonly struct FrozenCell(Cell cell, TopTileType surface, float at)
    {
        internal readonly Cell Cell = cell;
        internal readonly float At = at;
        internal bool Active => Cell.Tile.isTemporaryFrozen() && Cell.Tile.Type == surface;
    }
}
