using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>跟随当前窗口的唯一画签。只对自己的按钮接收输入，收起后不占用正文。</summary>
internal sealed class UiStyleTab : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    internal const string Icon = "ui/icons/iconPaintBucket";
    private static UiStyleTab instance;
    private UiStyleHost host;
    private RectTransform root, commands;
    private Tab layout, theme;
    private UiSkin selected;
    private bool inside, pinned;
    private float until;
    private Vector2 screen;
    private Vector2 size;
    private float scale;

    internal static void Follow(UiStyleHost window)
    {
        UiPalettePanel.Close();
        if (instance != null)
        {
            instance.host = null;
            instance.gameObject.SetActive(false);
        }
        if (window == null || window.Id == WindowPalette.Id) return;
        if (instance == null)
        {
            var rect = Block(window.Window.transform, "AppearanceTab", 0, 0, 25, 26, Color.clear).rectTransform;
            instance = rect.gameObject.AddComponent<UiStyleTab>();
            instance.Create(rect);
        }
        instance.Attach(window);
    }

    private void Create(RectTransform rect)
    {
        root = rect;
        UiInkVolume.Scope(root, UiPresentations.Mountain);
        var clasp = Art(root, "Palette", 0, 0, 25, 26, UiInk.Pine);
        Art(clasp.transform, "Brush", 3, 3, 19, 19, Icon).preserveAspect = true;
        var button = Action(clasp, () => { pinned = !pinned; Expand(pinned); });
        clasp.gameObject.AddComponent<UiStyleReset>().Restore = ResetWindow;
        UiTooltip.Set(button.gameObject, "Cultiway.Style.Studio", "Cultiway.Style.Hint");
        button.GetComponent<TipButton>().showOnClick = false;
        commands = Block(root, "Commands", 0, 26, 42, 80, Color.clear).rectTransform;
        theme = Key("ChangeStyle", "Theme", 1, Change);
        layout = Key("ChangeLayout", "Layout", 27, Layout);
        Key("StyleCollection", "Compose", 53, () =>
        {
            Expand(false);
            UiPalettePanel.Open(host, false);
        });
    }

    private Tab Key(string id, string title, int y, UnityEngine.Events.UnityAction run)
    {
        var tab = new Tab(commands, id, 0, y, 42, 25, null, run);
        tab.Text.text = UiPalettePanel.T(title);
        return tab;
    }

    private void Attach(UiStyleHost target)
    {
        host = target;
        root.SetParent(target.Window.transform, false);
        root.SetAsLastSibling();
        root.anchorMin = root.anchorMax = Vector2.one * .5f;
        inside = pinned = false;
        Expand(false);
        gameObject.SetActive(true);
        RefreshSkin();
        Position();
    }

    private void RefreshSkin()
    {
        var skin = host.Original ? host.Access > 0
            ? host.Effective.Compose(UiPresentations.Mountain).Theme : UiPresentations.Mountain.Theme
            : host.Volume.Current.Theme;
        if (skin.Native) skin = UiPresentations.Mountain.Theme;
        if (selected == skin) return;
        selected = skin;
        GetComponent<UiInkVolume>().Apply(new UiPresentation(theme: skin, motion: UiMotion.PageTurn));
    }

    internal static void UpdateSkin(UiStyleHost owner)
    {
        if (instance && instance.host == owner) instance.RefreshSkin();
    }

    /// <summary>根据当前尺寸选择可容纳画签的边。侧签已经占用上部时优先从下部弹出。</summary>
    private void Position()
    {
        size = host.Frame.rect.size;
        scale = root.parent.lossyScale.x;
        screen = new Vector2(Screen.width, Screen.height);
        var center = root.parent.InverseTransformPoint(host.Frame.TransformPoint(host.Frame.rect.center));
        float x = size.x / 2 + 24;
        bool fitsSide = x + 27 < screen.x / (2 * Mathf.Max(.01f, scale));
        var tabs = root.parent.Find("Tabs Right");
        bool busy = tabs != null && tabs.gameObject.activeInHierarchy && tabs.GetComponentInChildren<Button>() != null;
        bool left = busy && fitsSide && x + 72 < screen.x / (2 * scale);
        float y = Mathf.Max(0, size.y / 2 - 54);
        float top = Mathf.Min(size.y / 2 + 13, screen.y / (2 * scale) - 15);
        root.anchoredPosition = (Vector2)center + (fitsSide ? new Vector2(left ? -x : x, busy && !left ? -y : y)
            : new Vector2(size.x * .25f, top));
        int offset = left ? -17 : 0;
        Place(commands, offset, !fitsSide || !busy || left ? 26 : -80, 42, 80);
    }

    private void LateUpdate()
    {
        if (host == null) return;
        if (size != host.Frame.rect.size || screen.x != Screen.width || screen.y != Screen.height ||
            !Mathf.Approximately(scale, root.parent.lossyScale.x)) Position();
        if (commands.gameObject.activeSelf && !inside && !pinned && Time.unscaledTime >= until) Expand(false);
    }

    private void Expand(bool open)
    {
        commands.gameObject.SetActive(open);
        if (!open) { pinned = false; return; }
        Tooltip.hideTooltipNow();
        layout.Button.gameObject.SetActive(host.SupportsLayout);
        theme.Select(false);
        var compose = (RectTransform)commands.Find("StyleCollection");
        Place(compose, 0, host.SupportsLayout ? 53 : 27, 42, 25);
        UiInkVolume.Turn(commands);
    }

    public void OnPointerEnter(PointerEventData data)
    {
        inside = true;
        if (data.pointerId < 0 && !commands.gameObject.activeSelf) Expand(true);
    }

    public void OnPointerExit(PointerEventData data)
    {
        inside = false;
        until = Time.unscaledTime + .35f;
    }

    private void ResetWindow()
    {
        new UiStyleChoice().Save(UiStyleChoice.Window(host.Id));
        Expand(false);
    }

    private void Change()
    {
        var scope = UiStyleChoice.Window(host.Id);
        var edit = UiStyleChoice.Read(scope).Copy();
        var current = host.Effective.Compose(host.Original && host.Access > 0 ? UiPresentations.Mountain : host.Recommendation);
        int index = System.Array.FindIndex(UiPresentations.Choices, p => p.Style.Theme == current.Theme);
        edit["Theme"] = UiStyleChoice.Key((index + 1) % UiPresentations.Choices.Length);
        foreach (var field in new[] { "Controls", "Scene", "Motion" }) edit[field] = "Match";
        if (host.Original && host.Access == 0) edit["Access"] = "Full";
        edit.Save(scope);
    }

    private void Layout()
    {
        var scope = UiStyleChoice.Window(host.Id);
        var edit = UiStyleChoice.Read(scope).Copy();
        edit["Layout"] = host.Compact ? "Wide" : "Compact";
        edit.Save(scope);
    }
}

/// <summary>右键由持有原按钮的节点接收，左键继续走 Button。</summary>
internal sealed class UiStyleReset : MonoBehaviour, IPointerClickHandler
{
    internal System.Action Restore;
    public void OnPointerClick(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Right) Restore?.Invoke();
    }
}
