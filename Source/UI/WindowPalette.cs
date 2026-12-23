using NeoModLoader.api;
using UnityEngine;

namespace Cultiway.UI;

/// <summary>底栏入口使用游戏窗口管理返回与关闭；试排面板也可独立覆盖当前窗口。</summary>
public sealed class WindowPalette : AbstractWideWindow<WindowPalette>
{
    internal const string Id = "Cultiway.UI.Palette";

    protected override void Init()
    {
        var context = UiWindowContext.Bind(BackgroundTransform);
        UiWideWindowFit.Attach(context.Background);
        context.ApplyJournalFrame(false);
    }

    public override void OnNormalEnable() => UiPalettePanel.Open(null, true, (RectTransform)BackgroundTransform);
    public override void OnNormalDisable() => UiPalettePanel.Close();
}
