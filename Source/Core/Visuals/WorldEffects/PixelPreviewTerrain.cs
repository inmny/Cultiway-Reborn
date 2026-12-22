using System.Collections.Generic;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>把演武地图铺到地面特效下面。地块仍按原版每格四像素拼接，取景和法术使用相同的世界坐标。</summary>
internal sealed class PixelPreviewTerrain
{
    private const int Scale = 2;
    private const int Density = 4 * Scale;
    private readonly Dictionary<Sprite, Color32[]> samples = new();
    private readonly List<(int Index, TileTypeBase Terrain)> tiles = new();
    private Texture2D texture;
    private Color32[] pixels;
    private SubWorldCombat scene;
    private Rect framing;
    private RectInt bounds;
    private int changes;
    /// <summary>纸上演武的普通道路由画中石台承托。实际作用的地表始终保留。</summary>
    internal bool Paper { get; set; }
    private bool paintedPaper;

    internal void Draw(CommandBuffer commands, RenderTexture target, SubWorldCombat combat, Rect view)
    {
        if (scene != combat || framing != view || changes != combat.Changes || paintedPaper != Paper)
        {
            paintedPaper = Paper;
            scene = combat;
            changes = scene.Changes;
            framing = view;
            Rebuild();
        }
        Vector2 size = bounds.size;
        commands.Blit(texture, target, view.size / size, (view.min - (Vector2)bounds.min) / size);
    }

    private void Rebuild()
    {
        var grid = scene.Grid;
        // 只缓存镜头覆盖的地块及一格拼接边缘，避免重新上传整张小世界。
        int left = Mathf.Clamp(Mathf.FloorToInt(framing.xMin) - 1, 0, grid.Width - 1);
        int bottom = Mathf.Clamp(Mathf.FloorToInt(framing.yMin) - 1, 0, grid.Height - 1);
        int right = Mathf.Clamp(Mathf.CeilToInt(framing.xMax) + 1, left + 1, grid.Width);
        int top = Mathf.Clamp(Mathf.CeilToInt(framing.yMax) + 1, bottom + 1, grid.Height);
        bounds = new RectInt(left, bottom, right - left, top - bottom);
        int width = bounds.width * Density, height = bounds.height * Density;
        if (texture == null || texture.width != width || texture.height != height)
        {
            Release();
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "演武地貌", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            pixels = new Color32[width * height];
        }
        else System.Array.Clear(pixels, 0, pixels.Length);

        tiles.Clear();
        for (int y = bottom; y < top; y++)
        for (int x = left; x < right; x++)
        {
            int index = grid.GetIndex(x, y);
            var terrain = scene.Frozen.Contains(index) ? TopTileLibrary.frozen_high : grid.GetTerrainType(index);
            tiles.Add((index, terrain));
            if (grid.GetMainType(index).ground && ByWater(grid, x, y))
                tiles.Add((index, AssetManager.tiles.get("border_water")));
        }
        tiles.Sort(static (a, b) => a.Terrain.render_z != b.Terrain.render_z
            ? a.Terrain.render_z.CompareTo(b.Terrain.render_z) : a.Index.CompareTo(b.Index));
        foreach (var tile in tiles) Stamp(tile.Index, tile.Terrain, width, height);
        foreach (var tile in tiles)
            if (tile.Terrain == grid.GetTerrainType(tile.Index)) Scatter(tile.Index, tile.Terrain, width);
        Shade(width);
        texture.SetPixels32(pixels);
        texture.Apply(false);
    }

    private static bool ByWater(SubWorldGrid grid, int x, int y)
    {
        bool Water(int i, int j) => grid.Contains(i, j) && grid.GetMainType(grid.GetIndex(i, j)).liquid;
        return Water(x - 1, y) || Water(x + 1, y) || Water(x, y - 1) || Water(x, y + 1);
    }

    private void Stamp(int index, TileTypeBase terrain, int width, int height)
    {
        var grid = scene.Grid;
        int x = grid.GetX(index), y = grid.GetY(index);
        bool rim = terrain.force_edge_variation && y + 1 < grid.Height && grid.GetTerrainType(index + grid.Width) != terrain;
        var sprite = (rim ? terrain.sprites.getVariation(terrain.force_edge_variation_frame) : terrain.sprites.main).sprite;
        int w = (int)sprite.textureRect.width, h = (int)sprite.textureRect.height;
        if (!samples.TryGetValue(sprite, out var colors))
            samples.Add(sprite, colors = SpatialSpriteMesh.ReadPixels(sprite, w, h));
        int seed = Seed(x, y);
        int startX = (x - bounds.x) * Density + (Density - w * Scale) / 2;
        int startY = (y - bounds.y) * Density + (Density - h * Scale) / 2;
        for (int j = 0; j < h * Scale; j++)
        for (int i = 0; i < w * Scale; i++)
        {
            int tx = startX + i, ty = startY + j;
            if ((uint)tx >= width || (uint)ty >= height) continue;
            int u = (seed & 1) == 0 ? i / Scale : w - 1 - i / Scale;
            int v = (seed & 2) == 0 || rim ? j / Scale : h - 1 - j / Scale;
            var color = colors[v * w + u];
            if (color.a != 0) pixels[ty * width + tx] = color;
        }
    }

    private static int Seed(int x, int y)
    {
        int bits = (x * 73856093) ^ (y * 19349663);
        return (bits ^ (bits >> 13)) & int.MaxValue;
    }

    // 小草和水光只取本格种子，重播、换镜头和并排对照时始终停在同一个位置。
    private void Scatter(int cell, TileTypeBase terrain, int width)
    {
        var grid = scene.Grid;
        int x = grid.GetX(cell), y = grid.GetY(cell);
        int seed = Seed(x, y);
        int px = (x - bounds.x) * Density + 2 + (seed >> 9) % 4;
        int py = (y - bounds.y) * Density + 2 + (seed >> 5) % 3;
        int anchor = py * width + px;
        if (terrain == TileLibrary.shallow_waters && seed % 3 == 0)
        {
            var glint = new Color32(146, 227, 253, 255);
            pixels[anchor - 1] = pixels[anchor] = pixels[anchor + 1] = glint;
            pixels[anchor + width + 2] = glint;
        }
        if (terrain == TopTileLibrary.grass_high && seed % 4 == 0)
        {
            var shade = new Color32(46, 92, 45, 255);
            var leaf = new Color32(144, 182, 72, 255);
            pixels[anchor - 1] = pixels[anchor] = pixels[anchor + 1] = shade;
            pixels[anchor + width - 2] = pixels[anchor + 2 * width] = pixels[anchor + width + 1] = leaf;
            if ((seed & 16) != 0) pixels[anchor + 3 * width] = new Color32(255, 220, 128, 255);
        }
        if (terrain == TileLibrary.soil_high && seed % 3 == 0)
        {
            pixels[anchor] = pixels[anchor + 1] = new Color32(125, 78, 42, 255);
            pixels[anchor + width] = new Color32(216, 156, 93, 255);
        }
    }

    // 月下卷册的边缘隐入远山，地块中心保留可辨认的地表纹理和本场留下的痕迹。
    private void Shade(int width)
    {
        // 隔离演武只借用原版烧焦层配色，以中等烧焦阶段显示待清理的地块。
        var burn = World.world?.burned_layer?.color ?? Color.black;
        for (int index = 0; index < pixels.Length; index++)
        {
            int x = index % width + bounds.x * Density;
            int y = index / width + bounds.y * Density;
            var color = pixels[index];
            if (color.a == 0) continue;
            if (x == 0 || y == 0 || x == scene.Grid.Width * Density - 1 || y == scene.Grid.Height * Density - 1)
            {
                pixels[index] = default;
                continue;
            }
            int cell = scene.Grid.GetIndex(x / Density, y / Density);
            float u = ((x + .5f) / Density - framing.center.x) / framing.width;
            float v = ((y + .5f) / Density - framing.yMin) / framing.height;
            float grain = Mathf.PerlinNoise(x * .073f, y * .073f) - .5f;
            float vertical = (v - .32f) * 2.8f;
            float edge = u * u * 3.9f + vertical * vertical + grain * .48f;
            float fade = Mathf.SmoothStep(1, 0, (edge - .44f) * 1.43f);
            fade *= Mathf.SmoothStep(0, 1, Mathf.Min(.5f - Mathf.Abs(u), v) * 10f);
            float light = (.47f + .53f * fade) * (.94f + .42f * grain);
            var tint = new Color32((byte)(color.r * .62f * light), (byte)(color.g * .69f * light),
                (byte)((color.b * .68f + 26) * light), 255);
            if (scene.Grid.GetMainType(cell).liquid && !scene.Frozen.Contains(cell))
                tint = Color32.Lerp(tint, new Color32(6, 78, 103, 255), .28f);
            if (scene.Scorched.Contains(cell)) tint = Color32.Lerp(tint, burn, 7f / 30f);
            if (scene.Burning.Contains(cell))
                tint = Color32.Lerp(tint, new Color32(255, 84, 12, 255), (x + y * 3) % 5 == 0 ? .95f : .45f);
            if (Paper && !scene.Scorched.Contains(cell) && !scene.Burning.Contains(cell) && !scene.Frozen.Contains(cell))
            {
                var tile = scene.Grid.GetTerrainType(cell);
                if (tile == TopTileLibrary.grass_high || tile == TileLibrary.soil_high)
                {
                    // 避免淡色的纸面上留下一团黑影。战场发生变化后，土路和草地的状态也可读。
                    fade *= scene.Changes == 0 ? 0f : .46f;
                }
            }
            tint.a = (byte)(255 * fade);
            pixels[index] = tint;
        }
    }

    internal void Release()
    {
        if (texture != null) Object.Destroy(texture);
    }
}
