using UnityEngine;
using UnityEngine.UI;
using Part = Cultiway.UI.UiNativeParts.Part;

namespace Cultiway.UI;

/// <summary>同一按钮可从列表标题复用为普通条目。方向和开关状态随数据重新绑定。</summary>
internal sealed class UiCommandFace : UiControlPart
{
    private enum Kind { Fold, Sort, Column, Switch, Action }
    [SerializeField] private Kind kind;
    [SerializeField] private Image mark;
    [SerializeField] private Text caption;
    [SerializeField] private bool state;
    [SerializeField] private Vector2 margin;

    internal static void Switch(Button button, bool enabled) => Bind(button, Kind.Switch, enabled);
    internal static void Sort(Button button, bool descending) => Bind(button, Kind.Sort, descending);

    /// <summary>有序列保留高亮，失去排序的列复用原有页签。</summary>
    internal static void SortColumn(UiJournal.Tab tab, bool active, bool descending)
    {
        ResetRow(tab.Button);
        tab.Select(active);
        if (active) Bind(tab.Button, Kind.Column, descending);
    }

    internal static Sprite Arrow(bool down) => down ? UiResources.GetSprite("ui/Icons/iconArrowDOWN")
        : UiNativeParts.Layer(Part.Sort, "Arrow").sprite;
    internal static void Fold(Button button, bool folded) => Bind(button, Kind.Fold, folded);
    internal static void Action(Button button) => Bind(button, Kind.Action, false);

    internal static void ResetRow(Button button)
    {
        if (!button.TryGetComponent<UiCommandFace>(out var face)) return;
        face.enabled = false;
        face.mark.enabled = false;
        face.caption.rectTransform.offsetMax = face.margin;
    }

    private static void Bind(Button button, Kind kind, bool state)
    {
        if (!button.TryGetComponent<UiCommandFace>(out var face))
        {
            face = button.gameObject.AddComponent<UiCommandFace>();
            face.caption = button.GetComponentInChildren<Text>(true);
            var rect = face.caption.rectTransform;
            face.margin = rect.offsetMax;
            face.mark = UiJournal.Block(button.transform, "Indicator", 0, 0, 16, 16, Color.white);
            face.mark.preserveAspect = true;
            var anchor = face.mark.rectTransform;
            anchor.anchorMin = anchor.anchorMax = new Vector2(1, .5f);
            anchor.anchoredPosition = new Vector2(-11, 0);
        }
        face.enabled = true;
        face.kind = kind;
        face.state = state;
        face.Refresh();
    }

    protected override void Render()
    {
        if (!enabled || caption == null) return;
        bool native = Appearance.Widgets.Native;
        var surface = GetComponent<Image>();
        string key = kind switch
        {
            Kind.Column => UiInk.Red,
            Kind.Fold => UiInk.Fold,
            Kind.Sort => UiInk.Tag,
            Kind.Action => native ? UiInk.Action : UiInk.Red,
            _ => native ? UiInk.Switch : state ? UiInk.Pine : UiInk.Button
        };
        UiJournal.Slice(surface, key);
        bool dark = native || kind is Kind.Fold or Kind.Action or Kind.Column || kind == Kind.Switch && state;
        caption.color = dark ? UiJournal.Style.Ivory : UiTheme.Current.Ink.Ivory;
        mark.enabled = kind != Kind.Action;
        caption.rectTransform.offsetMax = mark.enabled ? new Vector2(-20, margin.y) : margin;
        UiJournal.Fit(caption, 7);
        if (!mark.enabled) return;
        bool down = kind == Kind.Fold ? !state : state;
        mark.sprite = kind == Kind.Switch
            ? UiResources.GetSprite(state ? UiIcons.ToggleOn : UiIcons.ToggleOff)
            : Arrow(down);
        mark.rectTransform.sizeDelta = Vector2.one * (kind == Kind.Switch ? 18 : 16);
    }
}
