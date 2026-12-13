using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>降低升魔仪式被单位自主发起的频率。</summary>
internal static class PatchDemonRituals
{
    /// <summary>每轮最多掷一次概率。未通过时从原版随机候选中移除升魔仪式。</summary>
    /// <param name="pPotPlots">本轮已经通过条件检查的谋划候选。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BehTryNewPlot), nameof(BehTryNewPlot.fillRandomPlots))]
    private static void FilterAutonomousRituals(ListPool<PlotAsset> pPotPlots)
    {
        bool rejected = false;
        for (int index = pPotPlots.Count - 1; index >= 0; index--)
        {
            if (!Plots.IsDemonRitual(pPotPlots[index])) continue;
            if (!rejected)
            {
                if (Randy.randomChance(Plots.AutonomousDemonRitualChance)) return;
                rejected = true;
            }
            pPotPlots.RemoveAt(index);
        }
    }
}
