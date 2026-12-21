using Cultiway.Content.SpiritVeins;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.Patch;

/// <summary>把自然奇观并入原版建图参数。设置只影响后续创建的世界。</summary>
internal static class PatchWonderSettings
{
    private static WonderOptions options = WonderOptions.Default;
    private static readonly string[] density = { "Off", "Sparse", "Normal", "Rich" };

    /// <summary>新地图拥有自己的选择快照，打开设置或读旧档不会改动已生成的地图。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(MapStats), nameof(MapStats.initNewWorld))]
    private static void Snapshot(MapStats __instance)
    {
        WonderField.Pending.Remove(__instance);
        WonderField.Pending.Add(__instance, new WonderField.Selection(options));
    }

    /// <summary>跟随原版尺寸行。只调节新地图的生成密度。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ScrollWindow), nameof(ScrollWindow.show))]
    private static void Show(ScrollWindow __instance)
    {
        if (__instance.screen_id != "new_world_templates_2") return;
        var host = __instance.transform_content;
        if (host == null || host.Find("NaturalWonders")) return;
        var row = new GameObject("NaturalWonders", typeof(RectTransform), typeof(LayoutElement));
        row.transform.SetParent(host, false);
        UiLayout.SetSize(row.transform, 226, 25);
        var size = host.Find("SizeButton");
        row.transform.SetSiblingIndex(size ? size.GetSiblingIndex() + 1 : 0);
        string TextFor(string key) => ("Cultiway.Wonders." + key).Localize();
        Button button = null;
        void Refresh() => UiElements.SetButtonLabel(button, TextFor("Title") + " · " + TextFor(density[options.Density]));
        button = UiElements.CreateButton(row.transform, "Density", "", 155, 23, () =>
        {
            options = new WonderOptions((options.Density + 1) % density.Length);
            Refresh();
        });
        button.GetComponentInChildren<Text>().fontSize = 10;
        Refresh();
    }
}
