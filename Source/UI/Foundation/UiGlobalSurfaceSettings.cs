using System;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.UI;

/// <summary>不属于独立窗口的全局界面使用的画风来源。</summary>
internal enum UiGlobalSurface
{
    None,
    Hud,
    MapTool,
}

/// <summary>为 HUD 和地图工具保存统一的全局画风选择。</summary>
internal static class UiGlobalSurfaceSettings
{
    private const string Prefix = "Cultiway.Journal.Global.";
    private const string HudKey = Prefix + "Hud";
    private const string MapKey = Prefix + "MapTool";

    internal static event Action Changed;

    internal static int HudIndex => Read(HudKey);
    internal static int MapToolIndex => Read(MapKey);

    internal static UiPresentation Resolve(UiGlobalSurface surface, UiPresentation fallback)
    {
        int index = surface switch
        {
            UiGlobalSurface.Hud => HudIndex,
            UiGlobalSurface.MapTool => MapToolIndex,
            _ => -1,
        };
        return index < 0 ? fallback : UiPresentations.Choices[index].Style;
    }

    internal static string Describe(int index)
    {
        if (index < 0) return "Cultiway.Style.Inherit".Localize();
        return ("Cultiway.Profile.Style." + UiPresentations.Choices[index].Key).Localize();
    }

    internal static void Cycle(UiGlobalSurface surface)
    {
        int next = Read(surface == UiGlobalSurface.Hud ? HudKey : MapKey) + 1;
        if (next >= UiPresentations.Choices.Length) next = -1;
        Set(surface, next);
    }

    internal static void Set(UiGlobalSurface surface, int index)
    {
        string key = surface == UiGlobalSurface.Hud ? HudKey : MapKey;
        PlayerPrefs.SetString(key, index < 0 ? string.Empty : UiPresentations.Choices[index].Key);
        PlayerPrefs.Save();
        UiInkVolume.RefreshGlobalSurfaces();
        Changed?.Invoke();
    }

    private static int Read(string key)
    {
        string value = PlayerPrefs.GetString(key, string.Empty);
        if (string.IsNullOrEmpty(value)) return -1;
        return Array.FindIndex(UiPresentations.Choices, entry => entry.Key == value);
    }
}
