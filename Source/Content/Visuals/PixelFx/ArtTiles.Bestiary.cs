using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>飞羽的亮脊偏向受光的一侧。外缘错开三处羽缺，根部是裸露的羽管。</summary>
    internal static readonly PixelImage Pinion=Cut(
        "....k....","...kWk...","...kWSk..","..kWWSk..","..kWSSsk.",
        ".kSWSssb.",".kSWAsk..","kWSSAssk.","kSSSAksk.","kSWsAbk..",
        ".ksSAbk..",".kbSAk...","..kbAk...","...kAk...","...kbk...","....k....");
    /// <summary>乌羽边缘有赤金色的透光带。</summary>
    internal static readonly PixelImage SunPinion=Cut(
        "....r....","...rYr...","...RYOr..","..RYyOkr.","..dYyukr.",
        ".rOYhBBk.",".rYdBbk..","rYOBYBBk.","rOdBduk..","rukBudkr.",
        ".rkBudk..",".ukBYk...","..kkYk...","...uYk...","...uhk...","....k....");
    /// <summary>珠光甲片。覆叠时上方一片压住下方暗根。</summary>
    internal static readonly PixelImage Plate=Cut(
        "...ggggg...",".ggSaaAtgg.","gWaAAtmgmtg","gaAAttmmmtg",
        "gttmtmmgmgk","kgmmmmggggk",".kgmggbbbk.",
        "..kbbbbbkk.","...kbbkk...","....kk.....");
    /// <summary>趾节的厚面与弧形勾甲各自转动。</summary>
    internal static readonly PixelImage Knob=Cut(
        "..kkkk..",".kWWSSk.","kSWSSssk","kSSssbbk","kSssbbbk",".ksbbbk.","..kkkk..");
    internal static readonly PixelImage HookNail=Cut(
        ".......S","......SW",".....SWW","...kSWWs","..kSWSsk",".kSWSSk.",
        ".kSSssk.","ksssbk..","kbbbk...","kbbk....",".kk.....");
    /// <summary>口腔里的锥齿从齿根向尖端收束。</summary>
    internal static readonly PixelImage ToothRoot=Cut(
        "...W...","..SW...","..WWs..","..WWs..",".SWWSk.",".WWSSk.",
        "kWyWSsk","kSYysik","kiisikk",".rrrkk.");
    internal static readonly PixelImage TailFin=Cut(
        "..g...g..",".gLg.gtg.","gLatgtAg.","gAttLtGg.","ggAtAtmgg","..gAAmgg.",
        "..gtAg...","...ggg...","...gmg...","....g....");
    internal static readonly PixelImage MoonEar=Cut(
        "i...........i","ivi.......ivi","iWlv.....vlWi","iWPlvv.vvlPWi",
        "iSWWyWWWyWWSi",".iWSSyWySSWi.",".ivkSWWWSkvi.","..iVkWWWkVi..",
        "..iWAAWAASi..","...iSWWWvi...","....iWpii....",".....iii.....");
    internal static readonly PixelImage MoonFur=Cut(
        ".....a...","...vWv...","..vWWiv..",".vWWWWvi.",".vWvWSSi.",
        "iWWSSSSvi","iaaSvWvvi","ivvvSSvVi",".iVVvvVi.",".iiVVVii.","...iii...");
    internal static readonly PixelImage DragonBrow=Cut(
        "...k...k....k..",".kkAG.gLg..gAk.","kAtgmgLLGgmtgk.","kLmggGLLGggmGgk",
        ".ggtGtaAtGGtgg.","..gWhGtytGhWg..",".kgykgtLtgrygg.",".ktggtLGtgggtk.",
        "..ktAAmytAAtk..","...gAWWgWWAg...","...kgggtgggk...","....gYygyYg....",
        "....kggmggk....",".....kkkkk.....");
    /// <summary>乌冠压在金眼上，两侧背光的墨羽略带藏蓝。</summary>
    internal static readonly PixelImage DawnCrow=Cut(
        "....R...R....","..k.ROuOR.k..","..kBkdYdkBk..",".kbbkBkkBbbk.",
        ".kkYukkkhYkk.","..kuYkYkYuk..","...kBYyYBk...","..kbbkYkbbk..",
        ".kbbBBuBBbbk.","kbbBkOOOkBbbk","kkBkRYyYRkBkk",".kkBrYYOrBkk.",
        "..kBBuddBBk..","...kkBBkkk...",".....kkk.....");
}
