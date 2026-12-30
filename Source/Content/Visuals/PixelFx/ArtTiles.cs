using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>百艺共用的原绘部件。空点保持透明，图案只解码一次。暗边和高光属于图案自身。</summary>
internal static partial class ArtTiles
{
    /// <summary>从上到下排版，像素画布的原点在左下。</summary>
    private static PixelImage Cut(params string[] rows)
    {
        int width = rows[0].Length;
        var image = new PixelSurface(width, rows.Length);
        foreach (var row in rows)
            if (row.Length != width) throw new System.FormatException("百艺画稿宽度不一致 " + row);
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < width; x++)
        {
            if (rows[y][x] == '.') continue;
            Rgba32 c = rows[y][x] switch
            {
                'k' => new(0x24, 0x27, 0x3e),
                'm' => new(0x34, 0x71, 0x66),
                't' => new(0x78, 0xb9, 0x8e),
                'y' => new(0xff, 0xec, 0x9b),
                'u' => new(0x72, 0x42, 0x36),
                'd' => new(0xd8, 0x79, 0x38),
                'i' => new(0x5a, 0x38, 0x5a),
                'n' => new(0x71, 0x71, 0xc5),
                'l' => new(0xe4, 0x84, 0xa7),
                'z' => new(0xd6, 0x6b, 0x4b),
                'H' => new(0x31, 0x1c, 0x2d),
                'h' => new(0x8d, 0x4b, 0x2b),
                'O' => new(0xe9, 0x94, 0x37),
                'Y' => new(0xff, 0xdb, 0x71),
                'R' => new(0xf2, 0x45, 0x36),
                'r' => new(0x8f, 0x17, 0x33),
                'P' => new(0xff, 0x82, 0x97),
                'p' => new(0x8d, 0x31, 0x5b),
                'A' => new(0x4e, 0xdd, 0xce),
                'a' => new(0xba, 0xff, 0xea),
                'B' => new(0x17, 0x18, 0x2c),
                'b' => new(0x16, 0x59, 0x76),
                'G' => new(0x42, 0xad, 0x60),
                'g' => new(0x11, 0x53, 0x48),
                'L' => new(0xc3, 0xf7, 0x70),
                'V' => new(0x64, 0x35, 0x8b),
                'v' => new(0xc4, 0x94, 0xff),
                'S' => new(0xba, 0xdd, 0xec),
                's' => new(0x66, 0x74, 0x96),
                'W' => new(0xff, 0xf9, 0xdc),
                'c' => new(0xe9, 0xbe, 0x88),
                _ => throw new System.FormatException("百艺色板中没有此色")
            };
            image.Set(x, rows.Length - 1 - y, c);
        }
        return image.Capture();
    }

    /// <summary>炉火。</summary>
    internal static readonly PixelImage Fire = Cut(
        "....Y....",
        "...YY..R.",
        ".R.YW.RY.",
        ".RYYWYYR.",
        "RYWWWWYOR",
        "ORYWWYYR.",
        ".RROYYR..",
        "....R....");

    /// <summary>绛雪丹。</summary>
    internal static readonly PixelImage Pill = Cut(
        "..rrr..",
        ".rYYOR.",
        "rYWWYOR",
        "rYWYYRR",
        "rOYYRRr",
        ".rRRRr.",
        "..rrr..");

    /// <summary>双叶。</summary>
    internal static readonly PixelImage Herb = Cut(
        "......ggg",
        "gg...gLLg",
        "gLGgGLGg.",
        ".GGLgg...",
        "...Gg....",
        "...g.....");

    /// <summary>银针。</summary>
    internal static readonly PixelImage Needle = Cut(
        ".HH.",
        "HYOH",
        ".HH.",
        ".Ss.",
        ".Ss.",
        ".Ss.",
        ".Ws.",
        ".Ws.",
        ".Ws.",
        ".W..",
        ".W..",
        ".S..");

    /// <summary>凝露。</summary>
    internal static readonly PixelImage Drop = Cut(
        "...a...",
        "...a...",
        "..aWa..",
        "..aWa..",
        ".aWWAa.",
        "aWWAAAb",
        "baAAAbb",
        ".baAbb.",
        "..bbb..");

    /// <summary>开锋。</summary>
    internal static readonly PixelImage Sword = Cut(
        "...W...",
        "..BSB..",
        "..BWSB.",
        "..BWSB.",
        "..BWSB.",
        "..BWSB.",
        "..BWSB.",
        "..BWSB.",
        "..BASB.",
        "..BASB.",
        "H.HYH.H",
        "HOYYOOH",
        "..HRH..",
        "..HhH..",
        "..HYH..",
        "..HRH..");

    /// <summary>云锦。</summary>
    internal static readonly PixelImage Robe = Cut(
        "...pp....pp...",
        "..pPvppppvPp..",
        ".ppPPWppWPppp.",
        "pPPpPPWWPPpPPp",
        "pPpppPWPPpppPp",
        "pPp.pOYOOp.pPp",
        "pp..pYYOOp..pp",
        "...pPPvpPPp...",
        "...pPvPPPPp...",
        "..pPPYPpYPPp..",
        "..pYYYYYYYYp..",
        "..pppppppppp..");

    /// <summary>朱果。</summary>
    internal static readonly PixelImage Fruit = Cut(
        "...gGGG",
        "..Hgg..",
        ".rRrrr.",
        "rYRRRRr",
        "rWRRRRr",
        "rRRRrrr",
        ".rrrrr.");

    /// <summary>兽足。</summary>
    internal static readonly PixelImage Paw = Cut(
        "..Y.Y..",
        "Y.O.O.Y",
        "O..Y..O",
        "..YYY..",
        ".OYYYO.",
        ".HOHOH.");

    /// <summary>灵蜂。</summary>
    internal static readonly PixelImage Bee = Cut(
        "..aW..Wa..",
        ".BWWBBWWB.",
        "..BBYYBB..",
        ".BYHYHYHB.",
        "BYWHYHYHBB",
        ".BBHYHYB..",
        "...BBBB...");

    /// <summary>桃花。</summary>
    internal static readonly PixelImage Flower = Cut(
        "...pPp...",
        "PP.pWP.PP",
        "pWPPWPWWp",
        ".pPYYYPP.",
        ".ppYOYPp.",
        ".PWYYYPp.",
        "pWPPPPWWp",
        ".pP.pp.P.");

    /// <summary>方孔钱。</summary>
    internal static readonly PixelImage Coin = Cut(
        "..HHHHH..",
        ".HYYYYOH.",
        "HYOOOOOOH",
        "HYOHHHOYH",
        "HYOH.HOYH",
        "HYOHHHOYH",
        "HOYYYYOOH",
        ".HOOOOOH.",
        "..HHHHH..");

    /// <summary>道书。</summary>
    internal static readonly PixelImage Book = Cut(
        "...BBBBBBBBB.",
        "..BaaAAAbbBB.",
        ".BaBbbbbbbB..",
        "BaYBcccbbB...",
        "BaYBcccbbB...",
        "BaYBbbbbBB...",
        "BaYBbbbbB....",
        ".BccWWccB....",
        "..BBBBBB.....");
}
