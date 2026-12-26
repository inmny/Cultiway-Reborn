using System;

namespace Cultiway.Content.Railways;

/// <summary>铺轨每八格收木、石和普通金属各一份，同国两端按各自库存分担。</summary>
internal static class RailwayFunding
{
    /// <summary>只计算本批费用。每种材料先取库存较多一方，多余部分再平分。</summary>
    /// <param name="payer">发起城。</param>
    /// <param name="partner">可共同出资的同国城市，没有时为空。</param>
    /// <param name="units">本批新增的费用份数。</param>
    /// <param name="first">发起城支出。</param>
    /// <param name="second">另一端支出。</param>
    internal static bool TrySplit(City payer, City partner, int units,
        out ConstructionCost first, out ConstructionCost second)
    {
        second = null;
        first = new ConstructionCost(units, units, units);
        if (payer == null) return false;
        if (partner == null || DebugConfig.isOn(DebugOption.CityInfiniteResources))
            return payer.hasEnoughResourcesFor(first);

        first.wood = Share(payer.amount_wood, partner.amount_wood, units);
        first.stone = Share(payer.amount_stone, partner.amount_stone, units);
        first.common_metals = Share(payer.amount_common_metals, partner.amount_common_metals, units);
        second = new ConstructionCost(units - first.wood, units - first.stone, units - first.common_metals);
        return payer.hasEnoughResourcesFor(first) && partner.hasEnoughResourcesFor(second);
    }

    /// <summary>让扣款后的两城库存尽量接近，单数时由发起城多付一份。</summary>
    /// <param name="stock">发起城库存。</param>
    /// <param name="other">另一端库存。</param>
    /// <param name="units">本批需要的份数。</param>
    private static int Share(int stock, int other, int units)
        => Math.Max(0, Math.Min(units, (stock - other + units + 1) / 2));
}
