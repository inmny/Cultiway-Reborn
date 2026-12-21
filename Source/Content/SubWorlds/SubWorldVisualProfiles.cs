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
        if (asset.resource_glint) asset.mist = Mist;
        asset.navigation_icon_path = "ui/icons/iconCustomWorld";
    }

    private static SubWorldMist? Mist(TileTypeBase surface)
    {
        if (surface == TopTileTypes.SkyFoam || surface == TopTileTypes.SkyMist)
            return new SubWorldMist("#f1fcff", 14f, .69f);
        if (surface == TopTileTypes.CanopyShade || surface == TopTileTypes.MossFloor)
            return new SubWorldMist("#d7f8b2", 8f, .28f);
        if (surface == TopTileTypes.FrostBed || surface == TopTileTypes.Reef)
            return new SubWorldMist("#c3faff", 6.5f, .4f);
        if (surface == TopTileTypes.Mire) return new SubWorldMist("#c0e771", 8, .5f);
        if (surface == TopTileTypes.ThunderSlate) return new SubWorldMist("#baaffe", 8, .40f);
        if (surface.lava || surface == TopTileTypes.Ember)
            return new SubWorldMist("#ffbc68", 5f, .35f);
        return null;
    }

    protected override void OnInit()
    {
    }
}
