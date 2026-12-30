using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>共用朱砂印，印底留一线红边。</summary>
    internal static readonly PixelImage Stamp = Cut(
        "...kkk...",
        "..kYOdk..",
        "..kOkhk..",
        "...hdh...",
        ".khYyOhk.",
        "kYYOOOddk",
        "khhhhhhhk",
        "krRRRRRrk",
        ".kkkkkkk.");

    /// <summary>狼毫笔尖朝左下，朱色束毫。</summary>
    internal static readonly PixelImage Brush = Cut(
        ".......kk",
        "......kYk",
        "......kdk",
        ".....kOh.",
        ".....kdh.",
        "....kOh..",
        "....kdh..",
        "...kYO...",
        "...krh...",
        "..hWy....",
        ".kWWc....",
        ".kWc.....",
        ".kk......",
        "k........");

    /// <summary>薄宣边缘夹着两道竹压条。</summary>
    internal static readonly PixelImage Paper = Cut(
        "uhOOOOOOOOOOOOOOOhu",
        "hcYYYYYYYYYYYYYYYch",
        "hcWWWWWWWWWWWWWWWch",
        "hcyWWWWWWWWWWWWWWch",
        "hcWWWWWWWWWWWWWWWch",
        "hcWWWWWWWWWWWWWWWch",
        "hcWWWWWWWWWWWWWWWch",
        "hcWWWWWWWWWWWWWWWch",
        "hcWWWWWWWWWWWWWWWch",
        "hcWWWWWWWWWWWWWWWch",
        "hcWWWWWWWWWWWWWWych",
        "hcWWWWWWWWWWWWWWWch",
        "hcWWWWWWWWWWWWWWWch",
        "hcYYYYYYYYYYYYYYYch",
        "uhOOOOOOOOOOOOOOOhu");

    /// <summary>茶汤在盏口以内。汤碗保留青花边。</summary>
    internal static readonly PixelImage
        Cup = Cut(".ggggggggg.", "gaLLLLLLLag", "gAmmGGGmmAg", ".gtaaaaAtg.", "..gmAktmg..", "...ggmgg...", "...kAAgk..."),
        Bowl = Cut(".....yy......", "..yyGLGRWy...", "byWWGWWWWyyyb", "bbaaaaaaaaabb", ".bSWWbWbWSsb.", "..bSbWSWSbb..", "...bbSSsbb...", "....bWasb...."),
        Hammer = Cut(".kkkkkkkkkk..", "kWSSssnSSSsk.", "kSssssbsssbk.", "kbbbbkhbbbk..", ".kkkkOhkkk...", "....kOk......", "....hdh......", "...kOh.......", "...hdh.......", "..kOak.......", "..khk........"),
        Shuttle = Cut("....hdddh....", "..hOYyyyYOh..", "hdOPpPPpPYOdh", "..hOdddddhu..", "....uhhhu...."),
        Ingot = Cut("u..........u.", "hOh..ddd..hYh", "hYYhYyyyYhYOu", ".hYOOYYYOOOh.", "..hddOOOdhh..", "..uOOOOOdu...", "...uuuuuu....");
}
