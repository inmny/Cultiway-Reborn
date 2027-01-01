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

}
