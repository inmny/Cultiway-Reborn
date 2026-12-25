using Cultiway.Const;
using HarmonyLib;
using strings;

namespace Cultiway.Patch;

/// <summary>灾害与新移民抽签跟随日历。已发生的火灾、龙卷风和角色移动使用正常模拟秒。</summary>
internal static class PatchWorldCadence
{
    /// <summary>换算本次经过的时间，保留原版计时器余量和其他世界行为的节奏。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(WorldBehaviour), nameof(WorldBehaviour.update))]
    private static void Update(WorldBehaviourAsset ____asset, ref float pElapsed)
    {
        if (____asset.id is S_WorldBehaviour.disasters or "migrants") pElapsed /= TimeScales.CalendarRatio;
    }
}
