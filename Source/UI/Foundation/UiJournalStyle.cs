using UnityEngine;

namespace Cultiway.UI;

/// <summary>卷册窗口统一的视觉层级。尺寸以原版画布单位计，缩放由窗口适配器处理。</summary>
internal sealed class UiJournalStyle
{
    /// <summary>外框、导航底色、正文底色。</summary>
    public readonly Color Ink = new Color32(10, 24, 30, 255), Rail = new Color32(14, 37, 43, 255),
        Paper = new Color32(20, 45, 49, 255);
    /// <summary>金属饰边、分隔线和标题。</summary>
    public readonly Color Bronze = new Color32(158, 128, 78, 255), Divider = new Color32(57, 86, 83, 255),
        Gold = new Color32(255, 216, 143, 255);
    /// <summary>主要内容、次要说明、强调文字与选中底纹。</summary>
    public readonly Color Ivory = new Color32(248, 243, 219, 255), Muted = new Color32(163, 192, 188, 255),
        Jade = new Color32(109, 237, 202, 255), Selected = new Color32(32, 93, 88, 255);
    /// <summary>生命、灵力和法力资源条。</summary>
    public readonly Color Health = new Color32(240, 108, 95, 255), Energy = new Color32(53, 208, 170, 255),
        Mana = new Color32(106, 177, 254, 255);
    /// <summary>原版题签染色、内容列表背景与导航行距。</summary>
    public readonly Color TitleTint = new Color32(96, 157, 167, 255), Row = new Color32(26, 57, 60, 255);
    public const int NavigationStep = 34, ChapterCount = 3;
    /// <summary>标题、正文及小号注释字号。</summary>
    public const int Title = 15, Body = 10, Caption = 8;
    /// <summary>主窗口边距、分栏间距、导航宽度与内容区宽度。</summary>
    public const int Margin = 12, Gap = 8, RailWidth = 88, DetailWidth = 260;
}
