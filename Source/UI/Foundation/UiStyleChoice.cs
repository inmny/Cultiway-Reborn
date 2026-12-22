using System;
using UnityEngine;

namespace Cultiway.UI;

/// <summary>只保存稳定的预设名。未指定的搭配随主画风切换。</summary>
internal struct UiStyleChoice
{
    private const string Prefix = "Cultiway.Journal.";
    internal int Theme, Controls, Scene, Motion;
    internal bool Compact;
    private static (string Key, UiPresentation Style)[] Options => UiPresentations.Choices;
    internal static UiStyleChoice Default => new() { Controls = -1, Scene = -1, Motion = -1 };
    internal static UiStyleChoice DefaultChoice() => Default;

    internal static UiStyleChoice From(UiPresentation presentation)
    {
        int theme = Array.FindIndex(Options, option => ReferenceEquals(option.Style.Theme, presentation.Theme));
        if (theme < 0) theme = presentation.Theme?.Native == true ? Options.Length - 1 : 0;
        return new UiStyleChoice { Theme = theme, Controls = -1, Scene = -1, Motion = -1 };
    }

    private static int Read(string id) => Array.FindIndex(Options, item => item.Key == PlayerPrefs.GetString(Prefix + id, ""));

    internal static UiStyleChoice Load() => new()
    {
        Theme = Math.Max(0, Read("Style")), Controls = Read("Controls"), Scene = Read("Scene"),
        Motion = Read("Motion"), Compact = PlayerPrefs.GetInt(Prefix + "Compact", 0) == 1
    };

    internal void Save()
    {
        PlayerPrefs.SetString(Prefix + "Style", Key(Theme));
        PlayerPrefs.SetString(Prefix + "Controls", Key(Controls));
        PlayerPrefs.SetString(Prefix + "Scene", Key(Scene));
        PlayerPrefs.SetString(Prefix + "Motion", Key(Motion));
        PlayerPrefs.SetInt(Prefix + "Compact", Compact ? 1 : 0);
        PlayerPrefs.Save();
    }

    internal static string Key(int index) => index < 0 ? "" : Options[index].Key;
    internal static int Next(int index) => index + 1 == Options.Length ? -1 : index + 1;

    internal UiPresentation Resolve()
    {
        var basis = Options[Theme].Style;
        return new UiPresentation(theme: basis.Theme,
            scene: Scene < 0 ? basis.Scene : Options[Scene].Style.Scene,
            motion: Motion < 0 ? basis.Motion : Options[Motion].Style.Motion,
            controls: Controls < 0 ? basis.Theme : Options[Controls].Style.Theme);
    }
}
