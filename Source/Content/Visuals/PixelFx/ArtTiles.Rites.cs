using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>髓腔透出青焰的断骨。根端两节互扣，刃端偏向内侧。</summary>
    internal static readonly PixelImage Marrow=Cut(
        ".....W...","....WWs..","...kWWS..","...kWSsk.",
        "..kWSSsk.","..kWAsk..","..kWAak..","..kWssk..",
        "..kWSsk..","..kWssk..",".kWWsSSk.","kWWssSWSk",
        "kSSsksssk",".kkk.kkk.");

    /// <summary>前额能见顶骨，两侧下颌各留一道缺口。</summary>
    internal static readonly PixelImage Skull=Cut(
        "....kkkkk....","..kkSWWWSSk..",".kSWWWWWWSsk.",
        "kSWWSSWWWSssk","kWSSSSWWWSSsk","kWSkkSSSkkSsk",
        "kskAAkskAAksk",".kSbbskSbbsk.","..kWskkkSsk..",
        "..ksWSWSWsk..","...ksksksk...","....k.k.k....");

    /// <summary>桃核形的红翅甲虫，背光一侧保留鳞纹。</summary>
    internal static readonly PixelImage Carapace=Cut(
        "..k...k..","..kkykk..",".kLykyLk.","..kgggk..",
        ".kGtkgGk.","kLtGkgGgk","ktGGkgGgk","kGtgkgggk",
        ".kGgkggk.",".kgggggk.","..kiik...","....k....");

    /// <summary>夜幡青面。发际向后隐去，长袖留给飘带逐节活动。</summary>
    internal static readonly PixelImage Pale=Cut(
        ".....gA....","...kAAag...","..kmWAAAk..",".kgAaWAAAk.",
        ".kbWWWWSbk.",".kbkWWSkbk.",".kgAbSbAgk.","..kSkbksk..",
        "..gbAsAbg..","...gbAbg...","....bgk....");

    /// <summary>蛊翼外缘有破口，翅脉从翅根贯到前缘。</summary>
    internal static readonly PixelImage VeinWing=Cut(
        "...aaA..","..aWaat.",".taStAt.",".taAAtg.",
        ".tAaAg..",".tAAg...","..tg....","..m.....");
}
