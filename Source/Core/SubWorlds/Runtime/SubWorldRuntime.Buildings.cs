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
        if (!AllowsBuilding || State != SubWorldRuntimeState.Running || (uint)anchorTile >= (uint)Grid.TileCount)
            return false;
        BuildingAsset asset = AssetManager.buildings.get(assetId);
        if (asset?.fundament == null) return false;
        var bounds = SubWorldBuildingGeometry.GetBounds(Grid.GetX(anchorTile), Grid.GetY(anchorTile), asset.fundament);
        if (!Grid.Contains(bounds.MinX, bounds.MinY) || !Grid.Contains(bounds.MaxX, bounds.MaxY)) return false;

        bool ground = false;
        bool ocean = false;
        for (int y = bounds.MinY; y <= bounds.MaxY; y++)
        for (int x = bounds.MinX; x <= bounds.MaxX; x++)
        {
            int tile = Grid.GetIndex(x, y);
            var terrain = Grid.GetTerrainType(tile);
            if (Buildings.TryGetAtTile(tile, out _) ||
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
        if (asset.docks && !(ground && ocean)) return false;

        asset.checkSpritesAreLoaded();
        var animations = asset.building_sprites?.animation_data;
        if (animations == null || animations.Count == 0) return false;
        int roll = (Seed * 397) ^ LocalObjectIds.NextValue;
        int index = (roll & int.MaxValue) % animations.Count;
        int variant = -1;
        for (int i = 0; i < animations.Count; i++)
        {
            int candidate = (index + i) % animations.Count;
            if (animations[candidate]?.main is not { Length: > 0 }) continue;
            variant = candidate;
            break;
        }
        if (variant < 0) return false;
        id = LocalObjectIds.Allocate();
        AddBuilding(id, assetId, GetTileCenter(anchorTile), new SubWorldVisual(variant),
            asset.random_flip && !asset.shadow && (roll & 2) != 0, null, Clock.LocalTime);
        nextDutyCheck = 0;
        return true;
    }

    /// <summary>创建已确定摆放数据的建筑。场景、放置和存档共用实体与占地登记。</summary>
    internal void AddBuilding(LocalObjectId id, string assetId, Vector3 position, SubWorldVisual visual,
        bool flip = false, string color = null, double appearanceTime = -1)
    {
        Entity entity = entityStore.CreateEntity(new Position(position),
            new SubWorldBuilding(id, assetId, flip, color, appearanceTime), visual);
        try { Buildings.Register(entity); }
        catch
        {
            entity.DeleteEntity();
            throw;
        }
    }

    /// <summary>通过建筑占地选中并拆除一座建筑，同时释放它的使用任务。</summary>
    internal bool TryRemoveBuildingAt(int tile)
    {
        if (!AllowsBuilding || !Buildings.TryGetAtTile(tile, out Entity entity)) return false;
        LocalObjectId id = entity.GetComponent<SubWorldBuilding>().LocalObjectId;
        Buildings.Unregister(id);
        DutyPosts.Remove(id.Value);
        nextDutyCheck = 0;
        Tasks.RemoveTarget(id.Value);
        entity.DeleteEntity();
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
}
