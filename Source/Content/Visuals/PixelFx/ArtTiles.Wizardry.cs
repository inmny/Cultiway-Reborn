using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>四棱晶尖共用暗色背脊，透明部分避开中心，旋转时仍能看到受光面。</summary>
    internal static readonly PixelImage ManaGem=Cut(
        "....n....","...nWn...","..nWaln..",".naWAvVn.","nvaAnVVnk",
        "nWAvnVikk","kbAnVikb.",".knnVik..","..kbVk...","...knk...","....k....");
    internal static readonly PixelImage Cinder=Cut(
        "....y....","...yY....","...yYO...","..YYyO...","..OYWOR..",
        ".RyWYYR..","rOWyYdRr.","rOyYORRr.","rRYROrrr.",".rOrkhk..",".rkYk....","..rR.....");
    internal static readonly PixelImage MagicBrick=Cut(
        "...kkkkkkkk...","..kyWWWWSyyk..",".kWSWSSySyckk.","kyyccccccuhhbk",
        "kcWWyuuuckhbbk","kccShyyyykhbbk","kcyySccchkhbbk","kccccchhhkbbk.",
        "khhuhhuukbbk..","kkkkkkkkkkk...");
    internal static readonly PixelImage WhiteLock=Cut(
        "...yYYYy...","..ySWWSYy..",".ySsskssYy.","kSk.....kYk","kSk..y..kck",
        "kYy.yWy.yYk","kSyYSWSYYck","kSSySASycck",".kSckbkcck.","..kycscyk..","...kkykk...");
    internal static readonly PixelImage BondLink=Cut(
        ".......kkk..","......kWyyk.",".....kWSkck.","....kWSkkyk.","...kWknyyk..",
        "..kvWvkck...","..kvnWkk....",".kvkkiVk....","kWkknVk.....","kvnnVk......",".kVVk.......","..kk........");
    internal static readonly PixelImage PortalBolt=Cut(
        "...yyyc..","..yWAnyk.",".kWYkkchk","kyAvvVyuk",".kYcYcck.","..kkckk..",
        "...kYk...","..kyYuk..","..kYccuk.","..kYuhk..","..kYccuk.","...kuuk..");
    internal static readonly PixelImage BoneRune=Cut(
        ".kk...kk..","kSSk.kWSk.","kWSSkWSkk.","kkSWyykk..",".kSSck....","..kWck....",
        "...kWck...","...kSSk...","...ksWck..","..kSSWSSk.","..kWkksWck","...k..kck.",".......k..");
    /// <summary>三层背甲和楔形尾，身体收缩时头和足可以分开摆动。</summary>
    internal static readonly PixelImage Basilisk=Cut(
        "......L......",".....gLg.....","..g.gAaAg.g..",".gLgALaAtgLg.",".gGtaAGGttGg.",
        "gALAtGtgmtAGg","gtGGmgmggmGgk","kgmgtLAGgmgk.",".kggGAGtggk..","..kggtgggk...","....kgkk.....");
    internal static readonly PixelImage SapGlass=Cut(
        "....Gg...","...GLg...","..GaLtG..","..GaaLtg.",".gatLWtg.","gaALGmmtg",
        "gLAGttggk","kgGmtgggk",".kgGggkk.","..kkkk...","...gL....");
    internal static readonly PixelImage Iris=Cut(
        "....VVVVV....","..kiPpPpPik..",".ipWnAAAnWpi.","kPWWaAbAAaWpk","kvWAAkBkbAWvk",
        "ipvvabBkbavvi",".ivvvAbAavVi.","..kiVvnlVik..","....iiiii....");
    internal static readonly PixelImage MoonLens=Cut(
        "...iiii...","..iWvWvi..",".iWWavVki.","iWavvvVnki","ivvvnVViik",
        "kSvnVVVikk","kVnnVViikk",".kiiVVikk.","..kiiikk..","...kkkk...");
    internal static readonly PixelImage Grimoire=Cut(
        ".iii......iii.",".iyWik..kiycik","iyWWyykiWWycck","iyWdsWkiWdhyck","iySSWykicdScck",
        "iyWWsykiWWdcck","iyWScykiycycck","kiccsykiycchkk","kiiucykiyiiVkk",".kiViiYiiVikk.","...kkkiikkk...");
    /// <summary>石岛有独立的草台、台基、悬岩和水晶根，塔身留给上层逐节升起。</summary>
    internal static readonly PixelImage Isle=Cut(
        "......kkkkkkk......","...kkyySWWSSyckk...","..kWScWWaAAaySSck..",
        ".kcSSyaAAAnyWSycck.","kycSSWSSsycyycchhuk","kssyyyyccccchhkhbkk",
        ".kssbssbbbkbkbbbkk.",".kbbsgksbbkbsskkk..","..kssgkbskkbsbk....",
        "...kskkbsknkbbk....","....k.kbbkVnkk.....","......kbkkvik......",
        ".......k.kiik......","..........kk.......");
    internal static readonly PixelImage Belfry=Cut(
        "......y......",".....yYk.....",".....yck.....","....kaAk.....","...kaAAbk....",
        "...kaAAbk....","..kSAAbbbk...","..ksAbbbnk...",".kSavbbbnVk..","kYyYcyYcYYyk.",
        ".kWWyccchhk..","..kSayhAchk..","..kSnYbbchk..","..kWWcSccuk..",
        ".kSyWWWSccuk.",".kyYyyyccchk.",".kWSbckbbhk..",".kWSbckbbhk..",".kSSbckbbhk..","..kkkkkkkkk..");
    internal static readonly PixelImage Obelisk=Cut(
        "...y...","..yWc..",".kWWck.",".kycck.","kYyYcck",".kySck.",".kSaWk.",
        ".kSayk.",".kSbck.",".kWcck.",".kScck.","kSyccck","kyyyhkk",".kkkkk.");
    internal static readonly PixelImage Arch=Cut(
        "....yyk....","..kWyYYyk..",".kWcynYcck.","kycVnVnncuk","kYkV...nkyk","kSk.....kck",
        "kYk.....kck","kWk.....kuk","kyk.....kyk","kck.....kck","kyk.....kck","kkk.....kkk");
    internal static readonly PixelImage Vellum=Cut(
        ".kyyYYykk.","kYWWyYccuk",".kWSyScck.",".kyWWcyyk.",".kWhccyyk.",".kyWcchck.",
        ".kWcccyyk.",".kyWhccck.",".kyWSScck.","kycYYYccuk",".kkiiiikk.");
}
