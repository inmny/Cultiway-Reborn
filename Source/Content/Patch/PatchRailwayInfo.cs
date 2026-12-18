using Cultiway.Content.Railways;
using Cultiway.Content.UI.Railways;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>接入原版城市详情和建站谋划说明。</summary>
internal static class PatchRailwayInfo
{
    /// <summary>重复点击已在筹建的城主时，保留原来的进度。</summary>
    /// <param name="pButton">玩家选择的谋划。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(PlotsEditor), nameof(PlotsEditor.addAugmentation))]
    private static bool KeepActiveTrack(PlotButton pButton)
        => pButton.getElementAsset() != Plots.BuildTrainTrack ||
           SelectedUnit.unit?.plot?.getAsset() != Plots.BuildTrainTrack || !SelectedUnit.unit.plot.isActive();

    /// <summary>在原版提示后补充实际线路或建站条件。</summary>
    /// <param name="pButton">被点击的原版谋划按钮。</param>
    /// <param name="__result">原版是否成功发起。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(PlotsEditor), nameof(PlotsEditor.addAugmentation))]
    private static void ExplainStationFailure(PlotButton pButton, bool __result)
    {
        if (pButton.getElementAsset() == Plots.BuildTrainTrack)
        {
            var actor = SelectedUnit.unit;
            string message = __result
                ? string.Format(WindowRailwayInfo.T("TrackPlanning"), actor.city.name, actor.plot.target_city.name)
                : WindowRailwayInfo.T(RailwayProposal.Find(actor, false, out _) ?? "TerrainBlocked");
            WorldTip.showNowTop(message, false);
            return;
        }
        if (__result || pButton.getElementAsset() != Plots.BuildTrainStation) return;
        string reason = RailwayStationBuildFeedback.GetFailure(SelectedUnit.unit);
        if (reason != null) WorldTip.showNowTop(reason, false);
    }

    /// <summary>原版即使行动失败也会记为完成。这里只改铁路失败的结算，并提示手动发起的玩家。</summary>
    /// <param name="__instance">正在结算的谋划。</param>
    /// <param name="pState">原版准备记录的结果。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Plot), nameof(Plot.finishPlot))]
    private static void TrackOutcome(Plot __instance, ref PlotState pState)
    {
        if (__instance.getAsset() != Plots.BuildTrainTrack || !__instance.isActive()) return;
        __instance.data.get(RailwayProposal.FailureKey, out string reason);
        if (reason != null) pState = PlotState.Cancelled;
        if (!__instance.data.forced || reason == null && pState != PlotState.Finished) return;
        WorldTip.showNowTop(WindowRailwayInfo.T(reason ?? "TrackStarted"), false);
    }

    /// <summary>在固定建站图标的原版悬浮说明中展示当前条件和库存。</summary>
    /// <param name="pTooltip">原版悬浮说明。</param>
    /// <param name="pData">当前谋划。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(TooltipLibrary), nameof(TooltipLibrary.showPlotInEditor))]
    private static void ExplainStationConditions(Tooltip pTooltip, TooltipData pData)
    {
        if (pData.plot_asset == Plots.BuildTrainStation)
            pTooltip.addDescription("\n" + RailwayStationBuildFeedback.GetDetails(SelectedUnit.unit));
        if (pData.plot_asset == Plots.BuildTrainTrack)
        {
            string reason = RailwayProposal.Find(SelectedUnit.unit, false, out _);
            pTooltip.addDescription("\n" + WindowRailwayInfo.T(reason ?? "TrackReady"));
        }
    }

    /// <summary>每次刷新只替换当前行回调，重复打开不会叠加监听。</summary>
    /// <param name="__instance">当前城市窗口。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(CityWindow), nameof(CityWindow.showStatsRows))]
    private static void AddRailwayEntry(CityWindow __instance)
    {
        var city = __instance.meta_object;
        if (city == null) return;
        var row = __instance.showStatRow("Cultiway.Railways.CityInfo", WindowRailwayInfo.T("Open"), pIconPath: "iconBoat");
        row.on_click_value = () => WindowRailwayInfo.OpenCity(city);
    }
}
