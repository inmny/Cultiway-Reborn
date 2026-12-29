using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Components.MaterialStructure;

namespace Cultiway.Content.Crafting;

/// <summary>两批材料各取至多五十份，剩余部分留在原件。界面确认时按两个批号复核。</summary>
internal readonly struct MaterialBlend(Entity secondary, MaterialLot first, MaterialLot second, MaterialCut cut)
{
    internal readonly Entity Secondary = secondary;
    internal readonly string FirstBatch = first.Batch, SecondBatch = second.Batch;
    internal readonly int FirstUnits = first.Units, SecondUnits = second.Units;
    internal readonly MaterialCut Cut = cut;
}

internal static partial class MaterialWorkshop
{
    /// <summary>修为、仙基随整件流转。不能将其切成两份合料。</summary>
    internal static bool Shareable(Entity item, out MaterialLot lot) => item.TryGetComponent(out lot) &&
        lot.Units >= 4 && !string.IsNullOrEmpty(lot.Batch) && !item.HasComponent<Jindan>() &&
        !item.HasComponent<XianBase>() && Available(item);

    /// <summary>成分、形态和连续结构决定可用工序。先试算再允许选择，保留同工序的不同配料。</summary>
    internal static IEnumerable<MaterialBlend> Blends(Actor actor, Entity input)
    {
        if (input.IsNull || !Shareable(input, out var a)) yield break;
        foreach (var other in actor.GetExtend().GetItems())
        {
            if (input == other || !Shareable(other, out var b) || a.Batch == b.Batch) continue;
            int total = Math.Min(a.Units, 50) + Math.Min(b.Units, 50);
            MaterialBlend Make(string form, ItemShapeAsset shape, MaterialStructure keep, int percent, float activity)
            {
                int loss = (total * percent + 99) / 100;
                return new MaterialBlend(other, a, b,
                    new MaterialCut(form, shape, keep, total - loss, 0, loss, activity));
            }
            bool liquid = a.Form is "Extract" or "Refined";
            bool solvent = b.Form is "Extract" or "Refined";
            if (liquid && solvent || a.Form == "Powder" && b.Form == "Powder")
                yield return Make("Blend", liquid ? ItemShapes.Liquid : ItemShapes.Stone, None, 4, .97f);
            if (a.Supports(Metal) && b.Supports(Mineral) && a.Form != "Alloy" && b.Form != "Alloy")
                yield return Make("Alloy", ItemShapes.Stone, Metal | Mineral, 12, .65f);
            if (a.Form == "Powder" && a.Conductive && solvent && b.Activity >= .4f)
                yield return Make("Pigment", ItemShapes.Liquid, None, 6, .98f);
            if (a.Form == "Refined" && a.Impurity < .1f && b.Supports(CrystalLattice))
                yield return Make("Grown", ItemShapes.Crystal, Mineral | CrystalLattice, 18, .85f);
        }
    }

    /// <summary>确认时重读两件实物。交付前锁住原料，晶种生长还要从脚下实付灵气。</summary>
    internal static bool Combine(Actor actor, Entity input, MaterialBlend choice)
    {
        if (actor == null || actor.isRekt() || !actor.isAlive() || input.IsNull || choice.Secondary.IsNull) return false;
        var owner = actor.GetExtend();
        if (!owner.GetItems().Contains(input)) return false;
        var current = Blends(actor, input).FirstOrDefault(row => row.Secondary == choice.Secondary &&
            row.FirstBatch == choice.FirstBatch && row.SecondBatch == choice.SecondBatch &&
            row.FirstUnits == choice.FirstUnits && row.SecondUnits == choice.SecondUnits && row.Cut.Form == choice.Cut.Form);
        var cut = current.Cut;
        if (cut.Shape == null || cut.Main != choice.Cut.Main || cut.Loss != choice.Cut.Loss) return false;
        var second = current.Secondary;
        var a = input.GetComponent<MaterialLot>();
        var b = second.GetComponent<MaterialLot>();
        a.Units = Math.Min(50, a.Units);
        b.Units = Math.Min(50, b.Units);
        float ratio = (float)b.Units / (a.Units + b.Units);
        float cost = cut.Form == "Grown" ? cut.Main * .05f : 0;
        int tile = WorldWakanService.GetTileId(actor.current_tile.x, actor.current_tile.y);
        if (cost > 0 && WorldWakanService.GetClean(tile) < cost) return false;
        var lot = MaterialFacts.Harvest(cut.Shape, a.Origin, a.Part);
        lot.Parent = a.Batch;
        lot.NaturalCode = a.NaturalCode;
        lot.NaturalSide = a.NaturalSide;
        lot.Units = cut.Main;
        lot.Loss = cut.Loss;
        lot.Form = cut.Form;
        lot.Structure = cut.Keep | ((a.Structure | b.Structure) & (Charged | Cold | MaterialStructure.Heat | Absorbent));
        lot.Activity = Mathf.Lerp(a.Activity, b.Activity, ratio) * cut.Activity;
        lot.Conduction = Mathf.Lerp(a.Conduction, b.Conduction, ratio);
        lot.Impurity = Mathf.Lerp(a.Impurity, b.Impurity, ratio);
        if (lot.Supports(Cold | MaterialStructure.Heat)) lot.Impurity = Mathf.Clamp01(lot.Impurity + .25f);
        if (cut.Form == "Pigment") lot.Conduction = a.Conduction;
        int quality = Mathf.FloorToInt(Mathf.Lerp((int)input.GetComponent<ItemLevel>(), (int)second.GetComponent<ItemLevel>(), ratio));
        input.AddTag<TagOccupied>();
        second.AddTag<TagOccupied>();
        Entity product = default;
        float paid = 0;
        try
        {
            if (cost > 0) paid = Combat.SkillV4.SpiritFlow.Take(tile, cost, surplus: false);
            if (paid < cost) { Combat.SkillV4.SpiritFlow.Deposit(tile, paid); return false; }
            product = SpecialItemUtils.StartBuild(cut.Shape, Core.Performance.SimulationTime.Now, actor.getName(), 1e6f)
                .AddComponent(lot).AddComponent(new CraftIngredients { Inputs = [a, b] }).AddComponent(ItemLevel.FromValue(quality))
                .AddComponent(new EntityName(("Cultiway.Inspect.Material." + cut.Form).Localize())).AddTag<TagIngredient>().Build();
            IngredientColorService.Apply(product);
            owner.AddSpecialItem(product);
            Deduct(input, a.Units);
            Deduct(second, b.Units);
            HistoryFacts.Item(actor, product, "Process");
            Knowledge.ResearchService.Product(owner, product);
            if (paid > 0) Combat.SkillV4.SpellInsights.Observe(actor, Combat.SkillV4.FieldSpells.Intake);
            return true;
        }
        catch
        {
            if (!product.IsNull) product.DeleteEntity();
            if (paid > 0) Combat.SkillV4.SpiritFlow.Deposit(tile, paid);
            throw;
        }
        finally
        {
            if (!input.IsNull) input.RemoveTag<TagOccupied>();
            if (!second.IsNull) second.RemoveTag<TagOccupied>();
        }
    }

    internal static void Deduct(Entity input, int units)
    {
        ref var lot = ref input.GetComponent<MaterialLot>();
        lot.Units -= units;
        if (lot.Units == 0) input.DeleteEntity();
    }
}
