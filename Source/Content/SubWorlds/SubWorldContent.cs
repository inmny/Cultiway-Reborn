using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.AIGC;
using Cultiway.Content.Components;
using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using Random = System.Random;
using Cultiway.Content.Semantics;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.SubWorlds;

/// <summary>首批遗迹材料和生态动物的配置。</summary>
internal static class SubWorldContent
{
    /// <summary>在新建实例的建筑与地形就绪后布置玩法内容。</summary>
    internal static void Populate(SubWorldRuntime runtime, SubWorldGeneratedScene scene)
    {
        if (scene.ResourceRegions != null || runtime.Purpose == SubWorldPurpose.Ruins) PopulateRuins(runtime, scene.ResourceRegions);
        if (scene.ResourceRegions != null)
        {
            SubWorldSimulation.PrepareConnections(runtime);
            if (scene.Relic != 0) runtime.Outpost = new SubWorldSettlement { Hall = scene.Relic, Gate = 0, SpringWakan = 0 };
            // 每个生境单独选择栖息地，出入口、桥面和建筑占地留空。
            var used = new HashSet<int>();
            foreach (var pair in scene.ResourceRegions)
            {
                int region = pair.Key;
                if (!runtime.TryGetUseTile(region, out int origin)) continue;
                var patch = runtime.ReachableGround(origin, SubWorldRuntime.AnimalRange);
                patch.RemoveAll(tile => used.Contains(tile) || runtime.Buildings.TryGetAtTile(tile, out _) ||
                    runtime.IsProtectedLocalTile(tile) || tile == origin);
                var form = new Crafting.NaturalForm(pair.Value.Form);
                var ground = runtime.Grid.GetTerrainType(origin);
                var pool = ground.biome_asset?.pot_units_spawn;
                IReadOnlyList<string> animals = pool is { Count: > 0 } ? pool : form.Ore ? RockAnimals : ForestAnimals;
                var random = new Random(RegionLayout.Fork(pair.Value.Seed, 19));
                int part = runtime.Layer == null ? -1 : Array.IndexOf(runtime.Layer.Layout.Parts, pair.Value);
                int capacity = part >= 0 && runtime.Layer.Layout.Composition != null
                    ? Math.Max(1, Mathf.FloorToInt(Habitat.Capacity(runtime.Layer.Layout, part)))
                    : patch.Count / 24;
                string species = Habitat.Choose(animals, capacity, random);
                if (species == null) continue;
                int cost = Habitat.Cost(AssetManager.actor_library.get(species));
                int number = Math.Min(capacity / cost, Math.Min(patch.Count / 24, random.Next(1, 4)));
                for (int i = 0; i < number; i++)
                {
                    int index = random.Next(patch.Count);
                    int tile = patch[index];
                    used.Add(tile);
                    patch.RemoveAt(index);
                    SettleAnimal(runtime, tile, species, random);
                }
            }
        }
        else if (runtime.Purpose == SubWorldPurpose.Ecology) PopulateEcology(runtime);
    }

    /// <summary>从入口可达的遗构里按世界种子抽取资源点。</summary>
    private static void PopulateRuins(SubWorldRuntime runtime, Dictionary<int, RegionPart> regions)
    {
        runtime.SpawnPoints.TryGet(SubWorldSpawnPointNames.Entry, out int entry);
        var paths = runtime.GroundRoutes(entry).Previous;
        var buildings = runtime.EntityStore.Query<SubWorldBuilding>().Entities
            .Select(entity => entity.GetComponent<SubWorldBuilding>())
            .ToDictionary(building => building.LocalObjectId.Value, building => building.BuildingAssetId);
        bool natural = regions != null;
        var candidates = buildings.Keys
            .Where(id => (!natural || regions.ContainsKey(id)) && runtime.TryGetUseTile(id, out int tile) && paths.ContainsKey(tile))
            .OrderBy(id => id).ToList();
        var random = new Random(runtime.Seed);
        if (candidates.Count < 2 || natural && candidates.Count != regions.Count) throw new InvalidOperationException("遗迹缺少可达的采集点");
        int count = natural ? regions.Count : random.Next(2, Math.Min(4, candidates.Count) + 1);
        string[] materials = [ItemShapes.Herb.id, ItemShapes.Wood.id, ItemShapes.Crystal.id];
        for (int i = 0; i < count; i++)
        {
            int index = natural ? 0 : random.Next(candidates.Count);
            string asset = buildings[candidates[index]];
            int distance = 0;
            if (natural && runtime.TryGetUseTile(candidates[index], out int tile))
                for (int step = tile; step != entry; step = paths[step]) distance++;
            var layout = runtime.Layer?.Layout;
            int region = natural && layout != null ? Array.IndexOf(layout.Parts, regions[candidates[index]]) + 1
                : natural ? candidates[index] : 0;
            int relic = 0;
            if (layout?.Composition != null && region > 0 && region == candidates[index])
            {
                int source = layout.Composition.Features[region - 1].Source;
                var node = layout.Composition.Nodes[source];
                if (node.Kind == RegionSource.Relic && node.Part == region - 1) relic = source + 1;
            }
            runtime.Resources.Add(candidates[index], new SubWorldResourceState
            {
                EntrySteps = distance, Region = region, RelicNode = relic,
                Form = natural ? regions[candidates[index]].Form : 0,
                Material = natural ? MaterialOf(asset) : materials[random.Next(materials.Length)]
            });
            candidates.RemoveAt(index);
        }
    }

    private static string MaterialOf(string assetId)
    {
        var asset = AssetManager.buildings.get(assetId);
        if (asset.building_type == BuildingType.Building_Mineral) return ItemShapes.Crystal.id;
        return asset.building_type == BuildingType.Building_Tree ? ItemShapes.Wood.id : ItemShapes.Herb.id;
    }

    /// <summary>按栖息地挑选原版可用生灵，沿用本地寻路和轮休。</summary>
    private static readonly string[] RockAnimals = ["sheep", "wolf", "rabbit"];
    private static readonly string[] ForestAnimals = ["rabbit", "deer", "chicken"];

    private static void SettleAnimal(SubWorldRuntime runtime, int tile, string species, Random random)
    {
        var entity = runtime.AddActor(species, runtime.GetTileCenter(tile), new SubWorldVisual(),
            new SubWorldMovement(2f, tile));
        long actor = entity.GetComponent<SubWorldActor>().LocalId;
        runtime.Animals.Add(actor, new SubWorldAnimalActivity { Home = tile, NextAt = random.Next(1, 4) });
    }

    /// <summary>挑选一片连通的陆地，布置一小群本地绵羊。</summary>
    private static void PopulateEcology(SubWorldRuntime runtime)
    {
        const int herdSize = 6;
        runtime.SpawnPoints.TryGet(SubWorldSpawnPointNames.Entry, out int entry);
        List<int> habitat = runtime.ReachableGround(entry, SubWorldRuntime.AnimalRange);
        if (habitat.Count < herdSize)
        {
            for (int tile = 0; tile < runtime.Grid.TileCount && habitat.Count < herdSize; tile++)
                habitat = runtime.ReachableGround(tile, SubWorldRuntime.AnimalRange);
        }
        if (habitat.Count < herdSize) throw new InvalidOperationException("生态小世界缺少连续陆地");
        var random = new Random(runtime.Seed);
        for (int i = 0; i < herdSize; i++)
        {
            int index = random.Next(habitat.Count);
            int tile = habitat[index];
            habitat.RemoveAt(index);
            SettleAnimal(runtime, tile, "sheep", random);
        }
    }

    /// <summary>按载体的真实落点和原版爆炸参数结算。先确认当地伤害，再尝试放置可采收遗物。</summary>
    internal static void Impact(SubWorldRuntime space, Actor source, Vector3 point, TerraformOptions effect, int radius)
    {
        var scene = space.Combat?.Scene;
        var contact = new WorldInfluence.SurfaceContact(space, scene);
        var centre = Vector2Int.FloorToInt(point);
        int reach = Mathf.Min(radius, Mathf.FloorToInt(WorldInfluence.Rules.Radius));
        bool burns = effect.set_fire || effect.explode_and_set_random_fire;
        string material = burns ? SpellV4Decorations.Fire : SpellV4Decorations.Earth;
        for (int y = -reach; y <= reach; y++)
        for (int x = -reach; x <= reach; x++)
        {
            if (x * x + y * y > reach * reach || !space.Grid.Contains(centre.x + x, centre.y + y)) continue;
            int tile = space.Grid.GetIndex(centre.x + x, centre.y + y);
            if (!effect.damage_buildings && space.Buildings.TryGetAtTile(tile, out _)) continue;
            contact.Apply(tile, Mathf.Sqrt(effect.damage), material);
        }
        contact.Publish();
        if (scene?.ConfirmHit != null)
        {
            foreach (var body in scene.Fighters)
            {
                if (!body.Alive || body.Person == source || effect.ignore_kingdoms?.Contains(body.Person?.kingdom?.asset?.id) == true ||
                    (body.Foot - point).sqrMagnitude > reach * reach) continue;
                scene.ConfirmHit(null, body, effect.damage, burns ? Core.ElementComposition.Static.Fire :
                    Core.ElementComposition.Static.Earth, body.Foot, effect.attack_type);
            }
        }
        if (!effect.explode_tile || !WorldInfluence.Allows(WorldImpact.Minerals) || space.Layer == null ||
            !space.Grid.Contains(centre.x, centre.y)) return;
        // 遗物复用资源点的使用格、采集和存档。避免堵塞通道或盖住当地来客。
        int landing = space.Grid.GetIndex(centre.x, centre.y);
        foreach (int tile in space.ReachableGround(landing, 3))
            if (space.TryPlaceDeposit("mineral_gems", tile, ItemShapes.Crystal.id)) break;
    }

    /// <summary>从现有物品形状创建基础材料，放入真实访客的随身物品。</summary>
    internal static bool GiveResource(Actor actor, SubWorldResourceState resource)
    {
        var shape = ModClass.L.ItemShapeLibrary.get(resource.Material);
        if (shape == null || !actor.isAlive()) return false;
        if (resource.Recipe != null)
            return OpportunityWorld.ReceiveOffering(actor, resource.Recipe, resource.SourceBatch);
        string source = $"{MapBox.current_world_seed_id}/subworld";
        long instance = 0;
        if (ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out instance, out long local) == true)
            source += $"/{instance}/{local}";
        if (resource.RelicNode > 0 && instance > 0)
        {
            var layout = ModClass.I.SubWorldManager.Get(instance).Layer.Layout;
            bool bone = (layout.Parts[resource.Region - 1].Seed & 1) != 0;
            var part = bone ? ItemShapes.Bone : ItemShapes.Crystal;
            var sample = MaterialFacts.Harvest(part, $"{source}/relic/{resource.RelicNode}/{resource.Harvests}");
            var piece = SpecialItemUtils.StartBuild(part, SimulationTime.Now, actor.getName(), 1e6f)
                .AddTag<TagIngredient>().AddComponent(ItemLevel.FromValue(1)).AddComponent(sample).Build();
            IngredientColorService.Apply(piece);
            piece.AddComponent(new EntityName(IngredientNameGenerator.GenerateDefaultName(piece)));
            actor.GetExtend().AddSpecialItem(piece);
            Autonomy.SupplyOrders.Offer(actor, piece);
            ExternalPotions.PotionSources.Explore(actor);
            return true;
        }
        var form = new Crafting.NaturalForm(resource.Form);
        if (form.Valid || resource.SeedPart != null)
        {
            source = $"{MapBox.current_world_seed_id}/subworld/{instance}/{resource.Region}/{resource.Harvests}";
            if (form.Valid && form.Ore)
            {
                Crafting.MineralDeposits.Give(actor, form, source);
                return true;
            }
            var plant = form.Valid ? Crafting.PlantHarvest.Describe(form) : Crafting.PlantHarvest.Find(resource.SeedPart);
            if (plant == null || resource.SeedPart != null && (plant.Shape != shape || plant.Part != resource.SeedPart))
                return false;
            var lot = MaterialFacts.Harvest(plant.Shape, source, plant.Part);
            lot.Activity = plant.Activity;
            lot.Structure |= MaterialStructure.Living | plant.Structure;
            if (form.Valid) form.Apply(ref lot);
            if (resource.SeedPart != null) lot.Parent = resource.SourceBatch;
            var harvest = SpecialItemUtils.StartBuild(plant.Shape, SimulationTime.Now, actor.getName(), 1e6f)
                .AddTag<TagIngredient>().AddComponent(ItemLevel.FromValue(1)).AddComponent(lot)
                .AddComponent(new EntityName(plant.Name)).Build();
            IngredientColorService.Apply(harvest);
            actor.GetExtend().AddSpecialItem(harvest);
            Autonomy.SupplyOrders.Offer(actor, harvest);
            return true;
        }
        if (shape == ItemShapes.Crystal && instance > 0)
        {
            Crafting.MineralDeposits.Relic(actor, source);
            return true;
        }
        var item = SpecialItemUtils.StartBuild(shape, SimulationTime.Now, year_limit: 1e6f)
            .AddTag<TagIngredient>().AddComponent(ItemLevel.FromValue(0))
            .AddComponent(MaterialFacts.Harvest(shape, source)).Build();
        IngredientColorService.Apply(item);
        item.AddComponent(new EntityName(IngredientNameGenerator.GenerateDefaultName(item)));
        actor.GetExtend().AddSpecialItem(item);
        return true;
    }
}
