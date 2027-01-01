using PixelFx;
namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>铁锭亮面随上层熔壳向左收，下面一圈是未冷透的内火。</summary>
    internal static readonly PixelImage HotSteel=Cut(
        "....kkkkkkk....","...kWWSSSSsk...","..kWSSsssssBk..",".kSWssssbbBBBk.",
        "ksWWSSSSsssskBk","kbbbsbbbbbBBkkk","kskkBBBBBBkkkHk","khROYYOORRrrHHk",
        ".kkkkkkkkkkkkk.");
    internal static readonly PixelImage SmithsBlock=Cut(
        ".......kkkkkkkkkkk....","...kkkkSSSSSSsssssk...",".kkWWSSSWWWWWSSsssbk..",
        "kbsSSSSSSSsssssbbBBkkk",".kbsbbSSSSSSSSSSSSBssk","..kkkkbbbssbbbbbBBkkk.",
        "......kbbBBBBBBBBk....",".......kbssbBBkkk.....",".......kbssbbBk.......",
        "......ksbbsbbBBk......",".....kssbbbbbBBBk.....","....ksssbbbbBBBBBk....",
        "...kbbbbbbbbBBBBBBk...","...kkkkkkkkkkkkkkkk...");
    /// <summary>折纸鹤的颈与背脊。左右翼由两片纸各自翻动。</summary>
    internal static readonly PixelImage FoldedBird=Cut(
        ".......rrR...","......rWyyrr.","......kSWkkkr","......kWyS...",
        "k....kWyyS...",".k..kWyyS....",".kWkWWySk....","..kWSysk.....",
        "...kSsk......","....kk.......");
    internal static readonly PixelImage PaperWing=Cut(
        "..........SS","........SSWS","......SSWWs.","....SSWWWs..","..SSWWWSs...",
        ".SWWWWSSs...","SWWSSSss....","SSSsssk.....","sss.........");
    /// <summary>翻开的纸楼。檐角保留纸背的灰痕和朱砂印。</summary>
    internal static readonly PixelImage PaperHouse=Cut(
        ".......r.......","......hWh......","....hSWWWSh....","k.hSWWyyyWWSk.k",
        "kkyWWWyyWWWSykk",".kSSbbbbbbbbsk.","...sWShyhSWs...",".kSSWWyyyWWSsk.",
        "kyyyYWyyWYYYyyk",".ksssssssssssk.","..kYWWRRRWWYk..","..kYWSrrrSWYk..",
        "..kyyYrrrYyyk..",".kssSSSSSSsssk.","..kkkkkkkkkkk..");
    internal static readonly PixelImage DewGlass=Cut(
        "...uhyhu...","...uYYhu...","..gAaAaAg..","...gsAsg...","...gWkAg...",
        "..gWSsAAg..",".gWWsskAAg.","gWaAAttABBg","gWaAttAAAgg","gWAtAmAtmgg",
        "gAttAmtmmgk",".gttmtmmgk.","..gmmgggk..","...kkkkk...");
}
