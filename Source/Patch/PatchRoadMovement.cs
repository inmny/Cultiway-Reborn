using System.Collections.Generic;
using System.Reflection;
using Cultiway.Core.Pathfinding;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>走进或离开道路时立即重算步速。</summary>
[HarmonyPatch]
internal static class PatchRoadMovement
{
    /// <summary>短路由逐格移动切换地表，远距离直走由当前位置检查切换。</summary>
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Actor), nameof(Actor.moveTo), new[] { typeof(WorldTile) });
        yield return AccessTools.Method(typeof(Actor), nameof(Actor.findCurrentTile));
    }

    /// <summary>记住移动前的路面速度。</summary>
    /// <param name="__instance">当前移动的单位。</param>
    /// <param name="__state">上一步的道路倍率。</param>
    private static void Prefix(Actor __instance, out float __state)
    {
        __state = RoadTravelSpeed.SurfaceMultiplier(__instance.current_tile?.Type);
    }

    /// <summary>倍率变化时立即刷新原版速度缓存。</summary>
    /// <param name="__instance">当前移动的单位。</param>
    /// <param name="__state">移动前的道路倍率。</param>
    private static void Postfix(Actor __instance, float __state)
    {
        RoadTravelSpeed.RefreshAfterStep(__instance, __state);
    }
}
