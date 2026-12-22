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
    /// <summary>宣纸以深墨排字，朱砂和青碧分别标明标题与可追查的资料。</summary>
    internal UiJournalStyle(bool paper = false)
    {
        if (!paper) return;
        Ivory = new Color32(35, 49, 43, 255);
        Gold = new Color32(139, 51, 30, 255);
        Muted = new Color32(101, 86, 63, 255);
        Jade = new Color32(23, 93, 80, 255);
        Divider = new Color32(173, 139, 90, 255);
        Health = new Color32(176, 62, 36, 255);
        Energy = new Color32(49, 132, 115, 255);
        Mana = new Color32(53, 112, 146, 255);
    }

    /// <summary>跨卷共用的旧页面颜色按角色转为纸面墨色。</summary>
    internal Color OnPaper(Color original)
    {
        var ink = UiTheme.Current.Ink;
        var palette = UiTheme.Current.Palette;
        if (original == palette.MutedText) return ink.Muted;
        if (original == palette.Success || original == palette.AccentText) return ink.Jade;
        if (original == palette.Error || original == palette.Warning) return ink.Gold;
        if (original == Gold) return ink.Gold;
        if (original == Ivory || original == Color.white) return ink.Ivory;
        if (original == Muted) return ink.Muted;
        if (original == Jade) return ink.Jade;
        if (original == Divider) return ink.Divider;
        return original;
    }

    /// <summary>主导航行距及每排页签数量。</summary>
    public const int NavigationStep = 34, ChapterCount = 3;
    /// <summary>标题、正文及小号注释字号。</summary>
    public const int Title = 15, Body = 10, Caption = 8;
    /// <summary>主窗口边距、分栏间距、导航宽度与内容区宽度。</summary>
    public const int Margin = 12, Gap = 8, RailWidth = 94, DetailWidth = 260;
}
