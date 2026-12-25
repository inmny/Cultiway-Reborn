using System;
using Cultiway.Content.Extensions;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Crafting;
using Cultiway.Core.Knowledge;

namespace Cultiway.Content.Knowledge;

internal static partial class Scholarship
{
    /// <summary>根据切身经历给可补入旧方的药性排序，结果只取自本次实际材料和本人所学。</summary>
    private static int Benefit(Motive reason, DoseAction action) => (reason, action) switch
    {
        (Motive.Hurt, DoseAction.Health or DoseAction.Sustain or DoseAction.Mend) => 110,
        (Motive.Defended, DoseAction.Spell or DoseAction.Temper) => 100,
        (Motive.Exhaustion, DoseAction.Spirit or DoseAction.Conserve) => 105,
        (Motive.Practice, DoseAction.Focus or DoseAction.Conserve or DoseAction.Anchor or DoseAction.Wash) => 95,
        (Motive.Shortage, DoseAction.Purify or DoseAction.Detox or DoseAction.Longevity) => 100,
        (Motive.Reading, _) => 76,
        _ => 0
    };

    /// <summary>保留旧方所选原理，再从同一批原料补一味。提交前重查库存、术式与旧方身份。</summary>
    private static IEnumerable<Proposal> ImproveMedicine(ResearchInputs desk)
    {
        var owner = desk.Owner;
        foreach (var source in desk.Pages.Where(p => Topic(p) == Medicine).Take(8))
        {
            var prior = Libraries.Manager.ElixirLibrary.get(source.Id);
            if (prior == null || !prior.QueryInventoryForIngredients(owner, out var materials)) continue;
            var choices = ElixirDiscoveryCommandConfigurator.Options(owner.Base, materials);
            foreach (var entry in choices.OrderByDescending(e => Benefit(desk.Reason, e.Value.Action))
                         .ThenBy(e => e.Key, StringComparer.Ordinal))
            {
                int merit = Benefit(desk.Reason, entry.Value.Action);
                if (merit == 0) break;
                Libraries.ElixirRecipeDefinition draft;
                try { draft = Libraries.ElixirRecipeBuilder.Revise(owner, materials, prior, entry.Value); }
                catch (ArgumentException) { continue; }
                if (draft == null || desk.Pages.Any(p => p.Kind == Medicine.Key && p.Id == draft.AssetId)) continue;
                var parents = new List<Chapter> { source };
                if (entry.Value.Spell != null && desk.Spells.TryGetValue(entry.Value.Spell, out var spell)) parents.Add(spell);
                yield return new Proposal(draft.AssetId, Format("ImproveMedicine", source.Title, DosePlan.Describe([entry.Value])),
                    merit, parents.ToArray(), () => owner.GetMaster(prior) > 0 &&
                    ElixirDiscoveryService.Experiment(owner.Base, materials, out var result, out _, revision: draft)
                        ? MedicinePage(result, owner.GetMaster(result)) : null);
                break;
            }
        }
    }
}
