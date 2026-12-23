using UnityEngine;
using UnityEngine.UI;
using Part = Cultiway.UI.UiNativeParts.Part;

namespace Cultiway.UI;

/// <summary>滑动范围、滚轮转发和拖动结束事件都随原版滑杆。只替换三层图件。</summary>
internal sealed class UiSliderFace : UiControlPart
{
    private SliderExtended slider;
    private Image rail, fill, handle, stud;

    protected override void Render()
    {
        if (slider == null)
        {
            slider = GetComponentInChildren<SliderExtended>(true);
            rail = slider.transform.Find("Background").GetComponent<Image>();
            fill = slider.fillRect.GetComponent<Image>();
            handle = slider.handleRect.GetComponent<Image>();
            stud = Clasp(slider.handleRect);
        }
        var skin = Appearance.Widgets;
        stud.enabled = !skin.Native;
        if (skin.Native)
        {
            Restore(rail, "Slider/Background");
            Restore(fill, "Slider/Fill Area/Fill");
            Restore(handle, "Slider/Handle Slide Area/Handle");
            slider.transition = UiNativeParts.Template(Part.Slider).GetComponentInChildren<SliderExtended>(true).transition;
            return;
        }
        slider.transition = Selectable.Transition.None;
        Set(rail, UiInk.Inset);
        Set(fill, UiInk.Pine);
        Set(handle, UiInk.Red);
        stud.sprite = UiResources.GetSprite(skin.Surface(UiInk.Gem));

        void Set(Image image, string part)
        {
            image.overrideSprite = null;
            image.sprite = UiResources.GetSprite(skin.Surface(part));
            image.type = Image.Type.Sliced;
            image.color = Color.white;
        }
    }

    /// <summary>实机设置和模组数值行共用固定像素的握扣。</summary>
    internal static Image Clasp(RectTransform handle)
    {
        var symbol = UiJournal.Block(handle, "Clasp", 0, 0, 11, 11, Color.white);
        symbol.rectTransform.anchorMin = symbol.rectTransform.anchorMax = Vector2.one * .5f;
        symbol.rectTransform.anchoredPosition = Vector2.zero;
        symbol.preserveAspect = true;
        return symbol;
    }

    private static void Restore(Image image, string path)
    {
        var source = UiNativeParts.Layer(Part.Slider, path);
        image.overrideSprite = null;
        image.sprite = source.sprite;
        image.type = source.type;
        image.color = source.color;
    }
}

/// <summary>搜索框沿用现有 InputField，原版在文字下增加输入槽。清空与键入复用同一个通知。</summary>
internal sealed class UiSearchFace : UiControlPart
{
    [SerializeField] private Image inset;
    [SerializeField] private Image icon;
    [SerializeField] private Sprite symbol;
    [SerializeField] private Button clear;
    private InputField input;

    internal void Bind(Image search)
    {
        icon = search;
        symbol = search.sprite;
        input = GetComponent<InputField>();
        UiJournal.Slice(input.image, UiInk.Search);
        inset = UiJournal.Block(transform, "InputBG", 0, 0, 0, 0, Color.white);
        inset.transform.SetAsFirstSibling();
        UiLayout.Stretch(inset.rectTransform, 5, 5, 4, 4);
        var close = UiJournal.Block(transform, "ClearQuery", 0, 0, 16, 16, Color.white);
        var rect = close.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(1, .5f);
        rect.anchoredPosition = new Vector2(-12, 0);
        close.preserveAspect = true;
        clear = UiJournal.Action(close, Clear);
        input.textComponent.RegisterDirtyVerticesCallback(SyncClear);
        Refresh();
    }

    private void Clear()
    {
        if (!input.IsInteractable() || input.readOnly) return;
        input.text = string.Empty;
        input.ActivateInputField();
    }

    private void SyncClear()
    {
        if (clear != null && input != null && clear.gameObject.activeSelf != (input.text.Length != 0))
            clear.gameObject.SetActive(input.text.Length != 0);
    }

    private void OnEnable() => SyncClear();

    private void OnDestroy()
    {
        if (input != null && input.textComponent != null)
            input.textComponent.UnregisterDirtyVerticesCallback(SyncClear);
    }

    protected override void Render()
    {
        if (input == null) input = GetComponent<InputField>();
        var skin = Appearance.Widgets;
        inset.enabled = skin.Native;
        if (skin.Native)
        {
            var layer = UiNativeParts.Layer(Part.Search, "InputBG");
            inset.sprite = layer.sprite;
            inset.type = layer.type;
        }
        icon.overrideSprite = null;
        icon.sprite = skin.Native && symbol == UiResources.GetSprite(UiIcons.Search)
            ? UiNativeParts.Layer(Part.Search, "InputBG/Icon").sprite : symbol;
        icon.rectTransform.sizeDelta = Vector2.one * (skin.Native ? 8 : 14);
        icon.rectTransform.anchoredPosition = new Vector2(12, 0);
        clear.image.sprite = skin.Native ? UiNativeParts.Layer(Part.Cancel, "Icon").sprite :
            UiResources.GetSprite(skin.Surface(UiInk.Folder + "close"));
        UiLayout.Stretch(input.textComponent.rectTransform, 21, 22, 1, 1);
        UiLayout.Stretch(input.placeholder.rectTransform, 21, 22, 1, 1);
        SyncClear();
    }
}

/// <summary>选色盘的内色只取业务提供的颜色。原版复用倾斜层和选中光圈。</summary>
internal sealed class UiSwatchFace : UiControlPart
{
    [SerializeField] private Image paint, seat;
    [SerializeField] private bool selected;
    [SerializeField] private RectTransform tilt;
    [SerializeField] private Image halo;

    internal static void Attach(Button button, Color color, bool selected)
    {
        var face = button.gameObject.AddComponent<UiSwatchFace>();
        face.seat = button.image;
        face.paint = button.transform.Find("Icon").GetComponent<Image>();
        face.paint.color = color;
        face.selected = selected;
        face.Refresh();
    }

    protected override void Render()
    {
        bool native = Appearance.Widgets.Native;
        if (native && tilt == null)
        {
            var original = UiNativeParts.Template(Part.Color).transform;
            tilt = Instantiate((RectTransform)original.Find("Tilt Effect"), transform, false);
            UiNativeParts.DisplayOnly(tilt);
            halo = Instantiate(original.Find("Selection").GetComponent<Image>(), transform, false);
            halo.raycastTarget = false;
            halo.transform.SetAsFirstSibling();
            UiLayout.Stretch(halo.rectTransform);
        }
        if (tilt != null)
        {
            tilt.gameObject.SetActive(native);
            halo.gameObject.SetActive(native && selected);
            if (native)
            {
                tilt.localScale = Vector3.one * (seat.rectTransform.rect.width / tilt.rect.width);
                tilt.Find("Inner").GetComponent<Image>().color = paint.color;
            }
        }
        paint.enabled = !native;
        if (native) seat.color = Color.clear;
        else UiJournal.Slice(seat, selected ? UiResources.SampleSelected : UiResources.SampleSeat);
    }
}
