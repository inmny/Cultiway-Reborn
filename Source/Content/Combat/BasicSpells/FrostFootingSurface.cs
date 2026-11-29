using System;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Pathfinding;
using HarmonyLib;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>用原版冰的地表外观承托一步，存档仍读到下面的原版浅水。</summary>
    internal sealed class FrostFootingSurface : IDisposable
    {
        /// <summary>只按当前格子的对象登记有效冰面。</summary>
        private static readonly ConditionalWeakTable<WorldTile, FrostFootingSurface> Active = new();

        /// <summary>共用的薄冰地表模板和它取材的原版冰面。</summary>
        private static TopTileType ice, originalIce;

        /// <summary>本次成冰所属的地图、格子和该格原有资料。</summary>
        private readonly MapBox map;
        private readonly WorldTile tile;
        private readonly WorldTileData data;

        /// <summary>在改地表前记住当前格子身份。</summary>
        /// <param name="map">本次结冰所属的地图。</param>
        /// <param name="tile">已经通过点选检查的浅水。</param>
        private FrostFootingSurface(MapBox map, WorldTile tile)
        {
            this.map = map;
            this.tile = tile;
            data = tile.data;
        }

        /// <summary>当前地表仍是本次写入的临时冰面。</summary>
        internal bool IsPresent => tile.data == data && ReferenceEquals(tile.Type, ice);

        /// <summary>只允许无覆盖物、无建筑且尚未结冰的普通原版浅水。</summary>
        /// <param name="tile">点到的原版地块。</param>
        internal static bool CanForm(WorldTile tile) =>
            IsBareWater(tile) && ReferenceEquals(tile.Type, TileLibrary.shallow_waters) &&
            !Active.TryGetValue(tile, out _);

        /// <summary>判断底层和原版覆盖层是否仍允许铺冰。</summary>
        /// <param name="tile">要检查的原版地块。</param>
        private static bool IsBareWater(WorldTile tile) =>
            tile?.data != null && ReferenceEquals(tile.main_type, TileLibrary.shallow_waters) &&
            tile.top_type == null && tile.building == null && !tile.isTemporaryFrozen();

        /// <summary>登记选中格，刷新原版地表和寻路，再回读生效结果。</summary>
        /// <param name="map">实际地图。</param>
        /// <param name="tile">要变成地面的浅水格。</param>
        internal static FrostFootingSurface TryForm(MapBox map, WorldTile tile)
        {
            EnsureIce();
            var surface = new FrostFootingSurface(map, tile);
            Active.Add(tile, surface);
            try
            {
                surface.Refresh();
                if (surface.IsPresent) return surface;
            }
            catch
            {
                surface.Dispose();
                throw;
            }

            surface.Dispose();
            return null;
        }

        /// <summary>只复制原版冰面绘制所需字段，通行由原版的地面判定处理。</summary>
        private static void EnsureIce()
        {
            TopTileType stock = TopTileLibrary.ice;
            if (ReferenceEquals(originalIce, stock)) return;
            originalIce = stock;
            ice = new TopTileType
            {
                id = stock.id,
                index_id = stock.index_id,
                sprites = stock.sprites,
                render_z = stock.render_z,
                draw_layer_name = stock.draw_layer_name,
                drawPixel = stock.drawPixel,
                color = stock.color,
                edge_color = stock.edge_color,
                walk_multiplier = stock.walk_multiplier,
                layer_type = TileLayerType.Ground,
                ground = true,
                can_be_frozen = false,
                can_be_autotested = false
            };
        }

        /// <summary>原版刷新格子时，仅为已登记且底层仍合适的格子保留冰面。</summary>
        /// <param name="tile">正在刷新资料的原版格子。</param>
        internal static void Apply(WorldTile tile)
        {
            if (Active.TryGetValue(tile, out FrostFootingSurface surface) &&
                surface.map == World.world && tile.data == surface.data && IsBareWater(tile))
                tile.cur_tile_type = ice;
        }

        /// <summary>按原版地块流程刷新显示和所在区块的陆水连接。</summary>
        private void Refresh()
        {
            map.setTileDirty(tile);
            map.map_chunk_manager.setDirty(tile.chunk);
            foreach (MapChunk neighbour in tile.chunk.neighbours_all)
                map.map_chunk_manager.setDirty(neighbour, pRegions: false);
            PathNavigationGridService.MarkDirty(tile);
        }

        /// <summary>放开仍属于本次施放的临时地表，让原版恢复当前底层。</summary>
        public void Dispose()
        {
            if (!Active.TryGetValue(tile, out FrostFootingSurface current) || current != this) return;
            Active.Remove(tile);
            if (map == World.world && tile.data == data &&
                ReferenceEquals(map.GetTile(tile.x, tile.y), tile))
                Refresh();
        }
    }
}

namespace Cultiway.Content.Patch
{
    /// <summary>允许渡冰在原版重读当前地表后恢复自己那一格的短时冰面。</summary>
    internal static class PatchFrostFootingSurface
    {
        /// <summary>只在原版刷新完成后处理渡冰记录的格子。</summary>
        /// <param name="__instance">原版刚刷新过的格子。</param>
        [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.updateStats))]
        private static void UpdateSurface(WorldTile __instance) => FrostFootingSurface.Apply(__instance);
    }
}
