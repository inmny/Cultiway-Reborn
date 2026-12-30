namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>蜂巢层层叠蜡，深色巢门嵌在正中。</summary>
    internal static readonly ArtPart Hive = new(m =>
    {
        m.Lathe(Brass, 9, -13, 13, -7, 13, 0, 10, 7, 5, 12, 2, 13);
        for (int i = -2; i <= 2; i++) m.Ring(Gold, 0, 5 * i, 0, 12 - i * i - i, 1.9f);
        m.Orb(Ink, 0, -4, 13, 4, 5, 2);
        m.Ring(Wood, 0, 14, 0, 3, 1.3f, 90);
    });

    /// <summary>竹筒中高低错落的签条。</summary>
    internal static readonly ArtPart Lots = new(m =>
    {
        m.Lathe(Wood, 8, -16, 10, 3, 8, 3, 7, 0);
        m.Ring(Gold, 0, -13, 0, 9, 1);
        m.Ring(Gold, 0, 3, 0, 10, 1);
        m.Box(Red, 0, -5, 10, 9, 9, 1, 45);
        m.Box(Gold, 0, -5, 11, 2, 6, 1);
        for (int i = -2; i <= 2; i++)
        {
            float y = 15 - i * i, z = i % 2 * 4;
            m.Box(Silk, 4 * i, y * .5f, z, 2.7f, y + 3, 2, -10 * i);
            m.Box(Red, 5 * i, y, z, 3, 3, 2.2f, -10 * i);
        }
    });

    /// <summary>罗盘内外分圈，磁针架在盘上。</summary>
    internal static readonly ArtPart Compass = new(m =>
    {
        m.Lathe(Wood, 13, -4, 16, -2, 16, 1);
        m.Ring(Gold, 0, 1, 0, 15, 1);
        m.Ring(Brass, 0, 1, 0, 9, 1);
        m.Lathe(Dark, 8, 1, 8, 2);
        for (int i = 0; i < 12; i++)
        {
            float a = i * UnityEngine.Mathf.PI / 6;
            m.Orb(i % 3 == 0 ? Red : Silk, 12 * UnityEngine.Mathf.Cos(a), 1, 12 * UnityEngine.Mathf.Sin(a), 1, 1, 1);
        }
        m.Rod(Red, 1.4f, 0, 4, 0, -5, 4, -8);
        m.Rod(Silk, 0.95f, 0, 4, 0, 5, 4, 8);
        m.Orb(Gold, 0, 5, 0, 2, 2, 2);
    }, 51, 46);

    /// <summary>砚池、砚台和斜搁的墨锭。</summary>
    internal static readonly ArtPart Inkstone = new(m =>
    {
        m.Box(0x45536e, 0, -2, 0, 26, 6, 21);
        m.Orb(Ink, 0, 1, -2, 10, 1, 7);
        m.Orb(Jade, -4, 2, -5, 4, .4f, 1);
        m.Box(Ink, 6, 5, 4, 7, 6, 16, 16);
        m.Box(Gold, 6, 5, 8, 7.4f, 6.4f, 2, 16);
        m.Box(Gold, 6, 5, 1, 7.4f, 6.4f, 2, 16);
    }, 41, 37, -15);

    /// <summary>木棋枰有四足，黑白子半圆凸起。</summary>
    internal static readonly ArtPart Board = new(m =>
    {
        m.Box(Brass, 0, -2, 0, 28, 5, 28);
        m.Box(0xffcc7f, 0, 1, 0, 28, 2, 28);
        for (int i = -2; i <= 2; i++)
        {
            m.Box(Wood, 5 * i, 2, 0, .8f, .5f, 21);
            m.Box(Wood, 0, 2, 5 * i, 21, .5f, .8f);
        }
        for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2) m.Box(Wood, 10 * i, -6, 10 * j, 4, 4, 4);
        m.Orb(Ink, 0, 3, 0, 2.4f, 1.5f, 2.4f);
        m.Orb(Ink, 5, 3, 5, 2.4f, 1.5f, 2.4f);
        m.Orb(Ink, -5, 3, -5, 2.4f, 1.5f, 2.4f);
        m.Orb(Silk, 0, 3, -5, 2.4f, 1.5f, 2.4f);
        m.Orb(Silk, 5, 3, 0, 2.4f, 1.5f, 2.4f);
    }, 48, 32, 25);

    /// <summary>竹杖上挂着行囊和小铜铃。</summary>
    internal static readonly ArtPart Staff = new(m =>
    {
        m.Rod(Brass, 1.7f, -5, -20, 0, 3, 15, 0, 7, 18, 0, 11, 16, 0);
        m.Rod(Red, 1, 1, 10, 0, -6, 9, 3, -10, 4, 4);
        m.Orb(Jade, -9, -1, 4, 6, 7, 5);
        m.Ring(Gold, -9, 4, 4, 3, 1);
        m.Orb(Gold, 10, 12, 0, 3, 3, 3);
    }, 16, 34);

    /// <summary>古琴漆底。弦与流苏随真实指法单独绘制。</summary>
    internal static readonly ArtPart Zither = new(m =>
    {
        m.Box(Wood, 0, 0, 0, 31, 3, 7);
        m.Box(Ink, 0, 1, 0, 30, 1.5f, 6);
        for (int i = -1; i <= 1; i += 2) m.Box(Gold, 14 * i, 1, 0, 1.6f, 3, 7);
        for (int i = -5; i <= 5; i++) m.Orb(Silk, i * 2.35f, 2, -2, .44f, .45f, .45f);
    }, 32, 4, 0);
}
