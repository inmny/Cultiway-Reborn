using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>卷刃、战旌和鬼面分别随手腕、阵风和肩甲运动。</summary>
    internal static readonly PixelImage RuinEdge=Cut(
        "......Y",".....WY","....YWS","...kWSs","..ksWkk","..kSRs.",
        ".kSsOk.",".kSRsk.",".kRYkk.","kRrss..","kkksk..","uYYYYu.",".hHOk..",".kRk...","..H....");
    internal static readonly PixelImage WarSilk=Cut(
        "HcYYYYcH","krRYYRrk","krrORrrk","kHRYYrHk","kHOrOrHk",
        "krHRHHrk","krrHHrHk","kHrrHHk.","kHr.HHk.","kH..r...","k...H...");
    internal static readonly PixelImage AsuraMask=Cut(
        "Y...........Y","OR..kYYYk..RO","kYOkYOROYkOYk",".kRrHYOHHrRk.",
        "kHssRRORRssHk","ksSRHkYkHRskk","kSWYOROROYWSk",".kHHYYRYYHHk.",
        "..YrsOkOsrY..",".kYWhHrHhWYk.","..kYOrrROYk..","...kSWHWSk...","....kHrHk....");
    /// <summary>吞口有暗腔和亮牙，月牙缺处留给吸入的残光。</summary>
    internal static readonly PixelImage Jaw=Cut(
        "...vvnnk...","..vVkBBkk..",".vVk..kBSk.","nVk....kBsk",
        "VBB....kBBk","kBn....sBBk","kBv...kBBVk",".kBkkkBBVk.",
        "..kBBnnVk..","...kVVik...","....ki.....");
    internal static readonly PixelImage VoidTooth=Cut(
        ".....av","....avn","...avnn","..avnVk",".avnVBk","avnVBk.","vnVBk..","nVBk...","Vk.....");
    /// <summary>面具的眼孔透出背后地色。睁合另由瞳线控制。</summary>
    internal static readonly PixelImage Masque=Cut(
        "..v.....l..",".vWv...Plp.",".WWSvvSllp.","kWvWWPPlppk","vWSSPlvllpi",
        "lWk.ilp.kpV",".WSkPlpkli.",".vWvWSllVk.","..SWplppV..","...vWPlV...","....vli....");
    internal static readonly PixelImage SilkEye=Cut(
        ".....l.....","..lvWWvli..",".lvVYkOVlp.","vWViYkOiVlv",
        ".liVYkOVpi.","..ipllppi..",".....p.....");
    internal static readonly PixelImage Silk=Cut(
        "..vvvWWl","..vWllpV",".vWllpp.",".vWplpV.","vWlplp..",
        "vlplpV..","llppV...","plpV....","ipV.....","i.......");
    /// <summary>钱缘上亮下暗，中央方孔与推命的指针各自转动。</summary>
    internal static readonly PixelImage Cash=Cut(
        "...WYYc...","..YtOOmc..",".YmYccYmc.","WOYkkkkYOh",
        "YOck..kcOh","ctYk..kYth","hOYkkkkYOh",".htYccYth.",".uhOOOOhu.","..uhhhuu..","...uuu....");
    internal static readonly PixelImage Sundial=Cut(
        "...Y...","..WYO..","..Yth..","..Ymh..","..Ymh..",".kYAhk.","kOWaWOk",
        ".kYmhk.","..cmh..","..ROr..","..rHr..","...r...");
}
