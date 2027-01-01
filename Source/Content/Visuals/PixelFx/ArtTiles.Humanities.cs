using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>琴面弦枕向内收，两边漆木留出侧棱。</summary>
    internal static readonly PixelImage Lacquer=Cut(
        "..HHhuHHHHHHHH...",".HYYyhOuuuudyHH..","hYhYhhhhhdOOYYOhH",
        "hOuhhhhhhuuuOudhH","HuuhhuuuuuHHuuhH.","..HHHHHHHHHHHHH..");
    /// <summary>朱文印泥。镇纸边缘留缺口。</summary>
    internal static readonly PixelImage Cinnabar=Cut(
        "..rrrrrrrrr.",".rRWWWWWWWrr","rRWrrWrrrWRr","rRWrrWrWrWRr","rRWWWWrWWWRr",
        "rRWrrrrWrWRr","rRWWrWWWrrRr","rRrWrWrWWWRr","rRWWWWWrWWRr",".rrrrrrrrrr.","..HHHHHHHH..");
    /// <summary>顶面覆着青苔，碑上错字依次残缺。</summary>
    internal static readonly PixelImage Stela=Cut(
        "....kgmtk....","..kmtSWWWsk..",".ktWSsssssBk.","kgSSkSSsksBBk","kSWSkkksksBBk",
        "kSWSsOOYksBBk","kSSskYksksBBk","ktSskOOYksBBk","kSSskkOkksBBk","kSSskYOYksBBk",
        "kmSskkOYksBkk","kgSskkskksBkk","ktSSsssksBBkk",".ksmtkkkBBkk.","kssSWSsssBBkk",
        "ktsksstmgkBBk",".kkkkkkkkkkk.");
    /// <summary>水墨皴染只画一段岩肩，由落点的远近层叠成景。</summary>
    internal static readonly PixelImage InkBluff=Cut(
        "......mmttm.....","...gmmmtWttmg...","..gttWWSSSsmkg..",".gtSWWSSsgmmkg..",
        ".kSWSSttmssskkm.","kWSSkkgmmgsbkbbk","kSSskmbbbsbkkkbk","gmssbbskbbBkkkB.",
        ".kbtskbskBkkBgmg","smtmsbbkmkbbmmtg","gmsskbbkBBkmgsbb","..gbkkkBBggbbk..","....gmmkgmkk....");
    /// <summary>斗笠边缘斜落，打结草茎略翘。</summary>
    internal static readonly PixelImage StrawHat=Cut(
        ".....uuH.....","....hyyhu....","...hyYYdhu...","..dyOYOYOhu..",".hyyOhdYdOhu.",
        "hYYOdYdhdhhdH","uuddhhuhuhuuH",".HHHuuuuHHHH.","....HHHHH....");
    /// <summary>棋子放大后仍有浅蓝天光、内侧反光和落座时的暗边。</summary>
    internal static readonly PixelImage BlackStone=Cut(
        ".....BBBBB.....","...BBsssssBB...","..BssSSSsskkB..",".BsSWWSSskkkkB.",
        ".BSWWssskkkkBB.","BksSsskkkkkkkBB","BkskkkkkkkkkkBB","BkkkkkkkkkkksBB",
        ".BkkkkkkkkksBB.",".BBkkkkkkksBBB.","..BBBkkkkBBBB..","...BBBBBBBBB...");
    internal static readonly PixelImage WhiteStone=Cut(
        ".....kkkkk.....","...ksWWWWWSk...","..kSWWWWWWWsk..",".kSWWWWWWWWSSk.",
        ".kWWWWWWWWSSsk.","ksWWWWWWWSSSssk","ksSWWWWSSSSsskk","ksSSSSSSSSssskk",
        ".ksSSSSSsssskB.",".kksssssssskBB.","..BkksssskkkB..","...BBBBBBBBB...");
}
