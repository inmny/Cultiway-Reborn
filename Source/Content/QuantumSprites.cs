using Cultiway.Abstract;
using UnityEngine;
using Cultiway.Content.Utils;
using Cultiway.Content.Visuals;
using strings;

namespace Cultiway.Content;
public class QuantumSprites : ExtendLibrary<QuantumSpriteAsset, QuantumSprites>
{
    [CloneSource(S_Quantum.draw_walls)]
    public static QuantumSpriteAsset EasternHumanWall { get; private set; }

    [CloneSource(S_Quantum.ate_item)]
    public static QuantumSpriteAsset SpecialItemIcon { get; private set; }

    [CloneSource("unit_banners")]
    public static QuantumSpriteAsset SkavenLeaderBanners { get; private set; }

    /// <summary>按可见街区提交的居民整身帧。</summary>
    [CloneSource("draw_units")]
    public static QuantumSpriteAsset Residents { get; private set; }

    /// <summary>随马车渲染车斗里的货物和乘客。</summary>
    [CloneSource("draw_units")]
    public static QuantumSpriteAsset WagonLoad { get; private set; }

    /// <summary>跟随可移动入口的外景和供能状态。</summary>
    [CloneSource("draw_units")]
    public static QuantumSpriteAsset PortView { get; private set; }

    /// <summary>露天建筑可供动物和居民行走的底层。</summary>
    [CloneSource("draw_buildings")]
    public static QuantumSpriteAsset BuildingFloors { get; private set; }

    protected override bool AutoRegisterAssets() => true;

    protected override void OnInit()
    {
		EasternHumanWall.draw_call = new QuantumSpriteUpdater(RenderEasternHumanWallUtils.drawWalls);
		EasternHumanWall.create_object = delegate(QuantumSpriteAsset _, QuantumSprite pQSprite)
		{
			pQSprite.sprite_renderer.sortingLayerID = SortingLayer.NameToID("Objects");
			pQSprite.setSharedMat(LibraryMaterials.instance.mat_world_object);
		};

        Residents.default_amount = 16;
        Residents.draw_call = Autonomy.PopulationRegister.Draw;
        SpecialItemIcon.draw_call = new QuantumSpriteUpdater(SpecialItemIconVfx.Draw);
        SpecialItemIcon.base_scale = 4f;


        SkavenLeaderBanners.draw_call = new QuantumSpriteUpdater(SkavenLeaderBannerVfx.Draw);

        WagonLoad.draw_call = WagonLoadVisual.Draw;
        WagonLoad.default_amount = 0;

        PortView.default_amount = 0;
        PortView.create_object = (_, sprite) =>
            sprite.sprite_renderer.sortingLayerName = Cultiway.Const.RenderSortingLayerNames.EffectsTop_5;
        PortView.draw_call = WorksView.Draw;

        BuildingFloors.default_amount = 0;
        BuildingFloors.create_object = (_, sprite) =>
            sprite.sprite_renderer.sortingLayerName = Cultiway.Const.RenderSortingLayerNames.EffectsBack_3;
        BuildingFloors.draw_call = BuildingGround.Draw;
    }

    protected override void PostInit(QuantumSpriteAsset asset)
    {
        base.PostInit(asset);
        if (!QuantumSpriteManager._initiated) return;
        
        QuantumSpriteGroupSystem group = new GameObject().AddComponent<QuantumSpriteGroupSystem>();
        group.create(asset);
        asset.group_system = group;
        asset.group_system.turn_off_renderer = asset.turn_off_renderer;
        if (Config.preload_quantum_sprites && asset.default_amount != 0)
        {
            for (int i = 0; i < asset.default_amount; i++)
            {
                group.getNext();
            }
            group.clearFull();
        }
    }
}
