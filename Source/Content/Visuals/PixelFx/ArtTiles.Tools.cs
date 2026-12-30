using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>斜悬的器胚从白热退到青钢，余烬沿刃飞走。开锋才取出铁砧。</summary>
    private static InkReel Tempering()
    {
        var anvil = Cut("kkkkkkkkkkkkkkk", "bWWSSSSSSSSSSsk", "kSsssssssssbbk.", "kkbbbbbkbkkk...",
            "..kkbbkkk......", "...kbbbk.......", "..kssbbsk......", ".kkkkkkkkk.....", ".hddhhdhhu.....", ".uuuuuuuuu.....");
        var edge = Cut("..k..", ".kWk.", ".kWSk", ".kWSk", ".kWSk", ".kWsk", ".kWsk", ".kWsk", ".kSsk", ".kSbk", ".kSbk", ".kbbk", "..kk.");
        var fire = Cut("..y..", ".yWO.", ".yWO.", ".yWO.", ".YWd.", ".YYd.", ".YYO.", ".OYO.", ".OYd.", ".ORd.", ".RRr.", ".Rrr.", "..r..");
        var hilt = Cut("h...k...h", "hOOhYhOOh", ".hhOOOh..", "...krk...", "...kRk...", "...khk...", "...hYh...");
        var glow = new Strip(3.9f, [new(0, 0, 3, a: 0), new(.34f, 0, 3), new(1.04f, 0, 3, a: .95f), new(2.49f, 0, 3, a: 0)], [fire]);
        var light = Trail(3.9f, 0, Pin(Cut(".W.", "aWa", ".W.")), new(0, 0, -2, a: 0),
            new(1.66f, 0, -2, a: 0), new(1.83f, 0, -2), new(2.43f, 0, 9), new(2.73f, 0, 11, a: 0));
        var blade = new Strip(3.9f, [new(0,14,12,angle:-.5f),new(.29f,14,10,angle:-.44f),
            new(.38f,14,11,angle:-.57f),new(1.91f,14,13,angle:-.24f),new(3.15f,14,12,angle:-.46f)],
            parts: [Pin(edge, 0, 3), glow, Pin(hilt, 0, -6), light]);
        Strip Ember(float sign) => Trail(3.9f, 0, Pin(Cut("Y", "R")), new(0, 14, 9, a: 0), new(.34f, 14, 9),
            new(.64f, 14 + 5 * sign, 14), new(1.23f, 15 + 8 * sign, 8, a: 0));
        return new(15, .074f, Bind(blade, Ember(-1), Ember(1), Spark(16, 22, 1.52f, 3.9f)), Pin(anvil));
    }

    /// <summary>石衣沿裂隙剥离，矿心露出，飞屑与石壳再度闭合。</summary>
    private static InkReel Crystals()
    {
        var heart = Cut("...a...", "..aWa..", ".aWASb.", "aWAAASb", "bAASAmb", "bAmmbbb", ".bAAbb.", "..bAb..", "...b...");
        var rock = Cut("...kk.", "..ksnk", ".knssk", "kssbbk", "ksbYsk", "kbnOkk", ".kbbsb", ".kkbbk", "...kk.");
        var chip = Cut("ksk", "bOb", "kk.");
        Strip Half(float side) => new(3.6f, [
            new(0,side*3,0,flip:side>0),new(.74f,side*3,0,flip:side>0),new(.9f,side*4,0,flip:side>0),
            new(1,side*3,0,flip:side>0),new(1.7f,side*7,side*2,angle:side*.55f,flip:side>0),
            new(2.44f,side*6,side,angle:side*.31f,flip:side>0),new(3.1f,side*3,0,flip:side>0)], [rock]);
        Strip Flake(float side) => Trail(3.6f, .17f * side, Pin(chip), new(0, 0, 0, a: 0), new(1, side * 4, -1, a: 0),
            new(1.53f, side * 6, -6, angle: 1), new(2.25f, side * 2, -8, angle: 3), new(3, -side * 5, -1, a: 0, angle: 5));
        var ore = Bind(Pin(heart), Half(1), Half(-1), Flake(1), Flake(-1), Spark(0, 4, 1.94f, 3.6f));
        return new(16, .074f, Breathe(15, 10, 2.85f, .87f, .1f, ore), ore);
    }

    /// <summary>五方小阵贴地逐边接续，幡脚迎风翻动。</summary>
    private static InkReel Formation()
    {
        var pole = Cut(".Y.", "hOh", ".u.", ".h.", ".h.", ".d.", ".h.", ".h.", ".h.", ".h.", ".h.", ".h.", ".u.", ".u.", ".k.");
        var cloth = Cycle(1.05f, 1, 2,
            Cut("OOOOOOOOO", "gttmmmbb.", "gAmYggb..", "gmtOYgbb.", "ggYtggb..", "bbggbb...", "g..bb.b..", "......g.."),
            Cut("OOOOOOOh.", "gttmmmmbb", "gAAOYggbb", "ggYYOgbb.", "ggAttgb..", ".bbggggb.", ".b..bb..g", "....b...."),
            Cut("OOOOOOOOO", "gttmmggb.", "gAmYggb..", "gmtOYgb..", "ggYtggbb.", "bbgggbbb.", "b..gb..b.", "...b....."));
        var flag = Bind(Pin(pole, -4, 0), cloth);
        var lattice = Cut(".........A.........", ".......at.ta.......", ".....aa..t..aa.....", "...at...a.a...ta...",
            ".aa.....t.t.....aa.", "Aaaaaaataaat...aaaA", ".t..a.a.....a.a..t.", "..ta.t.......t.at..", "...aaa.......aaa...",
            "....Aat.....taA....", "......aaaAaaa......");
        var floor = new Strip(3.6f, [new(0, 0, 0, a: .37f, size: 1.51f, back: true), new(1.85f, 0, 0, a: .92f, size: 1.51f, back: true), new(3, 0, 0, a: .24f, size: 1.51f, back: true)], [lattice]);
        var node = Cut(".Y.", "YWY", ".Y.");
        var cursor = new Strip(3.6f, [new(0,-13,0),new(.72f,0,8,back:true),new(1.44f,13,0),
            new(2.16f,7,-6),new(2.88f,-7,-6)], [node]);
        return new(12, .075f, Bind(floor, cursor, Breathe(14, 6, 2.65f, .52f, .12f, flag)), flag);
    }

    /// <summary>木偶倚肩探身，腕、踝、头各晚一拍。牵机时同一具木偶接受悬丝。</summary>
    private static InkReel Puppet()
    {
        var head = Cut(".uuYu..", "kOyyyOk", "uYccYdu", "uakaaku", ".hdYdh.", "..uuu..");
        var joint = Cut("uYh", ".d.", ".u.", ".O.", ".k.");
        var limb = new Strip(2.7f, [new(0,-4,0,angle:-.46f),new(.73f,-4,1,angle:-.6f),
            new(1.16f,-5,3,angle:-2.5f),new(1.53f,-5,3,angle:-1.9f),new(1.81f,-5,3,angle:-2.5f),
            new(2.23f,-4,0,angle:-.56f)], [joint]);
        Strip Leg(int side) => new(.96f, [new(0, 2 * side, -5, angle: .48f), new(.48f, 2 * side, -5, angle: -.48f)],
            [joint], shift: .18f * side);
        var toy = Bind(Leg(1), Leg(-1), Pin(Cut(".huuh.", "uYvYhu", "hVavVh", ".uVuh.", ".hYdh."), 0, -1),
            Pin(joint, 4, 0), limb, Breathe(0, 4, 1.9f, .42f, .22f, Pin(head)));
        var jump = new Strip(4.8f, [new(0,9,13),new(1.6f,9,13,angle:.17f),
            new(2.17f,14,18,angle:-.12f),new(2.79f,18,7,angle:-.21f),new(3.13f,18,8),
            new(3.74f,18,7),new(4.14f,15,17,angle:.3f)], parts: [toy]);
        return new(14, .071f, Bind(jump, Spark(14, 14, .8f, 4.8f)), toy);
    }

    /// <summary>飞梭穿过三色经丝，一横一横织出菱纹。完整木架只在织造时出现。</summary>
    private static InkReel Brocade()
    {
        var loom = Cut("uhh...........hhu", "uYh...........hYu", "hOOOOOOOOOOOOOOOh", "uYhP.v.W.v.P.hdhu", "uh.PlvlWlvlP..hhu", "uh.P.v.W.v.P..hhu",
            "uh.P.v.W.v.P..hhu", "uh.P.v.W.v.P..hhu", "uh.P.v.W.v.P..hhu", "hOOOOOOOOOOOOOOOh", "uuuPvvvWvvvPlhuuu", "uh.PvYvYvYvP..hhu", "hh.PPPPPPPPP..hhh");
        var weave = Cut("iPPYvvWvvYPPi", "pYvvYWaWYvvYp", "ivvYWaYaWYvvi", "pYvvYWaWYvvYp", "iPPYvvWvvYPPi");
        var silk = Cut("P..v..W..v..P", "l..v..a..v..l", "P..v..W..v..P", "l..v..a..v..l", "P..v..W..v..P", "l..v..a..v..l", "P..v..W..v..P");
        var warp = Cycle(1.4f, 0, 0, silk,
            Cut("P..v..W..v..P", "l..v..a..v..l", ".P.v..W..v.P.", ".l.v..W..v.l.", "P..v..W..v..P", "l..v..a..v..l", "P..v..W..v..P"));
        var fringe = new Strip(2.8f, [new(0,0,-3,a:0),new(1.41f,0,-3,a:.8f),
            new(2.02f,0,-5),new(2.65f,-1,-9,a:0,angle:-.14f)], [Cut("i..Y..Y..Y..i", "v..O..O..O..v", ".l..P.W.P..l.")]);
        var fabric = new Strip(2.8f, [new(0,0,2,a:0,size:.5f),new(.69f,0,2,a:.5f,size:.79f),
            new(1.73f,0,0),new(2.11f,0,-1),new(2.67f,0,-5,a:0)], [weave]);
        var shuttle = new Strip(2.8f, [new(0,-7,4,angle:.24f,size:.66f),new(.56f,7,2,angle:-.14f,size:.7f),
            new(1.21f,-7,0,angle:.15f,size:.71f),new(1.87f,6,-2,angle:-.14f,size:.66f),
            new(2.47f,-6,-4,angle:-.18f,size:.64f)], [Shuttle]);
        return new(17, .076f, Breathe(15, 11, 3.45f, 1.13f, .16f, warp, fringe, fabric, shuttle, Spark(1, 1, 1.08f, 2.8f)), Pin(loom));
    }

    /// <summary>湿纸离帘后折成白鹤，鹤从肩后飞回水面。换帧保留折痕与翅尖。</summary>
    private static InkReel Papermaking()
    {
        var screen = Cut("..uhuhuhuhuhuhu..", ".hYYYYYYYYYYYYYh.", ".hcycycycycycych.", ".hcycycycycycych.",
            "uhcycycycycycychu", "uhcycycycycycychu", ".hcycycycycycych.", ".hcycycycycycych.", ".hYYYYYYYYYYYYYh.", "..uuuuuuuuuuuuu..");
        var open = Cut("sssssssss", "sWWWWWWWS", "sWWWWWWWS", "sWWWWWWWS", "sWWWWWyyS", "sSSSSSSss");
        var fold = Cut("sWWWWWWs", "sSWWWWS.", "sSSWWS..", "sSsWS...", "ssSs....", "sSs.....", "ss......");
        var wings = Cycle(.51f, 0, 0, Cut("....W.....", "....WWS..W", "....WWS.W.", "..s.WSSS..", "ORWWWWWss.", "...SSSs..."),
            Cut("..........", ".........W", "........W.", "..s.SSSS..", "ORWWWWWWs.", "...SWSS..."), Cut(".........W", "..s.SSSSW.", "ORWWWWWss.", "....WSS...", "....WS....", "....W....."));
        var flight = new Strip(4.7f, [new(0,15,5,a:.34f),new(.7f,15,11,angle:-.09f),new(1,15,12,1,angle:.2f),
            new(1.36f,15,13,2),new(2,9,18,2),new(2.66f,-4,21,2),new(3.24f,-12,14,2),
            new(3.59f,-11,10,2,back:true,flip:true),new(4.18f,5,9,2,back:true,flip:true),new(4.5f,15,6,2,0,flip:true)],
            parts: [Pin(open), Pin(fold), wings], select: true);
        return new(17, .087f, Bind(flight, Spark(15, 6, .18f, 4.7f)), Pin(screen));
    }

    /// <summary>三粒灵蜂错开采粉，悬停时吐出六角蜜房。</summary>
    private static InkReel Swarm()
    {
        var cell = Cut(".YYY.", "O...Y", "O.y.Y", "d...O", ".ddd.");
        var comb = Bind(Pin(cell, -4, 0), Pin(cell, 0, 2), Pin(cell, 0, -2), Pin(cell, 4, 0));
        var wing = Cycle(.28f, 0, 0, Cut(".a.a.", ".WSW.", "kYkYk", ".OkO."), Cut(".....", "WaaSW", "kYkYk", ".OkO."));
        Strip Route(float shift, float h) => new(3.4f, [new(0,13,h),new(.44f,14,h+1),new(.92f,19,h+7),
            new(1.5f,15,h+12),new(2.28f,6,h+10,back:true),new(2.87f,9,h+5,back:true)],
            parts: [wing], shift: shift);
        var nest = new Strip(3.4f, [new(0,14,10,a:.15f),new(1,14,11,a:.89f),
            new(2,14,10,a:0)], parts: [comb], detail: .25f);
        return new(14, .072f, Bind(nest, Route(0, 5), Route(.78f, 7), Route(1.84f, 3), Spark(15, 7, .12f, 3.4f)), comb);
    }
}
