using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtTiles
{
    /// <summary>枝杖分叉，握柄以下收尖。</summary>
    internal static readonly PixelImage GreenRod = Cut(
        "....g....","...gLg...","g..gGg..g","gLg.g.gLg",".ggGYGgg.",".h.LWL.h.","..hAYAh..",
        "...hYh...","...gdh...","...gYg...","...hyg...","...hdh...","....h....");
    /// <summary>兽骨嵌入赤金冠沿。</summary>
    internal static readonly PixelImage WildCrown = Cut(
        "......H......","H..H.HWH.H..H","HYHhHYRYHhHYH","HdYhOYWYOhYdH",
        ".HhYOdYdOYhH.",".HYddHRHddYH.",".HhYOOOOOYhH.","..HHhhhhHHH..");
    /// <summary>雷云托住的双阙。</summary>
    internal static readonly PixelImage ThunderKeep = Cut(
        "......Y......","..Y..BnB..Y..",".BnBBvAvBBnB.",".BvBnAAAnBvB.",
        "BSnnBvYvBnnSB","BvYvBnWnBvYvB","BnOnBBYBBnOnB","BbbbnYYYnbbbB",".BnnnBWBnnnB.",
        "..BBBBYBBBB..",".....YB......",".....Y.......");
    /// <summary>双耳杯盛赤流。</summary>
    internal static readonly PixelImage RiverCup = Cut(
        ".....R.....","..H.PWP.H..",".HYHRRRHYH.","HhPYRRRYPhH","HhHrRPRrHhH",
        ".HHhrRrhHH.","...HhYhH...","....HYH....","...HhYhH...","..HOOOOOH..","..HHHHHHH..");
    /// <summary>螺心向内旋，外沿切出三片虚空。</summary>
    internal static readonly PixelImage VoidShell = Cut(
        "...BBvvB...","..BvAAB....",".BnABBnvBB.","BvBBvvvBAvB","BvBnBBvBBnB","BnBnAABnBnB",
        "BBvBnBBvBB.","..BvvvvBAnB",".BBnnBBnnB.","BvvBBB.BB..","BB.........");
    /// <summary>以两株相对生长的树托住沙漏。</summary>
    internal static readonly PixelImage SandTree = Cut(
        "g..Y.Y..g","gL.YWY.Lg",".gGYWYGg.",".HhdYdhH.","..bAYAb..","..bWYAb..","...bYb...",
        "..bA.Ab..","..bYYYb..",".HhdddhH.",".gGYWYGg.","gL.YWY.Lg","g..Y.Y..g");
}
