using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>棋石的厚边与反光。</summary>
    internal static readonly PixelImage Obsidian = Cut(
        "...BBB...", ".BBsssBB.", "BkWSskkkB", "BksskkkkB", "BkkkkkkkB", ".BkkBBBk.", "..BBBBB..");
    /// <summary>白子保留暗沿，浅地上也能分清。</summary>
    internal static readonly PixelImage Ivory = Cut(
        "...kkk...", ".kkWWWkk.", "kWWWWWWsk", "kWWWWWSsk", "kSSSSSssk", ".ksssssB.", "..BBBBB..");

    /// <summary>鬼火照亮的残面。</summary>
    internal static readonly PixelImage Shade = Cut(
        "...A.....A...",
        "..AaA...AaA..",
        ".bAaaAAAaaAb.",
        ".bASWWWWWSAb.",
        "bASBSSWSSBSAb",
        "bAABBASAABBA.",
        ".bAaWkbkWaAb.",
        "..bbWSSSWbb..",
        "...bWkWkWb...",
        "....bAbAb....");

    /// <summary>墨笔写王，虎眼留金。</summary>
    internal static readonly PixelImage InkFace = Cut(
        ".BBB...BBBBB...BBB.",
        "BWsB.BBSWkWSBB.BsWB",
        "BkBBBSSBBBBBSSBBBkB",
        ".BkSkWSSWkWSSWkSkB.",
        "..BSkSWBBBBBWSkSB..",
        ".BkkBSWWWkWWWSBkkB.",
        ".BSWBBBSSWSSBBBWSB.",
        ".BBWSYBkSWSkBYSWBB.",
        "BkSBWWWSBBBSWWWBSkB",
        ".BWWkWWWBrBWWWkWWB.",
        "..BBWWBkWkWkBWWBB..",
        "....BBWWWBWWWBB....",
        "......BBBBBBB......");

    /// <summary>蛟首。青鬃分件绘制，金角和张口共用同一个支点。</summary>
    internal static readonly PixelImage Wyrm = Cut(
        "....Y.....Y..............",
        "..Y.OY....OY....Y........",
        "...OOOY....OYYYY.........",
        ".....OOY..bAbO...........",
        "..A.bbgOYAaAAAb..........",
        "...AaaAbAAWWWaaAb........",
        "..bAAAaAgbbYYBbgAb.......",
        ".AAAbbgAYYYBYBAbAAbbbAb..",
        "...bgaAabBBBBbbAAaaWWAAb.",
        "..bggbAaaaAAgAAAbbbBgbAAb",
        ".bAmggbbbbbbbbbWWWWWWWWb.",
        "bAAgbbbrBrrrrrrBWBBBWBB..",
        "..gbAbBBrrRrrrrBB...B....",
        "..bAbbAbBRRRRrrrrrrBB....",
        "...bbAAAbbBWWWWWBBBB.....",
        "....AbAbAAAbbbbbbb.......",
        "......b..AAb.............");
}
