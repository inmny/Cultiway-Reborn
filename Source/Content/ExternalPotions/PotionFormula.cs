using Cultiway.Content.FamilyFarming;
using Cultiway.Content.Autonomy;

namespace Cultiway.Content.ExternalPotions;

/// <summary>一项辅料。每次先使用本人背包，剩下的由本城可用仓库补足。</summary>
internal readonly struct PotionSupply(string resource, int count)
{
    /// <summary>原版或家庭农业的资源编号。</summary>
    internal readonly string Resource = resource;
    /// <summary>每瓶用量。</summary>
    internal readonly int Count = count;

    /// <summary>界面和实际调制使用同一份可用量。</summary>
    internal int Available(Actor actor) => actor.inventory.getResource(Resource) +
        (actor.city == null ? 0 : SettlementStock.Available(actor.city, Resource));

    /// <summary>调用前已检查过整张配方，背包和仓库只扣各自承担的部分。</summary>
    internal void Spend(Actor actor)
    {
        int carried = System.Math.Min(Count, actor.inventory.getResource(Resource));
        if (carried > 0) actor.takeFromInventory(Resource, carried);
        if (carried < Count) SettlementStock.Withdraw(actor.city, Resource, Count - carried);
    }
}

/// <summary>各阶主材由途径与目标序列确定。普通材料组合不会生成主材。</summary>
internal static class PotionFormula
{
    /// <summary>原粮和小麦按人物所在城市当前的收获制度选择。</summary>
    internal static (PotionSupply first, PotionSupply second) For(Actor actor, Pathway path, int rank)
    {
        string grain = actor.city == null ? "wheat" : FamilyFarmService.HarvestResource(actor.city);
        return (path, rank) switch
        {
            (Pathway.Life, 9) => (new(grain, 1), new("herbs", 1)),
            (Pathway.Life, 8) => (new("herbs", 3), new("honey", 1)),
            (Pathway.Life, 7) => (new("herbs", 4), new("mushrooms", 2)),
            (Pathway.Beast, 9) => (new("berries", 1), new(grain, 1)),
            (Pathway.Beast, 8) => (new("mushrooms", 2), new("berries", 2)),
            (Pathway.Beast, 7) => (new("bananas", 3), new("honey", 1)),
            (Pathway.Calamity, 9) => (new("peppers", 1), new("stone", 1)),
            (Pathway.Calamity, 8) => (new("peppers", 2), new("herbs", 1)),
            (Pathway.Calamity, 7) => (new("snow_cucumbers", 3), new("stone", 2)),
            (Pathway.Demon, 9) => (new("desert_berries", 1), new("meat", 1)),
            (Pathway.Demon, 8) => (new("evil_beets", 2), new("meat", 1)),
            (Pathway.Demon, 7) => (new("evil_beets", 3), new("honey", 1)),
            (Pathway.Chaos, 9) => (new("mushrooms", 1), new("stone", 1)),
            (Pathway.Chaos, 8) => (new("stone", 3), new("common_metals", 1)),
            (Pathway.Chaos, 7) => (new("mushrooms", 3), new("meat", 2)),
            (Pathway.Miracle, 9) => (new("coconut", 1), new("berries", 1)),
            (Pathway.Miracle, 8) => (new("lemons", 2), new("herbs", 2)),
            (Pathway.Miracle, 7) => (new("lemons", 3), new("honey", 1)),
            (Pathway.Life, >= 1 and <= 6) => (new("herbs", 9 - rank), new("honey", (8 - rank) / 2)),
            (Pathway.Beast, >= 1 and <= 6) => (new("meat", 9 - rank), new("berries", 8 - rank)),
            (Pathway.Calamity, >= 1 and <= 6) => (new("peppers", 9 - rank), new("stone", 8 - rank)),
            (Pathway.Demon, >= 1 and <= 6) => (new("meat", 9 - rank), new("evil_beets", 8 - rank)),
            (Pathway.Chaos, >= 1 and <= 6) => (new("stone", 10 - rank), new("common_metals", (8 - rank) / 2)),
            (Pathway.Miracle, >= 1 and <= 6) => (new("lemons", 9 - rank), new("honey", (8 - rank) / 2)),
            _ => throw new System.ArgumentOutOfRangeException(nameof(rank))
        };
    }

    /// <summary>原版没有清水库存。取水需要已完工的水井或相邻水面，不把岩浆当作水。</summary>
    internal static bool HasWater(Actor actor) => actor.city?.getBuildingListOfType("type_well")?.Exists(well =>
        well.isUsable() && !well.isUnderConstruction()) == true ||
        actor.current_tile?.IsOceanAround() == true;
}
