using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>保存文字的原始语义色，切换主题时不从已换色的像素反推。富文本和业务颜色照常使用。</summary>
internal sealed class UiPaperText : Text
{
    [SerializeField] private Color source = Color.white;
    private UiSkin skin;

    public override Color color
    {
        get => base.color;
        set
        {
            source = value;
            base.color = skin?.Letter(value) ?? value;
        }
    }

    internal void Refresh()
    {
        var volume = GetComponentInParent<UiInkVolume>(true);
        skin = volume == null ? null : UiPaperArt.SkinFor(transform, volume.Current);
        color = source;
    }

    protected override void OnTransformParentChanged()
    {
        base.OnTransformParentChanged();
        Refresh();
    }
}

/// <summary>只登记参与换肤的界面图件。物品、角色、法术图标由各自的展示组件管理。</summary>
internal sealed class UiPaperArt : MonoBehaviour
{
    [SerializeField] private Image image;
    [SerializeField] private Sprite last;
    [SerializeField] private string key;
    internal static UiSkin SkinFor(Transform host, UiPresentation style)
    {
        if (style.Controls == null) return style.Theme;
        var part = host.GetComponentInParent<UiPaperArt>(true);
        return part != null && part.IsControl ? style.Widgets : style.Theme;
    }

    private bool IsControl => key != UiInk.Folder + "actor_paper" && key != UiInk.Folder + "spells_paper"
        && key != UiInk.Sheet && key != UiInk.Sky && key != UiInk.Foreground && key != UiInk.Distant;
    internal bool Highlighted => key == UiInk.Red || key == UiInk.Row && image.color.a > .5f;

    internal static void Bind(Image image, string path)
    {
        var scope = image.GetComponentInParent<UiInkVolume>(true);
        string key = scope == null ? path : UiInk.Surface(path);
        if (scope == null || key == null || !key.StartsWith(UiInk.Folder, System.StringComparison.Ordinal))
        {
            image.sprite = UiResources.GetSprite(key);
            return;
        }
        if (!image.TryGetComponent<UiPaperArt>(out var binding))
            binding = image.gameObject.AddComponent<UiPaperArt>();
        binding.key = key;
        binding.image = image;
        binding.Apply(scope.Current);
    }

    internal void Refresh()
    {
        if (image == null || image.sprite != last) return;
        var scope = GetComponentInParent<UiInkVolume>(true);
        if (scope != null) Apply(scope.Current);
    }

    private static Image OriginalLayer(string key) => key switch
    {
        UiInk.Action => UiNativeParts.Layer(UiNativeParts.Part.Action),
        UiInk.Switch => UiNativeParts.Layer(UiNativeParts.Part.Switch),
        UiInk.Toggle => UiNativeParts.Layer(UiNativeParts.Part.Toggle),
        UiInk.Tag => UiNativeParts.Layer(UiNativeParts.Part.Tag),
        UiInk.Search => UiNativeParts.Layer(UiNativeParts.Part.Search),
        UiInk.Fold => UiNativeParts.Layer(UiNativeParts.Part.Fold),
        UiInk.Empty => UiNativeParts.Layer(UiNativeParts.Part.Empty),
        _ => null
    };

    private void Apply(UiPresentation style)
    {
        var skin = IsControl ? style.Widgets : style.Theme;
        var path = key switch
        {
            UiInk.Sky => style.Scene.Sky,
            UiInk.Foreground => style.Scene.Foreground,
            UiInk.Distant => style.Scene.Distant,
            _ => skin.Surface(key)
        };
        bool hiddenByOwner = !image.enabled && last != null;
        var native = skin.Native ? OriginalLayer(key) : null;
        last = native != null ? native.sprite : path == null ? null : UiResources.GetSprite(path);
        image.sprite = last;
        image.enabled = !hiddenByOwner && last != null;
        if (image.type == Image.Type.Filled) return;
        if (key == UiInk.Folder + "silk" && !skin.Native) image.type = Image.Type.Tiled;
        else image.type = image.hasBorder ? Image.Type.Sliced : Image.Type.Simple;
    }
}

/// <summary>已有预制体保留原版 Text。仅在借到卷册时记录逻辑颜色，池中复用时接收新的业务颜色。</summary>
internal sealed class UiBorrowedText : MonoBehaviour
{
    private Text label;
    private Color source, applied;

    internal static void Bind(Text target, bool highlighted)
    {
        if (!target.TryGetComponent<UiBorrowedText>(out var item))
            item = target.gameObject.AddComponent<UiBorrowedText>();
        if (item.label == null || item.applied != target.color)
            item.source = UiJournal.Style.OnPaper(target.color);
        item.label = target;
        item.highlighted = highlighted;
        item.Refresh();
    }

    private bool highlighted;

    internal void Refresh()
    {
        if (label == null) return;
        var volume = GetComponentInParent<UiInkVolume>(true);
        if (volume == null) return;
        applied = highlighted ? UiJournal.Style.Ivory : UiPaperArt.SkinFor(transform, volume.Current).Letter(source);
        label.color = applied;
    }
}
