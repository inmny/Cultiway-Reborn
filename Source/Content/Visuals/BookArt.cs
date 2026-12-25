using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Core.Components;
using Cultiway.Core.Knowledge;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cultiway.Content.Visuals;

/// <summary>在界面线程按装帧、内容、品阶、合卷和版次印一张封面。作者、书名和查看者不参与绘制。</summary>
internal sealed partial class BookArt
{
    private const int Size = 28, Capacity = 512;
    private static readonly Dictionary<string, Color32[]> plates = new();
    private static readonly Dictionary<string, Sprite> printed = new();
    private static readonly Queue<string> order = new();
    private readonly Color32[] pixels;
    private readonly bool scroll;
    private static readonly Color32 Paper = Ink(0xfff5cd), Gold = Ink(0xffde86), Bronze = Ink(0xb1743e),
        Scarlet = Ink(0xe44326), Cinnabar = Ink(0x8d2524), Jade = Ink(0x66d4b3), Border = Ink(0x201e24);

    private BookArt(Color32[] plate)
    {
        pixels = (Color32[])plate.Clone();
        scroll = At(1, 12).a > 0;
    }

    /// <summary>藏书只取该册自身的目录。原版及没有目录的旧书继续使用原图。</summary>
    internal static Sprite Cover(Book book) => Render(Volume.Contents(book).ToArray(), Volume.Printing(book));
    internal static Sprite Page(Chapter page) => page == null ? null : Render([page], null);

    /// <summary>原版将图纹和书皮分开。合成后的书皮已含图纹，复用按钮时还原原书的图纹。</summary>
    internal static void Bind(Book book, Image cover, Image icon, bool originalLoaded = false)
    {
        var image = Cover(book);
        icon.enabled = image == null;
        if (image != null) cover.sprite = image;
        else if (!originalLoaded)
        {
            cover.sprite = SpriteTextureLoader.getSprite("books/book_covers/" + book.data.path_cover);
            icon.sprite = SpriteTextureLoader.getSprite("books/book_icons/" + book.getAsset().path_icons + book.data.path_icon);
        }
    }

    /// <summary>正文引用的术式以附篇处理，独立篇目再按门类归并。并列主题由编者顺序决定主封。</summary>
    private static (Chapter Main, Chapter[] Others) Contents(Chapter[] pages)
    {
        if (pages.Length == 1) return (pages[0], []);
        var spells = new HashSet<string>(pages.Where(p => Scholarship.Topic(p) == Scholarship.Spell && !p.Skill.IsNull)
            .Select(p => Scholarship.SpellId(p.Skill)));
        var included = new HashSet<string>();
        Chapter main = pages[0];
        int best = 0;
        foreach (var page in pages)
        {
            var references = Scholarship.Topic(page)?.References;
            if (references == null) continue;
            var inputs = references(null, page).Where(spells.Contains).Distinct().ToArray();
            included.UnionWith(inputs);
            if (inputs.Length <= best) continue;
            main = page;
            best = inputs.Length;
        }
        return (main, pages.Where(p => p.Kind != main.Kind && Scholarship.Topic(p) != null &&
            !(Scholarship.Topic(p) == Scholarship.Spell && !p.Skill.IsNull && included.Contains(Scholarship.SpellId(p.Skill))))
            .GroupBy(p => p.Kind).Select(g => g.First()).ToArray());
    }

    private static Sprite Render(Chapter[] pages, BookEdition edition)
    {
        if (pages.Length == 0) return null;
        var (main, others) = Contents(pages);
        if (Scholarship.Topic(main) is not { } topic) return null;
        int stage = ItemLevel.FromValue(pages.Max(p => p.Rank)).Stage;
        bool inherited = KnowledgeRegistry.Find(main.Key)?.Generation >= 3;
        string marker = edition == null ? "" : edition.Original.SequenceEqual(pages.Select(p => p.Key)) ? "note" : "edition";
        string key = $"{main.Kind}/{main.Id}|{stage}|{inherited}|{marker}|{pages.Length > 1}|{string.Join(",", others.Select(p => p.Kind))}";
        if (printed.TryGetValue(key, out var sprite) && sprite != null) return sprite;
        if (Plate(topic) is not { } plate) return SpriteTextureLoader.getSprite(topic.Icon);
        var art = new BookArt(plate);
        topic.Illustrate?.Invoke(art, main);
        art.Trim(stage, inherited);
        if (pages.Length > 1) art.Bindings(others);
        if (marker.Length > 0) art.Stamp(marker == "note");
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = "Book." + main.Kind, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(art.pixels);
        texture.Apply(false, true);
        sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(.5f,.5f), 100, 0, SpriteMeshType.FullRect);
        sprite.name = texture.name;
        // 其他窗口仍可能显示被移出的图，交给原版未引用资源回收。
        if (!printed.ContainsKey(key)) order.Enqueue(key);
        printed[key] = sprite;
        while (order.Count > Capacity) printed.Remove(order.Dequeue());
        return sprite;
    }

    /// <summary>门类图标就是底版。只在首次使用时读原始像素，不依赖图集是否可读。</summary>
    private static Color32[] Plate(Subject topic)
    {
        if (plates.TryGetValue(topic.Key, out var result)) return result;
        string path = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "GameResources", topic.Icon + ".png");
        if (!File.Exists(path)) return null;
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!image.LoadImage(File.ReadAllBytes(path)) || image.width != Size || image.height != Size) return null;
            return plates[topic.Key] = image.GetPixels32();
        }
        finally { Object.Destroy(image); }
    }

    internal static void Clear()
    {
        plates.Clear();
        printed.Clear();
        order.Clear();
    }

    /// <summary>书口从素纸、铜角、金边到玉饰。三代以上加传承结，与品阶独立。</summary>
    private void Trim(int stage, bool inherited)
    {
        if (stage >= 1)
        {
            var rim = stage >= 2 ? Gold : Bronze;
            if (scroll)
            {
                foreach (int x in new[] { 2, 23 })
                {
                    Fill(x, 4, 3, 1, rim);
                    Fill(x, 22, 3, 1, rim);
                    if (stage >= 2) Fill(x + 1, 10, 1, 8, rim);
                    if (stage >= 3)
                    {
                        Fill(x, 9, 1, 10, Jade);
                        Gem(x + 1, 13, Jade);
                    }
                }
            }
            else
            {
                Fill(5, 3, 5, 1, rim);
                Fill(5, 20, 5, 1, rim);
                if (stage >= 2) Fill(19, 4, 1, 16, Gold);
                if (stage >= 3)
                {
                    Fill(20, 4, 1, 16, Jade);
                    Gem(19, 6, Jade);
                    Gem(19, 17, Jade);
                }
            }
        }
        if (inherited) Gem(scroll ? 14 : 12, scroll ? 6 : 3, Ink(0xdfa8ff));
    }

    /// <summary>有附篇加书签。并列门类加相应颜色的叠页，正文留给主纹。</summary>
    private void Bindings(Chapter[] others)
    {
        if (others.Length > 0)
        {
            // 各篇并列时，后册露出书脊和纸边。前册仍保留完整主纹。
            var front = (Color32[])pixels.Clone();
            Array.Clear(pixels, 0, pixels.Length);
            for (int n = Math.Min(3, others.Length) - 1; n >= 0; n--)
            {
                var layer = Plate(Scholarship.Topic(others[n]));
                if (layer == null) continue;
                int edge = 3 - n, baseY = 24 + n;
                Fill(edge, 6 + n, 23 - edge, baseY - 4 - n, Border);
                Fill(edge + 1, 7 + n, 21 - edge, baseY - 7 - n, layer[Index(7, 8)]);
                Fill(edge + 1, baseY, 21 - edge, 1, layer[Index(7, 6)]);
                Fill(edge + 1, 10 + n, 4, 1, Gold);
            }
            for (int y = 2; y < Size; y++)
                for (int x = 0; x < Size - 1; x++)
                    if (front[Index(x, y)].a > 0) Dot(x + 1, y - 2, front[Index(x, y)]);
        }
        int label = scroll ? 2 : 6;
        Fill(label - 1, 2, 5, 7, Border);
        Fill(label, 2, 3, 6, Scarlet);
        Fill(label + 1, 2, 1, 5, Gold);
        Dot(label, 8, Cinnabar);
        Dot(label + 2, 8, Cinnabar);
    }

    private void Stamp(bool note)
    {
        int x = scroll ? 20 : 18;
        Fill(x, 18, 7, 7, Cinnabar);
        Fill(x + 1, 19, 5, 5, note ? Paper : Scarlet);
        var ink = note ? Cinnabar : Gold;
        Fill(x + 2, 20, 3, 1, ink);
        Fill(x + 2, 22, 3, 1, ink);
        if (!note)
        {
            Dot(x + 2, 21, ink);
            Dot(x + 4, 21, ink);
            Dot(x + 3, 19, ink);
            Dot(x + 3, 23, ink);
        }
    }

    private static Color32 Ink(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    private static int Index(int x, int y) => (Size - 1 - y) * Size + x;
    private Color32 At(int x, int y) => pixels[Index(x, y)];
    private void Dot(int x, int y, Color32 ink) => pixels[Index(x, y)] = ink;
    private void Fill(int x, int y, int w, int h, Color32 ink)
    {
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++) Dot(x + i, y + j, ink);
    }

    private void Gem(int x, int y, Color32 ink)
    {
        Fill(x - 1, y, 3, 1, ink);
        Fill(x, y - 1, 1, 3, ink);
        Dot(x, y, Paper);
    }
}
