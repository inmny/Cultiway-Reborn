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

    /// <summary>跟随原版尺寸行。第一列循环密度，其余三列可分别开关。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ScrollWindow), nameof(ScrollWindow.show))]
    private static void Show(ScrollWindow __instance)
    {
        if (__instance.screen_id != "new_world_templates_2") return;
        var host = __instance.transform_content;
        if (host == null || host.Find("NaturalWonders")) return;
        var row = new GameObject("NaturalWonders", typeof(RectTransform), typeof(LayoutElement));
        row.transform.SetParent(host, false);
        UiLayout.SetSize(row.transform, 226, 51);
        var size = host.Find("SizeButton");
        row.transform.SetSiblingIndex(size ? size.GetSiblingIndex() + 1 : 0);
        var buttons = new Button[WonderField.Profiles.Length + 1];
        var details = new Button[3];
        string TextFor(string key) => ("Cultiway.Wonders." + key).Localize();
        void Refresh()
        {
            UiElements.SetButtonLabel(buttons[0], TextFor("Title") + " · " + TextFor(density[options.Density]));
            UiElements.SetButtonLabel(details[0], TextFor("Mix" + options.Complexity));
            UiElements.SetButtonLabel(details[1], TextFor("Size") + " " + options.Size);
            UiElements.SetButtonLabel(details[2], TextFor(options.Evolving ? "Living" : "Static"));
            foreach (var detail in details) detail.interactable = options.Density > 0;
            foreach (var profile in WonderField.Profiles)
            {
                int i = (int)profile.Benefit;
                bool chosen = (options.Mask & (1 << i)) != 0 && options.Density > 0;
                var button = buttons[i + 1];
                UiElements.SetButtonLabel(button, TextFor(profile.Benefit.ToString()));
                button.image.color = chosen ? new Color32(174, 255, 215, 255) : new Color32(140, 140, 145, 255);
                button.GetComponentInChildren<Text>().color = chosen ? new Color32(255, 226, 145, 255) : new Color32(146, 146, 143, 255);
            }
        }
        void Select(int slot)
        {
            if (slot == 0)
                options = new WonderOptions((options.Density + 1) % density.Length, options.Mask == 0 ? 7 : options.Mask,
                    options.Complexity, options.Size, options.Evolving);
            else
            {
                int flag = 1 << (slot - 1);
                int mask = options.Density == 0 ? flag : options.Mask ^ flag;
                options = new WonderOptions(mask == 0 ? 0 : options.Density == 0 ? 2 : options.Density, mask,
                    options.Complexity, options.Size, options.Evolving);
            }
            Refresh();
        }
        for (int i = 0; i < buttons.Length; i++)
        {
            int slot = i;
            var button = UiElements.CreateButton(row.transform, "Option" + i, "", i == 0 ? 76 : 48, 23, () => Select(slot));
            button.GetComponent<RectTransform>().anchoredPosition = new Vector2(i == 0 ? -75 : -11 + (i - 1) * 50, 13);
            button.GetComponentInChildren<Text>().fontSize = 9;
            buttons[i] = button;
        }
        for (int i = 0; i < details.Length; i++)
        {
            int index = i;
            var button = UiElements.CreateButton(row.transform, "Detail" + i, "", 73, 22, () =>
            {
                options = new WonderOptions(options.Density, options.Mask,
                    index == 0 ? (options.Complexity + 1) % 3 : options.Complexity,
                    index == 1 ? options.Size >= 96 ? 64 : options.Size + 16 : options.Size,
                    index == 2 ? !options.Evolving : options.Evolving);
                Refresh();
            });
            button.GetComponent<RectTransform>().anchoredPosition = new Vector2((i - 1) * 75, -12);
            button.GetComponentInChildren<Text>().fontSize = 9;
            details[i] = button;
        }
        Refresh();
    }
}
