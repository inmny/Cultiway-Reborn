using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>在原版窗口实例上装帧。内容继续由游戏布局、着色和回收。</summary>
internal sealed class UiGameWindow
{
    private readonly UiStyleHost host;
    private readonly UiWindowContext context;
    private readonly RectTransform frame;
    private readonly Image paper, well, left, right;
    private readonly Dictionary<Image, UiGameSurface> surfaces = new();
    private readonly List<Image> images = new();
    private readonly Vector3 initialScale;
    private readonly Text title;
    private bool originalTitle;
    private bool active;
    private int level;
    private UiSkin controls;
    private WindowMetaTabButtonsContainer tabs;
    private UiListWatcher watcher;
    private readonly RectTransform view;
    private readonly Vector2 originalView;
    private readonly List<Image> retired = new();
    private bool scheduled;

    /// <summary>原版分页可能在回调之后挂入行，合并到下一次布局结束时处理。</summary>
    private void Schedule()
    {
        if (scheduled) return;
        scheduled = true;
        Canvas.willRenderCanvases += AfterLayout;
    }

    private void AfterLayout()
    {
        Canvas.willRenderCanvases -= AfterLayout;
        scheduled = false;
        if (host && host.isActiveAndEnabled) BindControls();
    }

    internal static UiGameWindow Attach(UiStyleHost host)
    {
        var context = UiWindowContext.Inspect(host.Frame);
        return context == null ? null : new UiGameWindow(host, context);
    }

    private UiGameWindow(UiStyleHost owner, UiWindowContext window)
    {
        host = owner;
        context = window;
        frame = owner.Frame;
        initialScale = host.Window.transform.localScale;
        view = context.OriginalScrollView as RectTransform;
        originalView = view.sizeDelta;
        title = frame.Find("Title").GetComponent<Text>();
        paper = UiJournal.Block(frame, "Binding", 0, 0, 0, 0, Color.white);
        UiLayout.Stretch(paper.rectTransform);
        paper.transform.SetAsFirstSibling();
        left = UiInkVolume.Axis(paper.rectTransform, false);
        right = UiInkVolume.Axis(paper.rectTransform, true);
        // 原版正文有动态亮字、国色和势力纹章，松墨内衬提供稳定的深底。
        well = UiJournal.Block(paper.transform, "Lining", 0, 0, 0, 0, Color.white);
        UiLayout.Stretch(well.rectTransform, 8, 8, 7, 7);
        paper.gameObject.SetActive(false);
    }

    internal void Apply(UiStyleChoice choice)
    {
        level = UiStyleHost.Level(choice);
        if (level == 0) { Restore(); return; }
        var look = choice.Compose(UiPresentations.Mountain);
        var skin = look.Theme;
        controls = look.Widgets;
        if (skin.Native && (level < 2 || controls.Native)) { Restore(); return; }
        if (!active) originalTitle = title.enabled;
        active = true;
        paper.gameObject.SetActive(!skin.Native);
        // 名称由原版的可编辑栏展示时，留出标题位置供原控件使用。
        bool hasTitle = originalTitle && title.gameObject.activeSelf && !string.IsNullOrWhiteSpace(title.text);
        context.ApplyJournalFrame(hasTitle, skin);
        if (!skin.Native)
        {
            UiJournal.Slice(paper, skin.Paper);
            paper.color = new Color(1, 1, 1, choice.Percent("Opacity") / 100f);
            UiJournal.Slice(well, skin.Surface(UiInk.Pine));
            UiJournal.Slice(left, skin.Axis);
            UiJournal.Slice(right, skin.Axis);
        }
        // 居中的定宽卷允许把视口边缘收进轴内。保持正文宽度和滚动坐标。
        if (view.anchorMin == view.anchorMax && originalView.x > 0)
        {
            float content = host.Window.transform_content ? host.Window.transform_content.rect.width : originalView.x;
            float width = Mathf.Max(content + 2, frame.rect.width - 24);
            view.sizeDelta = level == 4 ? new Vector2(Mathf.Min(originalView.x, width), originalView.y) : originalView;
        }
        float unit = host.Window.transform.parent.lossyScale.x;
        float fit = Mathf.Min((Screen.height - 20) / (unit * (frame.rect.height + 52)),
            (Screen.width - 40) / (unit * (frame.rect.width + 144)));
        float scale = choice.Percent("Scale") / 100f;
        if (level == 4 && choice["Scale"] == "") scale = 1.15f;
        host.Window.transform.localScale = initialScale * Mathf.Min(scale, fit);
        if (level < 2 || controls.Native) { ReleaseControls(); return; }
        if (watcher == null && host.Window.transform_content)
        {
            var content = host.Window.transform_content;
            watcher = content.GetComponent<UiListWatcher>() ?? content.gameObject.AddComponent<UiListWatcher>();
            watcher.Changed = Schedule;
        }
        if (tabs == null && host.Window.tabs != null)
        {
            tabs = host.Window.tabs;
            tabs.addTabShowCallback(OnPage);
        }
        BindControls();
    }

    private void OnPage(WindowMetaTab page)
    {
        if (active && host.isActiveAndEnabled) Schedule();
    }

    /// <summary>检查当前窗口的已创建图层。动态列表换页、增删条目后复用已登记的图件。</summary>
    private void BindControls()
    {
        if (!active || level < 2 || controls.Native) return;
        foreach (var item in surfaces.Keys)
            if (item == null || !item.transform.IsChildOf(host.Window.transform))
                retired.Add(item);
        foreach (var item in retired)
        {
            surfaces[item].Release();
            surfaces.Remove(item);
        }
        retired.Clear();
        host.Window.GetComponentsInChildren(true, images);
        foreach (var item in images)
        {
            if (item == null || item.sprite == null || item.transform.IsChildOf(paper.transform) ||
                item.GetComponentInParent<UiInkVolume>(true)) continue;
            if (surfaces.TryGetValue(item, out var bound)) bound.Apply(controls, level);
            else if (item.overrideSprite == item.sprite && UiGameSurface.Part(item.sprite.name, level) != null)
            {
                var entry = new UiGameSurface(item);
                surfaces.Add(item, entry);
                entry.Apply(controls, level);
            }
        }
        images.Clear();
    }

    private void ReleaseControls()
    {
        if (scheduled) Canvas.willRenderCanvases -= AfterLayout;
        scheduled = false;
        if (watcher != null) watcher.Changed = null;
        watcher = null;
        if (tabs != null) tabs.removeTabShowCallback(OnPage);
        tabs = null;
        foreach (var part in surfaces.Values) part.Release();
        surfaces.Clear();
    }

    internal void Restore()
    {
        if (!active) return;
        active = false;
        ReleaseControls();
        context.ApplyJournalFrame(originalTitle, UiPresentations.Original.Theme);
        if (view) view.sizeDelta = originalView;
        host.Window.transform.localScale = initialScale;
        paper.gameObject.SetActive(false);
    }
}

/// <summary>关注内容容器的行变化，复用时无需逐帧查找。</summary>
internal sealed class UiListWatcher : MonoBehaviour
{
    internal Action Changed;
    private void OnTransformChildrenChanged() => Changed?.Invoke();
}

/// <summary>按原始素材用途借用表面，实际图标、填充、选中信号、颜色与交互均由原控件持有。</summary>
internal sealed class UiGameSurface
{
    private readonly Image image;
    private Image.Type type;
    private Sprite applied;
    private UiSkin skin;
    private int level;
    private bool changing;
    private readonly Slider slider;
    private readonly bool thumb;
    private Image stud;

    internal UiGameSurface(Image item)
    {
        image = item;
        slider = item.GetComponentInParent<Slider>(true);
        thumb = slider && item.rectTransform == slider.handleRect;
        type = item.type;
        item.RegisterDirtyVerticesCallback(Refresh);
    }

    internal static string Part(string name, int level) => name switch
    {
        "tab_button_vertical_selected" or "tab_button_sort_selected" => UiInk.Red,
        "tab_button_vertical" or "tab_button_vertical_right" or "tab_button_sort" => UiInk.Button,
        "special_buttonRed" or "special_buttonRed_insides" => UiInk.Red,
        "special_buttonGray" or "windowNamePlate" or "darkInputFieldEmpty" or "windowNameEdit" => UiInk.Pine,
        "ScrollBar_Handle_gray" => UiInk.Button,
        "windowBar" when level >= 3 => UiInk.Folder + "meter",
        "windowInnerSliced" or "windowInnerSlicedRound" or "windowInnerSlicedSmall"
            or "background_tab_content" when level >= 3 => UiInk.Pine,
        _ => null
    };

    internal void Apply(UiSkin value, int depth)
    {
        skin = value;
        level = depth;
        Refresh();
    }

    private void Refresh()
    {
        if (changing || !image) return;
        if (image.overrideSprite != applied && image.overrideSprite != image.sprite) return;
        string path = image.sprite != null ? Part(image.sprite.name, level) : null;
        if (slider && path != null)
        {
            if (slider.fillRect == image.rectTransform) path = UiInk.Pine;
            else if (!thumb) path = UiInk.Inset;
        }
        if (thumb && path != null)
        {
            if (!stud) stud = UiSliderFace.Clasp(image.rectTransform);
            stud.sprite = UiResources.GetSprite(skin.Surface(UiInk.Gem));
        }
        if (stud) stud.enabled = path != null;
        Sprite next = path == null ? null : UiResources.GetSprite(skin.Surface(path));
        if (next == applied && (next == null || image.overrideSprite == next)) return;
        changing = true;
        try
        {
            if (applied == null) type = image.type;
            image.type = next == null ? type : next.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
            image.overrideSprite = applied = next;
        }
        finally { changing = false; }
    }

    internal void Release()
    {
        if (!image) return;
        image.UnregisterDirtyVerticesCallback(Refresh);
        if (stud)
        {
            stud.enabled = false;
            UnityEngine.Object.Destroy(stud.gameObject);
        }
        if (applied == null || image.overrideSprite != applied) return;
        image.overrideSprite = null;
        image.type = type;
    }
}
