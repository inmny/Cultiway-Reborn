using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.AIGC;
using Cultiway.Content.Components;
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
    internal static void Populate(SubWorldRuntime runtime)
    {
        if (runtime.Purpose == SubWorldPurpose.Ruins) PopulateRuins(runtime);
        if (runtime.Purpose == SubWorldPurpose.Ecology) PopulateEcology(runtime);
    }

    /// <summary>从入口可达的遗构里按世界种子抽取资源点。</summary>
    private static void PopulateRuins(SubWorldRuntime runtime)
    {
        runtime.SpawnPoints.TryGet(SubWorldSpawnPointNames.Entry, out int entry);
        var paths = runtime.GroundRoutes(entry).Previous;
        var buildings = runtime.EntityStore.Query<SubWorldBuilding>().Entities
            .Select(entity => entity.GetComponent<SubWorldBuilding>())
            .ToDictionary(building => building.LocalObjectId.Value, building => building.BuildingAssetId);
        bool natural = SpiritVeins.WonderField.Profiles.Any(p => p.Interior().id == runtime.TemplateId);
        var candidates = buildings.Keys
            .Where(id => runtime.TryGetUseTile(id, out int tile) && paths.ContainsKey(tile))
            .OrderBy(id => id).ToList();
        var random = new Random(runtime.Seed);
        if (candidates.Count < 2) throw new InvalidOperationException("遗迹缺少可达的采集点");
        int count = natural ? Math.Min(SpiritVeins.WonderTerrain.BranchCount, candidates.Count) : random.Next(2, Math.Min(4, candidates.Count) + 1);
        string[] materials = [ItemShapes.Herb.id, ItemShapes.Wood.id, ItemShapes.Crystal.id];
        for (int i = 0; i < count; i++)
        {
            int index = natural ? 0 : random.Next(candidates.Count);
            string asset = buildings[candidates[index]];
            int distance = 0;
            if (natural && runtime.TryGetUseTile(candidates[index], out int tile))
                for (int step = tile; step != entry; step = paths[step]) distance++;
            runtime.Resources.Add(candidates[index], new SubWorldResourceState
            {
                EntrySteps = distance,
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
            var entity = runtime.AddActor("sheep", runtime.GetTileCenter(tile), new SubWorldVisual(),
                new SubWorldMovement(2f, tile));
            long actor = entity.GetComponent<SubWorldActor>().LocalId;
            runtime.Animals.Add(actor, new SubWorldAnimalActivity { Home = tile, NextAt = random.Next(1, 4) });
        }
    }

    /// <summary>从现有物品形状创建基础材料，放入真实访客的随身物品。</summary>
    internal static bool GiveResource(Actor actor, string material)
    {
        var shape = ModClass.L.ItemShapeLibrary.get(material);
        if (shape == null || !actor.isAlive()) return false;
        string source = $"{MapBox.current_world_seed_id}/subworld";
        long instance = 0;
        if (ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out instance, out long local) == true)
            source += $"/{instance}/{local}";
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
