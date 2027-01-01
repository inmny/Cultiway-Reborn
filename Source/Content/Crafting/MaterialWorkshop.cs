using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Semantics;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals;
using Cultiway.Core.Skills.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Components.MaterialStructure;

namespace Cultiway.Content.Crafting;

/// <summary>一次短工序的试算结果，试算不动库存。</summary>
internal readonly struct MaterialCut(string form, ItemShapeAsset shape, MaterialStructure keep,
    int main, int scrap, int loss, float activity)
{
    internal readonly string Form = form;
    internal readonly ItemShapeAsset Shape = shape;
    internal readonly MaterialStructure Keep = keep;
    internal readonly int Main = main, Scrap = scrap, Loss = loss;
    internal readonly float Activity = activity;
}

/// <summary>工序读取可用结构。确认时重读原件并锁住，所有产物交付完成后才销毁原件。</summary>
internal static partial class MaterialWorkshop
{
    /// <summary>炼器、选药、制符和手工处理共用占用检查。筹备中的法术也保有原物。</summary>
    internal static bool Available(Entity item) => CanUse(item,null);
    private static bool CanUse(Entity item,string ticket) => ConstructedInventoryInputs.Admitted(item,ticket) &&
        item.HasComponent<ItemLevel>() && item.HasComponent<ItemCreation>();

    /// <summary>按实际形态和用途列出下一步，成分的损耗向上取整。</summary>
    internal static IEnumerable<MaterialCut> Options(Entity item) => Permitted(item,null);
    internal static IEnumerable<MaterialCut> Permitted(Entity item,string ticket)
    {
        if (!CanUse(item,ticket)) yield break;
        var facts = new MaterialFacts(item);
        var lot = facts.Lot;
        if (lot.Units < 4) yield break;
        var shape = facts.Shape.Type;
        MaterialCut Step(string form, ItemShapeAsset output, MaterialStructure keep, int percent,
            float activity = 1, int remainder = 0)
        {
            int loss = (lot.Units * percent + 99) / 100;
            int scrap = lot.Units * remainder / 100;
            return new MaterialCut(form, output, keep, lot.Units - loss - scrap, scrap, loss, activity);
        }
        // 矿工和傀儡交回一整件露头。玩家可选择在工坊沿天然界面分离，避免重复获得整份晶格。
        if (lot.Form == "Whole" && (lot.Part is "ore.crystal" or "ore.layer") &&
            new NaturalForm(lot.NaturalCode) is { Valid: true, Ore: true })
            yield return Step("Separate", shape, lot.Structure & ~(Metal | Absorbent), 0, remainder: 25);
        if (lot.Form == "Whole" && (lot.Structure & (Grain | Mineral)) != 0)
            yield return Step("Cut", shape, lot.Structure & ~(ThunderVein | CrystalLattice), 5, remainder: 27);
        if (lot.Form is "Whole" or "Cut" or "Scrap" && (lot.Structure & (Grain | Mineral)) != 0)
            yield return Step("Powder", ItemShapes.Stone, None, 10, .7f);
        if (lot.Form == "Paper" && lot.Supports(Writable, 8))
            yield return Step("Folded", ItemShapes.Silk, Writable, 4);
        if ((lot.Structure & Fibre) != 0 && lot.Form == "Whole")
        {
            yield return Step("Thread", ItemShapes.Silk, Thread | (lot.Structure & MoonSilk), 13, .8f);
            yield return Step("Paper", ItemShapes.Silk, Writable, 18, .6f);
        }
        if ((lot.Structure & Thread) != 0)
        {
            yield return Step("Paper", ItemShapes.Silk, Writable, 6, .75f);
            yield return Step("Cloth", ItemShapes.Silk, MaterialStructure.Cloth | Writable | (lot.Structure & MoonSilk), 8, .9f);
        }
        // 织物制具要保留完整经纬，散线和碎料不能直接当鞍。
        if (lot.Supports(MaterialStructure.Cloth, 16))
            yield return Step("Harness", ItemShapes.Silk, Harness | (lot.Structure & MoonSilk), 15, .9f);
        if (lot.Supports(MaterialStructure.Cloth,12))
            yield return Step("Reins",ItemShapes.Silk,Reins,12);
        if (lot.Supports(Metal,24) && lot.Form is "Tempered" or "Cut" or "Whole")
            yield return Step("Barding",shape,Barding,18);
        if (lot.Supports(Grain,22) && lot.Form is "Carved" or "Cut" or "Whole")
            yield return Step("Rack",shape,Rack,16);
        if (lot.Form is "Whole" or "Cut" or "Tempered" or "Grown" && (lot.Structure & (Mineral | Grain)) != 0)
            yield return Step("Carved", shape, lot.Structure | Carved | Writable, 14, .95f);
        if ((lot.Structure & Living) != 0 && lot.Form == "Whole" && (shape == ItemShapes.Lotus || shape == ItemShapes.Flower))
            yield return Step("Petals", ItemShapes.Flower, Living, 12, .95f);
        if ((lot.Structure & Living) != 0 || lot.Form == "Powder")
            yield return Step("Extract", ItemShapes.Liquid, None, 20, .92f);
        if (lot.Form is "Extract" or "Blend")
            yield return Step("Refined", ItemShapes.Liquid, None, 15);
        if (lot.Form is "Whole" or "Cut" && (lot.Structure & Mineral) != 0)
            yield return Step("Ingot", shape, Mineral | (lot.Structure & Metal), 12);
        if (lot.Form is "Ingot" or "Alloy") yield return Step("Tempered", shape, Mineral | Writable, 5);
    }

    /// <summary>纸张承载活性，符墨传递灵力。按剩余份量折算，演武和真实投送读取同一批数据。</summary>
    internal static float InscriptionScale(Entity item)
    {
        if (!item.TryGetComponent(out CraftIngredients batch)) return 1;
        float bonus = 0;
        foreach (var input in batch.Inputs)
        {
            float quality = input.Form switch
            {
                "Paper" or "Cloth" => (input.Activity + input.Conduction) * .5f,
                "Powder" or "Pigment" => input.Conduction,
                "Extract" or "Refined" => input.Activity,
                _ => 0
            };
            bonus += quality * input.Units * .0025f;
        }
        return 1 + Mathf.Min(.5f, bonus);
    }

    /// <summary>按封存的实际笔画求纸墨容量。基础载体可单独使用，供料不足时保留该份材料。</summary>
    internal static int StrokeDemand(Entity item)
    {
        var spell = item.TryGetComponent(out Talisman talisman) ? talisman.SkillContainer : item.GetComponent<MagicScroll>().SkillContainer;
        if (spell.IsNull || !spell.TryGetComponent(out SkillContainer container)) return 1;
        int signature = TalismanVfxManager.Signature(container.SkillEntityAssetID);
        int cost = 0;
        foreach (bool pixel in TalismanVfxManager.Strokes(signature)) if (pixel) cost++;
        return Mathf.Max(1, (cost + 2) / 3);
    }

    /// <summary>优先使用已经制成的纸和墨。原材料不会被自动研磨，缺项沿用基础载体。</summary>
    internal static void Inscribe(ActorExtend owner, Entity product)
    {
        if (product.HasComponent<CraftIngredients>()) return;
        int cost = StrokeDemand(product);
        Entity paper = default, ink = default;
        foreach (var item in owner.GetItems())
        {
            if (!item.TryGetComponent(out MaterialLot lot) || !Available(item)) continue;
            if (paper.IsNull && lot.Form is "Paper" or "Cloth" && lot.Supports(Writable) &&
                lot.Units * (lot.Form == "Cloth" ? 2 : 1) >= cost) paper = item;
            if (ink.IsNull && lot.IsInk && lot.Units * Mathf.Max(lot.Conduction, lot.Activity) >= cost) ink = item;
            if (!paper.IsNull && !ink.IsNull) break;
        }
        if (paper.IsNull && ink.IsNull) return;
        var inputs = new[] { paper, ink }.Where(item => !item.IsNull).ToArray();
        product.AddComponent(MaterialFacts.Record(inputs));
        float scale = InscriptionScale(product);
        if (product.HasComponent<Talisman>()) product.GetComponent<Talisman>().Strength *= scale;
        else product.GetComponent<MagicScroll>().Strength *= scale;
        foreach (var input in inputs) input.DeleteEntity();
    }

    /// <summary>交付实际加工产物。所有入口都重新核对持有者和上一次试算的批次。</summary>
    internal static bool TryProcess(Actor actor, Entity input, string form, out Entity output)
        => ProcessFor(actor, null, input, form, out output);

    /// <summary>客供料时由工匠经手，原料和产物留在出料方。自制时两人合一。</summary>
    internal static bool ProcessFor(Actor actor, ActorExtend owner, Entity input, string form, out Entity output)
        => ProcessOrder(actor,owner,input,form,out output,null);

    internal static bool ProcessOrder(Actor actor,ActorExtend owner,Entity input,string form,out Entity output,string ticket)
    {
        output = default;
        if (actor == null || actor.isRekt() || !actor.isAlive() || !CanUse(input,ticket)) return false;
        owner ??= actor.GetExtend();
        if (!owner.GetItems().Contains(input)) return false;
        var step = Permitted(input,ticket).FirstOrDefault(option => option.Form == form);
        if (step.Shape == null || step.Main <= 0) return false;
        var facts = new MaterialFacts(input);
        var parent = facts.Lot;
        parent.Batch ??= Guid.NewGuid().ToString("N");
        var products = new List<Entity>(2);
        input.AddTag<TagOccupied>();
        try
        {
            MakeChild(step.Shape, step.Form, step.Main, step.Loss, step.Keep, step.Activity, true);
            if (form == "Separate")
                MakeChild(ItemShapes.Stone, "Separate", step.Scrap, 0, Mineral | (parent.Structure & (Metal | Absorbent)), .5f, false);
            else if (step.Scrap > 0)
                MakeChild(facts.Shape.Type, "Scrap", step.Scrap, 0, parent.Structure & (Grain | Mineral), .5f, false);
            foreach (var product in products) owner.AddSpecialItem(product);
            owner.ExtractSpecialItem(input);
            input.DeleteEntity();
            output = products[0];
            Testing.SimulationLab.Active?.Session.Record("processed." + form, actor.id, output.Pid);
            HistoryFacts.Item(actor, output, "Process");
            Knowledge.ResearchService.Product(actor.GetExtend(), output);
            return true;
        }
        catch
        {
            foreach (var child in products)
                if (!child.IsNull) child.DeleteEntity();
            if (!input.IsNull && !owner.GetItems().Contains(input)) owner.AddSpecialItem(input);
            throw;
        }
        finally
        {
            if (!input.IsNull) input.RemoveTag<TagOccupied>();
        }

        // 主件继承唯一的修为资料。边料只保留物性，不能重复取得整颗金丹或仙基。
        void MakeChild(ItemShapeAsset shape, string kind, int units, int loss, MaterialStructure structure,
            float activity, bool primary)
        {
            var lot = parent;
            lot.Parent = parent.Batch;
            lot.Batch = Guid.NewGuid().ToString("N");
            lot.Units = units;
            lot.Loss = loss;
            lot.Form = kind;
            lot.Procedure = form;
            lot.PreviousPart = parent.Part;
            lot.PreviousForm = parent.Form;
            // 粉碎会截断雷纹，材料已吸收的元素仍能进入墨液和药液。
            lot.Structure = structure | (parent.Structure & (Charged | Cold | MaterialStructure.Heat | Absorbent));
            lot.Activity *= activity;
            lot.ConsignedCity = 0;
            lot.MakerSeal = 0;
            lot.Impurity = kind switch
            {
                "Refined" => parent.Impurity * .18f,
                "Extract" => parent.Impurity * .64f,
                "Powder" => Mathf.Clamp01(parent.Impurity + .26f),
                "Tempered" => parent.Impurity * .25f,
                _ => parent.Impurity
            };
            string title = ("Cultiway.Inspect.Material." + kind).Localize() + " · " + facts.Shape.shape_id.Localize();
            if (kind == "Separate")
            {
                var original = new NaturalForm(parent.NaturalCode);
                lot.Form = "Whole";
                lot.NaturalSide = !primary;
                lot.Part = primary ? "ore.core" : "ore.matrix";
                lot.Structure = structure | (parent.Structure & (Charged | Cold | MaterialStructure.Heat));
                lot.Conduction = primary ? parent.Conduction : Mathf.Clamp01(.36f + (lot.Supports(Metal) ? .42f : 0));
                title = original.Name + " · " + original.PartName(!primary);
            }
            var child = SpecialItemUtils.StartBuild(shape, facts.Creation.created_time, facts.Creation.creator,
                1e6f, facts.Creation.creator_asset_id).AddTag<TagIngredient>().AddComponent(lot)
                .AddComponent(ItemLevel.FromValue((int)facts.Level * units / parent.Units))
                .AddComponent(new EntityName(title)).Build();
            products.Add(child);
            if (input.TryGetComponent(out AliveTimer age)) child.AddComponent(age);
            if (input.TryGetComponent(out AliveTimeLimit limit)) child.AddComponent(limit);
            if (primary)
            {
                if (facts.Root is { } root) child.AddComponent(root);
                if (facts.Core is { } core) child.AddComponent(core);
                if (facts.Foundation is { } foundation) child.AddComponent(foundation);
            }
            IngredientColorService.Apply(child);
        }
    }
}
