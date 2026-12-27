using Cultiway.Content.Autonomy;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>借用原版区域登记，不再独立遍历全体生物。</summary>
internal static class PatchSettlementWatch
{
    [HarmonyPostfix, HarmonyPatch(typeof(SimObjectsZones), nameof(SimObjectsZones.addUnit))]
    private static void Observe(Actor __0, WorldTile __1) => SettlementWatch.Observe(__0, __1);
}
