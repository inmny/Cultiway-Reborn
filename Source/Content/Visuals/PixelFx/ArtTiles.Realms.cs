using PixelFx;
using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>金丹和月轮的留白避开道印轮廓。</summary>
    internal static readonly PixelImage GoldCore = Cut(
        "..hhh..", ".hYyyh.", "hYWWYYh", "hWyYOOh", "hYYOOhh", ".hOdhh.", "..hhh.."),
        Moon = Cut("....YYYYY....", "..YYyyyyyYY..", ".YyyyyyyyyyY.", ".YyyyyyyyyyY.",
            "YyyyyyyyyyyyY", "YyyyyyyyyyyyY", "YyyyyyyyyyyyY", "YyyyyyyyyyyyY", "YyyyyyyyyyyyY",
            ".YyyyyyyyyyY.", ".YyyyyyyyyyY.", "..YYyyyyyYY..", "....YYYYY....");

    /// <summary>元婴的小髻、衣袂、两束云带。</summary>
    internal static readonly Strip LittleSpirit = Bind(
        Cycle(1.62f, 0, -5, Cut("..taWWat..", ".aS....Sa.", "t........t"),
            Cut("..taWWat..", "aS......Sa", ".t......t."), Cut("..taWWat..", ".aS....Sa.", "..t....t..")),
        Pin(Cut("....Y....", "...uku...", "..kkhkk..", ".kyyyyyk.", ".kykykyk.", "..tyyyt..",
            ".aSaYaSa.", "WaamAmaaW", "..aaWaa..", ".aabAbaa.", "tSaaWaaSt")),
        Spark(-4, 3, 1.1f), Spark(4, 3, .31f));

    /// <summary>景物的两侧从同一份手绘原稿取形，错半拍开合。近景才保留飘动的花、星和火屑。</summary>
    private static Strip Vista(PixelImage wing, PixelImage mote, float seconds, float lift, float angle)
    {
        Strip Side(int sign) => new(seconds, [new(0,sign*10,0,angle:angle*sign,flip:sign>0),
            new(seconds*.4f,sign*11,1,angle:-angle*sign,flip:sign>0),
            new(seconds*.78f,sign*10,-.5f,angle:0,flip:sign>0)], [wing], shift: sign * .21f);
        Strip Float(int sign, float shift) => Trail(seconds, shift, Pin(mote), new(0, sign * 6, -lift * .5f, a: 0),
            new(seconds * .21f, sign * 10, -lift * .26f), new(seconds * .58f, sign * 15, lift * .45f, angle: .45f),
            new(seconds * .94f, sign * 10, lift, a: 0, angle: -.36f));
        return Bind(Side(-1), Side(1), Float(-1, 0), Float(1, seconds * .42f), Float(1, -seconds * .18f), Float(-1, seconds * .61f));
    }

    /// <summary>丹霞、青岚、剑阙、锦云、万木、天河和群峰。两侧共用笔序，保留不同的轮廓和动势。</summary>
    private static readonly Strip
        Flames = Vista(Cut("..Y..........", "..OY.....O...", "..RO....OY...", "...YO..ROY...", ".O.OYO..YO...",
            "YO..RYY.OYO..", "OY..RYyOOYO..", "RYO.RYyyOYYO.", "ROYROYWyyOYO.", "hOYOYYWWyyYOO", ".hOYYYOOYYYYY",
            "..hRORRRROOOO", "...uhhhuhhhuu"), Cut(".Y", "YO", "R."), 2.2f, 10, .08f),
        Mist = Vista(Cut(".....aa......", "....a..a.....", "...a....a....", "..W...A..W...", "..a..a.a.aa..",
            "...aa..a.....", ".....aa....a.", "..aaa.....a.a", ".aAataa..a..t", "aW....aaatttm",
            ".ttaaAAttmmgg", "...mmttmmgg.."), Cut(".a.", "aAa", ".b."), 3.4f, 9, .14f),
        Towers = Vista(Cut(".....W.......", "....aWa......", "..W.bWS...W..", "..S.bWS..aW..", "..S.bWS..bS..",
            "..b.sWS..bS..", ".YbYuSS.YbY..", ".kYkYyYukYk..", "..u..O...u...", "Y.u.uY..uu..Y",
            ".YhhuuuhhhYY.", "..ukkkkuhu...", "....uuu......"), Cut(".W.", "aSa", ".s."), 2.78f, 10, .085f),
        CloudSilk = Vista(Cut("...i.........", "..iPi........", ".iWyPi.......", ".PvWvPi......", "..iPPvPi.....",
            "l..iWvWPi....", "Pi..lWPvPi...", "vWl..lWPvPi..", ".vWPliPvWvPi.", "..ivWvWPiPvyP",
            "....iPPli..ii", "..li........."), Cut("lW", ".P"), 3.8f, -9, .19f),
        Grove = Vista(Cut(".....L.......", "...gLLG..P...", "..LGggm.lWl..", "..gGGgm..l...", "......h.u..Lg",
            "lP..Ghuu..LGG", "Wll.th...gGGg", "l..uh....ug..", ".uuuhh..u....", "....uhuuh....",
            ".....huuhhu..", ".......hhhhuu"), Cut("lWl", ".P."), 4.7f, -10, .11f),
        Heaven = Vista(Cut("........Y....", ".......nya...", "......v.Y....", "..a..v.......", ".aWaV........",
            "..b..b....n..", "..n...b..n...", "..n....aW....", "...n...Yn....", "....v.a..b...",
            "....nWa...b..", ".....Y.....nb"), Cut(".a.", "aWa", ".a."), 4.2f, 9, .26f),
        Peaks = Vista(Cut(".......a.....", "......aWa....", "...W..att....", "..aW.agmtg...", "..tttamggm...",
            ".gmgmtmggmg..", ".tgmgmgggbm..", "ggmbggbbggmg.", "gggmgmggggbgm", "ammttmaaaammm",
            ".baaammbbaatt", "...btbaaa...."), Cut(".L.", "tmg"), 3.6f, 7, .04f);

    /// <summary>一门一印。起笔与裂印按同一像素坐标，光色来自该门的工课。</summary>
    internal static readonly ArtSeal
        Cauldron = new(Cut("h.....h", "hYYYYYh", ".kRRRk.", "gAmmmAg", "gmYkYmg", ".uOOOu.", ".h...h."), Flames),
        Remedy = new(Cut(".g...G.", "gLG.Gtg", ".gYggg.", "...g...", "..aWa..", ".aaaWa.", "...a..."), Mist),
        Blade = new(Cut(".....aW", "....aWb", "...aSb.", "Y.aSb..", ".YSb...", "..Y....", ".h.Y..."), Towers),
        Sigil = new(Cut("YOYYYOh", "YRyRyRh", "YyrRryh", "YYRRRYh", "YyrYRYh", "YRYYrYh", ".hOOhh."), CloudSilk),
        Array = new(Cut(".Y.....", "hOOOOOh", ".gAaAg.", ".gAYAAg", ".ggggg.", ".u..g..", ".u....."), Heaven),
        PuppetSeal = new(Cut(".ggYgg.", "uYuuuhu", ".a...a.", ".aOOOa.", ".YkYkY.", "..hYh..", "..ulu.."), Towers),
        SilkSeal = new(Cut("p..P..p", "l.PWP.l", "lPWyWPl", "hOOYOOh", ".vWlWv.", ".PYWYP.", "..P.P.."), CloudSilk),
        Shoot = new(Cut(".....LL", "gG..LLg", "gLGgGg.", ".gGgg..", "...g.l.", "..g.lWl", ".ggg.l."), Grove),
        PawSeal = new(Cut("..O.O..", "O.Y.Y.O", "Y.....Y", "...Y...", "..yWO..", ".OYyYO.", ".hh.hh."), Grove),
        Honey = new(Cut("..OOO..", ".Y...Y.", "Y..y..O", "Y.YWY.O", "O..O..h", ".O...h.", "..hhh.."), Grove),
        TeaSeal = new(Cut("...a...", "..a..L.", "...aGg.", "gLLLLLg", "gtaaatg", ".gtAtg.", "..ggg.."), Mist),
        Rice = new(Cut("..Y.W..", ".yWYWy.", "WyyGyyW", "baaaaab", ".bWSWb.", "..bbb..", "..bSb.."), Flames),
        Jar = new(Cut("..rrr..", ".rRRRr.", "..hYh..", ".hOYOu.", "hYdOdhh", "hOdhOhu", ".uhhhu."), Mist),
        CoinSeal = new(Cut("..hOh..", ".hYyYh.", "hYOdOOh", "OOd.dOO", "hYOdOOh", ".hOOdh.", "..uhu.."), Heaven),
        NeedleSeal = new(Cut("..ddd..", ".hmmRR.", "dggRggd", "dmYygmd", "dgWmggd", ".SWmgh.", "..hhh.."), Peaks),
        StarSeal = new(Cut("...a...", "..avn..", ".v.Y.v.", "WyYWYyW", ".v.Y.v.", "..nva..", "...a..."), Heaven),
        Crystal = new(Cut("...W...", ".bWaA..", "aSauAb.", "bAAbmbb", "bmmbYAb", ".bbmbb.", "..bbb.."), Peaks),
        Crane = new(Cut("..W....", "..WS..W", "..WW.S.", "..WSS..", "RYWWWSs", "...sSS.", "....s.."), CloudSilk),
        DewSeal = new(Cut("...a...", "..aAa..", ".aWWAb.", "aWaAAAb", "baAAAmb", ".bammb.", "..bbb.."), Mist);
}
