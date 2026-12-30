using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Utils;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cultiway.Content.Systems.Render;

/// <summary>
/// 为已显化的法器实体创建世界视图。法器的位置、朝向和碰撞信息均来自 ECS 本体。
/// </summary>
public class ArtifactWorldRenderSystem
    : QuerySystem<Artifact, ArtifactManifestation, ItemShape, Position, Rotation>, IWorldStateClearable
{
    private readonly MonoObjPool<ArtifactWorldView> _pool;

    public ArtifactWorldRenderSystem()
    {
        var root = new GameObject("artifact_world_views");
        root.transform.SetParent(World.world.transform);
        root.transform.localPosition = Vector3.zero;
        root.transform.localScale = Vector3.one;

        var prefab = ModClass.NewPrefabPreview(nameof(ArtifactWorldRenderSystem) + "_Artifact")
            .AddComponent<ArtifactWorldView>();
        prefab.sprite_renderer = prefab.GetComponent<SpriteRenderer>();
        prefab.sorting_group = prefab.gameObject.AddComponent<SortingGroup>();
        prefab.sorting_group.sortingLayerName = RenderSortingLayerNames.Objects_4;
        prefab.sorting_group.sortingOrder = 0;
        prefab.sprite_renderer.sortingLayerName = RenderSortingLayerNames.Objects_4;
        prefab.sprite_renderer.sortingOrder = 0;
        prefab.sprite_renderer.spriteSortPoint = SpriteSortPoint.Pivot;
        prefab.sprite_renderer.sharedMaterial = LibraryMaterials.instance.mat_world_object;
        prefab.shadow_renderer = AddLayer(prefab.transform, "shadow", -1, LibraryMaterials.instance.mat_world_object);
        prefab.emission_renderer = AddLayer(
            prefab.transform,
            "emission",
            1,
            LibraryMaterials.instance.mat_world_object_lit);
        // 复用实例初次启用时登记整组身体、亮边和影子。相机接手期间不重复绘制。
        prefab.sprite_renderer.gameObject.AddComponent<Core.Visuals.Forms.FormNativeRegistration>();
        prefab.shadow_renderer.gameObject.AddComponent<Core.Visuals.Forms.FormNativeRegistration>();
        prefab.emission_renderer.gameObject.AddComponent<Core.Visuals.Forms.FormNativeRegistration>();
        prefab.anim_renderer = prefab.gameObject.AddComponent<AnimRenderer>();
        prefab.anim_renderer.bind = prefab.sprite_renderer;
        prefab.anim_renderer.defaultMaterial = prefab.sprite_renderer.sharedMaterial;

        _pool = new MonoObjPool<ArtifactWorldView>(
            prefab,
            root.transform,
            active_action: view => view.ResetVisualState());
    }

    void IWorldStateClearable.ClearWorldState()
    {
        _pool.Clear();
    }

    protected override void OnUpdate()
    {
        _pool.ResetToStart();
        if (!GeneralSettings.EnableArtifactSystems || !MapBox.isRenderGameplay() || MapBox.isRenderMiniMap())
        {
            _pool.ClearUnsed();
            return;
        }

        double worldTime = World.world.getCurWorldTime();
        float time = (float)worldTime;
        Query.ForEachEntity((
            ref Artifact _,
            ref ArtifactManifestation manifestation,
            ref ItemShape itemShape,
            ref Position position,
            ref Rotation rotation,
            Entity artifact) =>
        {
            if (!manifestation.visible || ArtifactAppearanceRenderer.UsesSpatialPresentation(artifact)) return;
            ArtifactShapeAsset shape = (ArtifactShapeAsset)itemShape.Type;
            ArtifactWorldSpriteSet sprites = shape.GetWorldSprites != null
                ? shape.GetWorldSprites(artifact, manifestation.active_visual)
                : ArtifactWorldSpriteSet.Single(
                    ArtifactManifestationTools.ResolveWorldSprite(artifact, manifestation.active_visual));
            Sprite sprite = sprites.Main;
            if (sprite == null) return;

            Sprite scaleReference = sprites.ScaleReference;
            float spriteSize = Mathf.Max(scaleReference.bounds.size.x, scaleReference.bounds.size.y);
            if (spriteSize <= 0f || manifestation.world_size <= 0f) return;

            ArtifactWorldView view = _pool.GetNext();
            view.artifact = artifact;
            view.sprite_renderer.sprite = sprites.Body != null ? sprites.Body : sprite;
            view.emission_renderer.sprite = sprites.Emission;
            view.shadow_renderer.sprite = sprites.Shadow;
            Color color = manifestation.control_state.GetStateColor(time);
            float pulseScale = 1f;
            float visualYaw = rotation.z;
            ArtifactModelPulseVisualState.Apply(artifact, worldTime, ref pulseScale, ref color, ref visualYaw);
            view.sprite_renderer.color = color;
            view.emission_renderer.color = color;
            view.shadow_renderer.color = new Color(1f, 1f, 1f, color.a);
            view.sprite_renderer.flipX = manifestation.flip_x;
            view.emission_renderer.flipX = manifestation.flip_x;
            view.shadow_renderer.flipX = manifestation.flip_x;
            view.emission_renderer.enabled = sprites.Emission != null;
            view.shadow_renderer.enabled = sprites.Shadow != null;
            view.transform.localPosition = position.value;
            view.transform.localRotation = Quaternion.Euler(0f, 0f, visualYaw);
            view.transform.localScale = Vector3.one * (manifestation.world_size / spriteSize * pulseScale);
            view.shadow_renderer.transform.rotation = Quaternion.identity;

            if (artifact.TryGetComponent(out SkillExecutionBodyLease lease) &&
                lease.execution.HasComponent<AnimAfterimage>())
            {
                ref AnimAfterimage afterimage = ref lease.execution.GetComponent<AnimAfterimage>();
                view.anim_renderer.SetAfterimage(sprite, color, ref afterimage, Vector2.zero, rotation.z);
            }
            else
            {
                view.anim_renderer.HideAfterimage();
            }
        });

        _pool.ClearUnsed();
    }

    private static SpriteRenderer AddLayer(
        Transform parent,
        string name,
        int sortingOrder,
        Material material)
    {
        GameObject layer = new(name);
        layer.transform.SetParent(parent, false);
        SpriteRenderer renderer = layer.AddComponent<SpriteRenderer>();
        renderer.sortingLayerName = RenderSortingLayerNames.Objects_4;
        renderer.sortingOrder = sortingOrder;
        renderer.spriteSortPoint = SpriteSortPoint.Pivot;
        renderer.sharedMaterial = material;
        return renderer;
    }

    [RequireComponent(typeof(SpriteRenderer))]
    private class ArtifactWorldView : MonoBehaviour
    {
        public Entity artifact;
        public SpriteRenderer sprite_renderer;
        public SpriteRenderer emission_renderer;
        public SpriteRenderer shadow_renderer;
        public SortingGroup sorting_group;
        public AnimRenderer anim_renderer;

        public void ResetVisualState()
        {
            artifact = default;
            anim_renderer.ResetVisualState();
            sprite_renderer.sprite = null;
            emission_renderer.sprite = null;
            emission_renderer.enabled = false;
            shadow_renderer.sprite = null;
            shadow_renderer.enabled = false;
            shadow_renderer.transform.localRotation = Quaternion.identity;
        }
    }
}
