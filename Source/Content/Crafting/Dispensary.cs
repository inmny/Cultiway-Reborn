using System;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>行炉只接一味疗伤药。择料与候火不占物，成丹时复验原批，再走正式占料和炼制。</summary>
internal static class Dispensary
{
    /// <summary>元婴分神照炉，化神再去一层杂质。药力和材料总量不增加。</summary>
    internal static float Purification(ActorExtend owner) =>
        owner.HasCultisys<Xian>() && owner.GetMainCultibook()?.GetCultivateMethod() == CultivateMethods.Furnace
            ? Math.Clamp(owner.GetCultisys<Xian>().CurrLevel - 2, 0, 2) * .25f : 0;

    /// <summary>从仍可用的材料中辨认药性，不从药材名称推测。</summary>
    private static Entity Find(ActorExtend owner, string batch)
    {
        foreach (var item in owner.GetItems())
        {
            if (!MaterialWorkshop.Available(item) || Autonomy.SupplyOrders.Reserved(item) || !item.TryGetComponent(out MaterialLot lot) ||
                string.IsNullOrEmpty(lot.Batch) || lot.Units < 20 || lot.Activity <= 0 ||
                batch != null && lot.Batch != batch || ElixirProfile.Property(lot, out _) != MedicineKind.Blood) continue;
            if (new ElixirProfile(new[] { lot }).Impurity < .25f) return item;
        }
        return default;
    }

    /// <summary>先用已会且药性合适的方。无师时从实际药材辨得单味救急散，药力仍由原配方系统分配。</summary>
    private static ElixirAsset Prepare(ActorExtend owner, Entity[] batch, int portions)
    {
        foreach (var (formula, depth) in owner.GetAllMaster<ElixirAsset>())
            if (depth > 0 && formula.Weave is { Length: 1 } plan && plan[0].Action == DoseAction.Health &&
                plan[0].Moment == EffectMoment.Timed && plan[0].Count == portions && formula.MatchIngredients(batch, out _) &&
                DosePlan.CanBrew(owner, batch, formula)) return formula;
        DosePart[] weave = [new DosePart { Action = DoseAction.Health, Count = portions, Share = 1 }];
        var draft = ElixirRecipeBuilder.Build(batch, weave, ("Cultiway.Art.Brew" + portions).Localize());
        var book = Libraries.Manager.ElixirLibrary.GetOrAddDefinition(draft, out _);
        if (!DosePlan.CanBrew(owner, batch, book)) return null;
        if (owner.GetMaster(book) <= 0) owner.Master(book, 1);
        return book;
    }

    /// <summary>药囊中有待用伤药时不再自行耗材。工序推进按本人实练日，外来占用会让本次候火落空。</summary>
    internal static bool Fire(ActorExtend owner, ArtStudy note, int rank, bool commit)
    {
        if (!GeneralSettings.EnableElixirSystems || CraftSessionService.HasActiveCraft(owner.Base)) return false;
        if (note.Target == 0)
        {
            if (owner.GetItems().Any(Clinic.Remedy)) return false;
            var raw = Find(owner, null);
            if (raw.IsNull) return false;
            if (!commit) return true;
            var lot = raw.GetComponent<MaterialLot>();
            int grade = raw.GetComponent<ItemLevel>();
            float heat = ModClass.I.SubWorldManager.IsAway(owner.Base) ? 0 :
                SpiritVeins.WonderField.Strength(owner.Base.current_tile, SpiritVeins.SiteBenefit.Heat);
            note.Due = note.Days + Workload.Days(owner.Base, grade, 0, false, heat);
            note.Target = owner.Base.id;
            note.Batch = lot.Batch;
            note.Subject = raw.TryGetComponent(out EntityName name) ? name.value : lot.Part;
            note.Begun++;
            ResultArt.Show(PracticeArt.Kindle, owner.Base);
            return true;
        }
        var material = Find(owner, note.Batch);
        if (material.IsNull || owner.GetItems().Any(Clinic.Remedy))
        {
            if (commit) { note.Missed++; note.Clear(); ActorChronicle.Add(owner.Base, "ColdStove"); }
            return false;
        }
        float cost = rank >= 2 ? 3 : 5;
        if (owner.GetCultisys<Xian>().wakan < cost) return false;
        if (!commit) return true;
        Entity[] batch = [material];
        int portions = Math.Min(1 + Math.Min(rank, 2), Math.Max(1, (int)ElixirAsset.CalculateBatchPotency(batch)));
        var recipe = Prepare(owner, batch, portions);
        if (recipe == null) { note.Missed++; note.Clear(); return false; }
        using var payment = WakanResourceService.BeginAbility(owner, cost);
        if (payment == null || !CraftSessionService.TryReserveElixir(owner.Base, recipe, batch, 0, out var product, out _)) return false;
        note.Clear();
        try
        {
            BehCraftElixir.Finish(owner, recipe, product, owner, batch);
        }
        catch
        {
            if (!product.IsNull && product.HasComponent<CraftingElixir>())
                CraftFailureService.Fail(product, CraftFailureReason.InvalidProcess);
            note.Missed++;
            throw;
        }
        payment.Commit();
        note.Paid += cost;
        note.Completed++;
        note.Formula = recipe.id;
        note.Subject = recipe.GetName();
        ActorChronicle.Add(owner.Base, "FieldBrew", note.Subject, rank: portions);
        ResultArt.Show(PracticeArt.Pearl, owner.Base);
        return true;
    }
}
