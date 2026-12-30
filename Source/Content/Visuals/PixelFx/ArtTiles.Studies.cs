namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>树身分出前后两枝，朱果垂在叶下。</summary>
    internal static readonly ArtPart Tree = new(m =>
    {
        m.Lathe(Dark, 6, -15, 10, -9, 10, -7);
        m.Ring(Gold, 0, -8, 0, 10, 1);
        m.Rod(Wood, 2.3f, 0, -9, 0, -3, -2, 0, 2, 4, 1, 3, 12, 0);
        m.Rod(Brass, 1.4f, -11, 5, 4, -3, -2, 0, 9, 1, -5);
        m.Orb(0x178355, 7, 4, -5, 9, 6, 6);
        m.Orb(Green, -8, 6, 4, 8, 5, 6);
        m.Orb(0x85de49, 0, 12, 0, 9, 5, 8);
        m.Orb(Red, -11, 3, 8, 2, 3, 2);
        m.Orb(Red, 4, 9, 6, 2, 2.5f, 2);
        m.Orb(Gold, 11, 1, -1, 2, 2, 2);
    });

    /// <summary>灵狐环尾抱珠，耳尖和尾梢留白。</summary>
    internal static readonly ArtPart Fox = new(m =>
    {
        m.Orb(0xff9c3d, -2, -4, 0, 8, 10, 7);
        m.Orb(Silk, -2, -5, 4, 6, 8, 4);
        m.Orb(0xff9c3d, 8, -5, -4, 5, 12, 5, -36);
        m.Orb(Silk, 14, 3, -4, 4, 7, 4, -20);
        for (int i = -1; i <= 1; i += 2)
        {
            m.Orb(Brass, -3 + 7 * i, 10, 1, 3, 7, 3, -23 * i);
            m.Orb(Silk, -3 + 8 * i, 14, 1, 2, 3, 2, -23 * i);
            m.Orb(Silk, -2 + 4 * i, -12, 5, 3, 2, 4);
        }
        m.Orb(0xffb646, -3, 5, 3, 10, 8, 7);
        m.Orb(Silk, -3, 2, 8, 8, 4, 4);
        m.Orb(Ink, -3, 3, 12, 1.6f, 1, 1);
        for (int i = -1; i <= 1; i += 2) m.Orb(Ink, -3 + 4 * i, 6, 10, 2, 1.3f, 1.4f, 25 * i);
        m.Orb(Jade, -2, -6, 9, 3, 3, 3);
    }, 14, 34, -10);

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

    /// <summary>浑天仪三重斜环共抱星核。</summary>
    internal static readonly ArtPart Astrolabe = new(m =>
    {
        m.Ring(Brass, 0, 0, 0, 15, 1.5f, 90);
        m.Ring(Gold, 0, 0, 0, 14, 1.2f, 17, 31);
        m.Ring(Iris, 0, 0, 0, 12, 1.3f, 140, -54);
        m.Orb(Jade, 0, 0, 0, 5, 5, 5);
        m.Rod(Gold, .8f, -5, -15, 0, 5, 15, 0);
        m.Orb(Silk, 5, 15, 0, 2, 2, 2);
        m.Orb(Silk, -5, -15, 0, 2, 2, 2);
    }, 18, 63);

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

    /// <summary>山水横卷，画幅夹在两根带金轴头的木杆之间。</summary>
    internal static readonly ArtPart Scroll = new(m =>
    {
        m.Box(Silk, 0, 0, 0, 26, 19, 1);
        for (int i = -1; i <= 1; i += 2)
        {
            m.Rod(Wood, 2, 13 * i, -12, 0, 13 * i, 12, 0);
            m.Rod(Gold, 2.25f, 13 * i, -10, 0, 13 * i, -8, 0);
            m.Rod(Gold, 2.25f, 13 * i, 8, 0, 13 * i, 10, 0);
            m.Box(Brass, 0, i * 9, 0, 25, 1, 1.4f);
        }
        m.Orb(Red, 6, 5, 1, 2, 2, .5f);
        m.Rod(Dark, 1, -11, -4, 1, -4, 5, 1, 1, -2, 1, 5, 1, 1, 10, -4, 1);
        m.Rod(Jade, 1, -10, -6, 1, 1, -4, 1, 7, -6, 1);
    }, 18, 35);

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
