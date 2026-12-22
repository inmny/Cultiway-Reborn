using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>窗口或局部区域持有一份组合。只在创建、换肤或换父级时解析继承关系。</summary>
internal sealed class UiInkVolume : MonoBehaviour
{
    private const string SharedKey = "Cultiway.Journal.SharedControls";
    private static UiSkin sharedControls;
    private static bool readShared;

    /// <summary>本机偏好只控制模组控件。首次读取在主线程，切换时同步刷新已有窗口。</summary>
    internal static UiSkin SharedControls
    {
        get
        {
            if (readShared) return sharedControls;
            var key = PlayerPrefs.GetString(SharedKey, "");
            foreach (var entry in UiPresentations.Choices)
                if (entry.Key == key) sharedControls = entry.Style.Theme;
            readShared = true;
            return sharedControls;
        }
    }

    internal static void Share(int index)
    {
        var skin = index < 0 ? null : UiPresentations.Choices[index].Style.Theme;
        if (SharedControls == skin) return;
        sharedControls = skin;
        PlayerPrefs.SetString(SharedKey, UiStyleChoice.Key(index));
        foreach (var volume in Resources.FindObjectsOfTypeAll<UiInkVolume>())
        {
            if (volume == null || volume.Paper == null || !volume.gameObject.scene.IsValid()) continue;
            if (volume.transform.parent?.GetComponentInParent<UiInkVolume>(true) != null) continue;
            volume.Apply(volume.overrides);
        }
    }

    internal RectTransform Paper { get; private set; }
    /// <summary>窗口外层，用于放置不参与画卷排版的个性化入口。</summary>
    internal RectTransform Outer => window == null ? null : (RectTransform)window.Background.parent;
    internal RectTransform Frame => window == null ? null : (RectTransform)window.Background;
    internal UiWindowCustomization Customization { get; private set; }
    internal UiPresentation Current { get; private set; } = UiPresentations.Register;
    private UiPresentation overrides;
    internal bool Hud { get; private set; }
    internal UiGlobalSurface GlobalSurface { get; private set; }
    private UiPresentation globalFallback;

    /// <summary>附体只接入控件与读数，沿用地图上的亮字和原有命中区域。</summary>
    internal static void AttachHud(RectTransform host, UiPresentation style = default)
    {
        var fallback = new UiPresentation(theme: style.Theme ?? UiPresentations.Mountain.Theme,
            motion: UiMotion.Still, controls: style.Controls ?? style.Theme ?? UiPresentations.Mountain.Theme);
        var scope = ScopeGlobal(host, UiGlobalSurface.Hud, fallback);
        scope.Hud = true;
    }

    internal static UiInkVolume ScopeGlobal(RectTransform host, UiGlobalSurface surface, UiPresentation fallback)
    {
        var self = Scope(host, fallback);
        self.GlobalSurface = surface;
        self.globalFallback = fallback;
        self.Apply(fallback);
        return self;
    }

    internal static void RefreshGlobalSurfaces()
    {
        foreach (var volume in Resources.FindObjectsOfTypeAll<UiInkVolume>())
        {
            if (volume == null || volume.GlobalSurface == UiGlobalSurface.None ||
                !volume.gameObject.scene.IsValid()) continue;
            volume.Apply(volume.globalFallback);
        }
    }

    internal static UiInkVolume AttachNativeWindow(Transform background)
    {
        if (background == null) return null;
        var host = background as RectTransform;
        if (host == null) return null;
        var context = UiWindowContext.BindNative(background);
        var self = host.GetComponent<UiInkVolume>() ?? Scope(host, UiPresentations.Original);
        self.window = context;
        self.initialSize = host.rect.size;
        self.close = host.parent?.Find("CloseBackground") as RectTransform;
        self.closeOrigin = self.close == null ? Vector2.zero : self.close.anchoredPosition;
        self.Customization ??= new UiWindowCustomization(self);
        self.Customization.Reposition();
        self.Customization.RefreshVisual();
        return self;
    }
    private UiWindowContext window;
    private bool title;
    private Vector2 initialSize, closeOrigin;
    private RectTransform close;

    internal void Resize(Vector2? size)
    {
        var frame = (RectTransform)window.Background;
        var target = size ?? initialSize;
        if (target == frame.sizeDelta) return;
        transition.Finish();
        frame.sizeDelta = target;
        Place(Paper, 0, 0, target.x, target.y);
        Place(leftAxis.rectTransform, -12, -12, 28, target.y + 24);
        Place(rightAxis.rectTransform, target.x - 16, -12, 28, target.y + 24);
        UiWindowContext.PositionBackButton(frame);
        Resized?.Invoke();
    }

    private void PositionClose()
    {
        if (close == null) return;
        close.anchoredPosition = closeOrigin + (Paper.rect.size - initialSize) * .5f;
    }
    private Image surface, leftAxis, rightAxis;
    private RectMask2D reveal;
    private UiLandscape landscape;
    private readonly UiPageTransition transition = new();
    internal event System.Action<UiPageLayout> Arrange;
    internal event System.Action Resized;

    internal static UiInkVolume Open(UiWindowContext context, UiVolume volume) =>
        Open(context, UiPresentations.Default(volume));

    /// <summary>画布尺寸由外层窗口管理。卷内排版只消费可用空间。</summary>
    internal static UiInkVolume Open(UiWindowContext context, UiPresentation presentation, bool showTitle = false)
    {
        var frame = (RectTransform)context.Background;
        var self = frame.gameObject.AddComponent<UiInkVolume>();
        self.window = context;
        self.title = showTitle;
        self.initialSize = frame.rect.size;
        self.close = (RectTransform)frame.parent.Find("CloseBackground");
        self.closeOrigin = self.close.anchoredPosition;
        var size = frame.rect.size;
        self.Paper = Block(frame, "Journal", 0, 0, size.x, size.y, Color.clear).rectTransform;
        self.Paper.gameObject.AddComponent<UiJournalScope>();
        self.surface = Block(self.Paper, "Paper", 0, 0, size.x, size.y, Color.white);
        self.reveal = self.Paper.gameObject.AddComponent<RectMask2D>();
        self.leftAxis = Axis(frame, false);
        self.rightAxis = Axis(frame, true);
        self.Apply(presentation);
        self.Customization = new UiWindowCustomization(self);
        return self;
    }

    /// <summary>单页和画卷共用轴头。两端按原像素保留，只有中段跟随窗口高度。</summary>
    internal static Image Axis(RectTransform frame, bool right, string sprite = null)
    {
        var size = frame.rect.size;
        var axis = Block(frame, right ? "RightAxis" : "LeftAxis", right ? size.x - 16 : -12, -12, 28, size.y + 24, Color.white);
        if (right) axis.rectTransform.localScale = new Vector3(-1, 1, 1);
        if (sprite != null) UiJournal.Slice(axis, sprite);
        return axis;
    }

    /// <summary>嵌套区域默认只继承。指定自身画心时才会增加一层景物。</summary>
    internal static UiInkVolume Scope(RectTransform host, UiPresentation style)
    {
        if (!host.TryGetComponent<UiInkVolume>(out var self)) self = host.gameObject.AddComponent<UiInkVolume>();
        self.Paper ??= host;
        self.Apply(style);
        return self;
    }

    /// <summary>把经营卷的已有画心提升为顶层窗口，接入外置入口而不重建原有内容。</summary>
    internal static UiInkVolume AttachWindow(UiWindowContext context)
    {
        var host = (RectTransform)context.Background;
        var self = host.GetComponent<UiInkVolume>() ?? Scope(host, UiPresentations.Register);
        self.window = context;
        self.initialSize = host.rect.size;
        self.close = (RectTransform)host.parent.Find("CloseBackground");
        self.closeOrigin = self.close == null ? Vector2.zero : self.close.anchoredPosition;
        self.Customization ??= new UiWindowCustomization(self);
        self.Customization.Reposition();
        self.Customization.RefreshVisual();
        return self;
    }

    /// <summary>重新绑定时模板、业务图标、滚动位置和预览实例留在原位。</summary>
    internal void Apply(UiPresentation style)
    {
        if (GlobalSurface != UiGlobalSurface.None)
            style = UiGlobalSurfaceSettings.Resolve(GlobalSurface, globalFallback);
        overrides = style;
        foreach (var scope in GetComponentsInChildren<UiInkVolume>(true)) scope.Resolve();
        foreach (var art in GetComponentsInChildren<UiPaperArt>(true)) art.Refresh();
        foreach (var text in GetComponentsInChildren<UiPaperText>(true)) text.Refresh();
        foreach (var text in GetComponentsInChildren<UiBorrowedText>(true)) text.Refresh();
        foreach (var part in GetComponentsInChildren<UiControlPart>(true)) part.Refresh();
        Customization?.RefreshVisual();
    }

    private void OnTransformParentChanged()
    {
        if (Paper != null && window == null) Apply(overrides);
    }

    private void Resolve()
    {
        transition.Finish();
        var parent = window == null && transform.parent != null ? transform.parent.GetComponentInParent<UiInkVolume>(true) : null;
        var inherited = parent == null
            ? new UiPresentation(controls: SharedControls).Over(UiPresentations.Register)
            : parent.Current;
        Current = overrides.Over(inherited);
        if (window != null)
        {
            var skin = Current.Theme;
            if (surface != null)
            {
                surface.enabled = !skin.Native;
                surface.sprite = skin.Native ? null : UiResources.GetSprite(skin.Paper);
                surface.type = surface.hasBorder ? Image.Type.Sliced : Image.Type.Simple;
                Place(surface.rectTransform, 0, skin.Top, Paper.rect.width, Paper.rect.height + skin.ExtraHeight);
                reveal.enabled = skin.ExtraHeight == 0 || Current.Motion.Unroll;
            }
            if (leftAxis != null && rightAxis != null)
            {
                leftAxis.enabled = rightAxis.enabled = skin.Axis != null;
                leftAxis.sprite = rightAxis.sprite = skin.Axis == null ? null : UiResources.GetSprite(skin.Axis);
                leftAxis.type = rightAxis.type = Image.Type.Sliced;
            }
            PositionClose();
            window.ApplyJournalFrame(title, skin);
            if (skin.Native) PositionClose();
        }
        Rect? area = window == null ? overrides.Layout.Landscape : Current.Layout.Landscape;
        if (area.HasValue && Current.Scene.Sky != null)
        {
            landscape ??= new UiLandscape(Paper, surface == null ? 0 : 1);
            landscape.Show(area.Value, Current.Layout.Crop ?? 0, Current.Scene);
        }
        else landscape?.Hide();
        Arrange?.Invoke(Current.Layout);
        OpenFrame();
    }

    private void OpenFrame()
    {
        if (window != null && reveal != null && leftAxis != null && rightAxis != null)
            transition.Open(Current.Motion, reveal, leftAxis.rectTransform, rightAxis.rectTransform);
    }

    internal static void Turn(RectTransform page, bool backward = false)
    {
        var volume = page.GetComponentInParent<UiInkVolume>(true);
        if (volume != null && page.gameObject.activeInHierarchy)
            volume.transition.Turn(page, backward, volume.Current.Motion);
    }

    /// <summary>旧预制体保留专有数值色，只把标题和普通文字转换为当前纸面语义。</summary>
    internal static void BindPage(Transform page)
    {
        if (!UiInk.OnPaper(page)) return;
        foreach (var label in page.GetComponentsInChildren<Text>(false))
        {
            if (label is UiPaperText) continue;
            var background = label.transform.parent.GetComponent<Image>();
            bool highlighted = background != null && background.TryGetComponent<UiPaperArt>(out var art) &&
                art.Highlighted;
            UiBorrowedText.Bind(label, highlighted);
        }
    }

    internal static void Impress(RectTransform seal)
    {
        var volume = seal.GetComponentInParent<UiInkVolume>(true);
        if (volume != null) volume.transition.Impress(seal, volume.Current.Motion);
    }

    private void OnEnable() => OpenFrame();

    private void Update()
    {
        transition.Tick(Time.unscaledTime);
        if (Current.Motion.Speed > 0) landscape?.Draw(Time.unscaledTime * Current.Motion.Speed);
    }

    private void OnDisable() => transition.Finish();
}
