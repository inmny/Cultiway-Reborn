using System;
using System.Collections.Generic;
using Cultiway.Utils.Extension;
using Cultiway.Content.SubWorlds;
using UnityEngine;
using Random = System.Random;

namespace Cultiway.Content.SpiritVeins;

/// <summary>环境能提供的条件。寻址和结算只查询所需条件。</summary>
internal enum SiteBenefit { Mountain, Growth, Heat }

/// <summary>一次建图的选项，常规先覆盖所有启用的地貌。</summary>
internal readonly struct WonderOptions(int density, int mask)
{
    internal readonly int Density = density;
    internal readonly int Mask = mask;
    internal static WonderOptions Default => new(2, 7);
}

/// <summary>静态地貌保留原位置。洞口绑定原建筑，产物由实际人物和矿体保存。</summary>
internal sealed class NaturalSite
{
    public int Tile;
    public int Seed;
    public SiteBenefit Benefit;
    public long Entrance;
    public int LayoutVersion;

    /// <summary>地基被淹没或门被拆除后，在月结中移除。</summary>
    internal bool Valid => World.world.tiles_list[Tile].Type.ground &&
        (Entrance == 0 || World.world.tiles_list[Tile].building?.getID() == Entrance);
}

/// <summary>一个世界中的天然环境。只索引受影响的陆地，选择工作时无需遍历奇观。</summary>
internal sealed class WonderField
{
    /// <summary>同一组资料驱动创建选项、选址、伴生物和环境查询。</summary>
    internal sealed class Profile(SiteBenefit benefit, SpiritEyeManifestation preferred, int radius,
        Func<WorldTile, bool> terrain, Func<Core.SubWorlds.Model.SubWorldTemplateAsset> interior,
        Func<BuildingAsset> gate, string tree, int forest, string ore = null, int plants = 0)
    {
        internal readonly SiteBenefit Benefit = benefit;
        internal readonly SpiritEyeManifestation Preferred = preferred;
        internal readonly int Radius = radius;
        internal readonly Func<WorldTile, bool> Terrain = terrain;
        internal readonly Func<Core.SubWorlds.Model.SubWorldTemplateAsset> Interior = interior;
        internal readonly Func<BuildingAsset> Gate = gate;
        internal readonly string Tree = tree;
        internal readonly int Forest = forest;
        internal readonly string Ore = ore;
        internal readonly int Plants = plants;
    }

    internal static readonly Profile[] Profiles =
    {
        new(SiteBenefit.Mountain, SpiritEyeManifestation.WindEye, 19,
            t => t.Type.mountains || t.Type.edge_mountains || t.Type.rocks,
            () => SubWorldTemplates.SkyPeaks, () => Buildings.CloudSpring, "pine_tree", 2),
        new(SiteBenefit.Growth, SpiritEyeManifestation.WoodBloom, 19,
            t => t.getBiome()?.grow_vegetation_auto == true,
            () => SubWorldTemplates.WorldTree, () => Buildings.RootSanctum, "enchanted_tree", 5, plants: 7),
        new(SiteBenefit.Heat, SpiritEyeManifestation.FireCave, 19,
            t => t.Type.lava || t.Type.rocks || t.Type.edge_hills,
            () => SubWorldTemplates.EmberGorge, () => Buildings.EmberVent, "crystal_tree", 2, ore: "mineral_adamantine")
    };

    private readonly List<NaturalSite> sites = new();
    private readonly Dictionary<int, (NaturalSite Site, TopTileType Cover, SiteBenefit Surface, float Weight)> footprint = new();
    internal IReadOnlyList<NaturalSite> Sites => sites;

    /// <summary>新世界在原版创建资料时冻结选择，读旧档不会消费下一局设置。</summary>
    internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MapStats, Selection> Pending = new();
    internal sealed class Selection(WonderOptions options) { internal readonly WonderOptions Options = options; }

    /// <summary>首次安装灵脉之后在游戏线程放置实体。</summary>
    internal void Populate(SpiritVeinManager veins)
    {
        MapStats stats = World.world.map_stats;
        if (!Pending.TryGetValue(stats, out var next)) return;
        Pending.Remove(stats);
        var options = next.Options;
        if (options.Density == 0) return;
        var random = new Random(unchecked((int)MapBox.current_world_seed_id ^ 0x13db47));
        var pool = new List<Profile>();
        foreach (var profile in Profiles)
            if ((options.Mask & (1 << (int)profile.Benefit)) != 0) pool.Add(profile);
        if (pool.Count == 0) return;
        int extent = Math.Min(MapBox.width, MapBox.height);
        int rounds = 1 + Math.Min(2, extent / 512);
        if (options.Density == 3) rounds *= 2;
        int first = random.Next(pool.Count);
        int count = options.Density == 1 ? 1 : rounds * pool.Count;
        for (int i = 0; i < count; i++)
        {
            Profile profile = pool[(first + i) % pool.Count];
            WorldTile point = Choose(profile, veins, random, extent);
            if (point == null) continue;
            var site = new NaturalSite { Tile = point.tile_id, Seed = random.Next(), Benefit = profile.Benefit, LayoutVersion = 1 };
            site.Entrance = SubWorldSimulation.OpenNaturalSite(ModClass.I.SubWorldManager, point, site.Seed,
                profile.Gate(), profile.Interior().id);
            if (site.Entrance == 0) continue;
            sites.Add(site);
            Index(site);
            Landscape(site);
            SeedResources(profile, point, random);
        }
    }

    /// <summary>顺着灵眼找开阔的落脚点，并从全图均匀取样，允许无灵眼的地形。</summary>
    private WorldTile Choose(Profile profile, SpiritVeinManager veins, Random random, int extent)
    {
        WorldTile best = null;
        float high = float.MinValue;
        int spacing = Mathf.Clamp(extent / 5, 25, 90);
        void Consider(int x, int y, float preference)
        {
            if (x < 15 || x >= MapBox.width - 15 || y < 15 || y >= MapBox.height - 15) return;
            WorldTile point = World.world.GetTileSimple(x, y);
            if (!Vacant(point) || point.zone?.city != null || point.Type.mountains) return;
            int nearest = spacing * 2;
            foreach (var site in sites)
            {
                var other = World.world.tiles_list[site.Tile];
                nearest = Math.Min(nearest, Math.Max(Math.Abs(x - other.x), Math.Abs(y - other.y)));
                if (nearest < 2 * profile.Radius) return;
            }
            float score = preference + random.Next(8) + 12f * nearest / spacing;
            int open = 0;
            for (int dx = -6; dx <= 6; dx += 3)
            for (int dy = -6; dy <= 6; dy += 3)
            {
                var cell = World.world.GetTileSimple(x + dx, y + dy);
                if (profile.Terrain(cell)) score += 1;
                if (!cell.Type.ground || cell.IsWater()) score -= 2;
                if (cell.main_type == TileLibrary.soil_low || cell.main_type == TileLibrary.soil_high) score += .5f;
                if (Vacant(cell)) open++;
            }
            score += open;
            if (open < 7) return;
            // 脚下能落门仍可能紧挨海峡或山巅，再抽样整片山谷，尽量留下连续的表土。
            for (int dx = -15; dx <= 15; dx += 5)
            for (int dy = -15; dy <= 15; dy += 5)
            {
                if (dx * dx + dy * dy > 240) continue;
                WorldTile cell = World.world.GetTileSimple(x + dx, y + dy);
                if (!Soil(cell)) score -= 3;
                else if (cell.hasBuilding()) score -= 1.5f;
            }
            // 入口南侧高大的原生林会遮住台阶，优先寻找林隙。
            if (score <= high) return;
            for (int dx = -3; dx <= 3; dx++)
            for (int dy = -6; dy <= 0; dy++)
                if (World.world.GetTileSimple(x + dx, y + dy).building?.asset.building_type == BuildingType.Building_Tree)
                    score -= 3;
            if (score <= high) return;
            if (profile.Ore != null && !Crafting.MineralDeposits.Available(point)) return;
            if (!SubWorldSimulation.CanOpenNaturalSite(ModClass.I.SubWorldManager, point, profile.Gate())) return;
            high = score;
            best = point;
        }
        foreach (var eye in veins.Eyes)
        {
            var center = World.world.tiles_list[eye.TileId];
            for (int j = 0; j < 40; j++)
                Consider(center.x + random.Next(-9, 10), center.y + random.Next(-9, 10),
                    eye.Manifestation == profile.Preferred ? 22 : 9);
        }
        for (int j = 0; j < 1800; j++) Consider(random.Next(MapBox.width), random.Next(MapBox.height), 0);
        return best;
    }

    private static bool Soil(WorldTile tile) => tile.main_type == TileLibrary.soil_high ||
        tile.main_type == TileLibrary.soil_low;

    private static bool Vacant(WorldTile t) => t.Type.ground && !t.Type.block && !t.Type.lava &&
        !t.Type.damage_units && !t.IsWater() && !t.hasBuilding() && !t.isOnFire();

    /// <summary>布设在门基外的表土上，留出中心通道。之后由普通灵植和矿带管理。</summary>
    private void SeedResources(Profile profile, WorldTile point, Random random)
    {
        int remaining = profile.Ore != null ? 7 : profile.Plants;
        for (int i = 0; i < 320 && remaining > 0; i++)
        {
            int x = random.Next(-13, 14), y = random.Next(-13, 14);
            if (x * x + y * y < 52 || x * x + y * y > 184 || Math.Abs(x) < 2) continue;
            var tile = World.world.GetTileSimple(point.x + x, point.y + y);
            if (!footprint.TryGetValue(tile.tile_id, out var land) || land.Surface != profile.Benefit ||
                land.Cover != tile.top_type || !Vacant(tile) || tile.countUnits() > 0 ||
                tile.zone?.city != null || !point.isSameIsland(tile)) continue;
            if (profile.Ore != null)
            {
                if (!Crafting.MineralDeposits.Available(tile) ||
                    World.world.buildings.addBuilding(profile.Ore, tile, pCheckForBuild: false) == null) continue;
            }
            else
            {
                var plant = World.world.units.createNewUnit(Actors.Plant.id, tile, pAdultAge: true);
                if (plant == null) continue;
                // 新地图已有跨季植株。首批花期随植株生成，采收后由实际吸收重新积累。
                var variety = Crafting.PlantHarvest.Kind(plant);
                if (variety != null) Crafting.PlantHarvest.Feed(plant, variety, variety.Cost *
                    (remaining == profile.Plants ? 1f : random.Next(3, 11) * .1f));
            }
            remaining--;
        }
    }

    /// <summary>每处地貌只采样一次，保留地表与位置的对应关系，供建图与修炼共同查询。</summary>
    private void Index(NaturalSite site)
    {
        WorldTile center = World.world.tiles_list[site.Tile];
        int radius = Profiles[(int)site.Benefit].Radius;
        var terrain = new WonderTerrain(site.Benefit, site.Seed, site.LayoutVersion);
        for (int dx = -radius; dx <= radius; dx++)
        for (int dy = -radius; dy <= radius; dy++)
        {
            var tile = World.world.GetTile(center.x + dx, center.y + dy);
            if (tile == null) continue;
            float x = (float)dx / radius, y = (float)dy / radius;
            var top = terrain.Sample(x, y, out _, out var surface);
            if (top == null) continue;
            footprint[tile.tile_id] = (site, top, surface, Mathf.Max(.16f, 1 - .8f * (x * x + y * y)));
        }
    }

    /// <summary>保留原有水陆、山体、树木、耕地和建筑，按地貌安置伴生林。</summary>
    private void Landscape(NaturalSite site)
    {
        var center = World.world.tiles_list[site.Tile];
        var random = new Random(site.Seed);
        foreach (var pair in footprint)
        {
            if (pair.Value.Site != site) continue;
            WorldTile tile = World.world.tiles_list[pair.Key];
            bool underTree = tile.building?.asset.building_type is BuildingType.Building_Tree or BuildingType.Building_Plant;
            if (!Soil(tile) || tile.zone?.city != null || !underTree && !Vacant(tile) || tile.countUnits() > 0 ||
                tile.top_type != null && tile.getBiome() == null) continue;
            tile.setTileTypes(tile.main_type, pair.Value.Cover);
            if (underTree || Math.Abs(tile.x - center.x) < 4 && Math.Abs(tile.y - center.y) < 6) continue;
            var profile = Profiles[(int)pair.Value.Surface];
            if (random.Next(100) < profile.Forest)
                World.world.buildings.addBuilding(profile.Tree, tile, pCheckForBuild: false);
        }
    }

    /// <summary>附近灵气充足时环境效果更强，失效地貌立即停止提供能力。</summary>
    internal static float Strength(WorldTile tile, SiteBenefit benefit)
    {
        var field = WorldboxGame.I?.SpiritVeins?.Wonders;
        if (tile == null || field == null || !field.footprint.TryGetValue(tile.tile_id, out var found) ||
            !found.Site.Valid || !tile.Type.ground || tile.Type.block) return 0;
        if (found.Surface != benefit && found.Site.Benefit != benefit) return 0;
        return found.Weight * Vitality(found.Site) * (tile.top_type == found.Cover ? 1f : .35f);
    }

    internal static float Vitality(NaturalSite site)
    {
        float clean = WorldWakanService.GetClean(World.world.tiles_list[site.Tile]);
        return .82f + .18f * Mathf.Clamp01(clean / 20f);
    }

    internal void Refresh()
    {
        if (sites.RemoveAll(site => !site.Valid) == 0) return;
        footprint.Clear();
        foreach (var site in sites) Index(site);
    }

    /// <summary>换图或读回时只重建空间查询，保留原有物件和地块。</summary>
    internal void Restore(IEnumerable<NaturalSite> saved)
    {
        sites.Clear();
        footprint.Clear();
        if (saved == null) return;
        foreach (var site in saved)
        {
            if (site == null || (uint)site.Tile >= World.world.tiles_list.Length ||
                (uint)site.Benefit >= Profiles.Length || footprint.ContainsKey(site.Tile)) continue;
            // 旧地图的石像仍保留原编号、占地、存档和遗迹状态。只替换这一座门的正常画面。
            var door = World.world.tiles_list[site.Tile].building;
            if (door?.asset.id == "statue" && door.getID() == site.Entrance && door.animData != null)
            {
                var model = Profiles[(int)site.Benefit].Gate();
                model.checkSpritesAreLoaded();
                door.animData = new BuildingAnimationData
                {
                    main = model.building_sprites.animation_data[0].main,
                    ruins = door.animData.ruins
                };
            }
            sites.Add(site);
            Index(site);
        }
    }
}
