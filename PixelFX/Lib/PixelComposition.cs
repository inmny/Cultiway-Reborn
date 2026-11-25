#if PIXELFX_LIBRARY
using System;
using System.Globalization;
using System.Linq;

namespace PixelFx;

/// <summary>可以参与游戏内创作的画法位置。</summary>
public enum PixelAlgorithmRole
{
    /// <summary>保留辨识度和体积的主体。</summary>
    Body,
    /// <summary>允许由其他作者独立添加的纹理或亮面。</summary>
    Detail
}

/// <summary>算法只读取角色给出的色板、固定种子和当前动画相位。</summary>
public readonly struct PixelAlgorithmInput
{
    public readonly Rgba32 Tint;
    public readonly int Seed;
    public readonly int Phase;

    /// <summary>当前画格使用的绘制输入。</summary>
    public PixelAlgorithmInput(Rgba32 tint, int seed, int phase)
    {
        Tint = tint;
        Seed = seed;
        Phase = phase;
    }
}

/// <summary>作者可登记任何使用这份只读输入的 C# 画法。</summary>
public sealed class PixelAlgorithm
{
    public readonly PixelAlgorithmRole Role;
    public readonly Action<PixelSurface, PixelAlgorithmInput> Draw;

    /// <summary>声明算法在组合里负责何处。</summary>
    public PixelAlgorithm(PixelAlgorithmRole role, Action<PixelSurface, PixelAlgorithmInput> draw)
    {
        Role = role;
        Draw = draw ?? throw new ArgumentNullException(nameof(draw));
    }
}

/// <summary>可冻结、保存和重放的程序化像素组合。</summary>
public sealed class PixelComposition
{
    /// <summary>定义格式版本有别于各算法自己的发布版本。</summary>
    private const string Prefix = "pixel/v1/";
    private readonly AlgorithmCatalog<PixelAlgorithm> algorithms = new();

    /// <summary>作者可在运行时贡献新算法。已登记编号保存旧实现。</summary>
    public void Register(string id, PixelAlgorithm algorithm)
    {
        if (!ValidId(id)) throw new ArgumentException("像素算法编号仅允许 ASCII 字母、数字、点和短横线", nameof(id));
        algorithms.Register(id, algorithm);
    }

    /// <summary>模块登记成功后才使用的新目录。</summary>
    public PixelComposition Copy()
    {
        var copy = new PixelComposition();
        foreach (var pair in algorithms.Entries) copy.algorithms.Register(pair.Key, pair.Value);
        return copy;
    }

    /// <summary>根据当时已登记的算法和种子选出一份可保存的组合。</summary>
    public string Compose(int seed)
    {
        string body = Choose(PixelAlgorithmRole.Body, seed, 0);
        string detail = Choose(PixelAlgorithmRole.Detail, seed, 1);
        return body == null || detail == null ? null : Prefix + body + "/" + detail + "/" +
            seed.ToString("X8", CultureInfo.InvariantCulture);
    }

    /// <summary>校验保存的数据格式，无须依赖游戏中的当前登记。</summary>
    public static bool IsDefinition(string id) => TryRead(id, out _, out _, out _);

    /// <summary>实际采样按保存的算法编号和种子执行。</summary>
    public PixelImage Paint(string id, Rgba32 tint, int phase)
    {
        if (!TryRead(id, out string body, out string detail, out int seed) ||
            !algorithms.TryGet(body, out var first) || first.Role != PixelAlgorithmRole.Body ||
            !algorithms.TryGet(detail, out var second) || second.Role != PixelAlgorithmRole.Detail) return null;
        var canvas = new PixelSurface(32, 32);
        var input = new PixelAlgorithmInput(tint, seed, phase);
        first.Draw(canvas, input);
        second.Draw(canvas, input);
        return canvas.Capture();
    }

    /// <summary>排序后抽取，合成结果与登记顺序无关。</summary>
    private string Choose(PixelAlgorithmRole role, int seed, int lane)
    {
        string[] choices = algorithms.Entries.Where(pair => pair.Value.Role == role)
            .Select(pair => pair.Key).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        if (choices.Length == 0) return null;
        int index = Math.Min(choices.Length - 1, (int)(PixelMotion.Noise(seed, lane) * choices.Length));
        return choices[index];
    }

    /// <summary>只接受简单稳定的编号，用版本区分不兼容算法变化。</summary>
    private static bool ValidId(string id) => id != null && id.Length is > 0 and <= 48 &&
        id.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '-');

    /// <summary>解析可稳定保存的两段算法和初始种子。</summary>
    private static bool TryRead(string id, out string body, out string detail, out int seed)
    {
        body = detail = null;
        seed = 0;
        if (id == null || id.Length > 120 || !id.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        string[] parts = id.Substring(Prefix.Length).Split('/');
        if (parts.Length != 3 || !ValidId(parts[0]) || !ValidId(parts[1]) || parts[2].Length != 8 ||
            !int.TryParse(parts[2], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out seed)) return false;
        body = parts[0];
        detail = parts[1];
        return true;
    }
}
#endif
