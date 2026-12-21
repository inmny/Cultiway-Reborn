using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>带名称、数值和高光刻面的共用资源条。数值使用实际量，条长限制在轨道内。</summary>
internal sealed class UiResourceMeter
{
    private readonly Text title, amount;
    private readonly Image fill;

    internal UiResourceMeter(Transform parent, float x, float y, float total)
    {
        bool ink = UiInk.OnPaper(parent);
        const int labelWidth = 48;
        title = UiJournal.Label(parent, "Resource", x, y, labelWidth, 18, UiJournalStyle.Caption, UiJournal.Style.Ivory);
        amount = UiJournal.Label(parent, "Amount", x + total - 80, y, 80, 18, UiJournalStyle.Caption,
            UiJournal.Style.Ivory, TextAnchor.MiddleRight);
        float width = total - labelWidth - 80;
        var track = UiJournal.Art(parent, "Track", x + labelWidth, y + 2, width, 14, UiResources.Channel);
        fill = ink ? UiJournal.Art(track.transform, "Fill", 1, 1, width - 2, 12, UiResources.Liquid)
            : UiJournal.Art(track.transform, "Fill", 9, 4, width - 18, 6, UiResources.Liquid);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    /// <summary>无上限时显示实际量，不伪造满条。</summary>
    internal void Set(string label, float value, float maximum, Color color)
    {
        title.text = label;
        amount.text = maximum > 0 ? $"{value:0} / {maximum:0}" : $"{value:0}";
        fill.color = color;
        fill.fillAmount = maximum > 0 ? Mathf.Clamp01(value / maximum) : 0;
    }
}
