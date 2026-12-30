using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>同一块肩侧位置。剑穗、翼晶、盾尾、兽耳和袖摆各有自己的微小相位。</summary>
    private static InkReel Pendant(int span, Strip piece) => new(span, .063f, piece, piece);

    /// <summary>穗子迟于佩件落下，首尾两拍连续。</summary>
    private static Strip Tassel(float x, float y, float phase) => new(1.42f,
        [
            new(0, x, y, angle: -.32f), new(.39f, x + .5f, y + .2f, angle: .18f), new(.87f, x, y - .16f, angle: .07f),
            new(1.22f, x - .51f, y, angle: -.5f)
        ],
        [Cut(".u.", "kYk", ".R.", "rR.", "r.z")], shift: phase);

    /// <summary>青玉短剑。剑身与坠穗分开，绝不左右翻转整个人物。</summary>
    internal static readonly InkReel JadeEdge = Pendant(8, Bind(
        Tassel(.45f, -6.3f, 0),
        Pin(Cut(
            "...b...", "..bWb..", "..bWb..", "..bWa..", "..bWa..", "..bAb..",
            "..bab..", "k.bAb.k", "kYOWOYk", ".kOYOk.", "...m...", "..kYk.."), 0, .75f)));

    /// <summary>星芒从两片弦月之间穿过。两翼一前一后回转。</summary>
    internal static readonly InkReel SkyShard = Pendant(12, Bind(
        new Strip(2.15f, [new(0, -3, .76f, angle: -.25f), new(1.04f, -4.45f, -.6f, angle: .18f, back: true)],
            [Cut("..V", ".nv", "Vv.", "Vn.", "Vv.", ".nv", "..V")]),
        new Strip(2.15f,
            [new(0, 4.45f, -.6f, angle: .18f, flip: true, back: true), new(1.04f, 3, .76f, angle: -.25f, flip: true)],
            [Cut("..V", ".nv", "Vv.", "Vn.", "Vv.", ".nv", "..V")]),
        Pin(Cut("..B..", ".BaB.", ".bWS.", "bAWvn", "bWaVn", "bSavV", ".bVn.", ".kVn.", "..V.."))));

    /// <summary>斗气留在赤金护心镜。暗红飘带垂到下缘。</summary>
    internal static readonly InkReel OathShield = Pendant(11, Bind(
        Tassel(-2, -4, .08f), Tassel(2, -3.92f, .25f),
        Pin(Cut("....H....", "..HHYHH..", "HHYYWYYHH", "HYrOYOrOH", "HYRrYrROH", "HOROYOzdH",
            "HOrrYrrdH", ".HYRzROH.", ".HOrRrdH.", "..HOYdH..", "...HOH...", "....H...."), 0, .94f)));

    /// <summary>两尾妖火以半拍之差收舒。兽面不跟随尾焰变形。</summary>
    internal static readonly InkReel BeastWick = Pendant(12, Bind(
        new Strip(1.4f, [new(0, -3, -2, angle: -.55f, back: true), new(.71f, -4, -.8f, angle: .27f, back: true)],
            [Cut(".p..", "Rz..", "ROO.", ".zYy", ".pOO", "..rr")]),
        new Strip(1.4f,
            [
                new(0, 3, -2, angle: .55f, flip: true, back: true),
                new(.71f, 4, -.8f, angle: -.27f, flip: true, back: true)
            ],
            [Cut(".p..", "Rz..", "ROO.", ".zYy", ".pOO", "..rr")], shift: .36f),
        Pin(
            Cut("r.......r", "Rr.....rR", "RYrprprYR", "rOWOYOYOr", "rRWWRWWRr", ".WWrWrWW.", ".WbYWYbW.", "..rWyWr..",
                "...rkr..."), 0, 1)));

    /// <summary>原妖丹供住的一缕小婴。发髻、眉心印、朱砂衣领和收放的长袖。</summary>
    internal static readonly InkReel SpiritChild = Pendant(14, Bind(
        new Strip(1.7f, [new(0, 0, -3), new(.74f, 0, -2.48f, angle: .14f)], [
            Cut(
                "k.........k", "pV.......Vp", ".plPRRRPvp.", "..pvyOylp..", "..VpPYPpV..", ".vnpPRPpnv.", ".VvWWWWWvV.",
                "...AaaaA...")
        ]),
        Pin(Cut("...BBk...", "...knB...", "..YOYOk..", ".kBknBBk.", "kBssBkBBk", "knkWYWkBk", "BWWWPWWWk",
            "kckWWWkck", ".kWcccyk.", "..kYRYk..", "...OYO..."), 0, 2.5f)));

    /// <summary>丹照用双珠。小珠沿大珠斜走，入背时整颗归后层。</summary>
    internal static readonly InkReel PairedPearl = Pendant(12, Bind(
        Pin(Cut("..uuu..", ".uYYOu.", "uYWYYOu", "uYYOYdu", "uYOOddh", ".uddhh.", "..hhh..")),
        new Strip(2.34f, [new(0, 4, 1), new(.62f, 0, -2.7f), new(1.15f, -4, -1), new(1.75f, 0, 2.7f, back: true)],
            [Cut(".ppp.", "pWWRp", "pPORr", "pRzrp", ".rrp.")])));

    /// <summary>由两片开合的侧件托出印心。血莲舒瓣、蛊虫振翅、月蚀吞光共用这一种关节。</summary>
    private static InkReel Winged(float beat, float distance, float turn, Strip centre, params string[] petal)
    {
        var image = Cut(petal);

        Strip Wing(int side) => new(beat, [
            new(0, distance * side, 0, angle: turn * side, back: true, flip: side > 0),
            new(.42f * beat, distance * side * .67f, .94f, angle: -turn * side * .55f, flip: side > 0),
            new(.72f * beat, distance * side * .9f, .4f, angle: turn * side * .5f, back: true, flip: side > 0)
        ], [image], shift: side * .036f * beat);

        return Pendant(13, Bind(Wing(-1), Wing(1), centre));
    }

    /// <summary>八派缩到肩侧仍用本派的轮廓。所绘一印只表示来路，不生成魂魄、兵刃或蛊虫。</summary>
    internal static readonly InkReel
        RedChalice = Winged(2.63f, 3.8f, .41f, Pin(Cut("..r..", ".rPr.", ".pWP.", "rWYOr", "pOYOr", ".rOr.", "..p..")),
            "p...", "rP..", "pWP.", ".rPz", ".rRO", "..rp"),
        Gossamer = Winged(.32f, 4.2f, .48f, Pin(Cut("g...g", ".gBg.", ".LBL.", "gBtBg", "gBLBg", ".bgb.", "..g..")),
            ".kbb.", "bAtAb", "bLAtb", ".bmg.", "bLgg.", ".gg.."),
        Eclipse = Winged(2.33f, 4, .69f,
            Pin(Cut("..prr..", ".pBBBp.", "rBBBBBr", "rBBBBBr", "zBBBBBr", ".rBBBp.", "..ppp..")),
            "..pR", ".pO.", "pz..", "p...", "p...", "Rz..", ".zO.", "..rY"),
        HungryEye = Pendant(11, Cycle(1.82f, 0, 0,
            Cut(".V.......V.", "..pV...Vp..", ".VvWVpVWvV.", "VvWvPkPvWvV", "VvvvPkPvvvV", ".VvvvPvvvV.",
                "..pVVVVVp.."),
            Cut("...........", "V.........V", ".VvVVVVVvV.", "..VvvPvvV..", "...VVVVV...", "...........",
                "..........."),
            Cut("...........", "...V...V...", ".VvvVVVvvV.", "VvWWPBPWWvV", ".VvvPBPvvV.", "..VvvpvvV..",
                "...VVVVV..."),
            Cut(".V.......V.", "..pV...Vp..", ".VvWVpVWvV.", "VvWvPkPvWvV", "VvvvPkPvvvV", ".VvvvPvvvV.",
                "..pVVVVVp.."))),
        OssuaryMask = Pendant(11, Bind(Tassel(.4f, -4, .07f), Pin(Cut(
                "..sssss..", ".sWWWWWs.", "kWccWccWk", "kWBBSBBWk", ".BbbWbbB.", ".sWcVcWs.", "..kWWWk..", "..skWks.."),
            0,
            1))),
        SoulRibbon = Pendant(10,
            Bind(
                Pin(Cut("..y..", ".nWn.", "kkYkk", "..Y..", "..n..", "..n..", "..n..", "..n..", "..n..", "..k.."), -2,
                    1),
                new Strip(1.86f, [new(0, .9f, -.1f, angle: -.12f), new(.94f, 1.62f, .22f, angle: .28f)],
                    [Cut("BBBBk.", "bVbVnk", "bSAAbk", "bAbAbk", "bSaAb.", "bVVbV.", "bV.b..", "b..V..")]))),
        WarFang = Pendant(9,
            Bind(Tassel(-.85f, -4.55f, 0),
                Pin(
                    Cut("......H", ".....HY", "....HYW", "...HYWR", "..HYWRH", ".HrWrH.", "HHOHH..", ".YHOH..",
                        "YH..H.."), 0, 1))),
        FateCash = Pendant(10, Bind(Tassel(0, -4.25f, .3f), Pin(Cut(
            "..uhhu..", ".uOYYOu.", "uYYWWYOh", "hYOHHYYh", "hYOHHOdh", "hOOYYOdh", ".hOOOdh.", "..hhhh.."), 0, 1)));
}