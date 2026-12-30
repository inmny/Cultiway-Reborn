namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>鼎盖中央为提钮，外圈贴合鼎口。</summary>
    internal static readonly ArtPart Lid = new(m =>
    {
        m.Lathe(Dark, 14, -4, 13, -1, 7, 3, 3, 4);
        m.Ring(Gold, 0, -3, 0, 14, 1.2f);
        m.Ring(Brass, 0, 1, 0, 10, 1);
        m.Orb(Gold, 0, 6, 0, 4, 3, 4);
        m.Orb(Jade, 0, 9, 0, 2, 2, 2);
    });

    /// <summary>盏口内收，茶汤留在口沿以下。</summary>
    internal static readonly ArtPart Cup = new(m =>
    {
        m.Lathe(Jade, 5, -8, 6, -6, 11, -2, 14, 6, 12, 6, 11, 3);
        m.Ring(Silk, 0, 6, 0, 13, 1);
        m.Ring(Dark, 0, -7, 0, 5, 1);
        m.Lathe(0x81b139, 11, 3, 11, 4);
    }, 31, 28);

    /// <summary>瓷碗留一道青花，灵膳上覆菜叶。</summary>
    internal static readonly ArtPart Bowl = new(m =>
    {
        m.Lathe(Silk, 6, -9, 10, -6, 14, 3);
        m.Ring(Dark, 0, 2, 0, 14, 1);
        m.Orb(0xffd771, 0, 3, 0, 13, 5, 13);
        m.Orb(Green, -5, 7, 3, 5, 2, 2, 22);
        m.Orb(Red, 4, 7, -2, 3, 3, 3);
    }, 31);

    /// <summary>带铜箍的锻锤。</summary>
    internal static readonly ArtPart Hammer = new(m =>
    {
        m.Rod(Wood, 2.3f, -5, -14, 0, 2, 12, 0);
        m.Box(0x53608c, 1, 6, 0, 24, 11, 11, -15);
        m.Box(Steel, -10, 9, 0, 5, 13, 13, -15);
        m.Box(Gold, 2, 6, 0, 3, 12, 12, -15);
    }, 23, 31, -12);

    /// <summary>织梭内绕一束绛线。</summary>
    internal static readonly ArtPart Shuttle = new(m =>
    {
        m.Orb(Brass, 0, 0, 0, 16, 5, 5);
        m.Box(Wood, 0, 1, 2, 20, 6, 6);
        m.Orb(Red, 0, 2, 4, 8, 3, 2);
        for (int i = -1; i <= 1; i++) m.Box(Silk, i * 4, 2, 6, 1, 4, 1);
    }, 20, 29);

    /// <summary>金锭两头翘起，中间留有凹槽。</summary>
    internal static readonly ArtPart Ingot = new(m =>
    {
        m.Box(Brass, 0, -2, 0, 21, 7, 12);
        for (int i = -1; i <= 1; i += 2) m.Box(Gold, 10 * i, 1, 0, 8, 12, 13, -36 * i);
        m.Orb(Gold, 0, 1, 0, 8, 5, 6);
    }, 25, 37);

    /// <summary>印纽、印台与朱砂。</summary>
    internal static readonly ArtPart Stamp = new(m =>
    {
        m.Box(Red, 0, -10, 0, 22, 4, 20);
        m.Box(Brass, 0, -6, 0, 23, 6, 21);
        m.Box(Gold, 0, -2, 0, 18, 3, 16);
        m.Ring(Gold, 0, 5, 0, 6, 2.5f, 90);
    }, 25, 36);

    /// <summary>狼毫笔尖朝左下，保留落笔位置。</summary>
    internal static readonly ArtPart Brush = new(m =>
    {
        m.Rod(Wood, 2.6f, -4, -7, 0, 9, 19, 0);
        m.Rod(Gold, 3, -3, -5, 0, -1, -1, 0);
        m.Rod(Gold, 3, 6, 13, 0, 7, 15, 0);
        m.Orb(Silk, -5, -10, 0, 4, 7, 4, -24);
        m.Rod(Ink, 2.2f, -7, -13, 0, -9, -19, 0);
    }, 10, 18, 0);

    /// <summary>生宣边缘由薄竹条压平，保留中间的书写区域。</summary>
    internal static readonly ArtPart Paper = new(m =>
    {
        m.Box(0xc59054, 0, 0, 0, 31, 24, 1);
        m.Box(Silk, 0, 0, .6f, 29, 22, .5f);
        for (int i = -1; i <= 1; i += 2) m.Rod(Brass, 1, -16, 12 * i, 0, 16, 12 * i, 0);
    }, 12, 29, 0);
}
