using System;
using System.Text;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>
/// 一个具体法器的统一外观实例。背包图标与世界贴图都由同一份组合数据生成。
/// </summary>
public struct ArtifactAppearance : IComponent
{
    public string template_key;
    public ArtifactAppearanceColorRole[] color_roles = [];
    public ArtifactAppearancePart[] parts = [];

    public ArtifactAppearance()
    {
    }

    public string GetCacheKey()
    {
        StringBuilder builder = new(template_key);
        ArtifactAppearanceColorRole[] roles = (ArtifactAppearanceColorRole[])(color_roles ?? []).Clone();
        Array.Sort(roles, (left, right) => string.CompareOrdinal(left.role, right.role));
        for (int i = 0; i < roles.Length; i++)
        {
            builder.Append("|color:").Append(roles[i].role).Append('=').Append(roles[i].color_scheme);
        }
        for (int i = 0; i < parts.Length; i++)
        {
            builder.Append('|').Append(parts[i].GetCacheKey());
        }
        return builder.ToString();
    }
}

/// <summary>整件法宝在某项颜色职责上选中的配色方案。</summary>
public struct ArtifactAppearanceColorRole
{
    public string role;
    public string color_scheme;
}

/// <summary>
/// 外观模板中一个放置位置实际选中的模块变体与配色。
/// </summary>
public struct ArtifactAppearancePart
{
    public string slot;
    public string module;
    /// <summary>实际镶料的构造。批号和磨损由器物通路保存。</summary>
    public int natural_code;
    public string variant;
    public string color_scheme;
    public ArtifactAppearanceColor[] colors = [];

    public ArtifactAppearancePart()
    {
    }

    public string GetCacheKey()
    {
        StringBuilder builder = new($"{slot}:{module}.{variant}:{color_scheme}");
        if (natural_code != 0) builder.Append("/mineral/").Append(natural_code);
        for (int i = 0; i < colors.Length; i++)
        {
            builder.Append(':')
                .Append(colors[i].material)
                .Append('=')
                .Append(colors[i].color_hex);
        }
        return builder.ToString();
    }
}

/// <summary>
/// 对模块某个材质通道的显式颜色覆盖。
/// </summary>
public struct ArtifactAppearanceColor
{
    public string material;
    public string color_hex;
}
