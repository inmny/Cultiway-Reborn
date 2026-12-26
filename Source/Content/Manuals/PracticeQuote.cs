using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>比较同一人在同一时间内的净收益，只在实际开始时重新取数支付。</summary>
internal readonly struct PracticeQuote
{
    /// <summary>本次真正使用的方式，决定资源及后果。</summary>
    internal readonly CultivateMethodAsset Method;
    /// <summary>供实际结算使用的效率。</summary>
    internal readonly CultivationEfficiencyResult Efficiency;
    /// <summary>一月可得量的估计，尚未算一次性外援。</summary>
    internal readonly float Yield;
    /// <summary>地点分数，兼顾危险和路程。</summary>
    internal readonly float Score;

    /// <summary>不访问人物与地图的数值部分。时间以标准月为单位。</summary>
    internal static float Demand(float available, float price, float rate, float months) =>
        available > 0 && price > 0 && rate > 0 && months > 0 ?
            (float)Math.Log10(1d + available / price) * rate * months * 6 : 0;

    /// <summary>场地读取留在本世界，有限资源按兑换率限制产出。</summary>
    private PracticeQuote(ActorExtend owner, WorldTile tile, CultivateMethodAsset method,
        CultivationEfficiencyResult efficiency, int radius)
    {
        Method = method;
        Efficiency = efficiency;
        var rule = method.EnvironmentRule;
        var context = new CultivationResourceContext(owner, tile.x, tile.y, radius);
        float available = (rule?.Resource ?? CultivationResources.WorldWakan).GetAvailable(in context);
        float cost = rule?.ResourcePerWakan ?? 1;
        Yield = cost > 0 ? Math.Min(available / cost, Demand(available, cost, efficiency.FinalMultiplier, 1)) : 0;
        float distance = Vector2Int.Distance(owner.Base.current_tile.pos, tile.pos);
        float risk = tile.isOnFire() || tile.Type.damage_units ? .5f : 0;
        Score = Yield / (1 + distance * .035f + risk);
    }

    /// <summary>允许比较专长与基础运转。辅助途径只取其已知方法，不复制主修收益。</summary>
    internal static PracticeQuote At(ActorExtend owner, WorldTile tile, CultibookAsset book, int radius,
        bool companions = true)
    {
        if (owner?.Base?.current_tile == null || tile == null || ModClass.I.SubWorldManager?.IsAway(owner.Base) == true)
            return default;
        var standard = CultivateMethods.Standard;
        var main = book?.GetCultivateMethod() ?? standard;
        var basic = CultivationEfficiencyResolver.AtRate(owner, null, main == standard ? 1 : .88f);
        var best = new PracticeQuote(owner, tile, standard, basic, radius);
        if (book != null) Select(ref best, owner, tile, book, radius, 1);
        if (companions && owner.TryGetComponent(out ActorCultibookState state) && state.Notes?.Aids is { Length: > 0 } aids &&
            state.MainCultibook == book && owner.HasCultisys<Xian>())
        {
            var flow = new ManualFlow(owner, book, state);
            if (flow.Load <= flow.Capacity && flow.Clash == 0)
                foreach (string id in aids)
                {
                    var aid = Libraries.Manager.CultibookLibrary.get(id);
                    if (aid == null || aid == book) continue;
                    var known = owner.GetMaster(aid);
                    if (known > 0) Select(ref best, owner, tile, aid, radius, .7f + .0025f * Math.Min(100, known));
                }
        }
        return best;
    }

    /// <summary>战斗和定时收益不提前计入静修。</summary>
    private static void Select(ref PracticeQuote best, ActorExtend owner, WorldTile tile,
        CultibookAsset book, int radius, float fraction)
    {
        var method = book.GetCultivateMethod();
        if (method == null || !method.Handles(CultivationTriggerKind.ActiveTick)) return;
        var rule = method.EnvironmentRule;
        float rate = rule == null ? 1 : rule.GetMultiplier(owner, rule.ResolveQuality(owner, tile));
        var value = new PracticeQuote(owner, tile, method,
            CultivationEfficiencyResolver.AtRate(owner, book, rate * fraction), radius);
        if (value.Score > best.Score || fraction == 1 && method == CultivateMethods.Standard) best = value;
    }
}
