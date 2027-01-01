using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>青钢轻剑。中脊留白，右侧藏锋，剑格用金。</summary>
    internal static readonly PixelImage LongEdge=Cut(
        "....W....","...aWb...","...aWA...","...aWAb..","..baWAb..",
        "..bAWAb..","..baWAb..","..baWAb..","..baWbb..","..baWAb..",
        "..baWAb..","..bASAb..","..bASAb..","..bASAb..","..bAabk..",
        ".YbASbkY.","kOYyWyYOk",".khOYOuk.","...bAk...","...kbk...",
        "...kAk...","...kOk...","....Y....");

    /// <summary>刀背厚，刀腹宽，斜削的刃线在外弧。</summary>
    internal static readonly PixelImage Sabre=Cut(
        ".........W..","........WS..","......kSWS..",".....ksWWs..",
        "....ksSWsk..","...ksSWWsk..","...kSSWSsk..","..ksSWWSsk..",
        "..ksSWWssk..","..ksSWSsnk..","..ksSWSnsk..","..ksSWSssk..",
        "..ksSWSssk..","..ksSSSnsk..","..kssSSssk..","..kssnsssk..",
        ".kdYYYYYddk.","..khOdOdhk..","....krRk....","....kRrk....",
        "....krRk....","....kRrk....","....kYOk....",".....kk.....");

    /// <summary>幻蝶一侧翅。根部贴身体，外缘有两处透明缺口。</summary>
    internal static readonly PixelImage GlassWing=Cut(
        ".......vv..","....vvaWWv.","..vvavvaWVk",".vnaVvvvVVk",
        ".vnVvyyvnV.","kVnvVyvvVk.","kVVnvnnVk..","kVnVnnVk...",
        ".knvnvvk...",".kVnvAvV...",".kVvvavnk..","..kvvVnV...",
        "...kVkk....","....k......");

    /// <summary>巨灵面甲。顶盔有俯视前额和两侧护颊。</summary>
    internal static readonly PixelImage Visor=Cut(
        ".....YY.....","...kyWYOk...","..kYOOOOdk..",".kOdYyYdhhk.",
        "kYOdhYdhhdOk","khhdYyYdhuuk",".kbYdOdYbbk.",".kaakOkaaik.",
        ".kAbhYhbbik.",".kbbdOdibik.","..kbhhhibk..","....kkik....");

    /// <summary>星铁核。深天空面与受热侧面在翻滚时交替露出。</summary>
    internal static readonly PixelImage StarCore=Cut(
        "....sskk...","..kSSWsnk..",".kSWSSsvnkk","ksSsvnvVnVk",
        "kSVvnVynVVk","ksVnYyYVVik",".kYnVYVviik",".kOVViviik.",
        "..kiViiik..","....kkk....");

    /// <summary>玉玺的斜顶、兽钮、卷云侧刻与朱泥底分开着色。</summary>
    internal static readonly PixelImage JadeSeal=Cut(
        ".......kYYk........",
        ".....kkYOYyYk......",
        "....kYydhYdYOk.....",
        "....kOdYyyOrOk.....",
        ".....khOYYdhk......",
        "....gkmkkkhkkmg....",
        "..gmtAAAAttttttmg..",
        ".mtAaAaaAAtttmmtgm.",
        "ktAaAAtAAttmmgggggk",
        "kAamAAttmmggggggbbk",
        "kttmttmmgggggbbbgbk",
        "kYyyYYYYYYYYYYYOOOk",
        "kgbAAgmAAmbgAAbmbbk",
        "kgbmAtmAbggbAtmbgbk",
        "kgbgAAAgmgbgAAAbbbk",
        "kbbggggggggbbbbbbbk",
        "kiRRRRzzRRRRRrrrHik",
        ".krrrrrrrrrrrrrrrk.",
        "..kkkkkkkkkkkkkkk..");

    /// <summary>札甲上下错缝，腰间前裙与两叶侧甲留出活动缝。</summary>
    internal static readonly PixelImage Lamellar=Cut(
        "...khYOdhOYhk...",
        "..kYyhdYYdhYyk..",
        ".kOsbbyYYybbhOk.",
        "kOdhbAkYYkAbhdOk",
        "khYdhsWAaashdYhk",
        ".khdOhbYYbhOdhk.",
        "..kBYdYYYYdYBk..",
        "..khhYhYYhYhhk..",
        "..kbbsOyyOsbbk..",
        "..kYYOdOOdOYYk..",
        ".khhYkrRRrkYhhk.",
        ".kYdhkRyyRkhdYk.",
        "kYdhBkyrRykBhdYk",
        "kdhk.krRRrk.khdk",
        ".kk..khYYhk..kk.",
        "......kkkk......");
}
