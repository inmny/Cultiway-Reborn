using UnityEngine;

namespace Cultiway.UI;

/// <summary>卷册材质随窗口选定，内部章节沿用同一套纸面和控件。</summary>
internal enum UiVolume { Portrait, Rehearsal, Catalog, Register }

/// <summary>像素卷册专用图件。独立图层都按一个源像素对应一个画布单位排版。</summary>
internal static class UiInk
{
    /// <summary>图件根目录，边界随同目录的切片定义载入。</summary>
    internal const string Folder = "cultiway/ui/ink/";
    /// <summary>插画槽使用当前场景的图层，静态装饰仍能直接指定资源。</summary>
    internal const string Sky = Folder + "@sky", Foreground = Folder + "@front", Distant = Folder + "@distant";
    /// <summary>共用按键、浅槽、印章和选中笔触。</summary>
    internal const string Button = Folder + "sand", Inset = Folder + "recess", Red = Folder + "red",
        Danger = Folder + "@danger", Pine = Folder + "pine", Socket = Folder + "recess", Wash = Folder + "inkstroke", Row = Folder + "rowstroke",
        Sheet = Folder + "sheet", Seal = Folder + "seal", Gem = Folder + "gem";
    /// <summary>同一动作在原版借用不同预制体。纸本按功能选用切片。</summary>
    internal const string Action = Folder + "@action", Switch = Folder + "@switch", Toggle = Folder + "@toggle",
        Search = Folder + "@search", Tag = Folder + "@tag", Fold = Folder + "@fold", Empty = Folder + "@empty";

    /// <summary>闭合的外框按真实纸面尺寸布置，轴头超出纸边十二格。</summary>
    internal static Vector2 Size(UiVolume volume) => volume switch
    {
        UiVolume.Portrait => new Vector2(600, 324),
        UiVolume.Rehearsal or UiVolume.Catalog => new Vector2(660, 352),
        _ => new Vector2(640, 380)
    };

    /// <summary>将旧卷册的共用部件映射为纸面版本，具体玩法的图像由原提供方负责。</summary>
    internal static string Surface(string path) => path switch
    {
        UiResources.Key or UiResources.Rest => Button,
        UiResources.Choice or UiResources.SampleSeat => Inset,
        UiResources.SampleSelected => Red,
        UiResources.Back => Folder + "back",
        UiResources.Dismiss => Folder + "close",
        UiResources.Chosen => Red,
        UiResources.Inscription or UiResources.LitLeaf => Row,
        UiResources.Leaf or UiResources.Socket or UiResources.Inkwell => Inset,
        UiResources.Channel => Folder + "meter",
        UiResources.Liquid => Folder + "fill",
        UiResources.Rail => Inset,
        UiResources.Runner => Pine,
        UiResources.Clasp => Gem,
        UiResources.Rule => Folder + "rule",
        UiResources.Wash => Sheet,
        _ => path
    };

    /// <summary>只在创建或重新绑定时读取窗口主题，不改变全局主题。</summary>
    internal static bool OnPaper(Transform host) => host.GetComponentInParent<UiInkVolume>(true) is { Hud: false };
}
