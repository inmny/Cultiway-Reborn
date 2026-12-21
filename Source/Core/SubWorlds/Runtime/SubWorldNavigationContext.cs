using System;
using System.Threading;
using System.Collections.Generic;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.Pathfinding;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>将 SubWorldGrid 发布成共享 PathFinder 使用的数值导航网格。</summary>
internal sealed class SubWorldNavigationContext
{
    private static int nextGeneration;

    private readonly SubWorldGrid grid;
    /// <summary>洞天建筑占用时，步行路线绕开占地。</summary>
    internal Func<int, bool> BlocksBuilding { get; set; }
    private readonly HashSet<int> changed = new();

    internal SubWorldNavigationContext(long instanceId, SubWorldGrid grid)
    {
        this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
        int generation = Interlocked.Increment(ref nextGeneration);
        WorldKey = PathWorldKey.SubWorld(instanceId, generation);
        var tiles = new PathTileSnapshot[grid.TileCount];
        for (int i = 0; i < tiles.Length; i++) tiles[i] = Capture(i);
        CurrentGrid = PathNavigationGrid.Create(WorldKey, grid.Width, grid.Height, tiles);
        grid.TerrainChanged = id => changed.Add(id);
    }

    internal PathWorldKey WorldKey { get; }
    internal PathNavigationGrid CurrentGrid { get; }
    internal long NavigationRevision => CurrentGrid.Revision;

    /// <summary>只在整批恢复或首次绑定占地规则时更新全图。</summary>
    internal void PublishTerrainChange()
    {
        for (int i = 0; i < grid.TileCount; i++) changed.Add(i);
        PublishPending();
    }

    internal void PublishBounds(SubWorldBuildingBounds bounds)
    {
        for (int y = bounds.MinY; y <= bounds.MaxY; y++)
        for (int x = bounds.MinX; x <= bounds.MaxX; x++) changed.Add(grid.GetIndex(x, y));
        PublishPending();
    }

    internal void PublishPending()
    {
        if (changed.Count == 0) return;
        CurrentGrid.UpdateTiles(changed, Capture);
        changed.Clear();
    }

    internal bool IsTerrainPassable(int tileIndex)
    {
        return CurrentGrid.TryGetTile(tileIndex, out PathTileSnapshot tile) && tile.Exists && tile.HasType &&
               !tile.Block;
    }

    internal float GetWalkMultiplier(int tileIndex)
    {
        return CurrentGrid.TryGetTile(tileIndex, out PathTileSnapshot tile)
            ? GroundTravel.Multiplier(tile.WalkMultiplier, false)
            : 0.05f;
    }

    private PathTileSnapshot Capture(int index)
    {
        var tile = PathTileSnapshot.Capture(grid.GetTerrainType(index));
        if (BlocksBuilding?.Invoke(index) == true)
            return new PathTileSnapshot(tile.Flags | PathTileFlags.Block, tile.Damage, tile.WalkMultiplier, tile.RegionId);
        if (grid.GetTile(index).AirOnly)
            return new PathTileSnapshot(tile.Flags | PathTileFlags.Block | PathTileFlags.AirOnly, 0, 1, tile.RegionId);
        return tile;
    }
}
