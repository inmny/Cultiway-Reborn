using System;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Core;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>把原版以五秒为月的家庭周期接到世界日历。原版仍执行相会、分娩和子代创建。</summary>
internal static class PatchFamilyCalendar
{
    /// <summary>妊娠、孵卵和其他使用同一成熟期的繁殖方式。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.getMaturationTimeSeconds))]
    private static void Maturation(ref float __result) => __result *= TimeScales.CalendarRatio;

    /// <summary>生育后的休整沿用物种的月数，其他战斗状态不参与。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.addAfterglowStatus))]
    private static bool Recovery(Actor __instance)
    {
        float scale = ExternalPotions.PotionRites.FamilyBlessing(__instance, __instance.lover) ? .5f : 1f;
        __instance.addStatusEffect("afterglow", __instance.asset.months_breeding_timeout * TimeScales.SecPerMonth * scale);
        return false;
    }

    /// <summary>日长切换前冻结当前换算率。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(WorldCalendar), nameof(WorldCalendar.Record))]
    private static void BeforeChange(out float __state) => __state = WorldCalendar.DaySeconds;

    /// <summary>只在改历时遍历已生效状态。按剩余日数换算，不重新触发获得事件。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WorldCalendar), nameof(WorldCalendar.Record))]
    private static void Rebase(float __state)
    {
        if (WorldCalendar.DaySeconds == __state) return;
        double scale = WorldCalendar.DaySeconds / (double)__state;
        foreach (var status in World.world.statuses)
        {
            if (status.is_finished || !Autonomy.FamilyCalendar.Timed(status.asset?.id)) continue;
            double remaining = status.getRemainingTime();
            if (remaining > 0) status.setDuration((float)(remaining * scale));
        }
    }

    /// <summary>资产编号与列表位置可能不同。只缓存资产引用，实际索引由原版分配。</summary>
    private static class Family
    {
        internal static readonly DecisionAsset Partner = AssetManager.decisions_library.get("find_lover");
        internal static readonly DecisionAsset Visit = AssetManager.decisions_library.get("check_lover_city");
        internal static readonly DecisionAsset Reproduce = AssetManager.decisions_library.get("sexual_reproduction_try");
    }

    /// <summary>原版保存的是上次尝试的时间戳。按日长历史检查家庭决策，不更改共享资产的冷却。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.isDecisionOnCooldown))]
    private static bool FamilyDecision(Actor __instance, int pIndex, double pCooldown, ref bool __result)
    {
        if (pIndex != Family.Partner?.decision_index && pIndex != Family.Visit?.decision_index &&
            pIndex != Family.Reproduce?.decision_index) return true;
        var dates = __instance.getDecisionsCooldowns();
        if (dates[pIndex] == 0) return true;
        __result = WorldCalendar.MonthsSince(dates[pIndex]) * 5d <= pCooldown;
        if (!__result) dates[pIndex] = 0;
        return false;
    }

    /// <summary>保留约会行为序列与动画，家庭活动中的等候按日历折算。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehRandomWait), nameof(BehRandomWait.execute))]
    private static void Wait(Actor __0, BehResult __result) => Stay(__0, __result);

    /// <summary>进屋后继续使用同一家庭等候尺度。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehStayInBuildingTarget), nameof(BehStayInBuildingTarget.execute))]
    private static void Stay(Actor __0, BehResult __result)
    {
        if (__result == BehResult.Continue && __0.ai.task?.id is "sexual_reproduction_civ_go" or
            "sexual_reproduction_civ_wait" or "sexual_reproduction_civ_action")
            __0.timer_action *= TimeScales.CalendarRatio;
    }
}
