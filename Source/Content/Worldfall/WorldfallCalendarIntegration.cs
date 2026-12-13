using System;
using System.Collections.Generic;
using System.Reflection;
using Cultiway.Abstract;
using Cultiway.Core;
using Cultiway.Patch;
using HarmonyLib;

namespace Cultiway.Content.Worldfall;

/// <summary>二维采用玩家日历，三维采用 Worldfall 的三十分钟昼夜和独立寿命。</summary>
internal sealed class WorldfallCalendarIntegration : ICanInit
{
    /// <summary>Worldfall 上帝视角是否正在显示三维画面。</summary>
    private static FieldInfo godView;
    /// <summary>Worldfall 是否正在附身人物。</summary>
    private static FieldInfo bodyView;
    /// <summary>获取 Worldfall 当前实例。</summary>
    private static Func<object> instance;
    /// <summary>获取 Worldfall 当前采用的世界计时倍率。</summary>
    private static Func<float> factor;

    /// <summary>通过可选模组的实际入口接入视角、计时、在线寿命和离线追赶。</summary>
    public void Init()
    {
        var lifeClock = AccessTools.TypeByName("FirstPerson.LifeClock");
        if (lifeClock == null) return;

        var mod = AccessTools.TypeByName("FirstPerson.WorldBoxMod");
        var pace = AccessTools.TypeByName("FirstPerson.WorldPace");
        godView = AccessTools.Field(AccessTools.TypeByName("FirstPerson.GodView"), "Active");
        bodyView = AccessTools.Field(mod, "_active");
        instance = (Func<object>)Delegate.CreateDelegate(typeof(Func<object>), AccessTools.PropertyGetter(mod, "Instance"));
        factor = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), AccessTools.PropertyGetter(pace, "Factor"));
        WorldCalendar.ExternalTimeScale = ExternalScale;

        var harmony = new Harmony("inmny.cultiway.worldfall.calendar");
        Install(harmony, AccessTools.Method(pace, "Wanted"), nameof(Wanted));
        Install(harmony, AccessTools.Method(pace, "LivesOf"), nameof(Lives));
        Install(harmony, AccessTools.Method(pace, "UpdateWorldTime"), nameof(AdvanceTime));
        if (AccessTools.TypeByName("FirstPerson.FrameGuard") is { } frameGuard &&
            AccessTools.Method(frameGuard, "WatchClock", new[] { typeof(MapBox) }) is { } watchClock)
            Install(harmony, watchClock, nameof(WatchClock));
        Install(harmony, AccessTools.Method(lifeClock, "Tick"), nameof(LifeTick));
        Install(harmony, AccessTools.Method(lifeClock, "Pass"), nameof(LifeTick));
        var ageing = AccessTools.TypeByName("FirstPerson.Core.Ageing");
        Install(harmony, AccessTools.Method(ageing, "Rate", new[] { typeof(int), typeof(int) }), nameof(LifeRate));
        Install(harmony, AccessTools.Method(ageing, "Rate", new[] { typeof(int), typeof(int), typeof(double) }), nameof(LifeRate));
        var catchUp = AccessTools.TypeByName("FirstPerson.WorldLand.WfCatchUp");
        Install(harmony, AccessTools.Method(catchUp, "ExtraYears"), nameof(ExtraYears));
    }

    /// <summary>为已核对过的 Worldfall 方法安装前置处理。</summary>
    /// <param name="harmony">本次对接使用的补丁组。</param>
    /// <param name="method">Worldfall 原方法。</param>
    /// <param name="prefix">当前类中对应的处理方法。</param>
    private static void Install(Harmony harmony, MethodInfo method, string prefix) =>
        harmony.Patch(method, prefix: new HarmonyMethod(typeof(WorldfallCalendarIntegration), prefix));

    /// <summary>三维上帝视角和附身视角共用 Worldfall 时钟。</summary>
    private static bool In3D => (bool)godView.GetValue(null) || instance() is { } mod && (bool)bodyView.GetValue(mod);

    /// <summary>只向统一计时入口提供三维的动作倍率；二维直接按动作秒计时。</summary>
    private static float? ExternalScale() => In3D ? factor() : null;

    /// <summary>三维一天三十分钟；二维不再受到 Worldfall 减速影响。</summary>
    /// <param name="__result">Worldfall 基础世界计时倍率。</param>
    private static bool Wanted(ref float __result) { __result = In3D ? 5f / 1800f : 1f; return false; }

    /// <summary>二维采用 Worldfall 的自然年龄档，关闭对怀孕等生命周期的独立加速。</summary>
    /// <param name="__result">Worldfall 寿命档位。</param>
    private static bool Lives(ref int __result)
    { if (In3D) return true; __result = 3; return false; }

    /// <summary>直接挂接原版方法的 Worldfall 调用也使用同一个日历入口。</summary>
    /// <param name="__0">当前世界资料。</param>
    /// <param name="__1">本次动作秒。</param>
    private static bool AdvanceTime(MapStats __0, float __1)
    { WorldCalendar.AdvanceTime(__0, __1); return false; }

    /// <summary>在地图和灵脉准备期间重置停走计时，准备完成后继续原有监测。</summary>
    /// <param name="__0">当前世界。</param>
    /// <param name="____seenTime">上次记录的世界时间。</param>
    /// <param name="____stillSince">时钟开始停走的现实时间。</param>
    /// <param name="____stillTold">是否已经报告这次停走。</param>
    private static bool WatchClock(MapBox __0, ref double ____seenTime, ref float ____stillSince, ref bool ____stillTold)
    {
        if (!SmoothLoader.isLoading() && !PatchFramePriorityScheduler.IsWorldInitializationPending()) return true;
        ____seenTime = __0.map_stats?.world_time ?? 0d;
        ____stillSince = -1f;
        ____stillTold = false;
        return false;
    }

    /// <summary>二维不执行额外增龄；持续更新采样起点，避免返回三维时补算二维经过的时间。</summary>
    /// <param name="____last">Worldfall 上次采样的原始世界秒。</param>
    /// <param name="____sweeping">是否还有尚未处理的增龄名单。</param>
    /// <param name="____sweep">正在分帧处理的人物名单。</param>
    private static bool LifeTick(ref double ____last, ref bool ____sweeping, List<Actor> ____sweep)
    {
        if (In3D) return true;
        ____last = World.world?.getCurWorldTime() ?? double.NaN;
        if (____sweeping) { ____sweeping = false; ____sweep.Clear(); }
        return false;
    }

    /// <summary>二维离线寿命记录只累计自然时间，返回三维时不会把这段时间再乘寿命倍率。</summary>
    /// <param name="__result">Worldfall 采用的寿命倍率。</param>
    private static bool LifeRate(ref double __result)
    { if (In3D) return true; __result = 1d; return false; }

    /// <summary>二维离线追赶不另加寿命年龄，三维保留 Worldfall 原有规则。</summary>
    /// <param name="__result">应额外加入的年数。</param>
    private static bool ExtraYears(ref int __result)
    {
        if (In3D) return true;
        __result = 0;
        return false;
    }
}
