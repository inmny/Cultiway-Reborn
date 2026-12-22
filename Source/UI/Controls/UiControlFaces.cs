using UnityEngine;
using UnityEngine.UI;
using Part = Cultiway.UI.UiNativeParts.Part;

namespace Cultiway.UI;

/// <summary>实际按钮保留输入、快捷键与回调。原版横签用自己的选择逻辑，侧签借用原分页组合。</summary>
internal sealed class UiTabFace : UiControlPart
{
    private Image surface, symbol;
    private Text label;
    private TabToggle filter;
    private RectTransform side;
    private bool selected, vertical;

    internal void Bind(Image image, Image icon, Text text, bool active, bool upright)
    {
        surface = image;
        symbol = icon;
        label = text;
        selected = active;
        vertical = upright;
        Refresh();
    }

    protected override void Render()
    {
        bool native = Appearance.Widgets.Native;
        if (!native && (side != null || filter != null))
            UiJournal.Slice(surface, selected ? UiResources.Chosen : UiResources.Rest);
        if (vertical && native && side == null)
        {
            side = UiNativeParts.Copy(Part.SideTab, transform);
            side.GetComponent<DragOrderElement>().enabled = false;
            DestroyImmediate(side.GetComponent<WindowMetaTab>());
            Prepare(side);
        }
        if (!vertical && native && filter == null)
        {
            var rect = UiNativeParts.Copy(Part.Filter, transform);
            filter = rect.GetComponentInChildren<TabToggle>(true);
            DestroyImmediate(filter.GetComponent<PowerButton>());
            Prepare(rect);
        }
        if (side != null)
        {
            side.gameObject.SetActive(vertical && native);
            if (vertical && native)
            {
                side.GetComponent<Image>().sprite = UiResources.GetSprite(selected
                    ? "ui/tab_button_vertical_selected" : "ui/tab_button_vertical");
                var icon = side.Find("Icon").GetComponent<Image>();
                icon.sprite = symbol?.sprite;
                icon.enabled = icon.sprite != null;
                icon.rectTransform.sizeDelta = Vector2.one * 19;
            }
        }
        if (filter != null)
        {
            filter.transform.parent.gameObject.SetActive(!vertical && native);
            if (native && !vertical)
            {
                if (selected) filter.select();
                else filter.unselect();
                filter.icon.enabled = false;
            }
        }
        if (native)
        {
            Image face = vertical ? side.GetComponent<Image>() : filter.background;
            surface.sprite = face.sprite;
            surface.type = face.type;
            face.enabled = false;
        }
        surface.color = Color.white;
        if (symbol != null)
        {
            symbol.enabled = !(native && vertical);
            symbol.rectTransform.anchoredPosition = vertical
                ? new Vector2(surface.rectTransform.rect.width / 2, -surface.rectTransform.rect.height / 2)
                : new Vector2(14.5f, -surface.rectTransform.rect.height / 2);
            bool available = surface.GetComponent<Button>().interactable;
            symbol.color = new Color(1, 1, 1, !available ? .3f : native && !selected ? .55f : 1);
        }
        label.enabled = !vertical;
    }

    private static void Prepare(RectTransform rect)
    {
        UiNativeParts.DisplayOnly(rect);
        rect.SetAsFirstSibling();
        UiLayout.Stretch(rect);
        // 业务层始终持有唯一标题。旧回调按子级取字时也必须命中同一份文字。
        foreach (var text in rect.GetComponentsInChildren<Text>(true)) DestroyImmediate(text.gameObject);
    }
}

/// <summary>图标槽使用实际图标与原版 TiltEffect。业务按钮、拖动和提示留在原来的宿主。</summary>
internal sealed class UiIconSeat : UiControlPart
{
    private Image socket, icon, picture;
    private RectTransform tilt;
    private bool selected, row;
    private Part kind;
    private bool locked, favorite;

    internal static UiIconSeat Attach(Image socket, Image icon, Part kind = Part.Trait)
    {
        var seat = socket.gameObject.AddComponent<UiIconSeat>();
        seat.socket = socket;
        seat.icon = icon;
        seat.kind = kind;
        return seat;
    }

    internal void Clear()
    {
        icon.sprite = null;
        if (picture != null) picture.sprite = null;
    }

    internal void Set(Sprite sprite, bool active = false, bool inRow = false, bool isLocked = false, bool isFavorite = false)
    {
        icon.sprite = sprite;
        icon.enabled = sprite != null;
        selected = active;
        row = inRow;
        locked = isLocked;
        favorite = isFavorite;
        Refresh();
    }

    protected override void Render()
    {
        if (icon == null) return;
        var skin = Appearance.Widgets;
        bool native = skin.Native;
        if ((native || locked || favorite) && tilt == null)
        {
            tilt = UiNativeParts.Copy(kind, icon.transform);
            UiNativeParts.DisplayOnly(tilt);
            picture = tilt.Find("icon").GetComponent<Image>();
            tilt.Find("outline").gameObject.SetActive(false);
        }
        bool useTilt = native || locked || favorite;
        if (tilt != null)
        {
            tilt.gameObject.SetActive(useTilt && icon.sprite != null);
            UiLayout.Stretch(tilt);
            picture.sprite = icon.sprite;
            picture.preserveAspect = true;
            UiLayout.Stretch(picture.rectTransform);
            tilt.Find("locked_bg").gameObject.SetActive(locked);
            var star = tilt.Find("favorited");
            if (star != null) star.gameObject.SetActive(favorite);
        }
        icon.color = useTilt ? Color.clear : Color.white;
        socket.enabled = !row;
        socket.sprite = UiResources.GetSprite(skin.Surface(selected ? UiInk.Pine : UiInk.Inset));
        socket.color = native && !selected ? Color.clear : Color.white;
        socket.type = Image.Type.Sliced;
    }
}

/// <summary>原版键值行的文字与跳转从业务控件读入，重用名称、数值、奇偶行、悬停与触屏行为。</summary>
internal sealed class UiFactRow : UiControlPart
{
    private Text key, data;
    private KeyValueField native;
    private int order;
    private Color odd, even;

    internal static UiFactRow Attach(RectTransform host, Text label, Text value, int index)
    {
        var row = host.gameObject.AddComponent<UiFactRow>();
        row.key = label;
        row.data = value;
        row.order = index;
        return row;
    }

    private void OnEnable()
    {
        if (native != null) Connect();
    }

    private void Connect()
    {
        native.on_click_value = () =>
        {
            if (data.raycastTarget && data.TryGetComponent<Button>(out var action) && action.interactable)
                action.onClick.Invoke();
        };
        native.on_hover_value = () =>
        {
            if (data.TryGetComponent<TipButton>(out var tip)) tip.showTooltipDefault();
        };
    }

    protected override void Render()
    {
        bool original = Appearance.Widgets.Native;
        if (original && native == null)
        {
            var rect = UiNativeParts.Copy(Part.Stat, transform);
            UiLayout.Stretch(rect);
            native = rect.GetComponent<KeyValueField>();
            foreach (var local in rect.GetComponentsInChildren<LocalizedText>(true)) local.enabled = false;
            native.icon.gameObject.SetActive(false);
            native.icon_secondary.gameObject.SetActive(false);
            native.auto_odd_even_coloring = false;
            odd = native.odd_color;
            even = native.even_color;
            native.name_text.font = native.value.font = UiTheme.Current.Font;
            UiJournal.Fit(native.value, 7);
        }
        key.enabled = data.enabled = !original;
        if (native == null) return;
        native.gameObject.SetActive(original);
        if (!original) return;
        native.name_text.text = key.text;
        native.value.text = data.text;
        native.name_text.color = UiJournal.Style.Ivory;
        native.value.color = data.raycastTarget ? UiJournal.Style.Jade : UiJournal.Style.Gold;
        native.odd_color = Appearance.Theme.Native ? odd : Color.white;
        native.even_color = Appearance.Theme.Native ? even : new Color32(213, 213, 213, 255);
        native.checkOddEvenColor(order);
        Connect();
    }
}
