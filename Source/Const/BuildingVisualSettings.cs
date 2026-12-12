using System;
using System.Globalization;
using UnityEngine;

namespace Cultiway.Const;

/// <summary>由玩家设置的三维建筑外观。</summary>
public static class BuildingVisualSettings
{
    /// <summary>大殿墙面默认使用白色。</summary>
    private static readonly Color32 DefaultWallColor = new(255, 255, 255, 255);

    /// <summary>当前大殿墙色。</summary>
    internal static Color32 HallWallColor { get; private set; } = DefaultWallColor;

    /// <summary>从模组设置读取新的大殿墙色。</summary>
    /// <param name="value">六位色号，可以带井号。</param>
    public static void SetHallWallColor(string value)
    {
        string text = value?.Trim();
        if (text?.StartsWith("#", StringComparison.Ordinal) == true) text = text.Substring(1);
        HallWallColor = text?.Length == 6 &&
                        uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint color)
            ? new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255)
            : DefaultWallColor;
    }
}
