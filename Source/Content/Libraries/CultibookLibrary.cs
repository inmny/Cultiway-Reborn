using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Persistence;

namespace Cultiway.Content.Libraries;

public class CultibookLibrary : DynamicAssetLibrary<CultibookAsset>
{
    /// <summary>旧版与新创功法共用登记入口，后台只拿到冻结的结构。</summary>
    public override CultibookAsset AddDynamic(CultibookAsset asset)
    {
        asset.Pattern = ManualPattern.Read(asset);
        asset.Clause?.Validate(asset);
        return base.AddDynamic(asset);
    }

    /// <summary>延续现有动态资产回收。人物、书本之外的持有者也可以保留真实知识。</summary>
    protected override void RemoveUnknownAssets(IEnumerable<string> candidates)
    {
        var unused = new HashSet<string>(candidates);
        foreach (var site in OpportunityWorld.Current.Sites.Values)
            if (!site.Closed && site.Book != null) unused.Remove(site.Book);
        foreach (var bond in OpportunityWorld.Current.Ties.Values) unused.Remove(bond.Book);
        if (unused.Count > 0) WorldObjectSaveService.RetainKnowledge(unused);
        if (unused.Count > 0) Autonomy.PopulationRegister.RetainLessons(unused);
        if (unused.Count > 0) base.RemoveUnknownAssets(unused);
    }
}