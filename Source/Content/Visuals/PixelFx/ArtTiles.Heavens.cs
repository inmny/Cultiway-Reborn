using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>长卷里藏着一江水，星图随斗柄徐转。</summary>
    internal static readonly ArtPart Scroll = new(RiverScroll()), Astrolabe = new(Dipper());

    /// <summary>画轴和远山固定，江上行舟与云头各走各的。飞禽越过轴头后绕回人物身后。</summary>
    private static InkReel RiverScroll()
    {
        var paper = Cut(
            "uuhhhhhhhhhhhhhhuu",
            "hcyyyyyyyyyyyyyych",
            "hyyyyyyyyyyyRzyyyh",
            "hyyyyytyyyyyzzyyyh",
            "hyyyytmtyyyyyyytyh",
            "hyyymsmgyytyyytmth",
            "hyybmmggtmmtytmmgh",
            "htmgbbgmgmmmtgggkh",
            "hmgkgmmgggtmgkgkkh",
            "hgkgmtmtttttmgggkh",
            "hGgttaaaataaaatggh",
            "htmtttAttttAtttmmh",
            "hcyyyyyyyyyyyyyych",
            "uuhhhhhhhhhhhhhhuu");
        var roller = Cut("kOk", "hYh", "kdk", "hch", "hch", "hch", "hch", "hch", "hch", "hch", "hch", "hch", "hch", "hch", "hch", "kdk", "hYh", "kOk");
        var cloud = new Strip(4.8f, [new(0,-5,1,a:0),new(.8f,-4,1,a:.79f),
            new(3.1f,3,2,a:.76f),new(4.4f,5,2,a:0)], [Cut("..WW..", ".WyWW.", "WWWWWW")]);
        var skiff = new Strip(5.6f, [new(0,-6,-3,a:0),new(.74f,-5,-3),
            new(3.36f,1,-3),new(4.8f,6,-3,a:0)], [Cut(".u..", "kkkk", ".aa.")]);
        var roll = Bind(Pin(paper), cloud, skiff, Pin(roller, -9, 0), Pin(roller, 9, 0));
        var wing = Cycle(.51f, 0, 0, Cut("k...k", ".W.W.", "..k.."), Cut(".....", "kWWWk", "..k.."),
            Cut(".....", "..k..", "kW.Wk"), Cut(".....", "kWWWk", "..k.."));
        var flight = new Strip(5.6f, [
            new(0,-2,1,a:0,size:.52f),new(.49f,-1,2,size:.56f),new(1.28f,3,5,size:.72f),
            new(1.87f,5,10),new(2.45f,-1,14),new(3.1f,-12,12),new(3.68f,-21,9),
            new(4.22f,-24,3,size:.84f,back:true),new(4.83f,-13,5,size:.67f,back:true),
            new(5.18f,-5,3,size:.48f),new(5.4f,-4,1,a:0,size:.48f)], parts: [wing], detail: .13f);
        var book = new Strip(4.6f, [new(0,16,10,angle:-.08f),new(1.7f,16,11,angle:.04f),
            new(3.2f,15,10,angle:.09f)], parts: [roll, flight]);
        return new InkReel(21, .070f, book, Bind(roll, flight));
    }

    /// <summary>斗柄指向斗魁，星芒逐点燃起。星线只在七星相应时接通。</summary>
    private static InkReel Dipper()
    {
        var cold = Cut(".b.", "bWb", ".b.");
        var blue = Cut("..n..", ".bAb.", "nAWAn", ".bAb.", "..n..");
        var white = Cut("..y..", ".vyv.", "yWWWy", ".vyv.", "..y..");
        var gold = Cut(".h.", "hYh", ".h.");
        Strip Star(int i, float x, float y) => new(4.4f, [
            new(0,x,y,0,.8f),new(.18f,x,y,1),new(.33f,x,y,2),new(.56f,x,y,1),
            new(.79f,x,y,0),new(2.8f,x,y,0,.68f),new(3.38f,x,y,0,1)],
            [i == 6 ? gold : cold, blue, white], shift: -.32f * i);
        var threads = Cut(
            ".....aa....................",
            "...aa..aa..................",
            ".aa......aa................",
            "a..........a...............",
            "............aa..........aaa",
            "..............a...aaaaaa..a",
            "...............aaa.......a.",
            "...............a.........a.",
            "................a........a.",
            "................a.......a..",
            ".................a...aaaa..",
            ".................aaaa......");
        var link = new Strip(4.4f, [new(0,0,0,a:.13f),new(1.84f,0,0,a:.44f),
            new(2.4f,0,0,a:.89f),new(2.94f,0,0,a:.36f),new(3.42f,0,0,a:0)],
            [threads], detail: .14f);
        var stars = Bind(link, Star(0, -13, 3), Star(1, -8, 6), Star(2, -3, 4), Star(3, 2, 0), Star(4, 4, -5), Star(5, 11, -4), Star(6, 13, 2), Spark(-11, 5, .26f), Spark(11, -6, 1.3f));
        var sweep = new Strip(6, [new(0,0,19,angle:-.23f,back:true),new(2.3f,2,21,angle:.13f,back:true),
            new(4.4f,-1,20,angle:.24f,back:true)], parts: [stars]);
        var falling = new Strip(4.4f, [new(0,12,24,a:0),new(2.28f,12,24,a:0),
            new(2.55f,7,21),new(2.88f,-4,15,a:.82f),new(3.16f,-12,10,a:0)],
            [Cut("......n", "....nb.", "...v...", "..a....", "yW.....")], detail: .3f);
        return new InkReel(25, .079f, Bind(sweep, falling), stars, daylight: .79f);
    }
}
