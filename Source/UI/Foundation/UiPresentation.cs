using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.UI;

/// <summary>槽位使用左上角坐标。局部排版可以只重新定位其中一栏。</summary>
internal readonly struct UiPageLayout
{
    internal readonly Rect? Navigation, Stage, Details, Spread, Landscape;
    internal readonly float? Crop;

    internal UiPageLayout(Rect? navigation = null, Rect? stage = null, Rect? details = null,
        Rect? spread = null, Rect? landscape = null, float? crop = null)
    {
        Navigation = navigation;
        Stage = stage;
        Details = details;
        Spread = spread;
        Landscape = landscape;
        Crop = crop;
    }

    internal UiPageLayout Over(UiPageLayout parent) => new(Navigation ?? parent.Navigation, Stage ?? parent.Stage,
        Details ?? parent.Details, Spread ?? parent.Spread, Landscape ?? parent.Landscape, Crop ?? parent.Crop);

    internal static readonly UiPageLayout Portrait = new(new Rect(10, 277, 580, 40), new Rect(18, 8, 246, 268),
        new Rect(312, 16, UiJournalStyle.DetailWidth, 256), new Rect(0, 0, 600, 277), new Rect(6, 7, 338, 270));

    /// <summary>固定详情栏尺寸，换到竖向信息流时只重排头像、页签和正文。</summary>
    internal static readonly UiPageLayout Compact = new(new Rect(17, 21, 32, 321), new Rect(55, 13, 246, 68),
        new Rect(54, 90, UiJournalStyle.DetailWidth, 256), landscape: new Rect(51, 9, 271, 76), crop: 4);

    internal static readonly UiPageLayout Catalog = new(new Rect(19, 10, 254, 330), new Rect(281, 8, 358, 330),
        new Rect(16, 45, UiJournalStyle.DetailWidth, 256), landscape: new Rect(262, 7, 392, 270), crop: 36);

    internal static UiPageLayout Editor(Vector2 size, float editorWidth)
    {
        const float margin = UiJournalStyle.Margin, gap = UiJournalStyle.Gap;
        float width = size.x - 2 * margin - gap - editorWidth;
        float height = size.y - 2 * margin;
        return new UiPageLayout(stage: new Rect(margin, margin, width, height),
            details: new Rect(margin + width + gap, margin, editorWidth, height),
            landscape: new Rect(6, 7, width + 2 * margin - 10, 270), crop: 180);
    }
}

/// <summary>主题只接管共用界面图件与语义色。空轴表示独立边框。</summary>
internal sealed class UiSkin
{
    internal readonly string Paper, Axis;
    internal readonly bool Native;
    internal readonly float Top, ExtraHeight;
    private readonly UiSkin parent;
    private readonly Dictionary<string, string> surfaces;
    private readonly Dictionary<Color, Color> colors;

    internal UiSkin(string paper, string axis, UiSkin parent = null, Dictionary<string, string> surfaces = null,
        Dictionary<Color, Color> colors = null, bool native = false, float top = 0, float extraHeight = 0)
    {
        Paper = paper;
        Axis = axis;
        this.parent = parent;
        this.surfaces = surfaces;
        this.colors = colors;
        Native = native;
        Top = top;
        ExtraHeight = extraHeight;
    }

    internal string Surface(string key)
    {
        if (key is UiInk.Switch or UiInk.Action or UiInk.Toggle or UiInk.Tag) return Surface(UiInk.Button);
        if (key is UiInk.Search or UiInk.Empty) return Surface(UiInk.Inset);
        if (key == UiInk.Fold) return Surface(UiInk.Pine);
        if (key == UiInk.Danger) return Native ? UiResources.DestructiveButton : Surface(UiInk.Red);
        if (key == UiInk.Folder + "actor_paper" || key == UiInk.Folder + "spells_paper") return Paper;
        if (surfaces != null && surfaces.TryGetValue(key, out var path)) return path;
        return parent == null ? key : parent.Surface(key);
    }

    internal Color Letter(Color value)
    {
        if (colors != null && colors.TryGetValue(value, out var color)) return color;
        return parent?.Letter(value) ?? value;
    }
}

/// <summary>背景只声明素材与点景类型。景物速度、开窗方式可单独改变。</summary>
internal enum UiAccent { None, Birds, Stars, Embers, Mist }

internal sealed class UiScenery
{
    internal readonly string Sky, Foreground, Distant;
    internal readonly UiAccent Accent;
    internal UiScenery(string prefix, UiAccent accent, string distant = null)
    {
        Sky = prefix == null ? null : prefix + "_sky";
        Foreground = prefix == null ? null : prefix + "_front";
        Distant = distant;
        Accent = accent;
    }

    internal static readonly UiScenery Empty = new(null, UiAccent.None);
}

/// <summary>开合方向、翻页位移、景物速率与落印用同一组可选参数。</summary>
internal sealed class UiMotion
{
    internal readonly float Opening, Page, Speed, Stamp;
    internal readonly Vector2 Offset;
    internal readonly bool Unroll;
    internal UiMotion(float opening, bool unroll, Vector2 offset, float speed = 1, float page = .19f, float stamp = .27f)
    {
        Opening = opening;
        Unroll = unroll;
        Offset = offset;
        Speed = speed;
        Page = page;
        Stamp = stamp;
    }

    internal static readonly UiMotion Scroll = new(.34f, true, Vector2.right * 7);
    internal static readonly UiMotion PageTurn = new(0, false, Vector2.right * 7);
    internal static readonly UiMotion Still = new(0, false, Vector2.zero, 0, 0, 0);
}

/// <summary>空项继承。明确指定 Empty 或 Still 可关闭背景或动画。</summary>
internal readonly struct UiPresentation
{
    internal readonly UiPageLayout Layout;
    internal readonly UiSkin Theme;
    internal readonly UiScenery Scene;
    internal readonly UiMotion Motion;
    /// <summary>控件可指定独立素材及行为。未指定时沿用当前区域的主题。</summary>
    internal readonly UiSkin Controls;
    internal UiSkin Widgets => Controls ?? Theme;

    internal UiPresentation(UiPageLayout layout = default, UiSkin theme = null, UiScenery scene = null,
        UiMotion motion = null, UiSkin controls = null)
    {
        Layout = layout;
        Theme = theme;
        Scene = scene;
        Motion = motion;
        Controls = controls;
    }

    internal UiPresentation Over(UiPresentation parent) => new(Layout.Over(parent.Layout), Theme ?? parent.Theme,
        Scene ?? parent.Scene, Motion ?? parent.Motion, Controls ?? parent.Controls);
}

/// <summary>素材与动效的默认搭配。可移到任何有相应插槽的窗口。</summary>
internal static class UiPresentations
{
    private const string Ink = UiInk.Folder, Art = "cultiway/ui/styles/";
    private static readonly UiSkin Paper = new(Ink + "actor_paper", Ink + "actor_axis");
    private static readonly UiSkin Soot = new(Ink + "spells_paper", Ink + "spells_axis", Paper);
    private static readonly UiSkin Book = new(Ink + "book", null, Paper, top: -2, extraHeight: 10);
    private static readonly UiJournalStyle Text = UiTheme.Current.Ink;

    internal static readonly UiPresentation Mountain = new(theme: Paper, scene: new UiScenery(Ink + "actor", UiAccent.Birds, Ink + "spells_front"),
        motion: UiMotion.Scroll);
    internal static readonly UiPresentation Valley = new(theme: Soot, scene: new UiScenery(Ink + "spells", UiAccent.Birds),
        motion: UiMotion.Scroll);
    internal static readonly UiPresentation Register = new(theme: Book, scene: UiScenery.Empty, motion: UiMotion.PageTurn);

    internal static readonly UiPresentation Magic = new(theme: Decorated("magic", 0x282343, 0x59357e, 0x40537c, 0x625775),
        scene: new UiScenery(Art + "magic", UiAccent.Stars), motion: new UiMotion(.38f, false, Vector2.up * 5));
    internal static readonly UiPresentation Knight = new(theme: Decorated("knight", 0x222e3e, 0x892e32, 0x2c5274, 0x4e5260),
        scene: new UiScenery(Art + "knight", UiAccent.Embers), motion: new UiMotion(.28f, true, Vector2.left * 6));
    internal static readonly UiPresentation Beast = new(theme: Decorated("beast", 0x3e251d, 0x852b16, 0x554720, 0x694835),
        scene: new UiScenery(Art + "beast", UiAccent.Mist), motion: new UiMotion(.42f, false, Vector2.down * 4, .74f));

    private static Color Rgb(int value) => new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);

    private static UiSkin Decorated(string id, int body, int heading, int link, int muted)
    {
        string prefix = Art + id + "_";
        var parts = new Dictionary<string, string>();
        foreach (var part in new[] { "silk", "sand", "red", "pine", "recess", "rule", "inkstroke", "rowstroke", "back", "close", "gem", "meter" })
            parts.Add(Ink + part, prefix + part);
        parts.Add(UiInk.Sheet, prefix + "paper");
        return new UiSkin(prefix + "paper", prefix + "axis", Paper, parts, new Dictionary<Color, Color>
        {
            [Text.Ivory] = Rgb(body), [Text.Gold] = Rgb(heading), [Text.Jade] = Rgb(link), [Text.Muted] = Rgb(muted)
        });
    }

    internal static readonly UiPresentation Original = new(theme: new UiSkin(UiResources.WindowInner, null, Paper,
        new Dictionary<string, string>
        {
            [UiInk.Button] = UiResources.Button, [UiInk.Red] = "ui/tab_button_sort_selected",
            [UiInk.Pine] = UiResources.Button, [UiInk.Inset] = UiResources.WindowInner,
            [UiInk.Wash] = UiResources.WindowInner, [UiInk.Row] = UiResources.WindowInner,
            [Ink + "silk"] = UiResources.WindowInner, [Ink + "rule"] = null,
            [Ink + "meter"] = UiResources.WindowInner, [UiInk.Gem] = null
        }, new Dictionary<Color, Color>
        {
            [Text.Ivory] = Color.white, [Text.Gold] = Rgb(0xffde8a), [Text.Jade] = Rgb(0x8be7ff),
            [Text.Muted] = Rgb(0xc7d4df), [Text.Health] = Rgb(0xff9494), [Text.Divider] = Rgb(0xc2b89a)
        }, native: true), scene: UiScenery.Empty, motion: UiMotion.Still);

    /// <summary>整窗、局部选择器与图鉴共用同一套预设顺序与本地化键。</summary>
    internal static readonly (string Key, UiPresentation Style)[] Choices =
    {
        ("Xian", Mountain), ("Magic", Magic), ("Knight", Knight), ("Beast", Beast), ("Native", Original)
    };

    internal static UiPresentation Default(UiVolume volume) => volume switch
    {
        UiVolume.Portrait => new UiPresentation(UiPageLayout.Portrait).Over(Mountain),
        UiVolume.Register => Register,
        _ => new UiPresentation(UiPageLayout.Catalog).Over(Valley)
    };
}
