using PixelFx;
using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>鼎盖、炉胆和朱符均能单独交给行艺画稿。</summary>
    internal static readonly PixelImage Lid = Cut(
        ".....k.....",
        "....kYk....",
        "..kkkOkkk..",
        ".kAtmmgggk.",
        "kYYOOOOOdhk",
        ".kkgggggkk.");

    /// <summary>归炉时先压住丹火，再从盖沿泄出一线烟。</summary>
    internal static readonly ArtPart Furnace = new(BronzeTripod());

    /// <summary>纸与朱迹分开落笔。</summary>
    internal static readonly ArtPart Seal = new(Charms(true)), Blank = new(Charms(false));

    /// <summary>明灭两次的细星。</summary>
    private static Strip Spark(float x, float y, float delay, float period = 2.1f) =>
        new(period, [new(0, x, y, 0, 0), new(.08f, x, y, 0), new(.18f, x, y, 1), new(.3f, x, y, 0), new(.49f, x, y, 0, 0)],
            [Cut("y"), Cut(".y.", "yWy", ".y.")], shift: delay, detail: .24f);

    /// <summary>从下到上依次为鼎足、铜腹、炉心、口沿和可起落的盖子。</summary>
    private static InkReel BronzeTripod()
    {
        var belly = Cut(
            ".kkk.........kkk.",
            "kYOhkkkkkkkkkhOk.",
            "kOhkOdrrrrrdOhkOk",
            "kdkkrRRRYRRRrkkdk",
            ".kYOOOOOOOOOOOdk.",
            "..kgmmggggggmgk..",
            ".kgAtmOYyYOgmgkk.",
            ".kmtgOggOggOgghk.",
            ".kgmgtkOOOkgmgkk.",
            "..kggmmgggmggkk..",
            "...kOOdhhhddOk...",
            "...kdhkkkkkhdk...",
            "..kYhk.kkk.khOk..",
            "..kkk.......kkk..");
        var heat = Cycle(.64f, 0, 3.5f,
            Cut("..O...R", ".RYR.RY", "ROYYRYO"),
            Cut("....Y..", "RY.OYO.", "OYYYWYO"),
            Cut("..R.YR.", ".ROYYO.", "ROYWYYR"),
            Cut("..Y....", ".OY.RY.", "RYWYYOR"));
        var front = Cut("kYYyYOOOOOOhk", ".kgggggggggk.");
        var lamp = Cycle(1.6f, 0, -1, Cut("O"), Cut("Y"), Cut("W"), Cut("Y"));
        var core = Bind(Pin(belly), heat, Pin(front, 0, 2), lamp);
        var lid = new Strip(3.6f, [
            new(0,0,5),new(.87f,0,5),new(.96f,0,5.8f,angle:.08f),new(1.04f,0,5),
            new(1.43f,0,5),new(1.62f,-.6f,8.8f,angle:.16f),new(1.9f,-.2f,9.6f,angle:-.04f),
            new(2.47f,.4f,8.7f,angle:-.11f),new(2.7f,0,5),new(2.81f,0,5.6f),new(2.94f,0,5)], [Lid]);
        var vapor = new[]{Cut("..a.",".a..","..t."),Cut(".a..","..a.","...t","..m."),
            Cut("aa...","..a..","...t.","..m..",".m..."),Cut(".a..a","t....","..t..")};
        Strip Smoke(float x, float delay) => new(3.6f, [
            new(0,x,5,a:0),new(1.45f,x,5,a:0),new(1.68f,x,8,0,.92f),new(1.99f,x+1,11,1,.8f),
            new(2.43f,x-1,14,2,.58f),new(2.8f,x-3,16,3,.4f),new(3.15f,x-4,17,3,0)],
            vapor, shift: delay, detail: .16f);
        var home = new Strip(3.6f, [new(0,14,10),new(1,14,11),new(1.53f,14,10),
            new(2.54f,14,12),new(2.78f,14,10),new(3.18f,14,9.6f)],
            parts: [core, Smoke(4, 0), Smoke(-4, -.26f), lid, Spark(6, 9, 1.72f, 3.6f), Spark(-4, 13, 1.43f, 3.6f)]);
        var shadow = new Strip(3.6f, [new(0, 14, 0, a: .42f, back: true), new(2.44f, 14, 0, a: .27f, back: true)],
            [Cut("..gggggggg..", "gggggggggggg", "..gggggggg..")], detail: .22f);
        return new InkReel(17, .069f, Bind(shadow, home), core);
    }

    /// <summary>符纸分成额、身、尾。折角露出背色，敕文走到末笔才迸出火屑。</summary>
    private static InkReel Charms(bool written)
    {
        var head = Cut(".uhhhh.", "hOYYYYh", "hYrrrOh", "hOYYYOh", "hyYyyOh", "hyYyyOh", "hYYyyOh", "hYyyYOh", "hYYyYOh", "hYYyyOh");
        var tail = Cycle(1.2f, 0, -6.5f,
            Cut("hYYYYOh", "hYOYOh.", "hYOOhu.", "hhhhu..", "......."),
            Cut("hYYYYOh", "hYYYYOh", "hYYYOOh", "hYOOOh.", "hhhhh.."),
            Cut("hYYYYOh", "hYYYYYh", ".hYYYOh", "..hOOhh", "...hh.."),
            Cut("hYYYYOh", "hYYYOOh", "hYOOOh.", "hhhhh..", "......."));
        var strokes = new[]{Cut(".....",".....",".....",".....",".....",".....","....."),
            Cut("R.R.R",".rRr.","..r..",".....",".....",".....","....."),
            Cut("r.R.r",".RRR.","..R..",".RRr.","..r..",".....","....."),
            Cut("r.r.r",".rRr.","..r..",".RRr.","..R..",".R.R.","R...R")};
        var script = new Strip(2.4f, [new(0,0,-1,3),new(.94f,0,-1,3),new(1.2f,0,-1,0),
            new(1.32f,0,-1,1),new(1.58f,0,-1,2),new(1.83f,0,-1,3)], strokes);
        var tip = new Strip(2.4f, [new(0,0,2,a:0),new(1.21f,0,2,a:0),new(1.33f,0,2),
            new(1.83f,2,-4),new(2.04f,4,-6,a:0)], [Cut("W")], detail: .23f);
        var slip = written ? Bind(Pin(head), tail, script, tip) : Bind(Pin(head), tail);
        var main = new Strip(2.8f, [new(0,13,12,angle:-.18f),new(.69f,15,14,angle:-.03f),
            new(1.36f,14,15,angle:.23f),new(2.14f,12,13,angle:.08f)], parts: [slip]);
        var orbit = new Strip(4.8f, [
            new(0,18,9,angle:-.4f,size:.75f),new(.66f,13,5,angle:-.6f,size:.69f),
            new(1.25f,0,4,angle:-.25f,size:.64f),new(1.81f,-11,7,angle:.32f,size:.7f),
            new(2.34f,-14,13,angle:.43f,size:.72f,back:true),new(3.02f,-8,18,angle:.27f,size:.62f,back:true),
            new(3.68f,2,19,angle:-.23f,size:.6f,back:true),new(4.4f,16,15,angle:-.43f,size:.7f)], parts: [slip], shift: .52f, detail: .2f);
        var talisman = written ? Bind(Pin(head), tail, Pin(strokes[3], 0, -1)) : slip;
        return new InkReel(10, .078f, Bind(orbit, main), talisman);
    }
}
