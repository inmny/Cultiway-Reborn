using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>百艺共用的原绘部件。空点保持透明，图案只解码一次。暗边和高光属于图案自身。</summary>
internal static class ArtTiles
{
    /// <summary>从上到下排版，像素画布的原点在左下。</summary>
    private static PixelImage Cut(params string[] rows)
    {
        int width = rows[0].Length;
        var image = new PixelSurface(width, rows.Length);
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < width; x++)
        {
            if (rows[y][x] == '.') continue;
            Rgba32 c = rows[y][x] switch
            {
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

    /// <summary>丹炉。</summary>
    internal static readonly PixelImage Furnace = Cut(
        "...HH.......HH...",
        "..HOYH.....HYOH..",
        "..HYHHHHHHHHHYH..",
        "..HOOYYYYYYYOOH..",
        "...HOOOOOOOOOH...",
        "..HOGggggggggOH..",
        ".HYggbAOYOAgGgOH.",
        ".HObggOYWYOgggOH.",
        ".HOgGgGOYOGGggOH.",
        "..HgggGGRGGGgGH..",
        "...HOOOOOOOOOH...",
        "....HOH.RRR.HOH..",
        "...HYOHHYRYHHOYH.",
        "...HHH..OOO..HHH.");

    /// <summary>云纹炉盖。</summary>
    internal static readonly PixelImage Lid = Cut(
        "......HHH......",
        ".....HYWOH.....",
        "......HOH......",
        "....HHHYHHH....",
        "...HgAAYAggH...",
        ".HHggGGOggGgHH.",
        "HOYYYYYYYYYYYOH",
        ".HHHHHHHHHHHHH.");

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

    /// <summary>悬壶。</summary>
    internal static readonly PixelImage Gourd = Cut(
        "......gg...g..",
        "....ggGLggGg..",
        "......HHOH....",
        ".....HOYYOH...",
        "....HYWYYOOH..",
        ".....HYYOOH...",
        ".....rRRRrrr..",
        "....HYOYYOH.rR",
        "...HYWYYOOOH.R",
        "..HYWWYGOOOH.r",
        "..HYYYgLGOOH..",
        "..HOYYGgOOOH..",
        "...HOOOOOHH...",
        "....HHHHH.....");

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

    /// <summary>曲颈玉甑。</summary>
    internal static readonly PixelImage Still = Cut(
        "...HH...........",
        "..HOYH...HHHH...",
        ".HgggHHHHgaaAH..",
        ".HbbgggAAggHgAH.",
        "..HgAHHHHHH.HGH.",
        "..HYOH......HHH.",
        "..HbbH..........",
        ".HgAggH.........",
        "HgWAAggH........",
        "HgAAgggH........",
        "HggGgggH........",
        ".HOOOOH.........",
        ".HH..HH.........");

    /// <summary>玄铁砧。</summary>
    internal static readonly PixelImage Anvil = Cut(
        ".......BBBBBBBB",
        "BBBBBBBSWWSSSsB",
        "BSWWWWWSSssssBB",
        ".BsssssBBBssB..",
        "..BBBssBsBsB...",
        ".....BsBBsB....",
        "....BsssBssB...",
        "...BBBBBBBBBB..");

    /// <summary>锻锤。</summary>
    internal static readonly PixelImage Hammer = Cut(
        "..BBBBBBB....",
        ".BSSWWSSsB...",
        "BsssSSsssB...",
        "BsssBBssBB...",
        ".BBBHOBB.....",
        "....HOH......",
        "....HOH......",
        "....HhH......",
        "....HhH......",
        "....HhH......",
        "....HHH......");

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

    /// <summary>朱砂符。</summary>
    internal static readonly PixelImage Seal = Cut(
        ".HHHHHHHHH.",
        "HOYYYYYYYOH",
        "HYrRRrRrRYH",
        "HYOrYRYrOYH",
        "HYRrrrRrRYH",
        "HYYrYRYrYYH",
        "HYYRrRrRYYH",
        "HYYRYrYRYH.",
        "HYrRRRrRYH.",
        "HYYrYRYYYH.",
        "HYRrRRRrYH.",
        "HYYRYrYYYH.",
        "HOYrRrYYOH.",
        "HOOYYYOOH..",
        ".HHHHHHH...");

    /// <summary>黄笺。</summary>
    internal static readonly PixelImage Blank = Cut(
        ".HHHHHHHHH.",
        "HOYYYYYYYOH",
        "HYOOOOOOOYH",
        "HYOYYYYYOYH",
        "HYOYYYYYOYH",
        "HYOYYYYYOYH",
        "HYOYYYYYOYH",
        "HYOYYYYYOH.",
        "HYOYYYYOYH.",
        "HYOYYYYOYH.",
        "HYOYYYYOYH.",
        "HYOOOOOOYH.",
        "HOYYYYYYOH.",
        "HOOYYYOOH..",
        ".HHHHHHH...");

    /// <summary>印玺。</summary>
    internal static readonly PixelImage Stamp = Cut(
        "...HHH...",
        "..HOYOH..",
        "...HOH...",
        ".HHOOOHH.",
        "HYOOOOOYH",
        "HrrrrrrrH",
        "rRRRRRRRr",
        ".rrrrrrr.");

    /// <summary>灵旗。</summary>
    internal static readonly PixelImage Flag = Cut(
        ".BH.........",
        ".HYH........",
        ".HOHBBB.....",
        ".HOBaAABB...",
        ".HOBAWYaABB.",
        ".HOBaYYAaAB.",
        ".HOBAWYABBB.",
        ".HOBAaBB....",
        ".HOBBB......",
        ".HhH........",
        ".HhH........",
        ".HhH........",
        ".HH.........");

    /// <summary>机关童子。</summary>
    internal static readonly PixelImage Doll = Cut(
        "....HHHHH....",
        "...HOYOOOH...",
        "..HHHHHHHHH..",
        "..HcWcWcWcH..",
        "..HcHcccHcH..",
        "...HcYYccH...",
        "....HRRRH....",
        ".HHHHgYGgHHH.",
        "HHOOHgYggHOOH",
        ".HhHHgGggHHOH",
        ".HOHHOYOOHHOH",
        ".HH.HHhHH.HH.",
        "...HOH.HOH...",
        "...HhH.HhH...",
        "..HHHH.HHHH..");

    /// <summary>偃师横木。</summary>
    internal static readonly PixelImage Bar = Cut(
        "....HHH....",
        "..H.HYH.H..",
        "HHHOHOHOHHH",
        "HOYYYYYYYOH",
        "HHHHHHHHHHH");

    /// <summary>织机。</summary>
    internal static readonly PixelImage Loom = Cut(
        "HH...........HH",
        "HOHHHHHHHHHHHOH",
        "HYOOOOYOOOOOOYH",
        "HhHPcYPpWPcYPHH",
        "HhHpWYPPcYPWPHH",
        "HhHWHYPpcWPWHHH",
        "HYHHHHHHHHHHHYH",
        "HOOYYYYYYYYOOOH",
        "HhHpPPYYPPppHHH",
        "HhHPYYPPYYPPHHH",
        "HhHcYPppPYWPHhH",
        "HOHHHHHHHHHHHOH",
        "HH...h..h....HH");

    /// <summary>飞梭。</summary>
    internal static readonly PixelImage Shuttle = Cut(
        "....HHHHH....",
        "..HHYWWYYHH..",
        "HHOOPPPppOOHH",
        "..HHOYYOOHH..",
        "....HHHHH....");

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

    /// <summary>竹帘。</summary>
    internal static readonly PixelImage Screen = Cut(
        "......HHHHH......",
        "..HHHHcccYYHHHH..",
        "HHYccWWWWWWWccYHH",
        "HOchchchchchchcOH",
        "HhcWWWWWWWWWWcchH",
        "HhchchchchchchchH",
        "HhccccccWWWWccchH",
        ".HHOOOOOOOOOOOHH.",
        "...HHHHHHHHHHH...");

    /// <summary>竹纸。</summary>
    internal static readonly PixelImage Paper = Cut(
        ".HHHHHHHHHHH.",
        "HccWWWWWWWWcH",
        "HcWWWWWWWWcH.",
        "HcWWWWWWWWcH.",
        "HcWWWWWWWccH.",
        "HcWWWWWWccH..",
        "HcccccccccH..",
        ".HHHHHHHHH...");

    /// <summary>灵果木。</summary>
    internal static readonly PixelImage Tree = Cut(
        "........gggg....",
        ".....gggGLLGg...",
        "....gGLGGRYGGg..",
        "..ggGYRLGrrGGggg",
        ".gLLGrrGGGLGLGg.",
        ".gGGGggHgggRYGg.",
        "..gggHhH..grrg..",
        "....HHYH.HHg....",
        "....HhhHhH......",
        ".....HhHH.......",
        "....HhH.........",
        "...HhhH.........",
        "..HhHhHH........",
        ".HgGggggHH......");

    /// <summary>朱果。</summary>
    internal static readonly PixelImage Fruit = Cut(
        "...gGGG",
        "..Hgg..",
        ".rRrrr.",
        "rYRRRRr",
        "rWRRRRr",
        "rRRRrrr",
        ".rrrrr.");

    /// <summary>雪狐。</summary>
    internal static readonly PixelImage Fox = Cut(
        ".B.....B....BB..",
        "BSB...BSB..BWSB.",
        "BSSBBBSSB..BWWB.",
        "BSWWWWWsB.BWWWB.",
        ".BWBWWBWB.BWWSB.",
        ".BSPWWPSB.BSSB..",
        "..BSWWSBBBSsB...",
        "...BrRRBSWSB....",
        "..BSWWSBWsB.....",
        "..BSWSSssB......",
        "..BWBsBBSB......",
        "..BBB.BBB.......");

    /// <summary>兽足。</summary>
    internal static readonly PixelImage Paw = Cut(
        "..Y.Y..",
        "Y.O.O.Y",
        "O..Y..O",
        "..YYY..",
        ".OYYYO.",
        ".HOHOH.");

    /// <summary>蜂房。</summary>
    internal static readonly PixelImage Hive = Cut(
        ".....HHHHH.....",
        "....HYOOOOH....",
        ".HHHHYYYYYHHHH.",
        "HOOOHOYYYHOOOYH",
        "HYOOOHOOOHYYOOH",
        ".HYYYHHHHHOOYH.",
        ".HHHHOOOOOHHHH.",
        "HOOOHYOOOYHOOOH",
        "HYYOHYYYYYHYOOH",
        ".HHHHOOOOOHHHH.",
        "....HHHHHHH....");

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

    /// <summary>青瓷壶。</summary>
    internal static readonly PixelImage Tea = Cut(
        ".....ggg.......",
        "....gAYAg......",
        "...ggAAgg...ggg",
        "gggGgggggg.gAAg",
        "gAAgaWAAAggG.gG",
        ".gaAWWAAGAg..gg",
        "..gAAAAggAgggG.",
        "..gGbAAgAGggg..",
        "...ggGGGGg.....",
        "....ggggg......");

    /// <summary>玉盏。</summary>
    internal static readonly PixelImage Cup = Cut(
        "ggggggggg",
        "gWWAAAWAg",
        ".gAgGgAg.",
        "..gGGGg..",
        "...gAg...",
        "..ggggg..");

    /// <summary>砂锅。</summary>
    internal static readonly PixelImage Pot = Cut(
        "......HHH......",
        "...HHHYYYHHH...",
        ".HHhOOOOOOOhHH.",
        "HHHHHHHHHHHHHHH",
        "HOHhhOYhYOhhHOH",
        ".HHhOROOOROhHH.",
        "..HhhhhhHhhhH..",
        "...HHHHHHHHH...");

    /// <summary>灵膳。</summary>
    internal static readonly PixelImage Bowl = Cut(
        "....WWWWW....",
        "..WWRRWLWWc..",
        ".WLLWYWRWcWc.",
        "BBBSWWWWWSSBB",
        ".BAASSSssAAB.",
        "..BASAAbssB..",
        "...BBbbbBB...",
        "....BBBBB....");

    /// <summary>封泥酒坛。</summary>
    internal static readonly PixelImage Wine = Cut(
        "....rrrrr....",
        "...rYRRRRr...",
        "..rrrYYrrrR..",
        "...HOYYYOH.r.",
        "..HhhOOOhhH..",
        ".HOOORRROhhH.",
        "HhOORYYYRhhHH",
        "HhhRYYHYYRhhH",
        "HhhORYYYRhhHH",
        ".HhhORRRhhHH.",
        ".HHhhOOOhHH..",
        "..HHHHHHHH...");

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

    /// <summary>签筒。</summary>
    internal static readonly PixelImage Lots = Cut(
        "..H..H...H.",
        ".HYHHYH.HYH",
        ".HcHHcHHcH.",
        "HHcHHcHHcH.",
        "HYHchcHcH..",
        ".HYhHhhH...",
        ".HHHHHHHH..",
        "HROOYYOORH.",
        "HRRRrrRRRH.",
        ".HrRYORrH..",
        ".HrYYYRrH..",
        ".HRRYORRH..",
        ".HRRrrRRH..",
        ".HOOYYOOH..",
        "..HHHHHH...");

    /// <summary>寻龙盘。</summary>
    internal static readonly PixelImage Compass = Cut(
        ".....HHHHH.....",
        "...HHYOYOYHH...",
        "..HOGgggggYOH..",
        ".HYgOYOOOYggYH.",
        ".HOgYgBBBgggOH.",
        "HYgOgBsssBgOgYH",
        "HOggBsaWasBggOH",
        "HYgOBsYHYsBOgYH",
        "HOggBsaWasBggOH",
        "HYgOgBsssBgOgYH",
        ".HOgYgBBBgggOH.",
        ".HYggOYOOOYgYH.",
        "..HOYgggggYOH..",
        "...HHYOYOYHH...",
        ".....HHHHH.....");

    /// <summary>浑天仪。</summary>
    internal static readonly PixelImage Astrolabe = Cut(
        ".....BBBBB.....",
        "...BBOOYYOBB...",
        "..BOB.BsB.BOB..",
        ".BYB..BsB..BYB.",
        ".BOB..BsB..BOB.",
        "BOsBsBBYBBsBsOB",
        "BYBBBBWWWBBBBYB",
        "BObBsBBYBBsBsOB",
        ".BOB..BsB..BOB.",
        ".BYB..BsB..BYB.",
        "..BOB.BsB.BOB..",
        "...BBOOYYOBB...",
        ".....BOYOB.....",
        "....BOOYOOB....",
        "...BBBBBBBBB...");

    /// <summary>狼毫。</summary>
    internal static readonly PixelImage Brush = Cut(
        "....HH.",
        "....HYH",
        "....HOH",
        "...HOH.",
        "...HYH.",
        "..HOH..",
        "..HrH..",
        ".BWWB..",
        ".BWsB..",
        ".BsB...",
        ".BB....",
        ".B.....");

    /// <summary>松烟砚。</summary>
    internal static readonly PixelImage Inkstone = Cut(
        "...BBBBBBBB...",
        ".BBssSSSsssB..",
        "BBSBBBBBBBsB..",
        "BSBBBBBBBBsB..",
        "BsssSSSSsssB..",
        ".BBBBBBBBBB...");

    /// <summary>山河卷。</summary>
    internal static readonly PixelImage Scroll = Cut(
        "H...............H",
        "YHHHHHHHHHHHHHHHY",
        "HcWWWcWWWRRWWWWcH",
        "HcWWWWWWWrWWaWWcH",
        "HcWWWGaWWWWggWWcH",
        "HcWagbgWWaGbgGWcH",
        "HcgGgbgGgggbgbgcH",
        "HggbgggbbggbbgggH",
        "HcWaaWWAAAAWaaWcH",
        "HcccccccccccccccH",
        "YHHHHHHHHHHHHHHHY",
        "H...............H");

    /// <summary>珍珑。</summary>
    internal static readonly PixelImage Board = Cut(
        "HHHHHHHHHHHHHHH",
        "HOYYYYYYYYYYYOH",
        "HYhYhYhYhYhYhYH",
        "HYhhhhhhhhhhhYH",
        "HYhYhYhYhYhYhYH",
        "HYhhhBBhhhWWhYH",
        "HYhYhBBYhYWWYYH",
        "HYhhhWWhhBBhhYH",
        "HYhYhWWYhBBYhYH",
        "HYhhhhhhhhhhhYH",
        "HYhYhYhYhYhYhYH",
        "HOYYYYYYYYYYYOH",
        "HHHHHHHHHHHHHHH");

    /// <summary>七弦琴。</summary>
    internal static readonly PixelImage Zither = Cut(
        ".............HHHHH",
        ".........HHHHYOOhH",
        "....HHHHHOOYYWOhhH",
        ".HHHOYcWWcccOOhhhH",
        "HhYYcWWccYhhhhHHR.",
        "HOcccYhhhhHHHH..R.",
        "HhhhhHHHHH......r.",
        ".HHHH...........R.");

    /// <summary>竹杖。</summary>
    internal static readonly PixelImage Staff = Cut(
        "...HHOHHH",
        "..HYOYYOH",
        "..HOHHHOH",
        "...HOH.HH",
        "...HOH.R.",
        "..HOH..r.",
        "..HOH..R.",
        "..HOH....",
        ".HYH.....",
        ".HOH.....",
        ".HOH.....",
        "HOH......",
        "HOH......",
        "HH.......");

    /// <summary>灵矿。</summary>
    internal static readonly PixelImage Ore = Cut(
        "....BB..B...",
        "...BWaBBSB..",
        "..BaAABSSsB.",
        ".BaAbBBsBssB",
        "BsBBBBaBssB.",
        "BssBsAaBbBB.",
        ".BsBBbbbBB..",
        "..BBBBBB....");

    /// <summary>赤金锭。</summary>
    internal static readonly PixelImage Ingot = Cut(
        "HH......HH",
        "HYHHHHHHYH",
        "HYYWWYYYOH",
        ".HYOYYOOH.",
        ".HHOOOOHH.",
        "..HHHHHH..");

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
