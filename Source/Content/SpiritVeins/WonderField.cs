using System;
using static Cultiway.Content.TopTileTypes;
using Cultiway.Core.SubWorlds.Generation;
using System.Collections.Generic;
using Cultiway.Utils.Extension;
using Cultiway.Content.SubWorlds;
using UnityEngine;
using Random = System.Random;

namespace Cultiway.Content.SpiritVeins;

/// <summary>环境能提供的条件。寻址和结算只查询所需条件。</summary>
internal enum SiteBenefit { Mountain, Growth, Heat }

/// <summary>一次建图的选项，常规先覆盖所有启用的地貌。</summary>
internal readonly struct WonderOptions(int density)
{
    internal readonly int Density = density;
    internal static WonderOptions Default => new(2);
}

/// <summary>静态地貌保留原位置。洞口绑定原建筑，产物由实际人物和矿体保存。</summary>
internal sealed class NaturalSite
{
    public int Tile;
    public int Seed;
    public SiteBenefit Benefit;
    public long Entrance;
    public int LayoutVersion;
    /// <summary>移动投影只保存实际覆盖的表土和后来人工占用的格子。</summary>
    public Dictionary<int,string> Bed, Ground;
    public HashSet<int> Excluded;
    public int OffsetX, OffsetY;
    /// <summary>旧地图仍从原始种子解释原轮廓。</summary>
    public RegionLayout Layout;
    /// <summary>供养后的当前阶段。零为丰茂，一为衰弱，二为枯竭。</summary>
    public int Stage;
    /// <summary>储备与生机按主世界月份推进。内景加速不会多领供养。</summary>
    public float Reserve, Health = 1f;
    /// <summary>实际累计到账、维持及再生支出。</summary>
    public double Received, Spent;
    /// <summary>驻点聚灵阵送到门前的盈余与沿途散失。到账后仍须从地面实取。</summary>
    public double Relayed, Lost;
    /// <summary>已推进的月份。</summary>
    public int Months;
    /// <summary>衰退时改动的地块及原表土，便于只恢复自己覆盖的地块。</summary>
    public Dictionary<int, string> Outside, Inside;

    /// <summary>地基被淹没或门被拆除后，在月结中移除。</summary>
    internal bool Valid => World.world.tiles_list[Tile].Type.ground &&
        (Entrance == 0 || World.world.tiles_list[Tile].building?.getID() == Entrance);
}

/// <summary>地貌的几何操作与环境用途分别声明。</summary>
internal enum Landform { Terraces, Branches, Faults }

/// <summary>一个世界中的天然环境。只索引受影响的陆地，选择工作时无需遍历奇观。</summary>
internal sealed partial class WonderField
{
    /// <summary>同一组资料驱动创建选项、选址、伴生物和环境查询。</summary>
    internal sealed class Profile(SiteBenefit benefit, SpiritEyeManifestation preferred, int radius,
        Func<WorldTile, bool> terrain, Func<Core.SubWorlds.Model.SubWorldTemplateAsset> interior,
        Func<BuildingAsset> gate, string tree, int forest, Func<float, TopTileType> band,
        Func<TopTileType> bridge, string[] deposits, Landform shape, Func<SpiritVeinLocalInfo, float> affinity,
        Func<float, string> boundary, string[] scenery, string ore = null, int plants = 0)
    {
        /// <summary>从中心向外取一层实际表土，连接和出产沿用同一区域。</summary>
        internal readonly Func<float, TopTileType> Band = band;
        internal readonly Func<TopTileType> Bridge = bridge;
        internal readonly string[] Deposits = deposits;
        /// <summary>同一几何操作可承载不同材料、外围和生境。</summary>
        internal readonly Landform Shape = shape;
        internal readonly Func<SpiritVeinLocalInfo, float> Affinity = affinity;
        internal readonly Func<float, string> Boundary = boundary;
        internal readonly string[] Scenery = scenery;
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

    /// <summary>新图奇观和后来显露的地点共用当地灵脉的朝向、纯度与地貌构造。</summary>
    internal static RegionLayout Compose(int seed, Profile profile, float[] weights, SpiritVeinLocalInfo info, int complexity)
    {
        var layout = RegionLayout.Plan(seed, (int)profile.Benefit, weights,
            Mathf.Atan2(info.FlowY, info.FlowX), complexity, 64 + 16 * complexity, true);
        layout.Composition = RegionComposition.Plan(layout, seed, (int)profile.Shape,
            info.Composition.water, info.Purity, info.Leakage, 0);
        PopulateShapes(layout);
        return layout;
    }

    internal static readonly Profile[] Profiles =
    {
        new(SiteBenefit.Mountain, SpiritEyeManifestation.WindEye, 19,
            t => t.Type.mountains || t.Type.edge_mountains || t.Type.rocks,
            () => SubWorldTemplates.SkyPeaks, () => Buildings.CloudSpring, "pine_tree", 2,
            d => d > .78f ? CloudShadow : d > .60f ? CloudRim : JadeTerrace,
            () => MistSlope, ["mineral_gems", "pine_tree"], Landform.Terraces,
            info => info.Composition.earth + info.Shelter, _ => "sky", ["mineral_stone", "pine_tree", "pine_tree"]),
        new(SiteBenefit.Growth, SpiritEyeManifestation.WoodBloom, 19,
            t => t.getBiome()?.grow_vegetation_auto == true,
            () => SubWorldTemplates.WorldTree, () => Buildings.RootSanctum, "enchanted_tree", 5,
            d => d > .76f ? MossFloor : d > .40f ? SpringLeaves : GoldenShoots,
            () => TreeRoot, ["fruit_bush", "enchanted_tree"], Landform.Branches,
            info => info.Composition.wood + info.Composition.water, r => r > 1.08f ? "mountains" : "shallow_waters",
            ["tree_green_2", "tree_green_3", "Cultiway.SacredBough", "Cultiway.SacredBough", "Cultiway.SacredBough"], plants: 7),
        new(SiteBenefit.Heat, SpiritEyeManifestation.FireCave, 19,
            t => t.Type.lava || t.Type.rocks || t.Type.edge_hills,
            () => SubWorldTemplates.EmberGorge, () => Buildings.EmberVent, "crystal_tree", 2,
            d => d > .62f ? Obsidian : d > .31f ? FireVein : Ember,
            () => Obsidian, ["mineral_adamantine", "mineral_mythril"], Landform.Faults,
            info => info.Composition.fire + info.Composition.iron,
            r => r > .98f ? "summit" : r > .72f ? "mountains" : "hills",
            ["mineral_stone", "mineral_stone", "mineral_metals"], ore: "mineral_adamantine")
    };

    /// <summary>装配的原料由部件本身持有，出产与门饰从这里取同一份构造。</summary>
    internal static void PopulateShapes(RegionLayout layout)
    {
        for (int i = 0; i < layout.Parts.Length; i++)
        {
            var part = layout.Parts[i];
            if (part.Form != 0) continue;
            var area = Profiles[part.Surface];
            part.Deposit = area.Deposits[part.Seed % area.Deposits.Length];
            if (layout.Composition != null)
            {
                var habitat = new WonderEnvironment(layout.Composition, i);
                if (habitat.Mineral > .62f) part.Deposit = "mineral_gems";
                else if (habitat.Growth > .7f) part.Deposit = "fruit_bush";
                else if (habitat.Heat > .7f) part.Deposit = "mineral_adamantine";
            }
            var asset = AssetManager.buildings.get(part.Deposit);
            var rng = new Random(RegionLayout.Fork(part.Seed, 7));
            bool ore = asset.building_type == BuildingType.Building_Mineral;
            var form = Crafting.NaturalForm.Create(ore, rng.Next(5), rng.Next(5), rng.Next(ore ? 6 : 5),
                rng.Next(ore ? 5 : 7), rng.Next(5), rng.Next(16));
            if (area.Ore != null) form = form.Evolve(3);
            part.Form = form.Code;
        }
    }

    private readonly WonderGate gates = new();

    /// <summary>主图只在门基锚点请求装配。</summary>
    internal Sprite GateSprite(Building building, Sprite basis)
    {
        if (basis == null || building.current_tile == null ||
            !footprint.TryGetValue(building.current_tile.tile_id, out var location)) return null;
        var site = location.Site;
        return site.Layout == null || building.id != site.Entrance ? null : gates.Picture(site, basis, site.Stage);
    }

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
        var pool = Profiles;
        int extent = Math.Min(MapBox.width, MapBox.height);
        int rounds = 1 + Math.Min(2, extent / 512);
        if (options.Density == 3) rounds *= 2;
        int first = random.Next(pool.Length);
        int count = options.Density == 1 ? 1 : rounds * pool.Length;
        for (int i = 0; i < count; i++)
        {
            Profile profile = pool[(first + i) % pool.Length];
            WorldTile point = Choose(profile, veins, random, extent);
            if (point == null) continue;
            var info = veins.GetLocalInfo(point.tile_id);
            var weights = new float[Profiles.Length];
            foreach (var candidate in pool)
            {
                float affinity = candidate.Affinity(info);
                weights[(int)candidate.Benefit] = 1 + 4 * Mathf.Clamp01(affinity);
            }
            var site = new NaturalSite { Tile = point.tile_id, Seed = random.Next(), Benefit = profile.Benefit, LayoutVersion = 3 };
            int complexity = Mathf.Clamp(Mathf.RoundToInt(info.Convergence + info.FillRatio) + random.Next(2), 0, 2);
            site.Layout = Compose(site.Seed, profile, weights, info, complexity);
            var plan = site.Layout.Composition;
            // 让首轮三种主体各保留其典型轮廓，承载方式仍可交叉。
            if (i < Profiles.Length && random.Next(3) != 0 && profile.Shape == Landform.Terraces)
                plan.Space = RegionSpace.Floating;

            var gate = Profiles[plan.Foundation % Profiles.Length].Gate();
            site.Entrance = SubWorldSimulation.OpenNaturalSite(ModClass.I.SubWorldManager, point, site.Seed,
                gate, profile.Interior().id, site.Layout);
            if (site.Entrance == 0) continue;
            sites.Add(site);
            Index(site);
            Landscape(site);
            SeedResources(point, new Random(RegionLayout.Fork(site.Seed, 3)));
        }
        SubWorldSimulation.ConnectRifts(ModClass.I.SubWorldManager);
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
                if (nearest < Math.Max(2 * profile.Radius, (site.Layout?.Radius ?? profile.Radius) + 22)) return;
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
    private void SeedResources(WorldTile point, Random random)
    {
        int remaining = 7;
        for (int i = 0; i < 320 && remaining > 0; i++)
        {
            int x = random.Next(-13, 14), y = random.Next(-13, 14);
            if (x * x + y * y < 52 || x * x + y * y > 184 || Math.Abs(x) < 2) continue;
            var tile = World.world.GetTileSimple(point.x + x, point.y + y);
            if (!footprint.TryGetValue(tile.tile_id, out var land) || land.Site.Tile != point.tile_id ||
                land.Cover != tile.top_type || !Vacant(tile) || tile.countUnits() > 0 ||
                tile.zone?.city != null || !point.isSameIsland(tile)) continue;
            var profile = Profiles[(int)land.Surface];
            if (profile.Plants == 0 && profile.Ore == null) continue;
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
        int radius = site.Layout?.Radius ?? Profiles[(int)site.Benefit].Radius;
        var terrain = new WonderTerrain(site.Benefit, site.Seed, site.LayoutVersion, site.Layout);
        for (int dx = -radius; dx <= radius; dx++)
        for (int dy = -radius; dy <= radius; dy++)
        {
            var tile = World.world.GetTile(center.x + site.OffsetX + dx, center.y + site.OffsetY + dy);
            if (tile == null) continue;
            float x = (float)dx / radius, y = (float)dy / radius;
            var top = terrain.Sample(x, y, out _, out var surface);
            if (top == null || tile.tile_id != site.Tile && footprint.TryGetValue(tile.tile_id, out var occupied) && occupied.Site != site) continue;
            footprint[tile.tile_id] = (site, top, surface, Mathf.Max(.16f, 1 - .8f * (x * x + y * y)));
        }
    }

    /// <summary>保留原有水陆、山体、树木、耕地和建筑，按地貌安置伴生林。</summary>
    private void Landscape(NaturalSite site)
    {
        var center = World.world.tiles_list[site.Tile];
        var random = new Random(site.Seed);
        if (site.Layout?.Composition?.Space == RegionSpace.Floating && site.Bed == null &&
            System.Array.Exists(site.Layout.Composition.Nodes, node => node.Kind == RegionSource.Wind))
        {
            site.Bed = new();
            site.Excluded = new();
            site.Ground = new();
            int span = site.Layout.Radius + 5;
            for (int dy = -span; dy <= span; dy++)
            for (int dx = -span; dx <= span; dx++)
            {
                var cell = World.world.GetTile(center.x + dx, center.y + dy);
                if (cell != null && Soil(cell) && Vacant(cell)) site.Ground[cell.tile_id] = cell.top_type?.id;
            }
        }
        foreach (var pair in footprint)
        {
            if (pair.Value.Site != site) continue;
            WorldTile tile = World.world.tiles_list[pair.Key];
            bool underTree = tile.building?.asset.building_type is BuildingType.Building_Tree or BuildingType.Building_Plant;
            if (!Soil(tile) || tile.zone?.city != null || !underTree && !Vacant(tile) || tile.countUnits() > 0 ||
                tile.top_type != null && tile.getBiome() == null) continue;
            if (site.Bed != null)
            {
                if (underTree || site.Excluded.Contains(tile.tile_id) ||
                    !site.Ground.TryGetValue(tile.tile_id, out string expected) || tile.top_type?.id != expected) continue;
                site.Bed[tile.tile_id] = tile.top_type?.id;
            }
            tile.setTileTypes(tile.main_type, pair.Value.Cover);
            if (site.Bed != null || site.Layout == null) continue;
            if (underTree || Math.Abs(tile.x - center.x) < 4 && Math.Abs(tile.y - center.y) < 6) continue;
            var profile = Profiles[(int)pair.Value.Surface];
            if (random.Next(100) < profile.Forest)
                World.world.buildings.addBuilding(profile.Tree, tile, pCheckForBuild: false);
        }
    }

    /// <summary>附近灵气充足时环境效果更强，失效地貌立即停止提供能力。</summary>
    internal static float Strength(WorldTile tile, SiteBenefit benefit) =>
        Mathf.Max(SiteStrength(tile,benefit),OpportunityWorld.Current.TreasureBenefit(tile,benefit));

    private static float SiteStrength(WorldTile tile,SiteBenefit benefit)
    {
        var field = WorldboxGame.I?.SpiritVeins?.Wonders;
        if (tile == null || field == null || !field.footprint.TryGetValue(tile.tile_id, out var found) ||
            !found.Site.Valid || !tile.Type.ground || tile.Type.block) return 0;

        if (found.Site.Layout != null && tile.top_type != found.Cover && found.Site.Outside?.ContainsKey(tile.tile_id) != true)
            return 0;
        if (found.Site.Layout?.Composition is { } plan)
        {
            var center = World.world.tiles_list[found.Site.Tile];
            int region = Nearest(found.Site.Layout, (tile.x - center.x - found.Site.OffsetX) / (float)found.Site.Layout.Radius,
                (tile.y - center.y - found.Site.OffsetY) / (float)found.Site.Layout.Radius);
            var local = new WonderEnvironment(plan, region, WorldWakanService.GetDirty(tile));
            float natural = found.Surface == benefit ? .62f * plan.Features[region].Life : 0;
            return found.Weight * Mathf.Max(natural, local.Value(benefit)) * (tile.top_type == found.Cover ? 1 : .35f);
        }
        if (found.Surface != benefit && found.Site.Benefit != benefit) return 0;
        return found.Weight * Vitality(found.Site) * (tile.top_type == found.Cover ? 1f : .35f);
    }

    internal static float Vitality(NaturalSite site)
    {
        if (site.Layout != null) return site.Health;
        float clean = WorldWakanService.GetClean(World.world.tiles_list[site.Tile]);
        return .82f + .18f * Mathf.Clamp01(clean / 20f);
    }

    internal void Refresh()
    {
        bool removed = false;
        for (int i = sites.Count - 1; i >= 0; i--)
        {
            var site = sites[i];
            if (site.Valid) continue;
            var space = Interior(site);
            if (space != null && !ModClass.I.SubWorldManager.Destroy(space.InstanceId)) continue;
            gates.Release(site.Entrance);
            sites.RemoveAt(i);
            removed = true;
        }
        if (!removed) return;
        footprint.Clear();
        foreach (var site in sites) Index(site);
    }

    /// <summary>换图或读回时只重建空间查询，保留原有物件和地块。</summary>
    internal void Restore(IEnumerable<NaturalSite> saved)
    {
        foreach (var previous in sites) gates.Release(previous.Entrance);
        sites.Clear();
        footprint.Clear();
        if (saved == null) return;
        foreach (var site in saved)
        {
            if (site == null || (uint)site.Tile >= World.world.tiles_list.Length ||
                (uint)site.Benefit >= Profiles.Length || footprint.ContainsKey(site.Tile)) continue;
            // 旧地图的石像仍保留原编号、占地、存档和遗迹状态。只替换这一座门的正常画面。
            site.Layout?.Validate(Profiles.Length);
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
