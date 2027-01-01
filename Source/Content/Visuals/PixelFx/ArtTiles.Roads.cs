using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>金身双目半闭，发髻与额珠分色，颊下收暗。</summary>
    internal static readonly PixelImage Enlightened=Cut(
        ".....kbWbk.....","....kbWWsbk....","...kbbsbbsbk...","..kbsAsAsbsbk..",
        "..bsbsbWbsbsk..",".kbbyWWYWWYbbk.",".kWYYYWRYYYOYk.",
        "YkWuuYYYYuuYOkY","YhYHkkYYkkHOOhO","YhYYYYYOYYYOOhu",
        "uhuYYYWYOYOOhuu","cYuhYYYOOOOhhOc",".O.hYhuuuhhh.O.",
        "....hYOOOch....",".....uhhhu.....");
    /// <summary>阶下金盏留出芯火的位置。</summary>
    internal static readonly PixelImage OilCup=Cut(
        "....Y....","....WO...","...YWW...","...OWYh..","..YRYYO..",
        "kYWWWWWYk","khhhOOdhk",".kghhhgk.","..kgtgk..","...OYh...","..khhhu..");
    /// <summary>微俯的宫灯，分离灯盖、灯壁和两束流苏。</summary>
    internal static readonly PixelImage TempleLight=Cut(
        "....kO....","..kYWYYk..",".YOhOOhOk.","hYYcccOOhu",".RYYWYROh.",
        ".rYYWYROh.",".zYYWYROh.",".hROROROh.","..cOOOOh..","...kuuk...","...O..h...","...r..r...");
    /// <summary>渡船只画船帮和舱口，撑篙人、篷与水痕由落点定位。</summary>
    internal static readonly PixelImage Skiff=Cut(
        ".u...........","hYc.........c","uYcYcccccYYcu","uucccdddccOhu",
        ".hcuhhhhhuhu.",".uOduuuuuuu..","..kkuuuuuk...","....kkkk.....");
    /// <summary>六道轮盘上的阴阳鱼，白瓷腹面保留侧缘。</summary>
    internal static readonly PixelImage Koi=Cut(
        "...kkWWWk..","..kWYYWWsk.",".kYWYkkYSk.","kWSWShYSsk.",
        "kYYSWSSsk..","kSWSSsk....","ksWsk......",".ksk.......","..sk.S.....","...SSk.....");
    /// <summary>红线在菱形绳结两侧折返，结眼镂空。</summary>
    internal static readonly PixelImage Cord=Cut(
        "....Y....","...YRO...","..OrYRO..",".RrR.Rrk.","YRr.Y.rrO",
        ".hRR.rrH.","..hRYrh..","...hzh...","...yOy...","..zR.rz..","..r...r..");
}
