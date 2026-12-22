using UnityEngine;
using UnityEngine.UI;
using Part = Cultiway.UI.UiNativeParts.Part;

namespace Cultiway.UI;

/// <summary>可调宽度与图标的资源条。共用 StatBar 负责遮罩、计数、点击重播和停用回收。</summary>
internal sealed class UiResourceMeter : UiControlPart
{
    private Text title;
    private StatBar bar;
    private Part current;
    private Image track, fill, icon;
    private Sprite originalTrack, originalFill, originalIcon, customIcon;
    private Color tint;
    private float value, maximum;

    internal static UiResourceMeter Create(Transform host, float x, float y, float width)
    {
        var root = UiJournal.Block(host, "Meter", x, y, width, 18, Color.clear);
        var meter = root.gameObject.AddComponent<UiResourceMeter>();
        meter.title = UiJournal.Label(root.transform, "Resource", 0, 0, 46, 18, UiJournalStyle.Caption, UiJournal.Style.Ivory);
        return meter;
    }

    internal void Set(string label, float amount, float max, Color color, Sprite symbol = null, Part? template = null)
    {
        value = amount;
        maximum = max;
        tint = color;
        customIcon = symbol;
        title.text = label;
        var source = template ?? (color == UiJournal.Style.Health ? Part.Health : Part.Mana);
        if (bar == null || current != source)
        {
            if (bar != null)
            {
                bar.gameObject.SetActive(false);
                Destroy(bar.gameObject);
            }
            current = source;
            bar = UiNativeParts.Meter(source, transform, 160, 15);
            icon = bar.transform.Find("Icon").GetComponent<Image>();
            icon.name = "ResourceIcon";
            track = bar.transform.Find("Background").GetComponent<Image>();
            fill = bar.bar.GetComponent<Image>();
            originalTrack = track.sprite;
            originalFill = fill.sprite;
            originalIcon = icon.sprite;
            bar.textField.fontSize = 9;
            bar.textField.resizeTextForBestFit = false;
            bar.textField.verticalOverflow = VerticalWrapMode.Overflow;
            bar.textField.horizontalOverflow = HorizontalWrapMode.Overflow;
            bar.gameObject.SetActive(true);
        }
        Refresh();
    }

    protected override void Render()
    {
        if (bar == null) return;
        var skin = Appearance.Widgets;
        var frame = bar.GetComponent<Image>();
        icon.sprite = customIcon ?? originalIcon;
        frame.sprite = skin.Native ? UiNativeParts.Template(current).GetComponent<Image>().sprite :
            UiResources.GetSprite(skin.Surface(UiInk.Folder + "meter"));
        track.sprite = skin.Native ? originalTrack : null;
        fill.sprite = skin.Native ? originalFill : UiResources.GetSprite(UiInk.Folder + "fill");
        fill.color = tint;
        Resize();
        if (maximum > 0)
            bar.setBar(Mathf.Clamp(value, 0, maximum), maximum, "/" + Mathf.RoundToInt(maximum).ToText(4), pReset: false);
        else
        {
            bar.resetTween();
            bar.textField.text = value.ToString("0.#");
        }
        UiTooltip.Set(bar.gameObject, title.text, maximum > 0 ? $"{value:0.#} / {maximum:0.#}" : value.ToString("0.#"));
    }

    private void OnRectTransformDimensionsChange()
    {
        if (bar != null) Resize();
    }

    private void Resize()
    {
        var width = ((RectTransform)transform).rect.width;
        float labelWidth = width < 120 ? 0 : 46;
        title.enabled = labelWidth > 0;
        UiJournal.Place((RectTransform)bar.transform, labelWidth, 1, width - labelWidth, 16);
    }
}
