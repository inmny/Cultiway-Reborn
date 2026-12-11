using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>内容系统共用的生命与灵气转移原语。</summary>
public static class CombatResourceEffects
{
    /// <summary>恢复生命或命魂完整度。</summary>
    public static void RestoreHealth(Actor target, float amount) => RestoreHealthResult(target, amount);

    /// <summary>恢复生命或命魂完整度，返回实际回复值。</summary>
    internal static float RestoreHealthResult(Actor target, float amount)
    {
        if (target == null || target.isRekt() || amount <= 0f) return 0f;
        if (target.GetExtend().HasComponent<YuanshenSoulCarrierState>())
            return YuanshenTravelService.RestoreSoulCarrierIntegrity(target, amount);
        int before = target.getHealth();
        target.restoreHealth(Mathf.Max(1, Mathf.RoundToInt(amount)));
        return Mathf.Max(0, target.getHealth() - before);
    }

    /// <summary>在目标灵气上限内恢复灵气，并返回实际恢复量。</summary>
    public static float RestoreWakan(Actor target, float amount)
    {
        if (target == null || target.isRekt() || amount <= 0f) return 0f;
        ActorExtend extend = target.GetExtend();
        if (!extend.HasCultisys<Xian>()) return 0f;

        ref Xian xian = ref extend.GetCultisys<Xian>();
        return WakanResourceService.Gain(extend, ref xian, amount);
    }

    /// <summary>扣除目标现有灵气，并返回实际扣除量。</summary>
    public static float DrainWakan(Actor target, float amount)
    {
        if (target == null || target.isRekt() || amount <= 0f) return 0f;
        ActorExtend extend = target.GetExtend();
        if (!extend.HasCultisys<Xian>()) return 0f;

        ref Xian xian = ref extend.GetCultisys<Xian>();
        return WakanResourceService.Spend(extend, ref xian, amount);
    }

    /// <summary>仅在目标拥有足额灵气时一次性支付固定消耗。</summary>
    public static bool TrySpendWakan(Actor target, float amount)
    {
        if (target == null || target.isRekt() || amount < 0f) return false;
        if (amount == 0f) return true;
        ActorExtend extend = target.GetExtend();
        if (!extend.HasCultisys<Xian>()) return false;
        ref Xian xian = ref extend.GetCultisys<Xian>();
        if (xian.wakan + 0.0001f < amount) return false;
        WakanResourceService.Spend(extend, ref xian, amount);
        return true;
    }

    /// <summary>把来源灵气转移给目标，并把目标无法容纳的部分退还来源。</summary>
    public static float TransferWakan(Actor source, Actor target, float amount)
    {
        if (source == target || target == null || target.isRekt() || amount <= 0f) return 0f;
        ActorExtend receiver = target.GetExtend();
        if (!receiver.HasCultisys<Xian>()) return 0f;
        float room = WakanResourceService.ResolveMaximum(receiver) - receiver.GetCultisys<Xian>().wakan;
        float drained = DrainWakan(source, Mathf.Min(amount, room));
        float restored = RestoreWakan(target, drained);
        if (restored < drained) RestoreWakan(source, drained - restored);
        return restored;
    }
}
