using System;

namespace Cultiway.Core.SubWorlds.Model;

/// <summary>
/// 定义小世界视图使用的静态视觉配置。
/// </summary>
/// <remarks>
/// 第一阶段仅建立资产边界，具体相机、光照和覆盖层字段由后续视图实现添加。
/// </remarks>
public sealed class SubWorldVisualProfileAsset : Asset
{
    /// <summary>WORLD 神力分区实例按钮使用的图标路径。</summary>
    public string navigation_icon_path;

    /// <summary>可采集物以原地亮点显示。</summary>
    public bool resource_glint;

    /// <summary>从格子的实际材质读出局部雾色和飘动范围，空值跳过。</summary>
    internal Func<TileTypeBase, SubWorldMist?> mist;

    /// <summary>Debug 模板可选的 Pawn Actor Asset ID；正式无 Actor 场景可以为空。</summary>
    public string pawn_actor_asset_id;

    /// <summary>验证视觉配置具备可注册的资产 ID。</summary>
    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(id)) throw new InvalidOperationException("SubWorld VisualProfile 缺少 ID");
        if (string.IsNullOrWhiteSpace(navigation_icon_path))
            throw new InvalidOperationException($"SubWorld VisualProfile 缺少导航图标: {id}");
    }
}

/// <summary>地表云雾的用色、宽度和浓度。宽度使用地图格数。</summary>
internal readonly struct SubWorldMist(string color, float width, float opacity)
{
    internal readonly string Color = color;
    internal readonly float Width = width;
    internal readonly float Opacity = opacity;
}
