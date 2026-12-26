using System;
using Cultiway.Core;
using Cultiway.Content.KingdomPolicies;

namespace Cultiway.Content.FamilyFarming;

/// <summary>每株农民播种的小麦随原版建筑保存麦类和播种时刻。</summary>
public static class FamilyCropCalendar
{
    /// <summary>原版建筑内的麦类记录。</summary>
    private const string SeasonKey = "cw.farm.wheat.season";

    /// <summary>播种成功后才记录，翻土和认领不开始计算生长期。</summary>
    /// <param name="crop">刚由农民播种的作物。</param>
    public static void Register(Building crop) => Register(crop, 0, 0);

    internal static void Register(Building crop, int inheritedSeason, int age)
    {
        if (age > 0) crop.data.set("cw.farm.age", age);
        int season = inheritedSeason == 0 ? FarmSeasonRules.SowingSeason(Date.getCurrentMonth()) : inheritedSeason;
        if (crop?.asset.wheat != true || season == 0 || !KingdomPolicyService.Has(crop, KingdomPolicyCard.SeasonalFarming)) return;
        crop.data.set(SeasonKey, season);
    }
    /// <summary>读取麦类，玩家直接生成的作物保留原版生长。</summary>
    /// <param name="crop">当前作物。</param>
    public static int Season(Building crop)
    { crop.data.get(SeasonKey, out int season, 0); return season; }
    /// <summary>按统一日历和实际播种时刻计算月龄。</summary>
    /// <param name="crop">已登记的作物。</param>
    private static double Age(Building crop)
    {
        crop.data.get("cw.farm.age", out int inherited, 0);
        return inherited + Math.Max(0, WorldCalendar.MonthsSince(crop.data.created_time));
    }
    /// <summary>按该株真实播种月龄和收获窗口估算还要等几个月，未登记的作物只预估已成熟者。</summary>
    internal static int MonthsToHarvest(Building crop, bool seasonal, int month)
    {
        int season = seasonal ? Season(crop) : 0;
        if (season == 0 && !crop.component_wheat.isMaxLevel()) return 12;
        double age = season == 0 ? 0 : Age(crop);
        for (int wait = 0; wait < 12; wait++)
        {
            int future = (month - 1 + wait) % 12 + 1;
            if (season == 0 ? !seasonal || FarmSeasonRules.HarvestMonth(future) :
                FarmSeasonRules.CanHarvest(season, age + wait, future)) return wait;
        }
        return 12;
    }

    /// <summary>已成熟作物的可交工月份。未登记季型时使用普通麦收期。</summary>
    internal static bool InSeason(Building crop, int month)
    {
        if (crop?.asset.wheat != true) return false;
        int season = Season(crop);
        return season == 0 ? FarmSeasonRules.HarvestMonth(month) :
            FarmSeasonRules.CanHarvest(season, Age(crop), month);
    }

    /// <summary>成熟并到了对应月份才能收割，内城最后收获由退耕规则另行判断。</summary>
    /// <param name="crop">准备收割的作物。</param>
    public static bool Ready(Building crop) => ReadyAt(crop, Date.getCurrentMonth());

    /// <summary>已到场工作按可信完工月份复核，普通查询使用当前月份。</summary>
    internal static bool ReadyAt(Building crop, int month)
    {
        if (crop?.asset.wheat != true || crop.component_wheat == null || !crop.isUsable()) return false;
        if (!KingdomPolicyService.Has(crop, KingdomPolicyCard.SeasonalFarming)) return crop.component_wheat.isMaxLevel();
        return (Season(crop) != 0 || crop.component_wheat.isMaxLevel()) && InSeason(crop, month);
    }
    /// <summary>按月龄更新原版外观，不再使用原版每级五十秒的生长速度。</summary>
    /// <param name="crop">原版麦类建筑。</param>
    public static bool Update(Building crop)
    {
        if (crop?.component_wheat == null) return false;
        if (!KingdomPolicyService.Has(crop, KingdomPolicyCard.SeasonalFarming)) return true;
        int season = Season(crop);
        if (season == 0) return true;
        var wheat = crop.component_wheat;
        int level = Math.Min(wheat._max_level, (int)(Age(crop) / FarmSeasonRules.GrowingMonths(season) * wheat._max_level));
        if (level != wheat._current_level) { wheat._current_level = level; wheat.checkSprite(); }
        return false;
    }
}
