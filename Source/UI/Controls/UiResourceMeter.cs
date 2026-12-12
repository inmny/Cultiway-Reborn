using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>带名称、数值和高光刻面的共用资源条。数值使用实际量，条长限制在轨道内。</summary>
internal sealed class UiResourceMeter
{
    private readonly Text title, amount;
    private readonly RectTransform fill;
    private readonly float width;

    internal UiResourceMeter(Transform parent, float x, float y, float total)
    {
        title = UiJournal.Label(parent, "Resource", x, y, 36, 18, UiJournalStyle.Caption, UiJournal.Style.Ivory);
        amount = UiJournal.Label(parent, "Amount", x + total - 80, y, 80, 18, UiJournalStyle.Caption,
            UiJournal.Style.Ivory, TextAnchor.MiddleRight);
        width = total - 121;
        var track = UiJournal.Block(parent, "Track", x + 36, y + 5, width + 2, 8, UiJournal.Style.Ink);
        fill = UiJournal.Block(track.transform, "Fill", 1, 1, width, 6, Color.white).rectTransform;
        fill.pivot = new Vector2(0, .5f);
        fill.anchoredPosition = new Vector2(1, -4);
        var gloss = UiJournal.Block(fill, "Light", 0, 0, 0, 1, new Color(1,1,1,.36f));
        gloss.rectTransform.anchorMax = Vector2.one;
    }

    /// <summary>无上限时显示实际量，不伪造满条。</summary>
    internal void Set(string label, float value, float maximum, Color color)
    {
        title.text = label;
        amount.text = maximum > 0 ? $"{value:0} / {maximum:0}" : $"{value:0}";
        fill.GetComponent<Image>().color = color;
        fill.sizeDelta = new Vector2(maximum > 0 ? width * Mathf.Clamp01(value / maximum) : 0, 6);
    }
}
