using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>只缓存底页的装帧和尺寸。</summary>
internal sealed class UiLeaf : MonoBehaviour
{
    internal UiSkin Skin;
    internal Vector2 Size;
    private CanvasGroup fade;
    internal CanvasGroup Fade => fade ??= gameObject.AddComponent<CanvasGroup>();
}

/// <summary>经营、参数和地图侧卷共用线装册的单页。按原像素取四角、书线和纸纹，避免把书脊压到正文中间。</summary>
internal static class UiMapSheet
{
    /// <summary>附体指令和参数选择共用小幅笺纸，保留原框的输入范围和布局边距。</summary>
    internal static void Pocket(UiWindowFrame frame)
    {
        var scope = UiInkVolume.Scope((RectTransform)frame.Root.transform, UiPresentations.Register);
        UiStyleHost.Register(scope, UiFamily.Hud).Refresh();
        frame.Root.gameObject.AddComponent<UiJournalScope>();
        frame.Root.gameObject.AddComponent<UiJournalEditScope>();
        UiJournal.Slice(frame.Background, UiInk.Sheet);
    }

    /// <summary>按窗口尺寸铺纸，书线和边角保持原像素密度。</summary>
    internal static void Bind(RectTransform host, UiPresentation style = default, UiFamily family = UiFamily.Map)
    {
        var scope = UiInkVolume.Scope(host, style.Over(UiPresentations.Register));
        var owner = UiStyleHost.Register(scope, family);
        var size = host.rect.size;
        var page = Block(host, "Leaf", 0, 0, size.x, size.y, Color.clear).rectTransform;
        page.SetAsFirstSibling();
        if (family == UiFamily.Map) owner.Refresh();
        else Paint(page, scope.Current.Theme, 1);
    }

    /// <summary>同一卷内保留正文、滚动和输入，仅在切换装帧时重做底图。</summary>
    internal static void Paint(RectTransform page, UiSkin skin, float opacity)
    {
        var size = page.rect.size;
        var leaf = page.GetComponent<UiLeaf>() ?? page.gameObject.AddComponent<UiLeaf>();
        leaf.Fade.alpha = opacity;
        if (leaf.Skin == skin && leaf.Size == size) return;
        leaf.Skin = skin;
        leaf.Size = size;
        UiLayout.ClearChildren(page, true);
        if (skin != UiPresentations.Register.Theme)
        {
            Art(page, "Paper", 0, 0, size.x, size.y, UiInk.Folder + "actor_paper");
            if (skin.Axis != null)
            {
                UiInkVolume.Axis(page, false, skin.Axis);
                UiInkVolume.Axis(page, true, skin.Axis);
            }
            return;
        }
        var book = UiResources.GetSprite(UiInk.Folder + "book");
        var texture = book.texture;
        var r = book.rect;
        const int left = 21, right = 15, top = 15, bottom = 18;
        // 短边以外只重复无中缝的纸纹，书线保持固定针距。
        Row(0, top, 0);
        for (float y = top; y < size.y - bottom; y += 320)
            Row(y, Mathf.Min(320, size.y - bottom - y), top);
        Row(size.y - bottom, bottom, r.height - bottom - 6);

        void Row(float y, float height, float sourceY)
        {
            Strip(0, left, 0);
            for (float x = left; x < size.x - right; x += 256)
                Strip(x, Mathf.Min(256, size.x - right - x), left);
            Strip(size.x - right, right, r.width - right);

            void Strip(float x, float width, float sourceX)
            {
                var strip = new GameObject("Paper", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                strip.transform.SetParent(page, false);
                strip.texture = texture;
                strip.uvRect = new Rect((r.x + sourceX) / texture.width, (r.yMax - sourceY - height) / texture.height,
                    width / texture.width, height / texture.height);
                strip.raycastTarget = false;
                Place(strip.rectTransform, x, y, width, height);
            }
        }
    }

    /// <summary>经营卷保留原生窗口导航和标题，章节由各自布局负责。</summary>
    internal static void Management(UiWindowContext context, bool showTitle = true, UiPresentation style = default, UiFamily family = UiFamily.World)
    {
        var host = (RectTransform)context.Background;
        UiWideWindowFit.Attach(host);
        host.gameObject.AddComponent<UiJournalScope>();
        host.gameObject.AddComponent<UiJournalEditScope>();
        Bind(host, style, family);
        var owner = host.GetComponent<UiStyleHost>();
        owner.SheetContext = context;
        owner.SheetTitle = showTitle;
        context.ApplyJournalFrame(showTitle, style.Theme);
    }
}
