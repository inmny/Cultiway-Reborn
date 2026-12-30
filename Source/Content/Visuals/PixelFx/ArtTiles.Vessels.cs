using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>药葫贴在腰边，两枚银针一出一收，药息循脉而上。</summary>
    private static InkReel Healing()
    {
        var shell = Cut("...uhu...", "...hOh...", "..hYYOh..", "..hyYOh..", "...uOu...", "..uRrRu..", ".hYyyyOh.", "hyWyGYYOh", "hyyGgLYOh", "hYyYgYOdh", ".hOOYOhh.", "..uhhhu..");
        var knot = new Strip(1.8f, [new(0, 5, -1, angle: .18f), new(.6f, 6, -1, angle: .53f), new(1.36f, 5, -1, angle: -.1f)],
            [Cut("r..", "RP.", ".R.", ".R.", ".O.", "rr.")]);
        var flask = Bind(Pin(shell), knot);
        var silver = Cut(".Y.", "hYh", ".s.", ".W.", ".S.", ".W.", ".S.", ".W.");
        Strip Follow(float delay) => Trail(3.2f, delay, Pin(silver),
            new(0, 10, 9, a: 0, angle: -.34f), new(.45f, 14, 15, angle: -.53f), new(1, 15, 19),
            new(1.3f, 15, 14), new(1.63f, 15, 15), new(2.16f, 10, 18, angle: .46f),
            new(2.84f, 9, 9, a: 0));
        var sprig = Trail(3.2f, 0, Pin(Herb), new(0, 9, 9, a: 0, size: .4f), new(1, 9, 12, a: .2f, size: .48f),
            new(1.44f, 14, 11, angle: .22f, size: .78f), new(2, 17, 12, angle: .61f, size: .82f), new(2.8f, 20, 16, a: 0, angle: 1, size: .42f));
        return new(10, .074f, Bind(Breathe(9, 6, 2.5f, .6f, .16f, flask), sprig, Follow(0), Follow(-.52f), Spark(15, 10, 1.85f, 3.2f)), flask);
    }

    /// <summary>玉露分成数滴绕行，合拢时浊质沉下。行艺时导管末端重新积露。</summary>
    private static InkReel Distilling()
    {
        var flask = Cut("...ukk..........", "...hYh...gggg...", "...gAmgggaAaAg..", "...gAaaAmgggAg..", "...gAmggg..gmg..", "...gAm......g...", "..hYOOh.........", ".gAaAAmg........", "gaWaAAmmb.......", "gWaAAmmmb.......", "gaAAmmmbb.......", ".gmbbbbB........", "..kOOOk.........");
        var lip = Cycle(1.24f, 12, -1, Cut(".a."), Cut(".A.", ".a."), Cut(".A.", "aWa", "bAb"), Cut("..."));
        var pearl = Cut(".....a.....", "....aAa....", "...aAaAb...", "..aaWAAAb..", ".aWaAAAmmb.", "baWAAammmmb", "baAAaWWaAmb", "baAAaWaaAmb", ".bmAAAAAmb.", "..bbAAmmb..", "....bbb....");
        var heart = new Strip(3.7f, [new(0,0,0),new(.42f,0,1,size:1.1f),new(1,0,0,size:.62f),
            new(2.2f,0,0,size:.72f),new(2.75f,0,0,size:1.12f),new(3.05f,0,0)], [pearl]);
        Strip Ripple(float side) => Trail(3.7f, 0, Pin(Drop), new(0, 0, 0, a: 0, size: .3f), new(.58f, 0, 0, a: 0, size: .44f),
            new(1, 5 * side, 4 * side, size: .56f), new(1.48f, 6 * side, -1 * side, size: .68f),
            new(2, 2 * side, -6 * side, size: .58f), new(2.69f, 0, 0, a: 0, size: .4f));
        var spent = Trail(3.7f, 0, Pin(Cut(".i.", "ihi", "..u")), new(0, 0, 0, a: 0),
            new(2.53f, 0, -3, a: 0), new(2.9f, 1, -6), new(3.36f, 0, -11, a: 0));
        return new(16, .083f, Breathe(13, 11, 2.7f, 1.5f, .09f, heart, Ripple(-1), Ripple(1), spent, Spark(1, 2, .91f, 3.7f)),
            Bind(Pin(flask), new Strip(0, [new(0, -6, 0)], parts: [lip])));
    }

    /// <summary>盏中嫩叶先浮后沉，热气勾勒两层远山。出汤时小壶与茶盏相对。</summary>
    private static InkReel Teacup()
    {
        var pot = Cut("......Y........", ".....gOg.......", "....gmAmg......", "gg.gttaaAg.ggg.", "gAgaaaaAAAgAAAg",
            ".gtWWAAAAmgm.gm", "..gtaAgAAAg..gm", "...gAmYmmmgmgg.", "...gmAgmgbg....", "....gggggg.....");
        var leaf = Trail(3.8f, 0, Pin(Herb), new(0, 5, 13, a: 0, angle: .8f, size: .52f), new(.6f, 3, 10, angle: .48f, size: .82f),
            new(1.6f, -3, 6, angle: -.68f, size: .87f), new(2.25f, 1, 2, angle: .23f, size: .69f), new(2.98f, 0, 1, a: 0, size: .5f));
        var peaks = Cut("..........a.....", ".........aW.....", "....a...aa.a....", "...a.a.aa...a.W.", "..a..W.a.....a.a", ".a....a.........", "a..............a");
        var hills = Trail(3.8f, 0, Pin(peaks), new(0, 0, 2, a: 0, size: .25f), new(.73f, 0, 6, a: .65f, size: .82f),
            new(1.55f, -1, 9, a: .85f), new(2.54f, 1, 11, a: 0));
        var steam = Cycle(1.62f, 0, 5, Cut("a...", ".a..", "..t.", ".a.."), Cut(".a..", "a...", "..a.", "..a."),
            Cut("..a.", ".a..", ".a..", "..a."));
        return new(15, .082f, Breathe(13, 7, 3.2f, .95f, .045f, hills, steam, Pin(Cup), leaf), Pin(pot));
    }

    /// <summary>暖焰内外异拍，火尖跃出的金鲤拱身翻尾，落回焰心后溅起残星。</summary>
    private static InkReel Cookfire()
    {
        var steamer = Cut("......uuu......", ".....uYyYu.....", "...uhYcccOhu...", "..hYOddOdddOh..",
            ".uhOOOOOOOOOhu.", "hhkhuuuuuuhukhO", "hOuOOOYYOOOuuOh", ".uhhhdddddhhhu.", "..uOOOYYOOOdu..", "...uhhhhhhhu...");
        var flame = Cycle(.68f, 0, 0, Fire, Cut("...R.....", "...OR..O.", "..OYY.RR.", ".ROWWOY..", "ROYWWYOO.", "RYWWWWYOR", ".ORYYOR..", "..rrr...."),
            Cut(".....O...", "..O.OYO..", "..ROYYR..", "R.OYWOR..", "ORYWWO.OR", "ROYWWYYOR", ".ROYYOR..", "...rr...."));
        var dish = Pin(Cut("uyyyyyyyyyyyu", ".hRRRRRRRRRh.", "..uhhhhhhuu..", "....kddk....."), 0, -4);
        var fish = Cycle(.53f, 0, 0, Cut("...R...O.", ".OYYO.OR.", "YkWyYOO..", ".OYYO.OR.", "...R...O."),
            Cut("...R.....", ".OYYO...O", "YkWyYOOR.", ".OYYO..RO", "...R....."));
        var leap = Trail(3.4f, 0, fish, new(0, 0, 0, a: 0, size: .45f), new(.8f, 0, 1, a: 0, size: .6f),
            new(1.18f, 3, 7, angle: -1.54f), new(1.75f, 1, 11, angle: -.23f),
            new(2.13f, -4, 8, angle: .72f), new(2.48f, -3, 2, angle: 1.39f), new(2.57f, 0, 0, a: 0, size: .62f));
        return new(15, .082f, Breathe(13, 7, 1.97f, .87f, .06f, dish, flame, leap, Spark(-5, 5, .84f, 3.4f), Spark(3, 7, 2.41f, 3.4f)),
            Bind(Pin(steamer), Spark(4, -4, .3f)));
    }

    /// <summary>腰葫挂红绦，月白酒线从口中逆流，散成三滴。</summary>
    private static InkReel Vintage()
    {
        var jar = Cut("..rrrrrrr..", ".rRPPRRRRr.", "..uYYYOOu..", ".uddhdhddu.", "uhdhOROdhdh", "uddORYROhdu", "udhuOROuhdu", ".udhhhhhdu.", "..uhdddhu..", "...uuuuu...");
        var bottle = Cut("...rrr...", "...hOh...", "..uOOdu..", "..uYdhu..", "...rrr...", ".uhdOOdhu",
            "uhOOYOhhh", "uOddYOhhu", "uOhYrYhhu", "uhdOrOhhu", ".uuhhhu..");
        var ribbon = Cycle(1.2f, 6, -2, Cut("r...", "RR..", ".P..", ".r..", "..r."), Cut("r...", "RR..", ".PR.", "..r.", "...r"), Cut("r...", "R...", ".PR.", ".r..", "r..."));
        var stream = Cut(".....Wy", "....SW.", "...WS..", "....S..", "....WW.", ".....a.", "....S..", "..WW...", "aS.....");
        var pour = new Strip(3.9f, [new(0, 3, 8, a: 0), new(.61f, 3, 8, a: .9f), new(1.84f, 3, 8), new(2.56f, 3, 8, a: 0)], [stream]);
        Strip Bead(float shift) => Trail(3.9f, shift, Pin(Cut(".S.", "SyW", ".a.")), new(0, 0, 4, a: 0), new(.37f, 4, 6),
            new(.81f, 5, 12), new(1.33f, 6, 15), new(1.95f, 1, 16), new(2.42f, -3, 12, a: 0));
        return new(11, .078f, Breathe(10, 7, 3.3f, .76f, .18f, pour, Pin(bottle), ribbon, Bead(0), Bead(-.4f), Bead(-.89f)), Pin(jar));
    }
}
