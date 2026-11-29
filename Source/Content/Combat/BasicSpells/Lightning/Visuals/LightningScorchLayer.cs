using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>把仍在原版世界里的雷灼画在地表。在这里观察焦痕的消退和清理。</summary>
internal sealed class LightningScorchLayer : MonoBehaviour
{
    private const int ChunkSize = 16, Density = 10, Resolution = ChunkSize * Density;
    private static LightningScorchLayer active;
    private readonly Dictionary<Vector2Int, ScorchChunk> chunks = new();
    private readonly List<Vector2Int> empty = new();
    private MapBox map;
    private float nextRefresh;
    private bool dirty;

    /// <summary>只有接到真实格子或读回原版焦痕才建立对应地表层。</summary>
    internal static void Track(MapBox map, WorldTile tile)
    {
        if (active == null)
        {
            var root = new GameObject("Cultiway.LightningScorches");
            root.transform.SetParent(map.transform, false);
            active = root.AddComponent<LightningScorchLayer>();
            active.map = map;
        }

        var block = new Vector2Int(tile.pos.x / ChunkSize, tile.pos.y / ChunkSize);
        if (!active.chunks.TryGetValue(block, out var chunk))
        {
            Vector2Int start = block * ChunkSize;
            var canvas = new PixelWorldCanvas(active.transform, "雷击焦痕", RenderSortingLayerNames.Objects_4, -123,
                Resolution, Resolution, Density);
            canvas.Place((Vector2)start + Vector2.one * (ChunkSize * .5f), false);
            active.chunks.Add(block, chunk = new ScorchChunk(start, canvas));
        }

        chunk.Tiles.Add(tile);
        active.dirty = true;
    }

    /// <summary>换世界时让这一层与原版世界的焦痕同时清空。</summary>
    internal static void Clear()
    {
        if (active == null) return;
        active.ReleaseCanvases();
        Destroy(active.gameObject);
        active = null;
    }

    /// <summary>新焦痕当帧显示，随后按短间隔检查真实状态是否改变。</summary>
    private void LateUpdate()
    {
        if (!dirty && Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .20f;
        bool changed = dirty;
        dirty = false;
        foreach (var pair in chunks)
        {
            ScorchChunk chunk = pair.Value;
            changed |= chunk.Tiles.RemoveWhere(tile => tile.burned_stages <= 0 || tile.Type.liquid || tile.Type.block || tile.Type.lava) > 0;
            if (chunk.Tiles.Count == 0)
            {
                empty.Add(pair.Key);
                continue;
            }

            foreach (WorldTile tile in chunk.Tiles)
            {
                int index = (tile.pos.y - chunk.Start.y) * ChunkSize + tile.pos.x - chunk.Start.x;
                int stage = CombatScorches.VisibleLightningStage(tile);
                changed |= stage != chunk.Last[index];
                chunk.Last[index] = stage;
            }
        }

        changed |= empty.Count != 0;
        foreach (var block in empty)
        {
            chunks[block].Canvas.Dispose();
            chunks.Remove(block);
        }
        empty.Clear();

        if (changed)
            foreach (ScorchChunk chunk in chunks.Values) Paint(chunk);
        if (chunks.Count == 0) Clear();
    }

    /// <summary>地块边缘留出原有纹理，连续焦痕可在两块确有雷灼的地面间相接。</summary>
    private void Paint(ScorchChunk chunk)
    {
        chunk.Canvas.Clear();
        foreach (WorldTile tile in chunk.Tiles)
        {
            int stage = CombatScorches.VisibleLightningStage(tile);
            if (stage <= 0) continue;
            int cellX = tile.pos.x, cellY = tile.pos.y;
            int seed = unchecked(cellX * 1837 + cellY * 3923);
            int left = (cellX - chunk.Start.x) * Density;
            int bottom = (cellY - chunk.Start.y) * Density;
            bool west = Marked(cellX - 1, cellY), east = Marked(cellX + 1, cellY);
            bool south = Marked(cellX, cellY - 1), north = Marked(cellX, cellY + 1);
            chunk.Canvas.Scorch(new Vector4(left, Resolution - bottom - Density, Density, seed),
                    new Vector4(stage, west ? 1f : 0f, east ? 1f : 0f, (south ? 1 : 0) + (north ? 2 : 0)));
        }

        chunk.Canvas.Publish();
    }

    /// <summary>跨分块读相邻格子，未受雷灼的地块不参与边缘相接。</summary>
    private bool Marked(int x, int y) => CombatScorches.VisibleLightningStage(map.GetTileSimple(x, y)) > 0;

    /// <summary>回收该世界持有的画布和纹理。</summary>
    private void OnDestroy()
    {
        ReleaseCanvases();
        if (active == this) active = null;
    }

    /// <summary>结束当前画层后释放它持有的图像。</summary>
    private void ReleaseCanvases()
    {
        foreach (ScorchChunk chunk in chunks.Values) chunk.Canvas.Dispose();
        chunks.Clear();
    }

    /// <summary>一个 16 格区域只持有一张透明图。</summary>
    private sealed class ScorchChunk(Vector2Int start, PixelWorldCanvas canvas)
    {
        internal readonly Vector2Int Start = start;
        internal readonly PixelWorldCanvas Canvas = canvas;
        internal readonly HashSet<WorldTile> Tiles = new();
        internal readonly int[] Last = new int[ChunkSize * ChunkSize];
    }
}
