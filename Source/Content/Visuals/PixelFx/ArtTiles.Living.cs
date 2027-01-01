using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>林冠向阳面黄绿，根部藏进墨青的内层。</summary>
    internal static readonly PixelImage Canopy=Cut(
        ".....gggg......","...ggGLLGgg....","..gGtLyLLLGg...","..gLLLLGGtGGg..",
        ".gLLGtGggGGLGg.","gGLLGGtGtgmtGg.","gGLGtGgGgmggggg","ggtGggggmgtGGgg",
        ".kgGggggggmgkg.",".kgmgmtmgggkkg.","..kggmggggkkk..","...kkgggggkk...",".....kkkkk.....");
    /// <summary>朝露挂在尚未舒展的嫩芽上。</summary>
    internal static readonly PixelImage Bud=Cut(
        ".......gLg.","..gg...GLLg",".gLLG.gLyGg","gLyLLGgLGg.",
        "gLLGGmGtg..",".gGttggg...","..ggggmg...","....gmg....","....ug.....");
    /// <summary>蜜蜂的胸节、腹带与后足。翅膀由绘制时的拍翼方向另接。</summary>
    internal static readonly PixelImage HoneyBody=Cut(
        "...kkk...","..kYyOk..",".kBWaBBk.",".kkYOkBk.","kkhYYOhkk",
        ".kkhhukk.",".kYyyYOk.","..kHHHk..","..kYOuk..","...kHk...","....k....");
    /// <summary>巡山灵兽伏地前奔，向前窄收口鼻。</summary>
    internal static readonly PixelImage Hunt=Cut(
        "khu.....uhk","kdhkkOkkhdk","kdYYdYdYYdk",".kOYhkHYOk.",".kdhWhWhdk.",
        ".kuAaWaAuk.","..kWyOYWh..","..kYyByWk..","...kWhWk...","....khk....");
    /// <summary>兽背沿脊线向腰收窄。侧面露口鼻，背面只画耳根和颈纹。</summary>
    internal static readonly PixelImage Pelt=Cut(
        "..kkkHk..",".khYYYuk.","kOYhyhYuk","khdYYOdhk","kuYYyYOuk","khuYyYuhk",".kOYyYuk.",
        ".kuYyYhk.",".khYYOuk.","kYdhYhuuk","kOYyYYOuk","kuhOYhuhk",".kkhuhkk.","...kkk...");
    internal static readonly PixelImage HuntSide=Cut(
        "..kk..kk....","..kYkkYuk...",".khYYdOYkk..","khYhYYdYYYk.","khuYOYWhhWk.",
        "kuYhYWhYOykk","khhOOWWWWWhk",".kuhOYWWhkk.","..kkhOOuk...","....kkkk....");
    internal static readonly PixelImage HuntBack=Cut(
        "...kkkkk...","kkkYydYYkkk","kYhdyYdYhYk",".kOYYYOOuk.",".khhOYuhuk.",
        ".kYYhhYOuk.","..kuOhhuk..","...khuuk...","....kkk....");
    /// <summary>双耳铁镬。锅口映着铜黄滚汤，底部隐约露出柴炭。</summary>
    internal static readonly PixelImage Casserole=Cut(
        "......kkkkkkkkk......","....kkSSSSsssbBkk....","..kkSSkuuuuhuhksskk..",
        ".kSSuhOOYYYOOOOdhuBk.","kkssuOyyGYYyhYYOOhskk","sBbsuYYyGGYYORYYOhskB",
        "BsksuhYYYYOYYYOOduskB","kkksskkhuOOOuhhksskkk","..ksbSSSSSsssssssBk..",
        "..kbsbbssssBBBBBBkk..","...kbbbbbBBkkkkkkk...","....kkBBkkkHkkBkk....",
        ".....ukkuRYYRkku.....",".....huuROyYORuh.....","......kuhhuhhuk......",".......kkkkkkk.......");
    /// <summary>木胎茶盏。碧汤里的浮叶偏着杯心。</summary>
    internal static readonly PixelImage TeaCup=Cut(
        "...kkkkkkk...",".kksWWWSSskk.","kSWWgggmWWSsk","kWLtmayttgWSk","ksWGmtGmmWSsk",
        ".kSSWWWWSSsk.",".ksSWWsssksk.","..kbSSSSbsk..","...kksssBk...","....kbbkk....");
    /// <summary>蒸笼交错的篾条，中间露一小团热气。</summary>
    internal static readonly PixelImage Steamer=Cut(
        "....uhhhu....","..uhYyyyYOu..",".hYYuYYYuYOh.","hYuYYuYYuYYOh","hYYuYYduYdYdh",
        "uOOYYuYYdOOOu","uuhuOOdOuhhhu","hddhuuhhdhdhu",".uOOdhuOdOhu.","..uuhhuhhuu..");
    /// <summary>酒坛红绸扎口，内收的底足比鼓腹暗两阶。</summary>
    internal static readonly PixelImage Ferment=Cut(
        "...rrRRrr...","..rPRRRRRr..","..uYYYYOhu..","...huuhuh.r.","..hYdhuuHhRr",
        ".hYOdOhuHHr.","huYdRRRRhHH.","hdOhRYRRuHH.","uOhhRRYRuHH.","uhuhRRRruHH.",
        ".HuhuhuHHH..",".HuuhhhuHH..","..HHHHHHH...");
    /// <summary>竹柄菜刃。亮刃偏向握柄外侧。</summary>
    internal static readonly PixelImage KitchenKnife=Cut(
        "....kkkkkkkk.","...kWWWWSSSsk","...kWSSssskkk","....kSsskkkBk","...hukkBBBBBk",
        "..hYuhkkkkkk.","..hduH.......",".uuhH........","uhuH.........","uHH..........");
    /// <summary>梭心空一格，朱色经纱自木轴两侧穿过。</summary>
    internal static readonly PixelImage Spindle=Cut(
        "....u....","...hYh...","..uOYOu..","..hYhOh..",".uYh.hu..",".hYRRRhH.",
        ".hYPlRhH.",".hYRRRhH.",".uYh.hu..","..hYhOu..","...hOu...","....u....");
}
