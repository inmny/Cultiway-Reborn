using UnityEngine;

namespace Cultiway.UI;

/// <summary>卷册窗口统一的视觉层级。尺寸以原版画布单位计，缩放由窗口适配器处理。</summary>
internal sealed class UiJournalStyle
{
    /// <summary>禁用状态、分隔线和题签。</summary>
    public readonly Color Divider = new Color32(94, 117, 111, 255),
        Gold = new Color32(255, 219, 147, 255);
    /// <summary>主要内容、次要说明、强调文字与选中底纹。</summary>
    public readonly Color Ivory = new Color32(248, 243, 219, 255), Muted = new Color32(163, 192, 188, 255),
        Jade = new Color32(109, 237, 202, 255), Selected = new Color32(32, 93, 88, 255);
    /// <summary>生命、灵力和法力资源条。</summary>
    public readonly Color Health = new Color32(240, 108, 95, 255), Energy = new Color32(53, 208, 170, 255),
        Mana = new Color32(106, 177, 254, 255);
    /// <summary>列表承托色保留少量底画，避免盖住整幅山水。</summary>
    public readonly Color Row = new Color32(24, 60, 61, 207), Dusk = new Color32(3, 17, 30, 169);
    /// <summary>主导航行距及每排页签数量。</summary>
    public const int NavigationStep = 34, ChapterCount = 3;
    /// <summary>标题、正文及小号注释字号。</summary>
    public const int Title = 15, Body = 10, Caption = 8;
    /// <summary>主窗口边距、分栏间距、导航宽度与内容区宽度。</summary>
    public const int Margin = 12, Gap = 8, RailWidth = 94, DetailWidth = 260;
}
