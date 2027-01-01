using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>算盘的上珠和下珠隔着一道压梁。</summary>
    internal static readonly PixelImage Abacus=Cut(
        "uuuuuuuuuuuuu","hYOOOOOOOOOYh","uhuhuhuhuhuhu","huYhYhYhYhYhh",
        "hhuhuhuhuhuhu","uOOOYYYOOOOOu","huYhuhYhuhYhu","uhuhYhuhuhuhu",
        "huYhuhYhYhYhu","huhuhYhuhYhuh","hYYYYYYOOOOOh","uuuuuuuuuuuuu");
    internal static readonly PixelImage Magnifier=Cut(
        "....hhh....","..hYyYYOh..",".hYaaAAtOh.","hYAAtmAmtOh","hYAAmgAmtOh",
        "hYgmgmmmgOh",".hYmmmggOh.","..hYOOOhhu.","...hhh..huu",".........uh");
    internal static readonly PixelImage Dispatch=Cut(
        "kkkYYYYYkkk","kYYyyyyyYYk","kYWWWWWWWYk","kYudWWuWWYk",
        "kYhWhWhWhYk","kYWWWWWWWYk","kYWWhWuWWYk","kYWWWWrrRYk",
        "kYWWWYrRrYk","kYYYyyyyYYk","kuYOOOYOOuk",".kkkkkkkkk.");
    /// <summary>檐角翘起，正脊向后收。金楼的每层在上一层屋脊落稳后搭起。</summary>
    internal static readonly PixelImage GoldenEaves=Cut(
        "........hhhhhhh........","......hhYYyYYYYhh......","....hhyYyYyYyYyYYhh....",
        "..hhYYyYYYYYYYyYYOOhh..","hhuOOYdOOYdOYdOOYOOOuhh","hYOOOOOOYOOOOOYOOOOhhYh",
        ".uYYYyyYYyYyYyyYYYYYYu.","..uhuhuhuhuhuhuhuhuhu..","...hRyudddduuddddyRh...",
        "...hRhhYhYhhuhYhYhRh...","...hrhuYhYhuuhYhYhrh...","..kuhuhuuuuuuuuuhuhuk..",
        ".kYYOOOYYYYYYYYYOOOYYk.","..uuuhhhhhhhhhhhhhuuu..");
    internal static readonly PixelImage FreightCart=Cut(
        ".....kkkkk.....","...kkYyYyykk...","..kYyhhyyyYOk..",".kYyYhhYyYYOOk.",
        ".kYYOhhYYYOOdk.",".kOOdhhdOOOdhk.",".khhuuuhhhhhuk.",".kYRhhYRhhYYYk.",
        "kkurOOOrOOOOukk","khhuhhhuhhhuhhk","kYhkuuuuuhuYhYk","khukkkkkkkkkuhk",
        ".kk.........kk.");
}
