using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>已登记的固有色板由细曲面和装配面共用。显示通道只在本次运行有效。</summary>
internal static class FormPalette
{
    /// <summary>以示例的色阶保留暗面、材质色和高光。</summary>
    internal static Color32[] Ramp(params int[] stops)
    {
        Color32 Read(int n) => new((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
        var result = new Color32[32];
        for (int i = 0; i < result.Length; i++)
        {
            float at = i * (stops.Length - 1) / 31f;
            result[i] = Color32.Lerp(Read(stops[FloorToInt(at)]), Read(stops[CeilToInt(at)]), at % 1);
        }
        return result;
    }

    /// <summary>把曲面色阶映射到法器的六档光照。通道按实际用色共用。</summary>
    private static readonly Dictionary<Color32[], string> channels = new();
    private static readonly Dictionary<string, Color32[]> ramps = new();

    internal static string Channel(Color32[] paint)
    {
        if (channels.TryGetValue(paint, out string name)) return name;
        name = "palette/" + channels.Count;
        channels.Add(paint, name);
        ramps[name] = [paint[0], paint[5], paint[10], paint[16], paint[24], paint[31]];
        return name;
    }

    internal static bool TryRamp(string name, out Color32[] paint) => ramps.TryGetValue(name, out paint);
}
