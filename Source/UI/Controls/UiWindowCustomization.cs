using System;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>窗口外的统一个性化入口。按钮、定位和试排窗口由所有顶层卷册共用。</summary>
internal sealed class UiWindowCustomization
{
    private const float Gap = 10f;
    private readonly UiInkVolume volume;
    private readonly RectTransform host;
    private readonly RectTransform frame;
    private readonly Button button;
    private readonly Image palette;
    private readonly Image brush;
    private UiStyleDesk desk;
    private UiStyleChoice localChoice;
    private Func<UiStyleChoice> read;
    private Action<UiStyleChoice> apply;
    private Func<Actor> subject;

    internal Button Button => button;
    internal UiStyleDesk Desk => desk;
    internal RectTransform Root => desk?.Root;

    internal UiWindowCustomization(UiInkVolume volume)
    {
        this.volume = volume;
        host = volume.Outer;
        frame = volume.Frame;
        button = UiElements.CreateIconButton(host, "StyleCollection", UiIcons.CustomizePalette, 32, 30, Open, 3f);
        button.transform.SetAsLastSibling();
        palette = button.transform.Find("Icon").GetComponent<Image>();
        palette.name = "Palette";
        palette.raycastTarget = false;

        var brushObject = new GameObject("Brush", typeof(RectTransform), typeof(Image));
        brushObject.transform.SetParent(button.transform, false);
        brush = brushObject.GetComponent<Image>();
        brush.raycastTarget = false;
        UiResources.SetImage(brush, UiIcons.CustomizeBrush);
        var brushRect = brush.rectTransform;
        brushRect.anchorMin = new Vector2(1, 0);
        brushRect.anchorMax = new Vector2(1, 0);
        brushRect.pivot = new Vector2(1, 0);
        brushRect.sizeDelta = new Vector2(16, 16);
        brushRect.anchoredPosition = new Vector2(-2, 2);
        brushRect.localRotation = Quaternion.Euler(0, 0, -35);

        UiTooltip.Set(button.gameObject, "Cultiway.Style.Desk", "Cultiway.Style.Hint");
        if (button.GetComponent<TipButton>() is { } tip) tip.showOnClick = false;
        volume.Resized += Reposition;
        localChoice = UiStyleChoice.From(volume.Current);
        Configure(null, null, null);
        Reposition();
        RefreshVisual();
    }

    internal void Configure(Func<UiStyleChoice> current, Action<UiStyleChoice> changed, Func<Actor> subject)
    {
        read = current ?? (() => localChoice);
        apply = changed ?? ApplyDefault;
        this.subject = subject;
        desk ??= new UiStyleDesk(volume.Paper, () => this.subject?.Invoke() ?? UiStyleDesk.FallbackActor(), selected => apply(selected));
    }

    internal void Reposition()
    {
        if (host == null || frame == null || button == null) return;
        var rect = button.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = Vector2.zero;
        Vector3 bottomRight = frame.TransformPoint(new Vector3(frame.rect.xMax, frame.rect.yMin, 0));
        Vector3 local = host.InverseTransformPoint(bottomRight);
        rect.anchoredPosition = new Vector2(local.x + Gap, local.y);
        button.transform.SetAsLastSibling();
    }

    internal void RefreshVisual()
    {
        UiSkin skin = volume.Current.Widgets;
        UiJournal.Slice(button.image, skin.Native ? UiResources.Button : skin.Surface(UiInk.Button));
        UiResources.SetImage(palette, UiIcons.CustomizePalette);
        UiResources.SetImage(brush, UiIcons.CustomizeBrush);
    }

    private void Open() => desk.Open(read());

    private void ApplyDefault(UiStyleChoice choice)
    {
        localChoice = choice;
        choice.Save();
        volume.Apply(choice.Resolve());
        RefreshVisual();
    }
}
