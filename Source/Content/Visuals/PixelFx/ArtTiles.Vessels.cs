namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>乌金、铜、青瓷、朱砂、木、玉与烟墨，亮面由转角决定。</summary>
    private const int Gold = 0xffb739, Brass = 0xbe6226, Jade = 0x17c3ab, Dark = 0x094853, Red = 0xf03236,
        Silk = 0xffedbc, Wood = 0x894029, Ink = 0x282641, Green = 0x58bf43, Steel = 0x86aaca, Iris = 0x8562ee;

    /// <summary>三足青铜鼎。口沿内收，内壁下沉，火在鼎中。</summary>
    internal static readonly ArtPart Furnace = new(m =>
    {
        m.Lathe(Dark, 5, -10, 10, -7, 12, -2, 11, 2, 9, 4, 10, 6, 8, 6, 7, 3);
        m.Lathe(Red, 7, 3.1f, 7, 3.5f);
        m.Orb(Gold, 0, 4, 0, 4, 1, 4);
        m.Ring(Gold, 0, 6, 0, 10, 1.4f);
        m.Ring(Brass, 0, -7, 0, 9, 1);
        m.Ring(Jade, 0, 2, 0, 11, .75f);
        for (int i = -1; i <= 1; i += 2)
        {
            m.Rod(Gold, 1.5f, 8 * i, 4, 0, 11 * i, 11, 0, 15 * i, 11, 0, 14 * i, 5, 0, 10 * i, 2, 0);
            m.Rod(Brass, 1.9f, 7 * i, -6, 5, 10 * i, -12, 6, 12 * i, -13, 7);
            m.Rod(Gold, .85f, 1 * i, -5, 11, 6 * i, -2, 10, 7 * i, 0, 9, 4 * i, -1, 11);
        }
        m.Rod(Brass, 2, 0, -6, -7, 0, -14, -10);
        m.Ring(Gold, 0, -2, 12, 3, 1, 90);
        m.Orb(Jade, 0, -2, 12, 2, 2, 2);
    });

    /// <summary>白玉药葫，腰间有朱绳和垂穗。</summary>
    internal static readonly ArtPart Gourd = new(m =>
    {
        m.Lathe(0xffcd63, 6, -15, 10, -13, 12, -7, 10, -2, 5, 2, 8, 6, 8, 10, 4, 14, 3, 16);
        m.Ring(Red, 0, 2, 0, 6, 1.5f);
        m.Ring(Dark, 0, 15, 0, 3, 1);
        m.Lathe(Wood, 2, 15, 3, 18);
        m.Rod(Red, 1, 4, 2, 4, 11, 3, 4, 14, -5, 6);
        m.Orb(Jade, 14, -7, 6, 2, 4, 2);
        m.Ring(Brass, -2, -6, 11, 4, 1, 90);
        m.Box(Dark, -2, -6, 11, 2, 6, 2);
        m.Box(Dark, -2, -6, 11, 6, 2, 2);
    });

    /// <summary>玉露曲颈瓶，导管从瓶顶折向外侧。</summary>
    internal static readonly ArtPart Still = new(m =>
    {
        m.Orb(Dark, -6, -6, 0, 9, 9, 9);
        m.Orb(Jade, -6, -6, 1, 8, 6, 9);
        m.Rod(Jade, 3, -6, 0, 0, -6, 11, 0, 0, 11, 0, 8, 8, 0, 13, 9, 0, 14, 5, 0);
        m.Ring(Gold, -6, 4, 0, 3, 1);
        m.Ring(Gold, -6, -13, 0, 6, 1.2f);
        m.Ring(Brass, 14, 5, 0, 3, .9f);
        m.Orb(Silk, -6, 12, 0, 4, 2, 4);
        m.Orb(Jade, 14, 1, 0, 1.5f, 2, 1.5f);
    }, 19, 31);

    /// <summary>点茶青瓷，壶把透空，嘴尖与壶肩分处两侧。</summary>
    internal static readonly ArtPart Tea = new(m =>
    {
        m.Lathe(Jade, 6, -9, 10, -5, 10, 1, 7, 5, 6, 6);
        m.Ring(Dark, 0, -8, 0, 6, 1);
        m.Rod(Jade, 2.5f, -7, -3, 0, -11, -1, 0, -14, 5, 0, -17, 6, 0);
        m.Ring(Dark, 11, 1, 0, 5, 1.55f, 90);
        m.Ring(Gold, 0, 6, 0, 6, 1);
        m.Lathe(Dark, 7, 6, 5, 8, 2, 9);
        m.Orb(Gold, 0, 10, 0, 2, 2, 2);
        for (int i = -1; i <= 1; i++) m.Orb(Silk, 3 * i, 0, 9, 1, 3, 1, -i * 40);
    });

    /// <summary>双耳紫砂甑，竹屉逐节叠起。</summary>
    internal static readonly ArtPart Pot = new(m =>
    {
        m.Lathe(Wood, 7, -9, 11, -6, 12, -3, 12, 5, 10, 7);
        for (int i = -1; i <= 1; i += 2) m.Ring(Brass, 13, 1, 0, 3, 1.25f, 36);
        for (int i = -1; i <= 1; i++) m.Ring(Gold, 0, i * 4, 0, 12, .87f);
        m.Lathe(Brass, 12, 6, 8, 9, 3, 10);
        m.Ring(Wood, 0, 10, 0, 3, 1.4f, 90);
    });

    /// <summary>老酒坛，坛肩垂下封泥红巾，正面贴菱花签。</summary>
    internal static readonly ArtPart Wine = new(m =>
    {
        m.Lathe(Wood, 8, -14, 12, -9, 14, 1, 12, 5, 7, 9, 7, 12);
        m.Ring(Brass, 0, -12, 0, 10, 1);
        m.Lathe(Red, 12, 6, 9, 10, 8, 14);
        m.Ring(Gold, 0, 10, 0, 9, .95f);
        m.Box(Red, 0, -1, 13, 12, 12, 2, 45);
        m.Box(Gold, 0, -1, 14, 9, 9, 1, 45);
        m.Box(Wood, 0, -2, 15, 3, 5, 1);
        m.Box(Wood, 0, 1, 15, 6, 1, 1);
        m.Rod(Red, 1.2f, 7, 10, 5, 13, 5, 4, 16, -2, 6);
    });
}
