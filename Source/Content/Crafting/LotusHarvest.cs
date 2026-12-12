using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>灵植中的寒玉莲。采收留根，下一季由原植株的修炼行为消耗当地灵气重新开花。</summary>
internal static class LotusHarvest
{
    private const string Bloom = "cultiway.lotus.bloom";
    private const string Season = "cultiway.lotus.regrow";

    /// <summary>用永久编号确定品种。生长情况跟随原版植物资料保存。</summary>
    internal static bool IsLotus(Actor plant)
    {
        if (plant == null || plant.isRekt() || plant.asset != Actors.Plant) return false;
        plant.data.get("cultiway.lotus.sown", out bool sown, false);
        return sown || plant.id % 9 == 0;
    }

    /// <summary>留种消耗整朵花，种在当前人物脚下。新株必须自己吸灵，不能复制母株的成熟度。</summary>
    internal static bool Sow(Actor actor, Friflo.Engine.ECS.Entity flower)
    {
        if (actor == null || actor.isRekt() || !actor.isAlive() || !MaterialWorkshop.Available(flower) ||
            !flower.TryGetComponent(out MaterialLot lot) || lot.Part != "lotus.bloom" || lot.Form != "Whole" ||
            !actor.GetExtend().GetItems().Contains(flower) || actor.current_tile == null ||
            !actor.current_tile.main_type.ground || actor.current_tile.Type.block || actor.current_tile.building != null ||
            ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out _, out _) == true) return false;
        foreach (var nearby in Finder.getUnitsFromChunk(actor.current_tile, 1, 2))
            if (nearby.isAlive() && nearby.asset == Actors.Plant) return false;
        var seedling = World.world.units.createNewUnit(Actors.Plant.id, actor.current_tile, pAdultAge: true);
        if (seedling == null) return false;
        seedling.data.set("cultiway.lotus.sown", true);
        seedling.data.set("cultiway.lotus.parent", lot.Batch);
        seedling.data.set(Bloom, 0f);
        flower.DeleteEntity();
        return true;
    }

    /// <summary>花期由实收灵气推动，受季节和灵气余量约束。</summary>
    internal static void Grow(Actor plant)
    {
        if (!IsLotus(plant) || plant.current_tile == null || !WorldWakanService.IsInitialized) return;
        plant.data.get(Season, out float next, 0f);
        if (SimulationTime.Now < next) return;
        plant.data.get(Bloom, out float stored, 0f);
        if (stored >= 1f) return;
        var tile = plant.current_tile;
        float gained = WorldWakanService.WithdrawClean(WorldWakanService.GetTileId(tile.x, tile.y), Mathf.Min(.25f, 1f - stored));
        if (gained > 0) plant.data.set(Bloom, Mathf.Min(1f, stored + gained));
    }

    /// <summary>仅满额植株展示最后的完全开放帧。</summary>
    internal static int GrowthFrame(Actor plant)
    {
        plant.data.get(Bloom, out float stored, 0f);
        return Mathf.FloorToInt(Mathf.Clamp01(stored) * 7);
    }

    /// <summary>目标搜索与真正采摘都检查成熟度。</summary>
    internal static bool Ready(Actor plant)
    {
        plant.data.get(Bloom, out float stored, 0f);
        return stored >= 1f;
    }

    /// <summary>一朵只允许一名采集者取得，交付失败则退回可采状态。</summary>
    internal static bool Pick(Actor collector, Actor plant)
    {
        if (!IsLotus(plant) || !plant.isAlive() || !collector.isAlive() || !Ready(plant) ||
            !collector.isInAttackRange(plant)) return false;
        var source = plant.GetExtend();
        var lot = MaterialFacts.Harvest(ItemShapes.Lotus, $"{MapBox.current_world_seed_id}/{plant.id}", "lotus.bloom");
        plant.data.get("cultiway.lotus.parent", out string parent, "");
        lot.Parent = parent;
        var flower = SpecialItemUtils.StartBuild(ItemShapes.Lotus, SimulationTime.Now, plant.getName(), 100, plant.asset.id)
            .AddComponent(lot).AddComponent(ItemLevel.FromValue(Mathf.Max(1, Mathf.FloorToInt(source.GetPowerLevel() * 3))))
            .AddComponent(new Friflo.Engine.ECS.EntityName("Cultiway.Material.IceLotus".Localize()))
            .AddTag<TagIngredient>().Build();
        plant.data.set(Bloom, 0f);
        try
        {
            if (source.TryGetComponent(out ElementRoot root)) flower.AddComponent(root);
            IngredientColorService.Apply(flower);
            collector.GetExtend().AddSpecialItem(flower);
            plant.data.set(Season, (float)SimulationTime.Now + TimeScales.SecPerYear);
            return true;
        }
        catch
        {
            if (!flower.IsNull) flower.DeleteEntity();
            plant.data.set(Bloom, 1f);
            throw;
        }
    }
}
