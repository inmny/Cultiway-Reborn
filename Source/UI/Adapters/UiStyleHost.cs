using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.UI;

/// <summary>稳定的功能类别，供本机偏好和窗口推荐搭配使用。</summary>
internal enum UiFamily { Portrait, Catalog, Magic, Knight, Beast, Civic, World, Workshop, Map, Hud }

/// <summary>每个窗口只登记一次。显示回调接管当前入口，关闭和销毁时释放引用。</summary>
internal sealed class UiStyleHost : MonoBehaviour
{
    internal static UiStyleHost Current { get; private set; }
    internal static event Action<UiStyleHost> Changed;
    internal UiFamily Family { get; private set; }
    internal ScrollWindow Window { get; private set; }
    internal UiInkVolume Volume { get; private set; }
    internal RectTransform Frame => (RectTransform)transform;
    internal string Id => Window != null ? Window.screen_id : Family.ToString();
    internal UiPresentation Recommendation { get; private set; }
    internal UiStyleChoice Effective { get; private set; } = new();
    internal bool Compact => Effective["Layout"] == "Compact";
    internal UiWindowContext SheetContext;
    internal bool SheetTitle;
    internal bool SupportsLayout => Arrange != null;
    internal Action<UiPresentation, bool> Arrange;
    internal Func<Actor> Subject;
    internal bool IsApplied => applied == revision;
    private int applied = -1;
    private static int revision;
    private static readonly HashSet<UiStyleHost> visible = new();

    internal static UiPresentation Typical(UiFamily family) => family switch
    {
        UiFamily.Knight => UiPresentations.Knight,
        UiFamily.Beast => UiPresentations.Beast,
        UiFamily.Magic => UiPresentations.Magic,
        UiFamily.Catalog or UiFamily.Workshop => UiPresentations.Valley,
        UiFamily.Portrait or UiFamily.Hud => UiPresentations.Mountain,
        _ => UiPresentations.Register
    };

    internal static void Install()
    {
        Changed -= UiStyleTab.Follow;
        Changed += UiStyleTab.Follow;
        ScrollWindow.removeCallbackShow(Show);
        ScrollWindow.removeCallbackHide(Hide);
        ScrollWindow.addCallbackShow(Show);
        ScrollWindow.addCallbackHide(Hide);
    }

    internal static UiStyleHost Register(UiInkVolume volume, UiFamily family)
    {
        var host = volume.gameObject.AddComponent<UiStyleHost>();
        host.Volume = volume;
        host.Family = family;
        host.Recommendation = volume.Current;
        if (family is not (UiFamily.Hud or UiFamily.Map))
            host.Window = volume.GetComponentInParent<ScrollWindow>(true);
        return host;
    }

    private static void Show(string id)
    {
        var window = ScrollWindow.getCurrentWindow();
        if (window == null || window.screen_id != id) return;
        var frame = window.transform.Find("Background");
        // 只有模组建窗时主动登记的宿主才参与。原版与第三方窗口由各自的管理器负责。
        if (!frame || !frame.TryGetComponent<UiStyleHost>(out var host) || host.Window != window) return;
        Current = host;
        if (host.applied != revision) host.Refresh();
        Changed?.Invoke(host);
    }

    private static void Hide(string id)
    {
        if (Current == null || Current.Id != id) return;
        Current = null;
        Changed?.Invoke(null);
    }

    /// <summary>只同步正在显示且受该项影响的窗口。隐藏实例下次打开读取最新偏好。</summary>
    internal static void Publish(string scope)
    {
        revision++;
        foreach (var host in new List<UiStyleHost>(visible))
        {
            if (!host || !host.isActiveAndEnabled) continue;
            if (scope == UiStyleChoice.Global || scope == UiStyleChoice.Category(host.Family) ||
                scope == UiStyleChoice.Window(host.Id)) host.Refresh();
            else if (host.applied >= 0) host.applied = revision;
        }
    }

    internal void Refresh() => Preview(null);

    internal void Preview(Dictionary<string, UiStyleChoice> drafts)
    {
        applied = drafts == null ? revision : -1;
        Effective = UiStyleChoice.Resolve(Family, Id, drafts);
        var style = Effective.Compose(Recommendation);
        if (Window && Window.TryGetComponent<UiWideWindowFit>(out var fit))
            fit.SetScale(Effective.Percent("Scale") / 100f);
        Volume.PaperOpacity = Effective.Percent("Opacity") / 100f;
        Volume.Intensity = Effective.Percent("Accent") / 100f;
        if (Arrange != null) Arrange(style, Compact);
        else Volume.Apply(style);
        UiStyleTab.UpdateSkin(this);
        if (Frame.Find("Leaf") is RectTransform page)
        {
            page.gameObject.SetActive(!style.Theme.Native || SheetContext == null);
            if (page.gameObject.activeSelf) UiMapSheet.Paint(page, style.Theme, Volume.PaperOpacity);
            SheetContext?.ApplyJournalFrame(SheetTitle, style.Theme);
        }
    }

    private void OnEnable()
    {
        visible.Add(this);
        if (applied != revision && Volume && !Window) Refresh();
    }
    private void OnDisable()
    {
        visible.Remove(this);
        if (Current == this) Hide(Id);
    }
}
