using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using strings;
using UnityEngine;

namespace Cultiway.UI.SubWorlds.Render;

/// <summary>查询 Building 类别与共享视觉状态，并复用原版 BuildingAsset Sprite 定义。</summary>
internal sealed class SubWorldBuildingRenderSystem : QuerySystem<Position, SubWorldBuilding, SubWorldVisual>,
    IWorldStateClearable
{
    private readonly SubWorldRenderState state;
    private readonly SubWorldRuntime runtime;
    private readonly Transform buildingsRoot;
    private readonly MonoObjPool<SubWorldBuildingView> pool;
    private readonly MonoObjPool<SubWorldBuildingView> shadows;
    /// <summary>复用原版图标，标出眼下可采集的遗迹建筑。</summary>
    private readonly MonoObjPool<SubWorldBuildingView> markers;
    private readonly Dictionary<string, BuildingAsset> assets = new(StringComparer.Ordinal);

    internal SubWorldBuildingRenderSystem(SubWorldRuntime runtime, SubWorldRenderState state, Transform parent)
    {
        this.runtime = runtime;
        this.state = state;
        GameObject buildings = new("Buildings");
        buildings.transform.SetParent(parent, false);
        buildingsRoot = buildings.transform;

        GameObject prefabObject = new("SubWorldBuildingViewPrefab");
        prefabObject.transform.SetParent(buildingsRoot, false);
        SpriteRenderer renderer = prefabObject.AddComponent<SpriteRenderer>();
        renderer.sortingLayerName = S_SortingLayer.Objects;
        var prefab = prefabObject.AddComponent<SubWorldBuildingView>();
        prefab.Bind(renderer);
        prefabObject.SetActive(false);
        pool = new MonoObjPool<SubWorldBuildingView>(prefab, buildingsRoot);
        GameObject shadowObject = new("SubWorldBuildingShadow", typeof(SpriteRenderer));
        shadowObject.transform.SetParent(buildingsRoot, false);
        SpriteRenderer shadow = shadowObject.GetComponent<SpriteRenderer>();
        var originalShadow = Resources.Load<QuantumSprite>("civ/p_shadow").GetComponent<SpriteRenderer>();
        shadow.sortingLayerID = originalShadow.sortingLayerID;
        shadow.sortingOrder = originalShadow.sortingOrder;
        shadow.sharedMaterial = originalShadow.sharedMaterial;
        shadow.color = originalShadow.color;
        shadowObject.SetActive(false);
        var shadowPrefab = shadowObject.AddComponent<SubWorldBuildingView>();
        shadowPrefab.Bind(shadow);
        shadows = new MonoObjPool<SubWorldBuildingView>(shadowPrefab, buildingsRoot);
        if (runtime.Resources.Count > 0 || runtime.Purpose == SubWorldPurpose.Ruins)
        {
            var markerObject = new GameObject("ResourceMarker", typeof(SpriteRenderer));
            markerObject.transform.SetParent(buildingsRoot, false);
            var markerRenderer = markerObject.GetComponent<SpriteRenderer>();
            markerRenderer.sprite = runtime.VisualProfile.resource_glint
                ? Core.PixelFx.PixelFxSkillSprites.GetOrCreate(Content.Visuals.CultivationInk.Star, new PixelFx.Rgba32(255, 235, 142))
                : UiResources.GetSprite(UiIcons.Gift);
            markerRenderer.sortingLayerName = S_SortingLayer.Objects;
            markerRenderer.sortingOrder = 100;
            var marker = markerObject.AddComponent<SubWorldBuildingView>();
            marker.Bind(markerRenderer);
            markerObject.SetActive(false);
            markers = new MonoObjPool<SubWorldBuildingView>(marker, buildingsRoot);
        }
        buildings.SetActive(false);
    }

    void IWorldStateClearable.ClearWorldState()
    {
        pool.Clear();
        shadows.Clear();
        markers?.Clear();
        assets.Clear();
    }

    protected override void OnUpdate()
    {
        if (buildingsRoot.gameObject.activeSelf != state.GameplayVisible)
            buildingsRoot.gameObject.SetActive(state.GameplayVisible);
        pool.ResetToStart();
        shadows.ResetToStart();
        markers?.ResetToStart();
        var quality = World.world.quality_changer;
        if (state.GameplayVisible && (state.KeepLocalDetail || quality.shouldRenderBuildings()))
        {
            float zoomScale = state.KeepLocalDetail ? 1f : quality.getTweenBuildingsValue();
            bool drawShadows = quality.shouldRenderBuildingShadows();
            // 宗门殿阁用原版的调色标记画屋瓦，洞天使用青蓝瓦，房舍自带的颜色照常显示。
            ColorAsset domainColor = runtime.Settlement == null && runtime.Outpost == null ? null : AssetManager.kingdom_colors_library.get("navy");
            Query.ForEachEntity((ref Position position, ref SubWorldBuilding building, ref SubWorldVisual visual,
                Entity _) =>
            {
                BuildingAsset asset = GetAsset(building.BuildingAssetId);
                Sprite main = SelectSprite(asset, visual, building, runtime.Clock.LocalTime);
                if (main == null) return;
                var original = main;
                int stage = runtime.HabitatStage;
                if (runtime.Resources.TryGetValue(building.LocalObjectId.Value, out var harvest))
                {
                    var form = new Content.Crafting.NaturalForm(harvest.Form);
                    if (form.Valid) main = Content.Visuals.Nature.NaturalPictures.HarvestSite(form,
                        harvest.Depleted, harvest.Progress) ?? main;
                }

                if (runtime.Layer != null && harvest?.Region > 0)
                {
                    var layout = runtime.Layer.Layout;
                    var plan = layout.Composition;
                    int index = harvest.Region - 1;
                    var feature = plan.Features[index];
                    var node = plan.Nodes[feature.Source];
                    stage = feature.Stage;
                    if (node.Part == index && node.Integrity > .05f && building.LocalObjectId.Value == harvest.Region)
                    {
                        var model = pool.GetNext();
                        int variant = layout.Parts[index].Seed % 12;
                        var key = (node.Kind, variant, stage);
                        bool relic = node.Kind == RegionSource.Relic;
                        var sprite = NaturalPictures.Composed(key, () => new NaturalModel(node.Kind, variant, stage),
                            relic ? 8f : 10f, relic ? 96 : 64);
                        model.Renderer.sprite = sprite;
                        model.Renderer.color = Color.white;
                        model.Renderer.flipX = false;
                        model.Renderer.sharedMaterial = LibraryMaterials.instance.dict[BuildingRendererSettings.cur_default_material];
                        model.transform.localScale = Vector3.one * zoomScale;
                        model.transform.localPosition = new Vector3(position.x,position.y + .5f,.1f);
                    }
                }
                SubWorldBuildingView view = pool.GetNext();
                ColorAsset color = building.Color == null
                    ? domainColor : AssetManager.kingdom_colors_library.get(building.Color);
                view.Renderer.sprite = main != original || asset.atlas_asset == null ? main :
                    DynamicSprites.getRecoloredBuilding(main, color, asset.atlas_asset);
                string material = visual.State == SubWorldVisualState.Ruin || !BuildingRendererSettings.wobbly_material_enabled
                    ? BuildingRendererSettings.cur_default_material : asset.material;
                if (LibraryMaterials.instance.dict.TryGetValue(material, out Material sharedMaterial))
                    view.Renderer.sharedMaterial = sharedMaterial;
                // 当地林冠和矿体的成色随供养改变，原有建筑保留本色。
                view.Renderer.color = stage > 0 && (harvest != null ||
                    asset.building_type is BuildingType.Building_Tree or BuildingType.Building_Plant)
                    ? Color.Lerp(Color.white, new Color(.85f, .48f, .35f), stage * .46f) : Color.white;
                view.Renderer.flipX = building.Flip;
                Vector3 point = new(position.x, position.y, -0.2f + asset.bonus_z);
                Vector3 scale = new(asset.scale_base.x * zoomScale, asset.scale_base.y * zoomScale, 1f);
                view.transform.localPosition = point;
                view.transform.localScale = scale;

                if (markers != null && runtime.Resources.TryGetValue(building.LocalObjectId.Value, out var resource) &&
                    !resource.Depleted)
                {
                    SubWorldBuildingView marker = markers.GetNext();
                    var size = marker.Renderer.sprite.bounds.size;
                    float width = .8f, lift = .65f;
                    if (runtime.VisualProfile.resource_glint)
                    {
                        float phase = (float)(runtime.Clock.LocalTime % 1024) * 3 + building.LocalObjectId.Value;
                        width = 1.1f + .48f * Mathf.Sin(phase);
                        lift = .24f + .1f * Mathf.Cos(phase);
                    }
                    marker.transform.localScale = Vector3.one * (width / Mathf.Max(size.x, size.y));
                    marker.transform.localPosition = point + Vector3.up * (main.bounds.max.y * scale.y + lift);
                }

                Sprite shadow = drawShadows ? DynamicSprites.getShadowBuilding(asset, original) : null;
                if (shadow == null) return;
                SubWorldBuildingView shadowView = shadows.GetNext();
                shadowView.Renderer.sprite = shadow;
                shadowView.transform.localPosition = point;
                shadowView.transform.localScale = scale;
            });
        }
        pool.ClearUnsed();
        shadows.ClearUnsed();
        markers?.ClearUnsed();
    }

    private BuildingAsset GetAsset(string buildingAssetId)
    {
        if (assets.TryGetValue(buildingAssetId, out BuildingAsset asset)) return asset;
        asset = AssetManager.buildings.get(buildingAssetId);
        asset.checkSpritesAreLoaded();
        assets.Add(buildingAssetId, asset);
        return asset;
    }

    /// <summary>优先取原版状态对应的帧组，再使用正常画面。</summary>
    internal static Sprite SelectSprite(BuildingAsset asset, SubWorldVisual visual, SubWorldBuilding building, double time)
    {
        if (visual.State == SubWorldVisualState.Construction && asset.building_sprites.construction != null)
            return asset.building_sprites.construction;
        var animations = asset.building_sprites.animation_data;
        if ((uint)visual.VariantIndex >= (uint)animations.Count || animations[visual.VariantIndex] == null) return null;
        BuildingAnimationData data = animations[visual.VariantIndex];
        if (visual.State == SubWorldVisualState.Default && building.AppearanceTime >= 0 &&
            data.spawn is { Length: > 0 } && asset.animation_speed > 0)
        {
            double age = time - building.AppearanceTime;
            double secondsPerFrame = asset.animation_speed / 60d;
            if (age >= 0 && age < secondsPerFrame * data.spawn.Length)
                return data.spawn[(int)(age / secondsPerFrame)];
        }
        Sprite[] frames = visual.State switch
        {
            SubWorldVisualState.Ruin => data.ruins,
            SubWorldVisualState.Disabled or SubWorldVisualState.Abandoned => data.main_disabled,
            SubWorldVisualState.Special => data.special,
            _ => data.main
        };
        if (frames is not { Length: > 0 }) frames = data.main;
        if (frames is not { Length: > 0 }) return null;
        if (visual.State is SubWorldVisualState.Ruin or SubWorldVisualState.Abandoned || frames.Length == 1)
            return frames[0];
        int frame = (int)((time * asset.animation_speed + building.LocalObjectId.Value) % frames.Length);
        return frames[frame];
    }

}

internal sealed class SubWorldBuildingView : MonoBehaviour
{
    private SpriteRenderer renderer;

    internal SpriteRenderer Renderer => renderer ??= GetComponent<SpriteRenderer>();

    internal void Bind(SpriteRenderer value)
    {
        renderer = value;
    }
}
