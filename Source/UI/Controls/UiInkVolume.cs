using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>窗口或局部区域持有一份组合。只在创建、换肤或换父级时解析继承关系。</summary>
internal sealed class UiInkVolume : MonoBehaviour
{
    internal RectTransform Paper { get; private set; }
    internal UiPresentation Current { get; private set; } = UiPresentations.Register;
    private UiPresentation overrides;
    private UiWindowContext window;
    private bool title;
    private Image surface, leftAxis, rightAxis;
    private RectMask2D reveal;
    private UiLandscape landscape;
    private readonly UiPageTransition transition = new();
    internal event System.Action<UiPageLayout> Arrange;

    internal static UiInkVolume Open(UiWindowContext context, UiVolume volume) =>
        Open(context, UiPresentations.Default(volume));

    /// <summary>画布尺寸由外层窗口管理。卷内排版只消费可用空间。</summary>
    internal static UiInkVolume Open(UiWindowContext context, UiPresentation presentation, bool showTitle = false)
    {
        var frame = (RectTransform)context.Background;
        var self = frame.gameObject.AddComponent<UiInkVolume>();
        self.window = context;
        self.title = showTitle;
        var size = frame.rect.size;
        self.Paper = Block(frame, "Journal", 0, 0, size.x, size.y, Color.clear).rectTransform;
        self.Paper.gameObject.AddComponent<UiJournalScope>();
        self.surface = Block(self.Paper, "Paper", 0, 0, size.x, size.y, Color.white);
        self.reveal = self.Paper.gameObject.AddComponent<RectMask2D>();
        self.leftAxis = Block(frame, "LeftAxis", -12, -12, 28, size.y + 24, Color.white);
        self.rightAxis = Block(frame, "RightAxis", size.x - 16, -12, 28, size.y + 24, Color.white);
        self.rightAxis.rectTransform.localScale = new Vector3(-1, 1, 1);
        self.Apply(presentation);
        return self;
    }

    /// <summary>嵌套区域默认只继承。指定自身画心时才会增加一层景物。</summary>
    internal static UiInkVolume Scope(RectTransform host, UiPresentation style)
    {
        if (!host.TryGetComponent<UiInkVolume>(out var self)) self = host.gameObject.AddComponent<UiInkVolume>();
        self.Paper ??= host;
        self.Apply(style);
        return self;
    }

    /// <summary>重新绑定时模板、业务图标、滚动位置和预览实例留在原位。</summary>
    internal void Apply(UiPresentation style)
    {
        overrides = style;
        foreach (var scope in GetComponentsInChildren<UiInkVolume>(true)) scope.Resolve();
        foreach (var art in GetComponentsInChildren<UiPaperArt>(true)) art.Refresh();
        foreach (var text in GetComponentsInChildren<UiPaperText>(true)) text.Refresh();
        foreach (var text in GetComponentsInChildren<UiBorrowedText>(true)) text.Refresh();
    }

    private void OnTransformParentChanged()
    {
        if (Paper != null && window == null) Apply(overrides);
    }

    private void Resolve()
    {
        transition.Finish();
        var parent = window == null && transform.parent != null ? transform.parent.GetComponentInParent<UiInkVolume>(true) : null;
        Current = overrides.Over(parent == null ? UiPresentations.Register : parent.Current);
        if (window != null)
        {
            var skin = Current.Theme;
            surface.enabled = !skin.Native;
            surface.sprite = skin.Native ? null : UiResources.GetSprite(skin.Paper);
            surface.type = surface.hasBorder ? Image.Type.Sliced : Image.Type.Simple;
            Place(surface.rectTransform, 0, skin.Top, Paper.rect.width, Paper.rect.height + skin.ExtraHeight);
            reveal.enabled = skin.ExtraHeight == 0 || Current.Motion.Unroll;
            leftAxis.enabled = rightAxis.enabled = skin.Axis != null;
            leftAxis.sprite = rightAxis.sprite = skin.Axis == null ? null : UiResources.GetSprite(skin.Axis);
            leftAxis.type = rightAxis.type = Image.Type.Sliced;
            window.ApplyJournalFrame(title, skin);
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
        if (window != null)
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
