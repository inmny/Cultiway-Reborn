using System;
using System.Linq;
using Cultiway.Core.Libraries;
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

/// <summary>同一株 Plant 持有品种、成熟进度和母批，生长和收获只在原人物身上结算。</summary>
internal static class PlantHarvest
{
    private const string Bloom = "cultiway.lotus.bloom";
    private const string Season = "cultiway.lotus.regrow";

    private const string Variety = "cultiway.plant.variety";
    private const string Parent = "cultiway.lotus.parent";
    private const string HarvestedSide = "cultiway.plant.side";
    private const string Charge = "cultiway.charged";

    /// <summary>品种声明采收部位、成熟耗灵、再生时长及可保留的结构。</summary>
    internal sealed class Species(string part, ItemShapeAsset shape, float cost, float years,
        MaterialStructure structure = MaterialStructure.None, float activity = .8f)
    {
        internal readonly string Part = part;
        internal readonly ItemShapeAsset Shape = shape;
        internal readonly float Cost = cost, Years = years, Activity = activity;
        internal readonly MaterialStructure Structure = structure;
        internal string Name => ("Cultiway.Resource." + Part).Localize();
        internal ItemShapeAsset Side => Shape == ItemShapes.Lotus || Shape == ItemShapes.Vine ? ItemShapes.Silk :
            Shape == ItemShapes.Wood || Shape == ItemShapes.Bamboo || Shape == ItemShapes.Fruit ? ItemShapes.Wood :
            Shape == ItemShapes.Blood ? ItemShapes.Tooth : ItemShapes.Liquid;
    }

    private static Species[] species;
    internal static Species[] Types => species ??=
    [
        new("lotus.bloom", ItemShapes.Lotus, 1, 1, MaterialStructure.MoonSilk),
        new("grass.leaf", ItemShapes.Herb, .5f, .5f),
        new("vine.sap", ItemShapes.Vine, 1, 1, MaterialStructure.Fibre),
        new("soul.resin", ItemShapes.Wood, 2, 3, MaterialStructure.Grain),
        new("bamboo.stem", ItemShapes.Bamboo, 1.5f, 2, MaterialStructure.Fibre | MaterialStructure.Grain),
        new("fungus.cap", ItemShapes.Mushroom, 2, 1.5f, activity: .95f),
        new("red.fruit", ItemShapes.Fruit, 2.5f, 2, activity: .92f),
        new("sun.petal", ItemShapes.Flower, 1, 1, MaterialStructure.Heat),
        new("moon.pollen", ItemShapes.Flower, 1, 1, MaterialStructure.Cold),
        new("algae.frond", ItemShapes.Herb, 1, .75f, MaterialStructure.Absorbent),
        new("thorn.sac", ItemShapes.Blood, 1.25f, 1),
        new("tea.bud", ItemShapes.Herb, 3, 2, activity: 1)
    ];

    /// <summary>自然萌发时按地块选种一次。保留已有的莲株和人工留种记录。</summary>
    internal static Species Kind(Actor plant)
    {
        if (plant == null || plant.isRekt() || plant.asset != Actors.Plant) return null;
        plant.data.get(Variety, out string part, "");
        if (!string.IsNullOrEmpty(part)) return Find(part);
        plant.data.get("cultiway.lotus.sown", out bool sown, false);
        int index = 0;
        if (!sown && plant.id % 9 != 0)
        {
            var tile = plant.current_tile;
            if (tile == null) return null;
            index = 1 + (int)((plant.id * 37 + tile.tile_id) % (Types.Length - 1));
            if ((plant.id & 1) == 0)
            {
                if (tile.isFrozen()) index = 8;
                else if (WorldWakanService.IsInitialized && WorldWakanService.GetDirty(tile) > 1) index = 9;
                else if (tile.neighbours.Any(t => t.Type.ocean)) index = 0;
                else if (tile.Type.summit) index = 11;
                else if (tile.neighbours.Any(t => t.Type.lava)) index = 7;
            }
        }
        plant.data.set(Variety, Types[index].Part);
        return Types[index];
    }

    internal static Species Find(string part)
    {
        foreach (var candidate in Types) if (candidate.Part == part) return candidate;
        return null;
    }

    internal static bool IsLotus(Actor plant) => Kind(plant)?.Part == "lotus.bloom";

    internal static bool CanSow(MaterialLot lot) => lot.Form == "Whole" && lot.Units >= 20 && Find(lot.Part) != null;

    /// <summary>人工留种和自然传播共用出生入口。</summary>
    private static bool Seed(WorldTile bed, string part, string parent)
    {
        if (bed == null || !bed.main_type.ground || bed.Type.block || bed.building != null) return false;
        foreach (var nearby in Finder.getUnitsFromChunk(bed, 1, 2))
            if (nearby.isAlive() && nearby.asset == Actors.Plant) return false;
        var seedling = World.world.units.createNewUnit(Actors.Plant.id, bed, pAdultAge: true);
        if (seedling == null) return false;
        seedling.data.set(Variety, part);
        seedling.data.set(Parent, parent);
        seedling.data.set(Bloom, 0f);
        return true;
    }

    /// <summary>留种消耗整朵花，种在当前人物脚下。新株必须自己吸灵，不能复制母株的成熟度。</summary>
    internal static bool Sow(Actor actor, Friflo.Engine.ECS.Entity flower)
    {
        if (actor == null || actor.isRekt() || !actor.isAlive() || !MaterialWorkshop.Available(flower) ||
            !flower.TryGetComponent(out MaterialLot lot) || !CanSow(lot) ||
            !actor.GetExtend().GetItems().Contains(flower) || actor.current_tile == null ||
            !actor.current_tile.main_type.ground || actor.current_tile.Type.block || actor.current_tile.building != null ||
            ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out _, out _) == true) return false;
        if (!Seed(actor.current_tile, lot.Part, lot.Batch)) return false;
        flower.DeleteEntity();
        return true;
    }

    /// <summary>花期由实收灵气推动，受季节和灵气余量约束。</summary>
    internal static void Grow(Actor plant)
    {
        var kind = Kind(plant);
        if (kind == null || plant.current_tile == null || !WorldWakanService.IsInitialized) return;
        var tile = plant.current_tile;
        if (Ready(plant))
        {
            // 每年最多尝试一次，传播消耗本季可采的花果。
            plant.data.get("cultiway.plant.spread", out float next, 0f);
            if (SimulationTime.Now < next || plant.id % 5 != 0 || !SideAvailable(plant)) return;
            plant.data.set("cultiway.plant.spread", (float)SimulationTime.Now + TimeScales.SecPerYear);
            int year = (int)(SimulationTime.Now / TimeScales.SecPerYear);
            if ((plant.id + year) % 7 != 0) return;
            int dx = (year & 1) == 0 ? 4 : -4;
            var bed = World.world.GetTile(tile.x + dx, tile.y + (int)(plant.id % 7) - 3);
            if (bed != null && WorldWakanService.GetClean(bed) > 0 && Seed(bed, kind.Part, $"{MapBox.current_world_seed_id}/{plant.id}/{year}"))
                Reset(plant, kind);
            return;
        }
        float demand = Need(plant, kind);
        if (demand <= 0) return;
        int cell = WorldWakanService.GetTileId(tile.x, tile.y);
        float gained = kind.Structure.HasFlag(MaterialStructure.Absorbent)
            ? WorldWakanService.WithdrawDirty(cell, demand) : WorldWakanService.WithdrawClean(cell, demand);
        Feed(plant, kind, gained);
    }

    internal static float Need(Actor plant, Species kind)
    {
        plant.data.get(Season, out float next, 0f);
        if (SimulationTime.Now < next || plant.current_tile.isOnFire()) return 0;
        plant.data.get(Bloom, out float stored, 0f);
        return Mathf.Clamp((1 - stored) * kind.Cost, 0, .25f);
    }

    internal static void Feed(Actor plant, Species kind, float gained)
    {
        if (gained <= 0) return;
        plant.data.get(Bloom, out float stored, 0f);
        float value = stored + gained / kind.Cost;
        plant.data.set(Bloom, value >= .99999f ? 1f : value);
    }

    private static void Reset(Actor plant, Species kind)
    {
        plant.data.set(Bloom, 0f);
        plant.data.get(HarvestedSide, out bool cut, false);
        plant.data.set(HarvestedSide, false);
        plant.data.set(Charge, false);
        plant.data.set(Season, (float)SimulationTime.Now + TimeScales.SecPerYear * (kind.Years + (cut ? 1 : 0)));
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
    internal static bool Pick(Actor collector, Actor plant) => Collect(collector, plant, false);

    internal static bool SideAvailable(Actor plant)
    {
        plant.data.get(HarvestedSide, out bool cut, false);
        return !cut && Ready(plant);
    }

    /// <summary>副产物每季最多一次。剪枝先扣当季份额，下一季延迟一年。</summary>
    internal static bool Collect(Actor collector, Actor plant, bool side)
    {
        var kind = Kind(plant);
        if (kind == null || !plant.isAlive() || collector == null || collector == plant || collector.isRekt() ||
            !collector.isAlive() || !Ready(plant) || side && !SideAvailable(plant) ||
            ModClass.I.SubWorldManager?.TryGetVisitor(collector.id, out _, out _) == true ||
            (collector.current_position - plant.current_position).sqrMagnitude > 6.25f) return false;
        var source = plant.GetExtend();
        var lot = Harvest(plant, kind);
        var shape = side ? kind.Side : kind.Shape;
        if (side)
        {
            lot.Part += ".cut";
            lot.Units = 25;
            lot.Structure = shape == ItemShapes.Silk ? MaterialStructure.Fibre :
                shape == ItemShapes.Liquid ? MaterialStructure.Living : MaterialStructure.Grain;
            if (kind.Structure.HasFlag(MaterialStructure.MoonSilk)) lot.Structure |= MaterialStructure.MoonSilk;
        }

        string name = side ? kind.Name + " · " + shape.id.Localize() : kind.Name;
        var flower = SpecialItemUtils.StartBuild(shape, SimulationTime.Now, plant.getName(), 100, plant.asset.id)
            .AddComponent(lot).AddComponent(ItemLevel.FromValue(Mathf.Max(1, Mathf.FloorToInt(source.GetPowerLevel() * 3))))
            .AddComponent(new Friflo.Engine.ECS.EntityName(name)).AddTag<TagIngredient>().Build();
        if (side) plant.data.set(HarvestedSide, true);
        else plant.data.set(Bloom, 0f);
        try
        {
            if (source.TryGetComponent(out ElementRoot root)) flower.AddComponent(root);
            IngredientColorService.Apply(flower);
            collector.GetExtend().AddSpecialItem(flower);
            if (!side) Reset(plant, kind);
            return true;
        }
        catch
        {
            if (!flower.IsNull) flower.DeleteEntity();
            if (side) plant.data.set(HarvestedSide, false);
            else plant.data.set(Bloom, 1f);
            throw;
        }
    }

    /// <summary>活采和植株死亡复用同一份来源与带电记录。</summary>
    internal static MaterialLot Harvest(Actor plant, Species kind)
    {
        var lot = MaterialFacts.Harvest(kind.Shape, $"{MapBox.current_world_seed_id}/{plant.id}", kind.Part);
        plant.data.get(Parent, out string parent, "");
        lot.Parent = parent;
        if (!SideAvailable(plant)) lot.Units -= 25;
        lot.Activity = kind.Activity;
        lot.Structure |= MaterialStructure.Living | kind.Structure;
        plant.data.get(Charge, out bool charged, false);
        if (charged && lot.Supports(MaterialStructure.Grain))
        {
            lot.Structure |= MaterialStructure.Charged;
            lot.Conduction = .92f;
        }
        if (kind.Part == "thorn.sac") lot.Impurity = .6f;
        return lot;
    }
}
