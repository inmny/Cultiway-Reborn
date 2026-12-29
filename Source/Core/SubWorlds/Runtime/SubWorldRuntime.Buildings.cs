using System;
using System.Collections.Generic;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>小世界内建筑从放置到拆除的统一入口。</summary>
internal sealed partial class SubWorldRuntime
{
    /// <summary>从原版建筑目录选择资产，在本地格子放置一个新实例。</summary>
    internal bool TryPlaceBuilding(string assetId, int anchorTile, out LocalObjectId id)
    {
        id = default;
        BuildingAsset asset = AssetManager.buildings.get(assetId);
        if (!PreviewPlacement(asset, anchorTile, out int variant, out bool flip)) return false;
        id = Place(asset, anchorTile, variant, flip);
        return true;
    }

    /// <summary>自然形成的采集点沿用建筑的占地和外观检查。开采沿用本层的工单和存档。</summary>
    internal bool TryPlaceDeposit(string assetId, int tile, string material)
    {
        var asset = AssetManager.buildings.get(assetId);
        if (Layer == null || !ResolvePlacement(asset, tile, out int variant, out bool flip) ||
            !CanPlaceBuilding(asset, tile, out var bounds)) return false;
        for (int y = bounds.MinY; y <= bounds.MaxY; y++)
        for (int x = bounds.MinX; x <= bounds.MaxX; x++)
        {
            int site = Grid.GetIndex(x, y);
            if (Grid.GetTile(site).TopAssetId == "road" || Layer.Doors.Exists(door => door.Tile == site) ||
                TryGetActorAtTile(site, out _)) return false;
        }
        int margin = bounds.MinY - 1;
        if (!TryUseTile(bounds.MinX, margin, out _) && !TryUseTile(bounds.MaxX, bounds.MaxY + 1, out _)) return false;
        var id = Place(asset, tile, variant, flip);
        Resources.Add(id.Value, new SubWorldResourceState { Material = material });
        return true;
    }

    private LocalObjectId Place(BuildingAsset asset, int anchorTile, int variant, bool flip)
    {
        var id = LocalObjectIds.Allocate();
        AddBuilding(id, asset.id, GetTileCenter(anchorTile), new SubWorldVisual(variant), flip, null, Clock.LocalTime);
        if (Navigation.BlocksBuilding != null && Buildings.TryGetBounds(id, out var bounds))
            Navigation.PublishBounds(bounds);
        nextDutyCheck = 0;
        return id;
    }

    /// <summary>检查占地与场地，修士选址和实际动工共用。</summary>
    internal bool CanPlaceBuilding(BuildingAsset asset, int anchorTile, out SubWorldBuildingBounds bounds)
    {
        bounds = default;
        if (asset?.fundament == null) return false;
        bounds = SubWorldBuildingGeometry.GetBounds(Grid.GetX(anchorTile), Grid.GetY(anchorTile), asset.fundament);
        if (!Grid.Contains(bounds.MinX, bounds.MinY) || !Grid.Contains(bounds.MaxX, bounds.MaxY)) return false;

        bool ground = false;
        bool ocean = false;
        for (int y = bounds.MinY; y <= bounds.MaxY; y++)
        for (int x = bounds.MinX; x <= bounds.MaxX; x++)
        {
            int tile = Grid.GetIndex(x, y);
            var terrain = Grid.GetTerrainType(tile);
            if (IsProtectedLocalTile(tile) || Buildings.TryGetAtTile(tile, out _) ||
                terrain.block && !asset.can_be_placed_on_blocks ||
                terrain.liquid && !asset.can_be_placed_on_liquid ||
                terrain.ocean && asset.destroy_on_liquid || terrain.lava && asset.affected_by_lava ||
                asset.needs_farms_ground && !Grid.GetMainType(tile).can_be_farm ||
                asset.only_build_tiles && !terrain.can_build_on ||
                !WorldLawLibrary.world_law_roots_without_borders.isEnabled() &&
                !asset.isOverlaysBiomeTags(terrain)) return false;
            ground |= terrain.ground;
            ocean |= terrain.ocean;
        }
        return !asset.docks || ground && ocean;
    }

    /// <summary>预览和落地使用同一候选外观与占地判定。预览只查看下一编号。</summary>
    internal bool PreviewPlacement(BuildingAsset asset, int anchorTile, out int variant, out bool flip)
    {
        return ResolvePlacement(AllowsBuilding ? asset : null, anchorTile, out variant, out flip);
    }

    private bool ResolvePlacement(BuildingAsset asset, int anchorTile, out int variant, out bool flip)
    {
        variant = -1;
        flip = false;
        if (asset == null || State != SubWorldRuntimeState.Running ||
            (uint)anchorTile >= (uint)Grid.TileCount) return false;
        asset.checkSpritesAreLoaded();
        var animations = asset.building_sprites?.animation_data;
        if (animations == null || animations.Count == 0) return false;
        int roll = (Seed * 397) ^ LocalObjectIds.NextValue;
        int index = (roll & int.MaxValue) % animations.Count;
        for (int i = 0; i < animations.Count; i++)
        {
            int candidate = (index + i) % animations.Count;
            if (animations[candidate]?.main is not { Length: > 0 }) continue;
            variant = candidate;
            break;
        }
        flip = asset.random_flip && !asset.shadow && (roll & 2) != 0;
        return variant >= 0 && CanPlaceBuilding(asset, anchorTile, out _);
    }

    /// <summary>创建已确定摆放数据的建筑。场景、放置和存档共用实体与占地登记。</summary>
    internal void AddBuilding(LocalObjectId id, string assetId, Vector3 position, SubWorldVisual visual,
        bool flip = false, string color = null, double appearanceTime = -1, int damage = 0)
    {
        Entity entity = entityStore.CreateEntity(new Position(position),
            new SubWorldBuilding(id, assetId, flip, color, appearanceTime) { Damage = Mathf.Max(0, damage) }, visual);
        try { Buildings.Register(entity); }
        catch
        {
            entity.DeleteEntity();
            throw;
        }
    }

    /// <summary>按原型耐久累计损伤。保护设施与任务目标沿用正式拆除许可，只有实际改变才返回正值。</summary>
    internal int ChangeDurability(int tile, int amount, bool repair)
    {
        if (amount <= 0 || IsProtectedLocalTile(tile) || !Buildings.TryGetAtTile(tile, out var entity)) return 0;
        ref var building = ref entity.GetComponent<SubWorldBuilding>();
        if (!AllowsBuilding && !Temporary.Contains(building.LocalObjectId.Value)) return 0;
        if (Resources.ContainsKey(building.LocalObjectId.Value) || Outpost?.Hall == building.LocalObjectId.Value) return 0;
        if (repair)
        {
            int restored = Math.Min(amount, building.Damage);
            building.Damage -= restored;
            return restored;
        }
        var asset = AssetManager.buildings.get(building.BuildingAssetId);
        if (asset?.base_stats == null || asset.flora) return 0;
        int maximum = Mathf.RoundToInt(asset.base_stats["health"]);
        if (maximum <= 0) return 0;
        int left = Math.Max(1, maximum - building.Damage);
        if (amount >= left) return TryRemoveBuildingAt(tile) ? left : 0;
        building.Damage += amount;
        return amount;
    }

    /// <summary>通过建筑占地选中并拆除一座建筑，同时释放它的使用任务。</summary>
    internal bool TryRemoveBuildingAt(int tile)
    {
        if (IsProtectedLocalTile(tile) || !Buildings.TryGetAtTile(tile, out Entity entity)) return false;
        LocalObjectId id = entity.GetComponent<SubWorldBuilding>().LocalObjectId;
        bool temporary = Temporary.Contains(id.Value);
        if ((!temporary && (!AllowsBuilding || Resources.ContainsKey(id.Value))) || Outpost?.Hall == id.Value) return false;
        if (Temporary.Remove(id.Value)) Resources.Remove(id.Value);
        bool occupied = Buildings.TryGetBounds(id, out var bounds);
        Buildings.Unregister(id);
        DutyPosts.Remove(id.Value);
        nextDutyCheck = 0;
        Tasks.RemoveTarget(id.Value);
        entity.DeleteEntity();
        if (occupied && Navigation.BlocksBuilding != null) Navigation.PublishBounds(bounds);
        return true;
    }

    /// <summary>确定建筑外侧可走的使用格。</summary>
    internal bool TryGetUseTile(long target, out int tile)
    {
        tile = -1;
        if (target <= 0 || target > int.MaxValue ||
            !Buildings.TryGetBounds(new LocalObjectId((int)target), out SubWorldBuildingBounds bounds)) return false;
        // 优先正门一侧，然后按固定顺序找四周，建筑占地无需参与路线。
        int center = (bounds.MinX + bounds.MaxX) / 2;
        if (TryUseTile(center, bounds.MinY - 1, out tile)) return true;
        for (int x = bounds.MinX; x <= bounds.MaxX; x++)
            if (TryUseTile(x, bounds.MinY - 1, out tile) || TryUseTile(x, bounds.MaxY + 1, out tile)) return true;
        for (int y = bounds.MinY; y <= bounds.MaxY; y++)
            if (TryUseTile(bounds.MinX - 1, y, out tile) || TryUseTile(bounds.MaxX + 1, y, out tile)) return true;
        return false;
    }

    /// <summary>候选使用格需留空并可通行。</summary>
    private bool TryUseTile(int x, int y, out int tile)
    {
        tile = Grid.Contains(x, y) ? Grid.GetIndex(x, y) : -1;
        return tile >= 0 && Navigation.IsTerrainPassable(tile) && !Buildings.TryGetAtTile(tile, out _);
    }

    /// <summary>洞天内门、落脚台和泉眼留给出入和修炼。</summary>
    internal bool IsProtectedLocalTile(int tile)
    {
        if (Settlement == null) return SpawnPoints.TryGet(SubWorldSpawnPointNames.Entry, out int landing) && landing == tile;
        int entry = SpawnPoints.GetRequired(SubWorldSpawnPointNames.Entry);
        return Math.Abs(Grid.GetX(tile) - Grid.GetX(entry)) <= 1 &&
               Math.Abs(Grid.GetY(tile) - Grid.GetY(entry)) <= 1 ||
               Buildings.TryGetAtTile(tile, out Entity entity) &&
               entity.GetComponent<SubWorldBuilding>().LocalObjectId.Value == Settlement.Gate ||
               tile == SpawnPoints.GetRequired(SubWorldSpawnPointNames.Spring);
    }

    /// <summary>将已走通的路线铺成石径，整条路只发布一次导航更新。</summary>
    internal void PaveRoad(IEnumerable<int> route)
    {
        bool changed = false;
        foreach (int tile in route)
        {
            var current = Grid.GetTile(tile);
            if (IsProtectedLocalTile(tile) || current.TopAssetId == "road") continue;
            Grid.SetTile(tile, new Model.SubWorldTile(current.MainAssetId, "road"));
            changed = true;
        }
        if (changed) PublishTerrain();
    }
}
