using System;
using System.Collections.Generic;
using Cultiway.Content.Libraries;

namespace Cultiway.Content.Testing;

public sealed partial class SimulationLab
{
    private readonly Dictionary<long, double> fractions = new();

    /// <summary>只对正在吸收的地块补足实验供给。按固定本底提高供应下限，避免每次结算复利放大。</summary>
    internal void Supply(Actor actor, CultivationResourceAsset resource)
    {
        float factor = rules.Resolve("supply", actor);
        if (factor == 1) return;
        int id = actor.current_tile.tile_id;
        float minimum = (factor - 1) * 100;
        float supplied;
        if (resource == CultivationResources.WorldWakan)
            supplied = WorldWakanService.AddClean(id, Math.Max(0, minimum - WorldWakanService.GetClean(id)));
        else if (resource == CultivationResources.TileDirtyWakan)
            supplied = WorldWakanService.AddDirty(id, Math.Max(0, minimum - WorldWakanService.GetDirty(id)));
        else return;
        Session.Add("supply.added", supplied);
    }

    /// <summary>汇总实收，分开报告请求为零和有请求但未取得资源的情况。</summary>
    internal void Settled(Actor actor, float requested, CultivationSettlementResult result)
    {
        Session.Add("meditation.requested", requested);
        Session.Add("meditation.spent", result.ResourceSpent);
        Session.Add("meditation.gained", result.WakanGained);
        Session.Record(result.WakanGained > 0 ? "meditation.effective" :
            requested > 0 ? "meditation.empty" : "meditation.noDemand", actor.id, amount: result.WakanGained);
        if (actor.asset.civ) Session.Add("resident.gained", result.WakanGained);
    }

    /// <summary>定时修炼每增加一次都重新走原本的资格与支付，保留小数余量。</summary>
    internal int Periods(Actor actor)
    {
        float factor = rules.Resolve("period", actor);
        if (factor == 1) return 1;
        fractions.TryGetValue(actor.id, out double pending);
        double count = pending + factor;
        fractions[actor.id] = count - (int)count;
        return (int)count;
    }
}
