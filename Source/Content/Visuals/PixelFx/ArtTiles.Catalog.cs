using static Cultiway.Content.Visuals.PixelFx.InkReel;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>每门由一张随身画和一份能交给工序的主体组成。</summary>
    internal static readonly InkReel Gourd, Still, Anvil, Ore, Flag, Compass, Doll, Loom, Screen, Hive,
        Tea, Pot, Wine, Lots, Inkstone, Board, Zither, Staff, Bar;

    /// <summary>先解码所有原画，再组装引用其他分件的画稿，不依赖分文件编译顺序。</summary>
    static ArtTiles()
    {
        Gourd = Healing(); Still = Distilling(); Anvil = Tempering(); Ore = Crystals();
        Flag = Formation(); Compass = Landform(); Doll = Puppet(); Loom = Brocade();
        Screen = Papermaking(); Hive = Swarm(); Tea = Teacup(); Pot = Cookfire(); Wine = Vintage();
        Lots = Divining(); Inkstone = Calligraphy(); Board = Stones(); Zither = Strings();
        Staff = Pilgrim(); Bar = Balance();
    }

    /// <summary>把一组原画挂到局部位置，按自身轻重起落。起手后的动作另取工序进度。</summary>
    private static Strip Breathe(float x, float y, float seconds, float lift, float roll, params Strip[] parts) =>
        new(seconds, [new(0,x,y,angle:-roll),new(seconds*.27f,x+.4f,y+lift),
            new(seconds*.51f,x,y+lift*.65f,angle:roll),new(seconds*.82f,x-.4f,y-lift*.4f)], parts: parts);

    /// <summary>小部件沿同一条路径先后运动。移相也带动部件内部的换帧。</summary>
    private static Strip Trail(float seconds, float shift, Strip piece, params Key[] path) =>
        new(seconds, path, parts: [piece], shift: shift, detail: .19f);
}
