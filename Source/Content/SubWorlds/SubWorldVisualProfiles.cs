using System.Reflection;
using Cultiway.Abstract;
using Cultiway.Core.SubWorlds.Model;

namespace Cultiway.Content.SubWorlds;

/// <summary>注册内容层的小世界视觉配置。</summary>
public sealed class SubWorldVisualProfiles : ExtendLibrary<SubWorldVisualProfileAsset, SubWorldVisualProfiles>
{
    /// <summary>残破古修道场视觉配置。</summary>
    public static SubWorldVisualProfileAsset RuinedDaoGround { get; private set; }

    /// <summary>自然奇观使用轻量的资源亮点。</summary>
    public static SubWorldVisualProfileAsset NaturalSite { get; private set; }

    protected override bool AutoRegisterAssets() => true;
    protected override string Prefix() => "Cultiway.SubWorld.Visual";

    protected override void ActionAfterCreation(PropertyInfo property, SubWorldVisualProfileAsset asset)
    {
        asset.resource_glint = property.Name == nameof(NaturalSite);
        asset.navigation_icon_path = "ui/icons/iconCustomWorld";
    }

    protected override void OnInit()
    {
    }
}
