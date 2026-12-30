using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>一枝春与衔玉灵狐。</summary>
    internal static readonly ArtPart Tree = new(SpringBranch()), Fox = new(JadeFox());

    /// <summary>枝从肩后斜出，两梢错季。嫩芽展叶，花落后才见朱果。</summary>
    private static InkReel SpringBranch()
    {
        var twig = Cut(
            "...............LH...",
            "..............GuH...",
            ".............Guh....",
            "............kchu..u.",
            ".........G..uhu.uu..",
            ".........h.khuuu....",
            ".....GL..huhhu......",
            "......Ghuhuh........",
            ".......uhhk.........",
            "....uuhhhk..........",
            "...uhhukk...........",
            "..uhuk..............",
            ".uhk................",
            "uk..................");
        var left = Cut("kgGGGL.", "kmtLGg.", ".gmGgk.", "..kkk..");
        var right = Cut("....GLk", "..GLGgk", ".Gttmg.", "gmggk..");
        var droop = Cut(".ggk.", "gtGgk", ".gtGk", "..gLk", "...g.");
        var leaf = new Strip(2.5f, [new(0,6,2,angle:-.1f),new(1.03f,6,2.5f,angle:.19f),
            new(1.87f,6,2,angle:-.2f)], parts: [Pin(right, 3, 1), Pin(droop, 2, -2)]);
        var stages = new[]{
            Cut(".l.","gpg",".g."),
            Cut(".il..","ilWl.","lWYPi",".iPi.","..i.."),
            Cut("..i.i..",".lWiWi.","iWPPlWi",".iYyPi.","illPlWi",".iWiPi.","..i.i.."),
            Cut(".Gg.",".gg.",".RPi",".pr."),
            Cut("..gG..",".gkgG.","irRRri","rYPRRr","iRRRri",".irrH.")};
        Strip Bloom(float x, float y, float shift) => new(5.5f, [
            new(0,x,y,0,.7f),new(.65f,x,y,1),new(1.08f,x,y,2),
            new(2.47f,x,y,1),new(2.73f,x,y-1,3),new(3.23f,x,y-2,4),
            new(4.76f,x,y-2,4),new(4.98f,x+.7f,y-3,4,.52f),new(5.2f,x+1,y-5,4,0),
            new(5.26f,x,y,0,0)], stages, shift: shift);
        Strip Petal(float x, float y, float shift) => new(5.5f, [
            new(0,x,y,a:0),new(2.12f,x,y,a:0),new(2.44f,x+1,y),new(2.83f,x+3,y-3,1),
            new(3.35f,x-1,y-7),new(3.83f,x-4,y-9,1),new(4.46f,x-2,y-15,a:0)],
            [Cut("lW", ".P"), Cut("Pl")], shift: shift, detail: .24f);
        var branch = Bind(Pin(twig), Pin(left, -2, 3), Pin(right, 4, 7), Pin(left, 2, 7), Pin(droop, -6, -4),
            leaf, Bloom(6, 6, 0), Bloom(-3, 1, 2.32f), Petal(6, 6, 0), Petal(6, 6, -.34f), Petal(-3, 1, 2.32f));
        var home = new Strip(3.7f, [new(0,10,10,angle:-.04f,back:true),new(1.2f,9,11,angle:.09f,back:true),
            new(2.7f,10,10.5f,angle:.03f,back:true)], parts: [branch]);
        return new InkReel(21, .078f, home, branch);
    }

    /// <summary>尾尖先扬后收，耳根和前爪各自迟一拍。绕到主人背后换向，停步时低头眨眼。</summary>
    private static InkReel JadeFox()
    {
        var tails = new[]{
            Cut("......yyW",".....yWWu","....dyyu.","...dOOh..","..dOOdh..",".uOOdh...","uhdhu....",".uu......"),
            Cut("....WWy","...yWyu","...OOu.","...dOu.","..dOOu.",".dOOdu.","udOdu..",".uuu..."),
            Cut("..WWy..",".yWyu..","..dOdu.","...dOu.","...dOOu","..dOOOu",".uOOdu.","uhhu...")};
        var tail = new Strip(1.65f, [new(0,6,.6f),new(.27f,5,1.3f,1),new(.58f,5,2,2),
            new(.81f,5,2,2),new(1.1f,5,1,1),new(1.4f,6,0)], tails);
        var torso = Cut("..huuuu..", ".hyyOOdu.", "uyWWyOOhu", ".hyaAdOdu", ".hWAaydhu", ".uWhyOOhu", ".uhuuhhu.");
        var face = Cut(".u.....u.", "udu...udu", "uPOdddOPu", ".hOyyOdu.", "uyyOyOyyu", "uyWyWyWyu", ".uykWWyu.", "..uhyuu..");
        var eyes = new Strip(2.45f, [new(0, 0, -1), new(1.73f, 0, -1, 1), new(1.93f, 0, -1)],
            [Cut("k...k"), Cut("hh.hh")]);
        var head = new Strip(3.1f, [new(0,-2,3),new(.8f,-2,3),new(1.04f,-2,4,angle:.16f),
            new(1.7f,-2,4,angle:.09f),new(2.06f,-2,2.6f),new(2.32f,-2,3)], parts: [Pin(face), eyes]);
        var feet = Cycle(.48f, 0, -4, Cut("uyk.uyk"), Cut(".ykuyk."), Cut("uyk.uyk"), Cut("uyk..yk"));
        var sit = Bind(tail, Pin(torso, 0, -1), Pin(Cut("uyk.uyk"), 0, -4), head);
        var run = Bind(tail, Pin(torso, 0, -1), feet, head);
        var walk = new Strip(5.8f, [
            new(0,14,5),new(.96f,14,5),new(1.17f,15,4,1),
            new(1.61f,9,8,1,angle:-.13f),new(2.06f,-3,4,1,angle:.07f),new(2.46f,-12,5,1),
            new(2.68f,-15,6,flip:true),new(3.29f,-15,6,1,flip:true),
            new(3.64f,-11,11,1,size:.95f,back:true,flip:true),
            new(4.16f,0,12,1,size:.87f,back:true,flip:true),
            new(4.75f,11,10,1,back:true,flip:true),new(5.04f,15,6,flip:true),
            new(5.23f,14,5)], parts: [sit, run], select: true);
        var shadow = new Strip(5.8f, [new(0,14,0,a:.39f,back:true),new(1.17f,15,0,a:.42f,back:true),
            new(1.61f,9,0,a:.19f,size:.67f,back:true),new(2.06f,-3,0,a:.41f,back:true),
            new(2.68f,-15,1,a:.4f,back:true),new(3.29f,-15,1,a:.38f,back:true),
            new(3.68f,-11,5,a:0,back:true),new(4.75f,11,4,a:0,back:true),new(5.04f,15,1,a:.35f,back:true)],
            [Cut("..gggggg..", "gggggggggg", "..gggggg..")], detail: .17f);
        var print = new Strip(5.8f, [new(0, 9, 0, a: 0), new(1.43f, 9, 0, a: 0), new(1.64f, 9, 0, a: .76f), new(2.34f, 9, 0, a: 0)],
            [Cut("A.A", ".a.")], detail: .32f);
        return new InkReel(17, .076f, Bind(shadow, print, walk), run);
    }
}
