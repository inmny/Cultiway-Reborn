using System;
using System.Collections.Generic;
using System.Threading;
using Cultiway.Core.Performance;

namespace Cultiway.Core.Pathfinding;

[Flags]
internal enum PathTileFlags : ushort
{
    None = 0,
    Exists = 1 << 0,
    HasType = 1 << 1,
    Block = 1 << 2,
    Lava = 1 << 3,
    Ocean = 1 << 4,
    Liquid = 1 << 5,
    DamageUnits = 1 << 6,
    Fire = 1 << 7,
    AirOnly = 1 << 8,
    Navigable = 1 << 9,
    Road = 1 << 10
}

/// <summary>
/// 工作线程使用的单格导航数据，不持有 Unity 或 WorldBox 运行时对象。
/// </summary>
internal readonly struct PathTileSnapshot
{
    internal PathTileSnapshot(PathTileFlags flags, float damage, float walkMultiplier, int regionId, string adaptation = null)
    {
        Flags = flags;
        Damage = damage;
        WalkMultiplier = walkMultiplier;
        RegionId = regionId;
        Adaptation = adaptation;
    }

    internal PathTileFlags Flags { get; }
    internal float Damage { get; }
    internal float WalkMultiplier { get; }
    internal int RegionId { get; }
    /// <summary>具备此标签的人物忽略步速变化。</summary>
    internal string Adaptation { get; }
    internal bool Exists => (Flags & PathTileFlags.Exists) != 0;
    internal bool HasType => (Flags & PathTileFlags.HasType) != 0;
    internal bool Block => (Flags & PathTileFlags.Block) != 0;
    internal bool Lava => (Flags & PathTileFlags.Lava) != 0;
    internal bool Ocean => (Flags & PathTileFlags.Ocean) != 0;
    /// <summary>桥下水道仅供船只选路，行人仍在干燥的桥面上行走。</summary>
    internal bool Navigable => (Flags & PathTileFlags.Navigable) != 0;
    internal bool Liquid => (Flags & PathTileFlags.Liquid) != 0;
    internal bool DamageUnits => (Flags & PathTileFlags.DamageUnits) != 0;
    internal bool IsOnFire => (Flags & PathTileFlags.Fire) != 0;
    /// <summary>这块地表有步行加速。</summary>
    internal bool IsRoad => (Flags & PathTileFlags.Road) != 0;

    /// <summary>从原版 terrain 资产提取不依赖 WorldTile 的寻路语义。</summary>
    internal static PathTileSnapshot Capture(TileTypeBase type)
    {
        if (type == null)
        {
            return default;
        }

        PathTileFlags flags = PathTileFlags.Exists | PathTileFlags.HasType;
        if (type.layer_type == TileLayerType.Ocean) flags |= PathTileFlags.Navigable;
        if (type.block) flags |= PathTileFlags.Block;
        if (type.lava) flags |= PathTileFlags.Lava;
        if (type.ocean) flags |= PathTileFlags.Ocean;
        if (type.liquid) flags |= PathTileFlags.Liquid;
        if (type.damage_units) flags |= PathTileFlags.DamageUnits;
        if (RoadTravelSpeed.IsRoad(type)) flags |= PathTileFlags.Road;
        return new PathTileSnapshot(flags, type.damage, type.walk_multiplier, -1,
            string.IsNullOrEmpty(type.ignore_walk_multiplier_if_tag) ? null : type.ignore_walk_multiplier_if_tag);
    }

    /// <summary>在模拟线程上提取一个地块的寻路语义。</summary>
    internal static PathTileSnapshot Capture(WorldTile tile)
    {
        if (tile?.data == null)
        {
            return default;
        }

        var terrain = Capture(tile.Type);
        PathTileFlags flags = terrain.Flags;
        if (RoadTravelSpeed.Underpass(tile)) flags |= PathTileFlags.Navigable;
        try
        {
            if (tile.isOnFire()) flags |= PathTileFlags.Fire;
        }
        catch
        {
            // 世界生成和清理边界上火焰数组可能尚未就绪，此时按无火处理。
        }

        return new PathTileSnapshot(
            flags,
            terrain.Damage,
            terrain.WalkMultiplier,
            tile.region?.id ?? -1, terrain.Adaptation);
    }
}

internal sealed class PathRegionSnapshot
{
    internal PathRegionSnapshot(int id, int centerTileId, int[] neighbours)
    {
        Id = id;
        CenterTileId = centerTileId;
        Neighbours = neighbours ?? Array.Empty<int>();
    }

    internal int Id { get; }
    internal int CenterTileId { get; }
    internal int[] Neighbours { get; }
}

/// <summary>
/// 区域级路径拓扑。原版重算区域后整体替换，工作线程持有的旧版本始终只读。
/// </summary>
internal sealed class PathRegionTopology
{
    private readonly Dictionary<int, PathRegionSnapshot> regions;

    private PathRegionTopology(int generation, int revision, Dictionary<int, PathRegionSnapshot> regions)
    {
        Generation = generation;
        Revision = revision;
        this.regions = regions ?? new Dictionary<int, PathRegionSnapshot>();
    }

    internal int Generation { get; }
    internal int Revision { get; }

    internal bool TryGetRegion(int regionId, out PathRegionSnapshot region)
    {
        return regions.TryGetValue(regionId, out region);
    }

    internal static PathRegionTopology Capture(MapBox world, WorldTile[] tiles, int generation, int revision)
    {
        MapChunk[] chunks = world?.map_chunk_manager?.chunks;
        if (chunks != null && chunks.Length > 0)
        {
            var chunkRegions = new Dictionary<int, PathRegionSnapshot>();
            for (int chunkIndex = 0; chunkIndex < chunks.Length; chunkIndex++)
            {
                MapChunk chunk = chunks[chunkIndex];
                if (chunk?.regions == null) continue;
                for (int regionIndex = 0; regionIndex < chunk.regions.Count; regionIndex++)
                {
                    MapRegion region = chunk.regions[regionIndex];
                    if (region == null || chunkRegions.ContainsKey(region.id)) continue;
                    chunkRegions.Add(region.id, CaptureRegion(region));
                }
            }

            if (chunkRegions.Count > 0)
            {
                return new PathRegionTopology(generation, revision, chunkRegions);
            }
        }

        var liveRegions = new Dictionary<int, MapRegion>();
        if (tiles != null)
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                MapRegion region = tiles[i]?.region;
                if (region != null && !liveRegions.ContainsKey(region.id))
                {
                    liveRegions.Add(region.id, region);
                }
            }
        }

        var result = new Dictionary<int, PathRegionSnapshot>(liveRegions.Count);
        foreach (KeyValuePair<int, MapRegion> pair in liveRegions)
        {
            result.Add(pair.Key, CaptureRegion(pair.Value));
        }

        return new PathRegionTopology(generation, revision, result);
    }

    private static PathRegionSnapshot CaptureRegion(MapRegion region)
    {
        var neighbours = new List<int>(region.neighbours?.Count ?? 0);
        if (region.neighbours != null)
        {
            for (int i = 0; i < region.neighbours.Count; i++)
            {
                MapRegion neighbour = region.neighbours[i];
                if (neighbour != null) neighbours.Add(neighbour.id);
            }
        }

        return new PathRegionSnapshot(region.id, ResolveRegionCenterTile(region), neighbours.ToArray());
    }

    private static int ResolveRegionCenterTile(MapRegion region)
    {
        if (region?.tiles == null || region.tiles.Count == 0)
        {
            return -1;
        }

        for (int i = 0; i < region.tiles.Count; i++)
        {
            WorldTile tile = region.tiles[i];
            if (tile?.data != null) return tile.data.tile_id;
        }

        return -1;
    }
}

/// <summary>
/// 世界级紧凑导航缓存。地块字段由模拟线程原子发布，寻路线程只读取标量数组。
/// </summary>
internal sealed class PathNavigationGrid
{
    internal const float DiagonalDistance = 1.41421356f;
    /// <summary>按方形区域记录道路数量，快速判断附近有没有路。</summary>
    private const int RoadBlockSize = 16;

    private static int nextIdentity;
    private readonly int[] flags;
    private readonly float[] damage;
    private readonly float[] walkMultipliers;
    private readonly int[] regionIds;
    /// <summary>每个世界只登记实际出现的适应标签，格子保存小编号。</summary>
    private readonly ushort[] adaptationIds;
    /// <summary>仅在写入世界地块时按需追加，已发布的标签编号保持不变。</summary>
    private string[] adaptationNames = Array.Empty<string>();

    /// <summary>仅在提交时读取人物的特性，后台只比较名称。</summary>
    internal string[] AdaptationsFor(Actor actor)
    {
        List<string> matches = null;
        foreach (string name in Volatile.Read(ref adaptationNames))
        {
            if (!actor.hasTag(name)) continue;
            matches ??= new List<string>();
            matches.Add(name);
        }
        return matches?.ToArray();
    }

    /// <summary>写入者先公布名称，再发布格号。</summary>
    private ushort Intern(string name)
    {
        if (name == null) return 0;
        int index = Array.IndexOf(adaptationNames, name);
        if (index >= 0) return (ushort)(index + 1);
        var names = new string[adaptationNames.Length + 1];
        adaptationNames.CopyTo(names, 0);
        names[names.Length - 1] = name;
        Volatile.Write(ref adaptationNames, names);
        return checked((ushort)names.Length);
    }
    /// <summary>一横行包含的道路统计块数。</summary>
    private readonly int roadBlockWidth;
    /// <summary>每块内有加速效果的道路格数。</summary>
    private readonly int[] roadCounts;
    private PathRegionTopology topology;
    private int topologyRevision;
    private long revision;

    private PathNavigationGrid(PathWorldKey worldKey, int width, int height, int tileCount)
    {
        Identity = Interlocked.Increment(ref nextIdentity);
        WorldKey = worldKey;
        Generation = worldKey.Generation;
        Width = width;
        Height = height;
        TileCount = tileCount;
        MaxWalkMultiplier = 1f;
        flags = new int[tileCount];
        damage = new float[tileCount];
        walkMultipliers = new float[tileCount];
        regionIds = new int[tileCount];
        adaptationIds = new ushort[tileCount];
        roadBlockWidth = (width + RoadBlockSize - 1) / RoadBlockSize;
        roadCounts = new int[roadBlockWidth * ((height + RoadBlockSize - 1) / RoadBlockSize)];
        revision = 1;
    }

    internal SharedApproach Approaches { get; } = new();
    internal int Identity { get; }
    internal PathWorldKey WorldKey { get; }
    internal int Generation { get; }
    internal long Revision => Volatile.Read(ref revision);
    internal int Width { get; }
    internal int Height { get; }
    internal int TileCount { get; }
    internal float MaxWalkMultiplier { get; private set; }
    internal PathRegionTopology Topology => Volatile.Read(ref topology);

    internal bool MatchesCurrentWorld(WorldTile[] tiles)
    {
        return WorldKey.Kind == PathWorldKind.MainWorld &&
               tiles != null && tiles.Length == TileCount && Width == MapBox.width && Height == MapBox.height &&
               Generation == SimulationTime.Generation;
    }

    internal bool TryGetTile(int tileId, out PathTileSnapshot tile)
    {
        if ((uint)tileId >= (uint)TileCount)
        {
            tile = default;
            return false;
        }

        PathTileFlags currentFlags = (PathTileFlags)Volatile.Read(ref flags[tileId]);
        if ((currentFlags & PathTileFlags.Exists) == 0)
        {
            tile = default;
            return false;
        }

        int tag = Volatile.Read(ref adaptationIds[tileId]);
        tile = new PathTileSnapshot(
            currentFlags,
            Volatile.Read(ref damage[tileId]),
            Volatile.Read(ref walkMultipliers[tileId]),
            Volatile.Read(ref regionIds[tileId]), tag == 0 ? null : Volatile.Read(ref adaptationNames)[tag - 1]);
        return true;
    }

    internal bool TryGetTileAt(int x, int y, out int tileId, out PathTileSnapshot tile)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
        {
            tileId = -1;
            tile = default;
            return false;
        }

        tileId = x + y * Width;
        return TryGetTile(tileId, out tile);
    }

    internal int XOf(int tileId)
    {
        return tileId % Width;
    }

    internal int YOf(int tileId)
    {
        return tileId / Width;
    }

    internal int ManhattanDistance(int firstTileId, int secondTileId)
    {
        return Math.Abs(XOf(firstTileId) - XOf(secondTileId)) +
               Math.Abs(YOf(firstTileId) - YOf(secondTileId));
    }

    internal float OctileDistance(int firstTileId, int secondTileId)
    {
        int dx = Math.Abs(XOf(firstTileId) - XOf(secondTileId));
        int dy = Math.Abs(YOf(firstTileId) - YOf(secondTileId));
        int diagonal = Math.Min(dx, dy);
        return Math.Max(dx, dy) + (DiagonalDistance - 1f) * diagonal;
    }

    /// <summary>只在当前一段行程附近有可加速的路时，进入道路比较。</summary>
    /// <param name="start">起始格编号。</param>
    /// <param name="target">目标格编号。</param>
    internal bool HasNearbyRoad(int start, int target)
    {
        int x = XOf(start), y = YOf(start);
        int dx = XOf(target) - x, dy = YOf(target) - y;
        int length = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (length <= 1) return false;
        const int lookahead = 64;
        int range = Math.Min(length, lookahead);
        int toX = x + dx * range / length, toY = y + dy * range / length;
        int margin = Math.Min(range, 16);
        int left = Math.Max(0, Math.Min(x, toX) - margin) / RoadBlockSize;
        int right = Math.Min(Width - 1, Math.Max(x, toX) + margin) / RoadBlockSize;
        int bottom = Math.Max(0, Math.Min(y, toY) - margin) / RoadBlockSize;
        int top = Math.Min(Height - 1, Math.Max(y, toY) + margin) / RoadBlockSize;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
            if (Volatile.Read(ref roadCounts[row * roadBlockWidth + column]) > 0) return true;
        return false;
    }

    /// <summary>从纯标量 tile 快照创建非主世界导航网格。</summary>
    internal static PathNavigationGrid Create(PathWorldKey worldKey, int width, int height,
        IReadOnlyList<PathTileSnapshot> tiles, long revision = 1)
    {
        int tileCount = checked(width * height);
        if (width <= 0 || height <= 0 || tiles == null || tiles.Count != tileCount)
        {
            throw new ArgumentException("寻路网格尺寸或 tile 数量无效", nameof(tiles));
        }

        var grid = new PathNavigationGrid(worldKey, width, height, tileCount);
        for (int i = 0; i < tileCount; i++)
        {
            PathTileSnapshot tile = tiles[i];
            grid.WriteTile(i, tile);
        }
        grid.revision = Math.Max(1L, revision);
        return grid;
    }

    internal static PathNavigationGrid Capture(MapBox world, int generation)
    {
        WorldTile[] tiles = world?.tiles_list;
        int width = MapBox.width;
        int height = MapBox.height;
        if (tiles == null || tiles.Length == 0 || width <= 0 || height <= 0)
        {
            return null;
        }

        var grid = new PathNavigationGrid(PathWorldKey.MainWorld(generation), width, height, tiles.Length);
        for (int i = 0; i < tiles.Length; i++)
        {
            grid.WriteTile(i, PathTileSnapshot.Capture(tiles[i]));
        }

        grid.topologyRevision = 1;
        grid.topology = PathRegionTopology.Capture(world, tiles, generation, grid.topologyRevision);
        return grid;
    }

    internal void UpdateTiles(WorldTile[] worldTiles, IReadOnlyList<int> dirtyTileIds)
    {
        if (worldTiles == null || worldTiles.Length != TileCount || dirtyTileIds == null || dirtyTileIds.Count == 0)
        {
            return;
        }

        bool revised = false;
        for (int i = 0; i < dirtyTileIds.Count; i++)
        {
            int tileId = dirtyTileIds[i];
            if ((uint)tileId >= (uint)TileCount) continue;
            var next = PathTileSnapshot.Capture(worldTiles[tileId]);
            if (TryGetTile(tileId, out var old) && old.Flags == next.Flags && old.RegionId == next.RegionId &&
                old.Damage == next.Damage && old.WalkMultiplier == next.WalkMultiplier && old.Adaptation == next.Adaptation) continue;
            WriteTile(tileId, next);
            revised = true;
        }

        if (revised) Interlocked.Increment(ref revision);
    }

    internal void ReplaceTopology(MapBox world)
    {
        int nextTopologyRevision = Interlocked.Increment(ref topologyRevision);
        PathRegionTopology next = PathRegionTopology.Capture(world, world?.tiles_list, Generation,
            nextTopologyRevision);
        Volatile.Write(ref topology, next);
        Interlocked.Increment(ref revision);
    }

    /// <summary>世界持有者一次发布一批修改。正在消费的路线只需重新核对即将走的边。</summary>
    internal void UpdateTiles(IEnumerable<int> changes, Func<int, PathTileSnapshot> capture)
    {
        foreach (int id in changes) WriteTile(id, capture(id));
        Interlocked.Increment(ref revision);
    }

    private void WriteTile(int tileId, PathTileSnapshot tile)
    {
        if (tile.WalkMultiplier > MaxWalkMultiplier) MaxWalkMultiplier = tile.WalkMultiplier;
        bool wasRoad = ((PathTileFlags)flags[tileId] & PathTileFlags.Road) != 0;
        if (wasRoad != tile.IsRoad)
        {
            int block = YOf(tileId) / RoadBlockSize * roadBlockWidth + XOf(tileId) / RoadBlockSize;
            Volatile.Write(ref roadCounts[block], roadCounts[block] + (tile.IsRoad ? 1 : -1));
        }
        // flags 最后发布；读到新 flags 的线程也能看到此前写入的成本和区域数据。
        Volatile.Write(ref damage[tileId], tile.Damage);
        Volatile.Write(ref walkMultipliers[tileId], tile.WalkMultiplier);
        Volatile.Write(ref regionIds[tileId], tile.RegionId);
        Volatile.Write(ref adaptationIds[tileId], Intern(tile.Adaptation));
        Volatile.Write(ref flags[tileId], (int)tile.Flags);
    }
}

/// <summary>
/// 在模拟线程维护导航缓存；工作线程不会接触实时 WorldTile、MapRegion 或火焰数组。
/// </summary>
internal static class PathNavigationGridService
{
    private static readonly object DirtySync = new();
    private static readonly HashSet<int> DirtyTiles = new();
    private static PathNavigationGrid current;
    private static bool topologyDirty;

    internal static PathNavigationGrid Current => Volatile.Read(ref current);

    internal static void BuildForCurrentWorld()
    {
        MapBox world = World.world;
        if (world?.tiles_list == null || world.tiles_list.Length == 0)
        {
            Clear();
            return;
        }

        PathNavigationGrid grid = PathNavigationGrid.Capture(world, SimulationTime.Generation);
        Volatile.Write(ref current, grid);
        lock (DirtySync)
        {
            DirtyTiles.Clear();
            topologyDirty = false;
        }
    }

    internal static void MarkDirty(WorldTile tile)
    {
        int tileId = tile?.data?.tile_id ?? -1;
        if (tileId < 0) return;
        lock (DirtySync)
        {
            DirtyTiles.Add(tileId);
        }
    }

    internal static void MarkTopologyDirty(IEnumerable<MapChunk> chunks)
    {
        if (chunks == null) return;
        lock (DirtySync)
        {
            foreach (MapChunk chunk in chunks)
            {
                if (chunk?.tiles == null) continue;
                for (int i = 0; i < chunk.tiles.Length; i++)
                {
                    int tileId = chunk.tiles[i]?.data?.tile_id ?? -1;
                    if (tileId >= 0) DirtyTiles.Add(tileId);
                }
            }

            topologyDirty = true;
        }
    }

    internal static void FlushDirty()
    {
        PathNavigationGrid grid = Current;
        MapBox world = World.world;
        WorldTile[] worldTiles = world?.tiles_list;
        if (grid == null || !grid.MatchesCurrentWorld(worldTiles))
        {
            BuildForCurrentWorld();
            return;
        }

        List<int> dirty;
        bool refreshTopology;
        lock (DirtySync)
        {
            if (DirtyTiles.Count == 0 && !topologyDirty) return;
            dirty = new List<int>(DirtyTiles);
            DirtyTiles.Clear();
            refreshTopology = topologyDirty;
            topologyDirty = false;
        }

        grid.UpdateTiles(worldTiles, dirty);
        if (refreshTopology)
        {
            grid.ReplaceTopology(world);
        }
    }

    internal static void Clear()
    {
        Volatile.Write(ref current, null);
        lock (DirtySync)
        {
            DirtyTiles.Clear();
            topologyDirty = false;
        }
    }
}
