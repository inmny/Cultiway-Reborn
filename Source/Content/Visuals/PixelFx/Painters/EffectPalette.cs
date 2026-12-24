using System;

namespace PixelFx.Cultiway;

/// <summary>现用独立画法的材料配色。</summary>
internal static class EffectPalette
{
    /// <summary>按用途选取色阶主色，已有显式染色时可被覆盖。</summary>
    public static Rgba32 ColorFor(string form)
    {
        if (string.IsNullOrEmpty(form)) return new Rgba32(192, 226, 229);
        if (Has(form, "ice", "frost")) return new Rgba32(171, 233, 255);
        if (Has(form, "water", "wave", "steam")) return new Rgba32(115, 212, 226);
        if (Has(form, "fire", "flame", "furnace", "fox_breath", "solar", "yang")) return new Rgba32(255, 165, 70);
        if (Has(form, "lightning", "thunder")) return new Rgba32(151, 215, 255);
        if (Has(form, "wood", "leaf", "tree", "vine", "root", "healing", "rejuvenation")) return new Rgba32(136, 225, 120);
        if (Has(form, "poison")) return new Rgba32(144, 189, 82);
        if (Has(form, "earth", "stone", "rock", "mountain", "palm", "fracture")) return new Rgba32(231, 176, 114);
        if (Has(form, "gold", "seal")) return new Rgba32(255, 224, 135);
        if (Has(form, "yin", "shadow", "entropy", "chaos", "rift")) return new Rgba32(189, 142, 235);
        return new Rgba32(192, 226, 229);
    }

    /// <summary>辨认旧形体声明里的稳定用途。</summary>
    private static bool Has(string form, params string[] words)
    {
        foreach (string word in words)
            if (form.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }
}
