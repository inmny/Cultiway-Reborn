using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.SpiritVeins;
using Cultiway.Core;
using Cultiway.Core.Components;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>一次修炼资源消耗与灵气产出的实际结算结果。</summary>
public readonly struct CultivationSettlementResult
{
    /// <summary>创建一条已经提交的结算结果。</summary>
    public CultivationSettlementResult(float resourceSpent, float wakanGained, float shared = 0)
    {
        Shared = shared;
        ResourceSpent = resourceSpent;
        WakanGained = wakanGained;
    }

    /// <summary>实际扣除的修炼资源量。</summary>
    public float ResourceSpent { get; }

    /// <summary>角色实际获得的灵气。</summary>
    public float WakanGained { get; }

    /// <summary>已分给其他去向的灵气，不再算入可截留的损耗。</summary>
    public float Shared { get; }
}

/// <summary>修炼资源扣除和灵气写入的统一结算入口。</summary>
public static class CultivationSettlementService
{
    /// <summary>从当前站位采集。只转成随身原料，采集工日不能同时吐纳或增长熟练度。</summary>
    internal static bool Gather(ActorExtend owner, CultivationEnvironmentRule rule, float days)
    {
        if (ModClass.I.SubWorldManager?.IsAway(owner.Base) == true || rule?.GatherPerDay is not > 0 || days <= 0 || Autonomy.TrainingPlan.Unsafe(owner.Base)) return false;
        var tile = owner.Base.current_tile;
        if (tile.isOnFire() || tile.Type.damage_units || !CultivationEnvironmentService.CanUse(owner, rule, tile)) return false;
        var context = new CultivationResourceContext(owner, tile.x, tile.y, CultivationField.Radius(owner));
        var source = rule.Resource;
        if (source?.GetAvailable == null || source.WithdrawUpTo == null) return false;
        float request = rule.Collectible(owner, source.GetAvailable(in context), days);
        if (request <= 0) return false;
        float paid = source.WithdrawUpTo(in context, request);
        if (paid <= 0) return false;
        float stored = rule.Reserve.Store(owner, paid * rule.Recovery);
        CultivationField.Draw(tile, source, paid);
        var session = Core.Testing.ExperimentSession.Current;
        session?.Add("segments.harvest", paid);
        session?.Add("segments.carried", stored);
        session?.Add("segments.collectDays", days);
        return true;
    }

    /// <summary>是否输出修炼结算调试记录；默认关闭。</summary>
    public static bool EnableDebugTracing { get; set; }

    /// <summary>消耗指定修炼资源并按固定兑换率获得灵气，只扣除实际可转化的数量。</summary>
    public static CultivationSettlementResult ConvertToWakan(
        ActorExtend actor,
        CultivationResourceAsset resource,
        float requestedWakan,
        float resourcePerWakan,
        int tileX = -1,
        int tileY = -1,
        int radius = 0,
        float trainingDays = 0, CultibookAsset operated = null)
    {
        if (actor == null || resource?.WithdrawUpTo == null || !(requestedWakan > 0) ||
            !(resourcePerWakan > 0) || !float.IsFinite(resourcePerWakan) ||
            !actor.HasCultisys<Xian>()) return default;

        if (resource.LocalField && ModClass.I.SubWorldManager?.IsAway(actor.Base) == true) return default;
        if (ReferenceEquals(resource, CultivationResources.WorldWakan))
        {
            int resolvedX = tileX >= 0 ? tileX : actor.Base.current_tile?.x ?? -1;
            int resolvedY = tileY >= 0 ? tileY : actor.Base.current_tile?.y ?? -1;
            int tileId = WorldWakanService.GetTileId(resolvedX, resolvedY);
            if (actor.HasElementRoot())
            {
                SpiritVeinManager manager = WorldboxGame.I?.SpiritVeins;
                requestedWakan *= 1f + (manager?.GetElementMatchBonus(tileId, actor.GetElementRoot()) ?? 0f);
            }
        }

        float maximum = WakanResourceService.ResolveMaximum(actor);
        float outputCapacity = Mathf.Max(0f, maximum - actor.GetCultisys<Xian>().wakan);
        float outputRequest = Mathf.Min(requestedWakan, outputCapacity);
        if (outputRequest <= 0f) return default;

        var resourceContext = new CultivationResourceContext(actor, tileX, tileY, radius);
        float resourceRequest = outputRequest * resourcePerWakan;
        float spent = Mathf.Clamp(resource.WithdrawUpTo(in resourceContext, resourceRequest), 0f, resourceRequest);
        float intake = spent / resourcePerWakan;
        float shared = PracticeShares.Assign(actor, operated, resource, intake, maximum);
        intake -= shared;
        var support = trainingDays > 0 && intake > 0 && intake < outputCapacity
            ? OpportunityWorld.Current.PracticeSupport(actor) : null;
        float bonus = support?.Extra(actor, intake, maximum, trainingDays) ?? 0;
        // 合并为一次写入。满灵截断、资源枯竭或没有额外入账时不支付。
        float gained = WakanResourceService.Gain(actor, ref actor.GetCultisys<Xian>(), intake + bonus);
        if (bonus > 0 && gained > intake)
        {
            float extra = Math.Min(bonus, gained - intake);
            support.TrainingSpent += support.Pay(2d * extra / maximum, FortuneUse.Practice);
            Core.Testing.ExperimentSession.Current?.Add("omen.trainingGain", extra);
        }
        if (ReferenceEquals(resource, CultivationResources.WorldWakan) && actor.Base.asset.civ &&
            actor.Base.current_tile != null && ModClass.I.SubWorldManager?.IsAway(actor.Base) != true)
            OpportunityWorld.Current.PracticeAt(actor.Base.current_tile, resourceRequest, spent);
        Trace(actor, resource, spent, gained);
        return new CultivationSettlementResult(spent, gained, shared);
    }

    /// <summary>不消耗外部修炼资源而增加灵气，并返回实际增加量。</summary>
    public static float GainWakan(ActorExtend actor, float requestedWakan)
    {
        if (actor == null || requestedWakan <= 0f || !actor.HasCultisys<Xian>()) return 0f;
        ref Xian xian = ref actor.GetCultisys<Xian>();
        return WakanResourceService.Gain(actor, ref xian, requestedWakan);
    }

    /// <summary>按地块灵气浓度执行一次不计入修炼方式实践的自然吸收。</summary>
    [Hotfixable]
    public static float AbsorbAmbientWakan(
        ActorExtend actor,
        float multiplier,
        float targetMaximum = -1f)
    {
        if (actor?.Base?.current_tile == null || multiplier <= 0f) return 0f;
        Vector2Int position = actor.Base.current_tile.pos;
        var resourceContext = new CultivationResourceContext(actor, position.x, position.y);
        float available = CultivationResources.WorldWakan.GetAvailable(in resourceContext);
        float current = actor.GetCultisys<Xian>().wakan;
        float maximum = targetMaximum > 0f
            ? Mathf.Min(targetMaximum, actor.Base.stats[BaseStatses.MaxWakan.id])
            : actor.Base.stats[BaseStatses.MaxWakan.id];
        float requested = Mathf.Min(
            Mathf.Max(0f, maximum - current),
            Mathf.Log10(available + 1f) * multiplier);
        return ConvertToWakan(actor, CultivationResources.WorldWakan, requested, 1f,
            position.x, position.y).WakanGained;
    }

    private static void Trace(
        ActorExtend actor,
        CultivationResourceAsset resource,
        float spent,
        float gained)
    {
        if (!EnableDebugTracing || spent <= 0f) return;
        ModClass.LogInfoConcurrent(
            $"修炼结算 actor={actor.Base.data.id} resource={resource.id} spent={spent:F3} wakan={gained:F3}");
    }
}
