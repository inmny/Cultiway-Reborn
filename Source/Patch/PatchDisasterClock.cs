using Cultiway.Const;
using HarmonyLib;
using strings;

namespace Cultiway.Patch;

/// <summary>灾害抽签跟随纪元进度。已发生的火灾、龙卷风和角色移动使用正常模拟秒。</summary>
internal static class PatchDisasterClock
{
    /// <summary>换算本次经过的时间，保留原版计时器余量和其他世界行为的节奏。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(WorldBehaviour), nameof(WorldBehaviour.update))]
    private static void Update(WorldBehaviourAsset ____asset, ref float pElapsed)
    {
        if (____asset.id == S_WorldBehaviour.disasters) pElapsed /= TimeScales.CalendarRatio;
    }
}
