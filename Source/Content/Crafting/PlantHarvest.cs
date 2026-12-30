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
        MaterialStructure structure = MaterialStructure.None, float activity = .8f, NaturalForm form = default)
    {
        internal readonly string Part = part;
        internal readonly ItemShapeAsset Shape = shape;
        internal readonly float Cost = cost, Years = years, Activity = activity;
        internal readonly MaterialStructure Structure = structure;
        internal readonly NaturalForm Form = form;
        internal string Name => Form.Valid ? Form.Name : ("Cultiway.Resource." + Part).Localize();
        internal ItemShapeAsset Side => Form.Valid ? ItemShapes.Herb : Shape == ItemShapes.Lotus || Shape == ItemShapes.Vine ? ItemShapes.Silk :
            Shape == ItemShapes.Wood || Shape == ItemShapes.Bamboo || Shape == ItemShapes.Fruit ? ItemShapes.Wood :
            Shape == ItemShapes.Blood ? ItemShapes.Tooth : ItemShapes.Liquid;
    }

    private static Species[] species;
    /// <summary>只为已写入旧品种的植株和历史实物保留原物性。</summary>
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

    /// <summary>创建时确定构造。旧档和人工播种在恢复后使用已经保存的部件。</summary>
    internal static void Initialize(Actor plant, bool restore)
    {
        if (plant?.asset != Actors.Plant || plant.current_tile == null || Form(plant).Valid) return;
        if (restore)
        {
            plant.data.get(Variety, out string part, "");
            if (Find(part) != null) return;
            plant.data.get("cultiway.lotus.sown", out bool sown, false);
            if (sown || plant.id % 9 == 0)
            {
                plant.data.set(Variety, "lotus.bloom");
                return;
            }
        }
        var tile = plant.current_tile;
        var random = new System.Random(NaturalForm.Seed(plant.id, tile.tile_id));
        int body = random.Next(5), crown = random.Next(5), blade = random.Next(5);
        int color = random.Next(7), foliage = random.Next(5);
        if (random.Next(3) == 0)
        {
            if (tile.isFrozen()) color = 1;
            else if (tile.neighbours.Any(t => t.Type.lava)) color = 2;
            else if (tile.neighbours.Any(t => t.Type.ocean)) body = 0;
            else if (tile.Type.summit) body = 2;
        }
        var form = NaturalForm.Create(false, body, crown, blade, color, foliage, random.Next(16));
        plant.data.set(NaturalForm.Key, form.Code);
    }

    /// <summary>地图准备只读此值，不分配品种对象。</summary>
    internal static NaturalForm Form(Actor plant)
    {
        plant.data.get(NaturalForm.Key, out int code, 0);
        return new NaturalForm(code);
    }

    /// <summary>主材来自花果，副材取叶。茎节和表面特征决定保留下来的结构。</summary>
    internal static Species Kind(Actor plant)
    {
        if (plant == null || plant.isRekt() || plant.asset != Actors.Plant) return null;
        var form = Form(plant);
        if (!form.Valid)
        {
            plant.data.get(Variety, out string part, "");
            return Find(part);
        }
        return Describe(form);
    }

    /// <summary>原版植株和内景植株由相同的部件解释药性与花期。</summary>
    internal static Species Describe(NaturalForm form)
    {
        bool fruit = form.Crown >= 3;
        var shape = fruit ? ItemShapes.Fruit : form.Crown == 0 ? ItemShapes.Lotus : ItemShapes.Flower;
        var structure = form.Body switch
        {
            0 when form.Crown == 0 => MaterialStructure.MoonSilk,
            1 => MaterialStructure.Fibre,
            2 => MaterialStructure.Fibre | MaterialStructure.Grain,
            3 => MaterialStructure.Grain,
            _ => MaterialStructure.None
        };
        if (form.Color == 1) structure |= MaterialStructure.Cold;
        if (form.Color is 2 or 5) structure |= MaterialStructure.Heat;
        if (form.Base == 2 && form.Blade == 2) structure |= MaterialStructure.Absorbent;
        string partName = fruit ? "plant.fruit" : form.Crown == 0 ? "lotus.bloom" : "plant.flower";
        return new Species(partName, shape, 1 + form.Crown * .25f, 1 + form.Body * .25f,
            structure, .6f + form.Crown * .04f + form.Blade * .025f, form);
    }

    internal static Species Find(string part)
    {
        foreach (var candidate in Types) if (candidate.Part == part) return candidate;
        return null;
    }

    /// <summary>返回这株实际消耗的母批，供接手时核对。</summary>
    internal static string ParentOf(Actor plant)
    {
        plant.data.get(Parent, out string batch, "");
        return batch;
    }

    internal static bool IsLotus(Actor plant) => Kind(plant)?.Part == "lotus.bloom";

    internal static bool CanSow(MaterialLot lot)
    {
        if (lot.Form != "Whole" || lot.Units < 20) return false;
        var form = new NaturalForm(lot.NaturalCode);
        return form.Valid ? !form.Ore && !lot.NaturalSide : Find(lot.Part) != null;
    }

    /// <summary>人工留种和自然传播共用出生入口。</summary>
    private static bool Seed(WorldTile bed, string part, string parent, NaturalForm mother) =>
        TrySeed(bed, part, parent, mother, out _);

    /// <summary>出生成功才交还植株编号。运种和手工播种使用相同的间距与继承规则。</summary>
    internal static bool TrySeed(WorldTile bed, string part, string parent, NaturalForm mother, out long planted)
    {
        planted = 0;
        if (bed == null || !bed.main_type.ground || bed.Type.block || bed.building != null) return false;
        foreach (var nearby in Finder.getUnitsFromChunk(bed, 1, 2))
            if (nearby.isAlive() && nearby.asset == Actors.Plant) return false;
        var seedling = World.world.units.createNewUnit(Actors.Plant.id, bed, pAdultAge: true);
        if (seedling == null) return false;
        if (mother.Valid)
        {
            // 继承株形和花果。一个次要部件有机会分化，演化层、成熟度与带电状态不继承。
            var child = Form(seedling);
            int leaf = child.Pose % 5 == 0 ? child.Blade : mother.Blade;
            int foliage = child.Pose % 5 == 1 ? child.Base : mother.Base;
            int color = child.Pose % 5 == 2 ? mother.Latest switch
            {
                1 => 1,
                2 => 3,
                3 => 2,
                _ => child.Color
            } : mother.Color;
            var inherited = NaturalForm.Create(false, mother.Body, mother.Crown, leaf, color, foliage, child.Pose);
            seedling.data.set(NaturalForm.Key, inherited.Code);
        }
        else
        {
            seedling.data.set(NaturalForm.Key, 0);
            seedling.data.set(Variety, part);
        }
        planted = seedling.id;
        seedling.data.set(Parent, parent);
        seedling.data.set(Bloom, 0f);
        return true;
    }

    /// <summary>留种消耗整朵花，种在当前人物脚下。新株必须自己吸灵，不能复制母株的成熟度。</summary>
    internal static bool Sow(Actor actor, Friflo.Engine.ECS.Entity flower) =>
        SowAt(actor, flower, actor?.current_tile, out _);

    /// <summary>在同一片陆地近身下种，交还真正出生的植株。</summary>
    internal static bool SowAt(Actor actor, Friflo.Engine.ECS.Entity flower, WorldTile bed, out long planted)
    {
        planted = 0;
        if (actor == null || actor.isRekt() || !actor.isAlive() || !MaterialWorkshop.Available(flower) ||
            !flower.TryGetComponent(out MaterialLot lot) || !CanSow(lot) ||
            !actor.GetExtend().GetItems().Contains(flower) || actor.current_tile == null ||
            bed == null || bed != actor.current_tile && (!actor.current_tile.isSameIsland(bed) ||
                Math.Abs(bed.x - actor.current_tile.x) + Math.Abs(bed.y - actor.current_tile.y) > 3) ||
            ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out _, out _) == true) return false;
        if (!TrySeed(bed, lot.Part, lot.Batch, new NaturalForm(lot.NaturalCode), out planted)) return false;
        if (lot.Strain > 0) World.world.units.get(planted).data.set("cw.strain", Math.Min(4,lot.Strain));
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
            int year = WorldCalendar.Year(SimulationTime.Now);
            if (!Fortune.Chance(plant.GetExtend(), FortuneUse.Growth, 1d / 7)) return;
            int dx = (year & 1) == 0 ? 4 : -4;
            var bed = World.world.GetTile(tile.x + dx, tile.y + (int)(plant.id % 7) - 3);
            if (bed != null && WorldWakanService.GetClean(bed) > 0 && Seed(bed, kind.Part, $"{MapBox.current_world_seed_id}/{plant.id}/{year}", kind.Form))
                Reset(plant, kind);
            return;
        }
        float demand = Need(plant, kind);
        if (demand <= 0) return;
        int cell = WorldWakanService.GetTileId(tile.x, tile.y);
        float gained = kind.Structure.HasFlag(MaterialStructure.Absorbent)
            ? Combat.SkillV4.SpiritFlow.Cleanse(cell, demand) : Combat.SkillV4.SpiritFlow.Take(cell, demand, surplus: false);
        Feed(plant, kind, gained);
    }

    internal static float Need(Actor plant, Species kind)
    {
        plant.data.get(Season, out float next, 0f);
        if (SimulationTime.Now < next || plant.current_tile.isOnFire()) return 0;
        plant.data.get(Bloom, out float stored, 0f);
        float uptake = .25f * (1 + .35f * SpiritVeins.WonderField.Strength(plant.current_tile, SpiritVeins.SiteBenefit.Growth));
        return Mathf.Clamp((1 - stored) * kind.Cost, 0, uptake);
    }

    internal static float Feed(Actor plant, Species kind, float gained)
    {
        gained = Mathf.Min(gained, Need(plant, kind));
        if (gained <= 0) return 0;
        plant.data.get(Bloom, out float stored, 0f);
        float value = stored + gained / kind.Cost;
        plant.data.set(Bloom, value >= .99999f ? 1f : value);
        return gained;
    }

    private static void Reset(Actor plant, Species kind)
    {
        plant.data.set(Bloom, 0f);
        plant.data.get(HarvestedSide, out bool cut, false);
        plant.data.set(HarvestedSide, false);
        plant.data.set("cw.pollinated", 0);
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
    internal static bool Collect(Actor collector, Actor plant, bool side) => Gather(collector, plant, side, out _);

    /// <summary>以正式交割产生的批次认种，不能按形状另取库存。</summary>
    internal static bool Gather(Actor collector, Actor plant, bool side, out string batch)
    {
        batch = null;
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
            if (kind.Form.Valid)
            {
                lot.Structure = MaterialStructure.Fibre | MaterialStructure.Living | (kind.Structure & MaterialStructure.MoonSilk);
                lot.Activity = .45f + kind.Form.Blade * .07f;
                lot.Conduction = .32f + kind.Form.Base * .05f;
                lot.Impurity = 0;
                kind.Form.Apply(ref lot, true);
            }
            else
            {
                lot.Structure = shape == ItemShapes.Silk ? MaterialStructure.Fibre :
                    shape == ItemShapes.Liquid ? MaterialStructure.Living : MaterialStructure.Grain;
                if (kind.Structure.HasFlag(MaterialStructure.MoonSilk)) lot.Structure |= MaterialStructure.MoonSilk;
            }
        }
        string name = kind.Name;
        if (side) name += " · " + (kind.Form.Valid ? kind.Form.PartName(true) : shape.id.Localize());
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
            HistoryFacts.Item(collector, flower, "Gather");
            Combat.SkillV4.SpellInsights.FromResult(collector, Core.Skills.Spells.SpellEventKind.Grown,
                Combat.BasicSpells.BasicSpellRole.Support);
            Autonomy.SupplyOrders.Offer(collector, flower);
            if (!side) Reset(plant, kind);
            Knowledge.ResearchService.Product(collector.GetExtend(), flower);
            batch = lot.Batch;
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
        if (kind.Form.Valid) kind.Form.Apply(ref lot);
        plant.data.get("cw.strain",out int strain,0);
        plant.data.get("cw.pollinated",out int selected,0);
        lot.Strain = Math.Max(strain,selected);
        if (lot.Strain > 0)
        {
            lot.Activity += lot.Strain * .05f;
            lot.Conduction += lot.Strain * .04f;
            // 留良种牺牲本季的出产。
            if (selected > 0) lot.Units -= 10;
        }
        if (kind.Part == "thorn.sac") lot.Impurity = .6f;
        return lot;
    }
}
