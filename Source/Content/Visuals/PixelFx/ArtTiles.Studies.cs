using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>三钱轮流侧翻，到齐才显卦线。起卦时换成装满竹签的筒。</summary>
    private static InkReel Divining()
    {
        var cup = Cut("...R..R...", ".ROO..OY.R", ".YOYROOY.O", "..OYYOY.Y.", ".OYOOOYOO.",
            ".hYYYYYYh.", ".uhddddhu.", ".uhhYdhhu.", ".udhYhdhu.", ".uhdddhuu.", ".uYYYYYYu.", "..uuuuuu..");
        var cash = Cut(".hOh.", "hYYOh", "OY.hO", "hOOdh", ".hOh.");
        var thin = Cut(".O.", "hYO", "hYO", "hdO", ".u.");
        var edge = Cut(".d.", ".Y.", ".Y.", ".O.", ".d.");
        Strip Toss(float x, float y, float shift) => new(4.2f, [
            new(0,x,y),new(.45f,x,y+1,1),new(.63f,x,y+5,2),new(.79f,x,y+7,1),
            new(.92f,x,y+7),new(1.09f,x,y+6,1),new(1.22f,x,y+4,2),new(1.4f,x,y,1),
            new(1.55f,x,y+1),new(1.79f,x,y)], [cash, thin, edge], shift: shift);
        var trigram = Cut("YYYYYYY", ".......", "yy...yy", ".......", "YYY.YYY");
        var sign = new Strip(4.2f, [new(0,14,15,a:0),new(2.42f,14,15,a:0),
            new(2.89f,14,17),new(3.39f,14,17),new(3.95f,14,19,a:0)], [trigram]);
        return new(10, .08f, Bind(Toss(9, 11, 0), Toss(14, 6, -.43f), Toss(19, 11, -.92f), sign), Pin(cup));
    }

    /// <summary>微缩山脉沿地气显现，龙脉的亮点穿过山口，盘心一点朱砂应之。</summary>
    private static InkReel Landform()
    {
        var disk = Cut("....uuuuuuu....", "..uhOYYYYYdhu..", ".hYOhuuhhhuYOu.", "uYhhmmmAbbbhhOu", "hOmggaYAaAggmOh",
            "hYgggggYgggggYh", "hOmggaAYaAggmOh", "uhhhmbbmmbmhhdu", ".hdOhuhuhuhOdu.", "..uhdOOOOOdhu..", "....uuuuuuu....");
        var needle = new Strip(3.5f, [new(0,0,0,angle:-.8f),new(.61f,0,0,angle:.72f),new(1.4f,0,0,angle:1.8f),
            new(2.17f,0,0,angle:.1f),new(2.6f,0,0,angle:-.9f)], [Cut("r", "R", "R", "y", "S", "S", "a")]);
        var ridge = Cut("..........a..........", ".........aWa.........", ".....L..atmta........", "....Lt.atammg...L....",
            "...Ltgtgmgmggg.LtL...", "..ttggmgmgggggttmgL..", ".mggmgmgmgmgmmgmgggm.", "gmgmgmgmgmgmgmgmgggmg");
        var mountains = new Strip(4, [new(0,0,2,a:0,back:true),new(.8f,-4,4,a:.8f,size:1.19f,back:true),
            new(1.53f,-5,5,a:.98f,size:1.24f,back:true),new(3,-1,4,a:.74f,size:1.14f,back:true),new(3.85f,0,1,a:0,back:true)], [ridge]);
        var vein = Trail(4, 0, Pin(Cut(".Y.", "yWy", ".Y.")), new(0, -16, -1, a: 0), new(.41f, -10, -2),
            new(.9f, -6, 1), new(1.39f, -2, -1), new(2.13f, 4, -3), new(2.57f, 10, 0), new(2.99f, 14, 8), new(3.27f, 14, 9, a: 0));
        return new(15, .075f, Bind(mountains, vein, Breathe(15, 8, 3.1f, .82f, .06f, Pin(disk), needle)), Pin(disk));
    }

    /// <summary>悬笔蘸墨，一点、一横、一竖依次落下。完整书写仍取真实笔顺。</summary>
    private static InkReel Calligraphy()
    {
        var stone = Cut("..kkkkkkkkkk.", "ksSSSSSSSSSsk", "kSkbbbbkbksnk", "kskbkkkkkksnk", "kskkkakkkbsbk", "kssbbbbbbssbk", ".kbsssssbbbk.", "..kkkkkkkkk..");
        var letters = new[]{Cut("..k..","...k.",".....",".....",".....",".....","....."),
            Cut("..k..","...k.",".....","kkkkk",".....",".....","....."),
            Cut("..k..","...k.",".....","kkkkk","..k..","..k..","..kk.")};
        var sigil = new Strip(4.25f, [new(0,14,11,a:0),new(.83f,14,11,a:0),new(1,14,11),
            new(1.73f,14,11,1),new(2.39f,14,11,2),new(3.18f,14,12,2,.85f),new(3.78f,15,14,2,0)],
            letters);
        var pen = new Strip(4.25f, [new(0,15,10,angle:-.11f),new(.22f,15,9),new(.86f,18,20),
            new(1.05f,19,19),new(1.34f,15,17),new(1.82f,21,17),new(1.95f,18,17),
            new(2.45f,19,14),new(2.68f,20,16),new(3.55f,21,20,angle:-.23f)], [Brush]);
        var drop = Trail(4.25f, 0, Pin(Cut(".k.", "kkk", ".b.")), new(0, 12, 4), new(.32f, 12, 4, a: 0),
            new(3.22f, 18, 14, a: 0), new(3.59f, 18, 13), new(4, 13, 6));
        return new(13, .078f, Bind(Pin(stone, 12, 4), drop, sigil, pen), Pin(stone));
    }

    /// <summary>身侧黑白二子分合，一隅棋路若隐若现。实战局面仍由棋规落子。</summary>
    private static InkReel Stones()
    {
        var black = Cut(".kkk.", "ksbBk", "kbBBk", "kBBBk", ".kkk.");
        var white = Cut(".bbb.", "bWWWS", "bWyWS", "bSSSb", ".bbb.");
        var grid = Cut("..y...y...y..", "..y...y...y..", "yyYyyyYyyyYyy", "..y...y...y..", "..y...y...y..", "..y...y...y..",
            "yyYyyyYyyyYyy", "..y...y...y..", "..y...y...y..", "..y...y...y..", "yyYyyyYyyyYyy", "..y...y...y..", "..y...y...y..");
        var wood = new Strip(4.4f, [new(0, 0, 0, a: .16f), new(1.18f, 0, 0, a: .83f), new(3.2f, 0, 0, a: .81f), new(3.97f, 0, 0, a: .16f)], [grid]);
        var dark = new Strip(4.4f, [new(0, 6, 4), new(.84f, 4, 7), new(1.15f, 4, 0), new(3.31f, 4, 0), new(3.99f, 6, 3)], [black]);
        var pale = new Strip(4.4f, [new(0, -6, -2), new(1.29f, -5, 2), new(1.65f, 0, 6), new(1.97f, 0, 0), new(3.22f, 0, 0), new(4, -5, -2)], [white]);
        var ghost = new Strip(4.4f, [new(0, 0, -4, a: 0), new(.88f, 0, -4), new(2.1f, 0, -4), new(2.86f, 0, -6, a: 0)], [black], detail: .18f);
        var play = Bind(wood, ghost, dark, pale, Spark(0, 1, 2.28f, 4.4f));
        return new(14, .082f, Breathe(14, 11, 3.78f, .62f, .07f, play), play);
    }

    /// <summary>旧漆琴面、螺钿琴徽与逐段过弦的微光，指法交给原来的曲拍。</summary>
    private static InkReel Strings()
    {
        var wood = Cut(".kkkkk....kkkkkkkkkkkk..", "khOddukkkkuddddddddhhuhk",
            "kYhyyyyyyycycycycycyhYYk", "kOhuuuhuhuhuhuhuhuhuhOOk",
            "kYhdddddddddddddddddhYhk", ".kuhhukkkkuuuuuuuuuuhkk.", "..kkk......kkkkkkkkkk...");
        var sheen = new Strip(3.7f, [new(0,-10,0,a:0),new(1,-10,0,a:0),new(1.19f,-7,0),
            new(2.25f,8,1),new(2.48f,11,1,a:0)], [Cut(".a.", "aWa", ".a.")], detail: .21f);
        var core = Bind(Pin(wood), sheen, Spark(-7, 1, .55f, 3.7f));
        return new(24, .08f, core, core);
    }

    /// <summary>青竹杖轻点，铜铃余摆。短暂山影从杖尖生起，顺着草履印散去。</summary>
    private static InkReel Pilgrim()
    {
        var bamboo = Cut("....uhh..", "...hYOdu.", "..hOh.hOh", "..uYh..h.", "..gGg....", "..hYh....", "..hOh....", "..uOu....",
            "..hOh....", "..hOh....", "..gGg....", "..hOh....", "..hOh....", "..hOh....", "..hOh....", "..uOu....", "..ugu....", "..kkk....");
        var pack = Cut("...uGu..", ".ggmYmg.", "gaAatmmg", "gatmmgmg", ".gmgmgg.", ".gugggg.");
        var bell = new Strip(1.61f, [new(0, 3, 3), new(.33f, 4, 3, angle: .46f), new(.83f, 2, 3, angle: -.42f), new(1.2f, 3, 3)],
            [Cut("r..", "P..", "YY.", "dYO", ".h.")]);
        var staff = Bind(Pin(bamboo), Pin(pack, -4, 1), bell);
        var rap = new Strip(1.61f, [new(0,13,9),new(.6f,12,12,angle:-.18f),new(.94f,13,9),
            new(1.12f,13,9.6f),new(1.26f,13,9)], parts: [staff]);
        var track = Cut("..Y.....L..", ".YdY...Lta.", "d...Y.L..ta");
        var wake = Trail(3.22f, 0, Pin(track), new(0, 8, -1, a: 0), new(.96f, 9, 0, a: 0), new(1.4f, 6, 1, a: .87f),
            new(2.1f, -2, 0, a: .6f), new(2.97f, -9, -2, a: 0));
        var ridge = Cut(".............W.....", "............aWt....", "......a....tmma....",
            ".....Wa...ttmmt...a", "...aamm..ttggmtt.at", "..ttggmtgmgggmmttgg", ".mgggmggmgmggggmgmg");
        var mist = new Strip(1.62f, [new(0,-10,-3,a:0,back:true),new(.38f,-10,0,a:.72f,back:true),
            new(.97f,-10,1,a:.84f,back:true),new(1.51f,-10,3,a:0,back:true)], [ridge]);
        var footprint = Cut("YY", "yY", ".y");
        Strip Step(float x, float y, float delay, bool flip) =>
            new(1.62f, [new(0,x,y,a:0,flip:flip),new(.15f,x,y,flip:flip),
                new(.61f,x,y,a:.65f,flip:flip),new(.85f,x,y,a:0,flip:flip)], [footprint], shift: -delay);
        return new(12, .08f, Bind(rap, wake), Bind(mist, staff, Step(-22, -12, .08f, false),
            Step(-17, -10, .31f, true), Step(-12, -8, .55f, false), Step(-7, -6, .79f, true)));
    }

    /// <summary>横木可作牵线架，也能系钱察势。两端与中央玉扣分色。</summary>
    private static InkReel Balance()
    {
        var bar = Cut("......gAg......", "uhhddhAyAhddhhu", "hOOYYOhAhOYYOOh", "uhhhhhuguhhhhhu");
        var beam = Bind(Pin(bar), new Strip(0, [new(0, 5, -4, size: .65f)], [Coin]));
        return new(15, .08f, Breathe(13, 11, 2.42f, .5f, .32f, beam), Pin(bar));
    }
}
