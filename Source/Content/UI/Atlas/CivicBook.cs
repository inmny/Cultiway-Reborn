using System;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.Atlas;

/// <summary>村务与铁路共用的经营卷册。卷首和落款固定，只有右侧正文随内容滚动。</summary>
internal sealed class CivicBook
{
    /// <summary>与原版宽窗适配器一起使用的设计尺寸。</summary>
    internal static readonly Vector2 Size = new(716, 404);
    /// <summary>扣除铜边和两侧留白后的内宽。</summary>
    private const float Width = 662;
    /// <summary>窗口的输入组，弹出编辑层时暂停响应。</summary>
    internal readonly CanvasGroup Owner;
    /// <summary>右栏正文，预留原版滚动条槽。</summary>
    internal readonly UiScrollPane Pane;
    /// <summary>各页共用的操作区。</summary>
    internal readonly RectTransform Footer;
    /// <summary>地图与关联窗口入口。</summary>
    internal readonly Tab Atlas, Related;
    /// <summary>对象名称和归属。</summary>
    private readonly Text title, affiliation;
    /// <summary>对象的实际形象和所属国旗。</summary>
    private readonly Image portrait, cloth, flag;
    /// <summary>左侧目录。</summary>
    private readonly Tab[] chapters;
    /// <summary>在切换语言和切换页面时从同一处取得章节名。</summary>
    private readonly Func<int, string> chapterName;

    /// <summary>按现有卷册的页签和题签建立两侧区域。</summary>
    /// <param name="context">原版窗口节点。</param>
    /// <param name="name">窗口内容节点名。</param>
    /// <param name="prefix">原页签名的前缀。</param>
    /// <param name="icons">按目录顺序提供的图标。</param>
    /// <param name="chapterName">按序号取得本地化名称。</param>
    /// <param name="select">切换到对应章节。</param>
    /// <param name="atlas">返回山河志。</param>
    /// <param name="related">查看国策或铁路全图。</param>
    internal CivicBook(UiWindowContext context, string name, string prefix, string[] icons,
        Func<int, string> chapterName, Action<int> select,
        UnityEngine.Events.UnityAction atlas, UnityEngine.Events.UnityAction related)
    {
        this.chapterName = chapterName;
        UiMapSheet.Management(context);
        var root = CivicArt.Panel(context.Background, name, Width, 350);
        root.localPosition = Vector3.down * 5;
        Owner = root.gameObject.AddComponent<CanvasGroup>();
        Art(root, "Seat", 0, 0, 39, 39, UiResources.Socket);
        portrait = Block(root, "Portrait", 4, 4, 31, 31, Color.white);
        portrait.preserveAspect = true;
        title = Label(root, "Title", 47, 1, 198, 37, 16, Style.Gold);
        cloth = Block(root, "Cloth", 250, 6, 26, 26, Color.white);
        flag = Block(root, "Flag", 254, 10, 18, 18, Color.white);
        cloth.preserveAspect = flag.preserveAspect = true;
        affiliation = Label(root, "Affiliation", 281, 1, 127, 37, 11, Style.Ivory);
        Atlas = new Tab(root, "Atlas", 412, 5, 102, 28, UiIcons.World, atlas);
        Related = new Tab(root, "Related", 520, 5, 142, 28, null, related);
        Rule(root, 0, 42, Width);
        Block(root, "Divider", 105, 55, 1, 246, Style.Divider);
        chapters = new Tab[icons.Length];
        for (int i = 0; i < icons.Length; i++)
        {
            int chapter = i;
            chapters[i] = new Tab(root, prefix + i, 0, 57 + 39 * i, 98, 32, icons[i], () =>
            {
                select(chapter);
                UiInkVolume.Turn(Pane.Root);
            });
        }
        Pane = UiScrollPane.CreateVertical(root, "Pages", 548, 254);
        Place(Pane.Root, 114, 50, 548, 254);
        Pane.AttachOriginalScrollbar(context.ScrollbarTemplate);
        Pane.SetSurface(UiSurface.WindowInner, 2);
        Pane.ScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        Rule(root, 0, 311, Width);
        Footer = CivicArt.Panel(root, "Actions", Width, 31);
        Place(Footer, 0, 318, Width, 31);
    }

    /// <summary>同时刷新对象与目录，切换语言或所属国家后也使用当前资料。</summary>
    /// <param name="name">当前对象名。</param>
    /// <param name="sprite">村庄、车站或车头。</param>
    /// <param name="country">实际归属，失效时清空。</param>
    /// <param name="related">右上角操作名称。</param>
    /// <param name="selected">当前章节。</param>
    internal void Bind(string name, Sprite sprite, Kingdom country, string related, int selected)
    {
        title.text = name;
        portrait.sprite = sprite;
        portrait.enabled = sprite != null;
        cloth.enabled = flag.enabled = country != null;
        affiliation.text = country?.name ?? "";
        if (country != null)
        {
            cloth.sprite = country.getElementBackground();
            cloth.color = country.getColor().getColorMainSecond();
            flag.sprite = country.getElementIcon();
            flag.color = country.getColor().getColorBanner();
        }
        Atlas.Text.text = LocalizedTextManager.getText("Cultiway.Atlas.Title");
        Related.Text.text = related;
        SetKeySurface(Related.Button.GetComponent<Image>(), false);
        for (int i = 0; i < chapters.Length; i++)
        {
            chapters[i].Text.text = chapterName(i);
            chapters[i].Select(i == selected);
        }
    }
}
