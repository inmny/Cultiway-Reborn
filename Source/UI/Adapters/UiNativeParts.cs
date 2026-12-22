using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cultiway.UI;

/// <summary>从原版资源取完整子树。缓存只持有未实例化的资源，副本的生命周期跟随宿主。</summary>
internal static class UiNativeParts
{
    internal enum Part
    {
        Health, Mana, Stamina, ShortHealth, Avatar, Stat, Value, Title, SideTab, Filter, Trait, Equipment, Action,
        Switch, Slider, Search, Sort, Fold, Toggle, Tag, Color, Cancel, Empty, Kingdom
    }

    private const string Content = "Background/Scroll View/Viewport/Content/";
    private const string Bars = Content + "content_happiness_hunger/bar_container/";
    private static readonly Dictionary<Part, GameObject> originals = new();

    internal static (string Resource, string Child) Source(Part part) => part switch
    {
        Part.Health => ("windows/unit", Content + "content_health_bar/HealthBar"),
        Part.Mana => ("windows/unit", Bars + "Mana"),
        Part.Stamina => ("windows/unit", Bars + "Stamina"),
        Part.ShortHealth => ("ui/PossessionUI", "Inner/Character Panel/Icons/HealthBar"),
        Part.Avatar => ("ui/UnitAvatarElement", null),
        Part.Stat => ("ui/KeyValueFieldStats", null),
        Part.Value => ("ui/IconValue", null),
        Part.Title => ("ui/tab_title_container_counting", null),
        Part.SideTab => ("ui/WindowMetaTabButton", null),
        Part.Filter => ("ui/TabToggleGeneric", null),
        Part.Trait => ("ui/unit_window_elements/ActorTraitButton", "TiltEffect"),
        Part.Equipment => ("ui/EquipmentButton", "TiltEffect"),
        Part.Action => ("ui/PrefabWorldBoxButton", null),
        Part.Switch => (UiResources.SettingButtonPrefab, "OptionArea/Switch"),
        Part.Slider => (UiResources.SettingButtonPrefab, "SliderArea"),
        Part.Search => ("windows/actor_asset", Content + "FieldsList/SearchField"),
        Part.Sort => ("ui/SortButtonGeneric", null),
        Part.Fold => ("ui/UnfoldButton", "Background"),
        Part.Toggle => ("ui/ToggleButton", null),
        Part.Tag => ("ui/MapTagButton", null),
        Part.Color => ("ui/ColorElement", null),
        Part.Cancel => ("ui/CancelButton", null),
        Part.Kingdom => ("ui/PrefabBannerKingdom", null),
        Part.Empty => ("ui/list_window_list", "No Items/InnerBG"),
        _ => throw new ArgumentOutOfRangeException(nameof(part))
    };

    internal static GameObject Template(Part part, bool required = true)
    {
        if (originals.TryGetValue(part, out var template) && template != null) return template;
        var (path, child) = Source(part);
        template = Resources.Load<GameObject>(path);
        if (template != null && child != null) template = template.transform.Find(child)?.gameObject;
        if (template == null && !required) return null;
        if (template == null) throw new InvalidOperationException($"原版组件缺失 {path}/{child}");
        originals[part] = template;
        return template;
    }

    /// <summary>窗口只取得自己的实例。绑定之前保持隐藏，防止原生神力、拖动或旧文字先行注册。</summary>
    internal static RectTransform Copy(Part part, Transform parent)
    {
        var clone = Object.Instantiate(Template(part), ModClass.I.PrefabLibrary, false);
        clone.SetActive(false);
        var rect = (RectTransform)clone.transform;
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        return rect;
    }

    /// <summary>借用显示层时输入归还宿主。保留原版阴影、倾斜、文字布局与遮罩。</summary>
    internal static void DisplayOnly(RectTransform rect)
    {
        foreach (var graphic in rect.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        foreach (var tip in rect.GetComponentsInChildren<TipButton>(true)) tip.enabled = false;
        foreach (var text in rect.GetComponentsInChildren<LocalizedText>(true)) text.enabled = false;
    }

    /// <summary>只借原件的图层。按钮和输入框继续由宿主处理焦点、快捷键及业务回调。</summary>
    internal static Image Layer(Part part, string child = null)
    {
        var root = Template(part).transform;
        return (child == null ? root : root.Find(child)).GetComponent<Image>();
    }

    internal static StatBar Meter(Part part, Transform host, float width, float height)
    {
        var rect = Copy(part, host);
        var bar = rect.GetComponent<StatBar>();
        UiJournal.Place(rect, 0, 0, width, height);
        bar.textField.font = UiTheme.Current.Font;
        return bar;
    }
}
