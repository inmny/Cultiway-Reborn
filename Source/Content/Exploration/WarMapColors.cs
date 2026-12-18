using UnityEngine;

namespace Cultiway.Content.Exploration;

/// <summary>探索任务窗口中的简略地形记忆。</summary>
internal static class WarMapColors
{
    /// <summary>依次为未知、平原、水面、山地、沙地、岩浆和植被。</summary>
    private static readonly Color32[] Colors = {
        new(17,22,32,255), new(176,174,117,255), new(53,133,186,255), new(156,149,151,255),
        new(220,187,117,255), new(216,89,41,255), new(77,152,97,255) };

    /// <summary>沿用小地图的明暗提示区分当前视野。</summary>
    internal static Color32 Terrain(WarMap map, int id)
    {
        byte land = map.Terrain[id];
        if (land == 0) return Colors[0];
        Color32 c = Colors[land];
        if (map.Visible.Contains(id)) return c;
        return new Color32((byte)(c.r / 2), (byte)(c.g / 2), (byte)(c.b / 2), 255);
    }
}
