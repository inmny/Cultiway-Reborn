namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>铁砧有突出砧角和收腰，砧面留一截红铁。</summary>
    internal static readonly ArtPart Anvil = new(m =>
    {
        m.Box(Wood, -2, -10, 0, 22, 6, 14);
        m.Box(Ink, -2, -4, 0, 12, 9, 10);
        m.Box(0x4c547a, -2, 1, 0, 21, 5, 11);
        m.Box(Steel, -2, 5, 0, 25, 4, 13);
        m.Orb(Steel, 10, 4, 0, 7, 3, 5);
        m.Box(Red, 0, 8, 0, 18, 2, 4);
        m.Box(Gold, -6, 8, 0, 8, 2.4f, 4.3f);
        m.Box(Brass, -2, -8, 7, 22, 1, 1);
    }, 30, 36, -14);

    /// <summary>黄符沿折痕向前垂下，敕纹各笔顺着纸面。</summary>
    internal static readonly ArtPart Seal = new(m => Talisman(m, true)), Blank = new(m => Talisman(m, false));

    /// <summary>落朱前后使用同一张符纸。</summary>
    private static void Talisman(ArtParts m, bool written)
    {
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 8, z = i == 1 ? 0 : 2;
            m.Box(Gold, x, 0, z, 8, 36, 1.6f);
            m.Box(Red, x, 14, z + 1, 8, 2, 1);
            m.Box(Brass, x, -15, z + 1, 8, 1, 1);
        }
        m.Rod(Brass, 1.6f, -14, 18, 1, 14, 18, 1);
        if (!written) return;
        m.Rod(Red, 1.3f, -9, 8, 4, -4, 11, 4, 0, 6, 2, 5, 11, 4, 9, 8, 4);
        m.Rod(Red, 1.4f, 0, 10, 2, -2, 1, 2, 3, -4, 2, -5, -11, 4);
        m.Rod(Red, 1.3f, -8, -2, 4, 0, 1, 2, 7, 3, 4, 5, -6, 4, 9, -10, 4);
    }

    /// <summary>旗面沿横杆分三折，尾端垂下两道幡脚。</summary>
    internal static readonly ArtPart Flag = new(m =>
    {
        m.Rod(Brass, 1.5f, -10, -19, 0, -10, 17, 0);
        m.Orb(Gold, -10, 17, 0, 2.5f, 3, 2.5f);
        m.Box(Gold, 1, 13, 0, 27, 2, 2);
        m.Box(Dark, 1, 3, 0, 18, 19, 2);
        for (int i = -1; i <= 1; i += 2)
        {
            m.Box(Jade, 1 + i * 9, 1, 2, 4, 23, 2);
            m.Box(Gold, 1 + i * 9, -10, 2, 4, 2, 2);
        }
        m.Box(Gold, 1, 4, 1, 9, 9, 1, 45);
        m.Box(Jade, 1, 4, 2, 5, 5, 1, 45);
    }, 18, 43);

    /// <summary>牵机木偶有圆木关节，脸上嵌两枚灵石。</summary>
    internal static readonly ArtPart Doll = new(m =>
    {
        m.Box(Brass, 0, 0, 0, 11, 11, 8);
        m.Box(Wood, 0, 10, 0, 15, 11, 12);
        m.Box(Silk, 0, 10, 6, 13, 8, 1);
        m.Orb(Iris, 0, 0, 4, 3, 3, 2);
        for (int i = -1; i <= 1; i += 2)
        {
            m.Orb(Dark, 3 * i, 10, 7, 1.5f, 2, 1);
            m.Orb(Gold, 8 * i, 3, 0, 3, 3, 3);
            m.Box(Wood, 11 * i, 0, 1, 4, 9, 5, 35 * i);
            m.Orb(Jade, 13 * i, -4, 2, 2, 2, 2);
            m.Box(Wood, 4 * i, -10, 0, 5, 10, 6, 9 * i);
            m.Orb(Gold, 4 * i, -6, 0, 2, 2, 3.5f);
            m.Box(Brass, 5 * i, -15, 1, 6, 3, 8);
        }
    }, 18);

    /// <summary>交叉的提线架。</summary>
    internal static readonly ArtPart Bar = new(m =>
    {
        m.Box(Wood, 0, 0, 0, 31, 3, 4);
        m.Box(Brass, 0, 1, 0, 4, 3, 21);
        m.Orb(Jade, 0, 3, 0, 3, 2, 3);
        for (int i = -1; i <= 1; i += 2) m.Box(Gold, 14 * i, 0, 0, 2, 4, 5);
    }, 29, 18);

    /// <summary>两根卷轴之间，经线绕过木架变为锦缎。</summary>
    internal static readonly ArtPart Loom = new(m =>
    {
        for (int i = -1; i <= 1; i += 2)
        {
            m.Box(Wood, 12 * i, 0, -5, 3, 28, 4);
            m.Box(Brass, 12 * i, -12, 0, 4, 3, 22);
            m.Box(Gold, 12 * i, 11, -5, 4, 2, 5);
        }
        m.Rod(Brass, 2, -15, 9, -5, 15, 9, -5);
        m.Rod(Wood, 2, -15, -6, 8, 15, -6, 8);
        for (int i = -3; i <= 3; i++) m.Rod(i % 2 == 0 ? Silk : Iris, .65f, 3 * i, 9, -4, 3 * i, -5, 8);
        m.Box(Iris, 0, -8, 10, 19, 8, 2);
        m.Box(Gold, 0, -10, 11, 19, 1, 1);
        m.Box(Silk, 0, -8, 11, 4, 4, 1, 45);
    });

    /// <summary>捞纸竹帘，帘面和两侧扶手留有空隙。</summary>
    internal static readonly ArtPart Screen = new(m =>
    {
        m.Box(Silk, 0, 0, 0, 27, 1, 20);
        for (int i = -4; i <= 4; i++) m.Box(0xd3a364, i * 3, .6f, 0, .8f, 1, 20);
        for (int i = -1; i <= 1; i += 2)
        {
            m.Box(Wood, 14 * i, 0, 0, 3, 4, 22);
            m.Box(Brass, 0, 0, 10 * i, 31, 4, 2);
            m.Rod(Brass, 1, 14 * i, 1, -5, 14 * i, 5, -5, 14 * i, 5, 5, 14 * i, 1, 5);
        }
    }, 43, 34);

    /// <summary>乌铁矿石的侧面长出几簇晶芽。</summary>
    internal static readonly ArtPart Ore = new(m =>
    {
        m.Orb(0x465571, 0, -5, 0, 15, 9, 12);
        for (int i = -1; i <= 1; i++)
        {
            m.Box(i == 0 ? Jade : Steel, 7 * i, i == 0 ? 4 : 0, 2, 6, i == 0 ? 22 : 16, 7, -25 * i);
            m.Orb(Silk, 10 * i, i == 0 ? 15 : 7, 2, 3, 3, 3);
            m.Orb(Gold, 8 * i, -6, 9, 3, 2, 3, 30);
        }
    });
}
