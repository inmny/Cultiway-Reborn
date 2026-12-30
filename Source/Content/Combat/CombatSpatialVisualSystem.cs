using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Systems.Render;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Visuals.Status;
using Cultiway.Content.Utils;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Visuals;
using Cultiway.Core.Visuals;
using Cultiway.Utils;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using PixelFx.Cultiway;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>读取地刺、真实武器与组合法宝的现有状态，提供两个视角共用的空间快照。</summary>
internal sealed class CombatSpatialVisualSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>当前显示帧的模型快照；没有自己的玩法时钟。</summary>
    internal static readonly List<SpatialVisualMeshInstance> Meshes = new();
    /// <summary>元神的实际位置与法相。</summary>
    private readonly ArchetypeQuery<Position, Scale, YuanshenNodeState, YuanshenDharmaAppearance> manifestations;
    /// <summary>实际单帧物品的空间显示。</summary>
    private readonly ArchetypeQuery<Position, Rotation, AnimData, Scale> spriteBodies;
    private readonly ArchetypeQuery<ArtifactSpatialProjection> projections;
    /// <summary>已经显化的组合外观法宝。</summary>
    private readonly ArchetypeQuery<Position, Rotation, ArtifactAppearance, ArtifactManifestation> artifacts;
    /// <summary>原版几何视图的世界根节点。</summary>
    private readonly Transform root;
    /// <summary>复用到历史最大可见数量的二维视图。</summary>
    private SpatialNativeMeshView view;
    /// <summary>本帧经过原版镜头裁剪的同材质批次。</summary>
    private readonly List<SpatialVisualMeshInstance> nativeBatch = new();
    /// <summary>已经按深度排好的像素薄片，直接进入共用着色器。</summary>
    private readonly List<SpatialVisualMeshInstance> images = new();
    /// <summary>借用人物前层，像素薄片全部退场时归还。</summary>
    private PixelWorldSharedLayers.Layer imageLayer;
    /// <summary>已提供实物归属和空间轴的投影画片。</summary>
    private readonly WorldEffectBatch scene = new();
    /// <summary>空间模型在原版视图里的垂足，和法术使用同一个地面批次。</summary>
    private PixelWorldCanvas shade;
    private PixelWorldCanvas Shade => shade ??= PixelWorldCanvas.ShadowPlane(PixelWorldCast.WorldEffectRoot(World.world),
        new Rect(-16f, -16f, MapBox.width + 32, MapBox.height + 32));
    /// <summary>只登记读取查询，不增加施法、支付与命中入口。</summary>
    /// <param name="world">现有世界实体库。</param>
    internal CombatSpatialVisualSystem(EntityStore world)
    {
        QueryFilter filter = new();
        filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive>());
        artifacts = world.Query<Position, Rotation, ArtifactAppearance, ArtifactManifestation>(filter);
        manifestations = world.Query<Position, Scale, YuanshenNodeState, YuanshenDharmaAppearance>(
            new QueryFilter().WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>()));
        QueryFilter spriteFilter = new();
        spriteFilter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive>());
        spriteFilter.AllTags(Tags.Get<TagSpatialSpriteBody>());
        spriteBodies = world.Query<Position, Rotation, AnimData, Scale>(spriteFilter);
        projections = world.Query<ArtifactSpatialProjection>(filter);
        root = new GameObject("combat_spatial_visuals").transform;
        root.SetParent(World.world.transform, false);
    }

    /// <summary>先采样原有状态，再绘制需要替换旧整张动画的主体。</summary>
    protected override void OnUpdateGroup()
    {
        CombatVisualAudio.UpdateVolume();
        NativeFireGlow.Ensure();
        Meshes.Clear();
        NativeProjectileFlights.Prune();
        shade?.Clear();
        bool drawNative = MapBox.isRenderGameplay();
        if (drawNative)
        {
            int detailBudget = 384;
            ArtifactSpatialVisualRuntime.Append(Meshes, ref detailBudget);
            SkillV4.WorldSpellCast.AppendFigures(Meshes);
            foreach (var node in manifestations.Entities)
            {
                Vector3 foot = node.GetComponent<Position>().value;
                if (!SpatialVisualEffects.IsRelevant(foot, 6f)) continue;
                var identity = node.GetComponent<YuanshenNodeState>();
                Actor actor = World.world.units.get(identity.owner_actor_id);
                if (actor?.data == null) continue;
                Color color = node.GetComponent<YuanshenDharmaAppearance>().element_color;
                color.a = identity.role == YuanshenNodeRole.Avatar ? .86f : identity.role == YuanshenNodeRole.Manifestation ? .52f : .72f;
                float height = Mathf.Clamp(node.GetComponent<Scale>().y * 6f, .6f, 5f);
                Shade.Shadow(foot, height * .32f, height * .13f, color.a);
                ActorProjection.Append(Meshes, ActorProjection.Read(actor), foot + Vector3.forward * (height * .5f),
                    height, color, "yuanshen:projection", identity.owner_actor_id);
            }
            GoldenBellSpatialVisualCue.AppendMeshes(Meshes, World.world.getCurWorldTime());
            TalismanVfxManager.Append(Meshes, Shade);
            Meshes.AddRange(RenderStatusAnimationSystem.Meshes);
            SampleSpriteBodies();
            SampleProjections();
            WeaponControl.WeaponControlFlight.AppendSpatial(Meshes, Shade);
            PixelFxPresentation.Append(Meshes, Shade);
            GroundWeaponService.Append(Meshes);
            SampleArtifacts();
            ArtifactCombatDrawing.Draw(World.world.getCurWorldTime());
        }
        shade?.PublishShadows();
        nativeBatch.Clear();
        images.Clear();
        Shader shader = drawNative ? PixelWorldBatch.SupportedShader() : null;
        var worlds = ModClass.I.SubWorldManager;
        long focus = worlds?.FocusedInstanceId ?? 0;
        // 已投影到地图坐标，洞天位置不再加第二次原点。
        scene.Begin(root, focus);
        foreach (SpatialVisualMeshInstance instance in Meshes)
        {
            if (!drawNative || !instance.DrawNative || !IsNativeVisible(instance)) continue;
            if (shader != null && instance.Model.Image != null)
            {
                if (instance.DepthOwner is not { } owner) images.Add(instance);
                else
                {
                    long space = worlds?.TryGetVisitor(owner, out long room, out _) == true ? room : 0;
                    if (space == focus) scene.Append(instance);
                }
            }
            else nativeBatch.Add(instance);
        }
        scene.Publish();
        images.Sort(static (left, right) => NativeDepth(left).CompareTo(NativeDepth(right)));
        PixelWorldSharedLayers.SetImages(ref imageLayer,
            images.Count == 0 ? null : PixelWorldCast.WorldEffectRoot(World.world), shader, images);
        if (nativeBatch.Count > 0 && view == null) view = SpatialNativeMeshView.Create(root);
        if (view != null) view.DrawBatch(nativeBatch);
    }

    /// <summary>和原来的原版空间画面使用相同的前后顺序。</summary>
    private static float NativeDepth(in SpatialVisualMeshInstance pose)
    {
        Vector3 center = pose.TransformPoint(pose.Model.Bounds.center);
        return center.z - center.y - pose.NativeGround;
    }

    /// <summary>单帧真实武器与纸符不会被当作整张法术动画处理。</summary>
    private void SampleSpriteBodies()
    {
        spriteBodies.ForEachEntity((ref Position position, ref Rotation rotation, ref AnimData animation, ref Scale scale, Entity entity) =>
        {
            if (animation.CurrentFrame == null || entity.Tags.Has<TagRecycle>()) return;
            Color tint = entity.TryGetComponent(out AnimTint color) ? color.Value : Color.white;
            Meshes.Add(new SpatialVisualMeshInstance(SpatialSpriteMesh.Get(animation.CurrentFrame), position.value,
                Quaternion.Euler(0f, 0f, AnimVisualUtils.GetVisualAngle(entity, ref rotation)), scale.value, tint, true));
        });
    }

    /// <summary>剑阵直接用实际扫掠两端和宽度画剑影。</summary>
    private void SampleProjections()
    {
        double now = World.world.getCurWorldTime();
        projections.ForEachEntity((ref ArtifactSpatialProjection projection, Entity entity) =>
        {
            if (projection.Pose.Tint.a <= 0f || !ArtifactCombatDrawing.IsProjectedBladeLive(entity) ||
                !entity.TryGetComponent(out ColliderSweptBody body)) return;
            var blade = body.After(1f);
            Vector3 axis = blade.B - blade.A;
            float length = axis.magnitude;
            if (length <= .001f) return;
            float width = blade.Radius * 2f;
            if (SpatialVisualEffects.IsRelevant(projection.Pose.Position, length + width))
            {
                Shade.ShadowEdge(blade.A - axis * .16f, blade.B, Mathf.Max(width, .105f), projection.Pose.Tint.a, blade: true);
                if (projection.LeavesWake)
                    ArtifactCombatDrawing.ProjectedBlade(entity)?.AddPoint(blade.A, projection.Pose.Position, now);
            }
            if (entity.HasComponent<ArtifactSpatialAttackMotion>())
            {
                Color light = Color.Lerp(projection.Tint, Color.white, .33f);
                light.a = .70f;
                Meshes.Add(projection.Pose.WithPixelBody(new SpatialPixelBody(light, blade.B, 1.15f)));
                return;
            }
        });
    }

    /// <summary>复用组合模型和材质；原有显化系统仍负责位置、大小与控制状态。</summary>
    private void SampleArtifacts()
    {
        double now = World.world.getCurWorldTime();
        artifacts.ForEachEntity((ref Position position, ref Rotation rotation, ref ArtifactAppearance _,
            ref ArtifactManifestation manifestation, Entity entity) =>
        {
            if (!ArtifactAppearanceRenderer.UsesSpatialPresentation(entity) ||
                (!manifestation.visible && !HasSpatialController(entity)) || entity.Tags.Has<TagRecycle>() ||
                !ArtifactAppearanceRenderer.TryGetSpatialPose(entity, out SpatialVisualMeshInstance pose)) return;
            pose = GoldenBellSpatialVisualCue.PaintBody(entity, pose, now);
            pose = ArtifactSectorDrawing.PaintBody(entity, pose, now);
            pose = ArtifactCombatDrawing.PaintBody(entity, pose);
            Meshes.Add(pose);
            if (pose.NativePixelBody.HasValue && ArtifactCombatDrawing.Find(entity) == null) ProjectBody(pose);
        });
    }

    /// <summary>取显化后的三根模型轴在地图上的跨度，竖起的器身只投下底面。</summary>
    private void ProjectBody(in SpatialVisualMeshInstance pose)
    {
        Bounds bounds = pose.NativeModel.Bounds;
        Vector3 centre = pose.ProjectNative(pose.TransformPoint(bounds.center));
        Vector3 half = Vector3.Scale(bounds.extents, pose.Scale) * (pose.NativePixelBody?.Scale ?? 1f);
        if (!SpatialVisualEffects.IsRelevant(centre, half.magnitude)) return;
        Quaternion rotation = (pose.NativePixelBody?.Rotation ?? Quaternion.identity) * pose.Rotation;
        centre.z -= pose.NativeGround;
        Shade.ShadowModel(centre, rotation * Vector3.right * half.x, rotation * Vector3.up * half.y,
            rotation * Vector3.forward * half.z, pose.Tint.a * .87f);
    }

    /// <summary>实际装备或独立运动也参与法宝显示。</summary>
    /// <param name="artifact">当前显化的法宝。</param>
    private static bool HasSpatialController(Entity artifact)
    {
        if (artifact.HasComponent<ArtifactIndependentMotion>() || artifact.HasComponent<SkillExecutionBodyLease>()) return true;
        foreach (Entity owner in artifact.GetIncomingLinks<EquippedArtifactRelation>().Entities)
        {
            Actor actor = owner.GetComponent<ActorBinder>().Actor;
            if (actor != null && actor.isAlive()) return true;
        }
        foreach (Entity inventory in artifact.GetIncomingLinks<ArtifactSectInstallationRelation>().Entities)
            if (inventory.TryGetComponent(out SectInventoryBinder binder) && binder.Sect != null &&
                !binder.Sect.isRekt() && ArtifactSectService.ResolveInstallationBuilding(binder.Sect) != null) return true;
        return false;
    }

    /// <summary>原版按完整投影边界裁剪，避免大型主体的中心出镜后提前消失。</summary>
    /// <param name="instance">包含几何、姿态和大小的主体快照。</param>
    private static bool IsNativeVisible(SpatialVisualMeshInstance instance)
    {
        if (MapBox.isRenderMiniMap()) return false;
        Vector2 min = new(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new(float.NegativeInfinity, float.NegativeInfinity);
        Bounds bounds = instance.NativeModel.Bounds;
        for (int i = 0; i < 8; i++)
        {
            Vector3 point = instance.TransformPoint(bounds.center + Vector3.Scale(bounds.extents,
                new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)));
            point = instance.ProjectNative(point);
            Vector3 viewport = World.world.camera.WorldToViewportPoint(new Vector3(point.x, point.y + point.z));
            min = Vector2.Min(min, viewport);
            max = Vector2.Max(max, viewport);
        }
        return max.x >= 0f && min.x <= 1f && max.y >= 0f && min.y <= 1f;
    }

    /// <summary>退出世界时清掉快照和绘制引用，不触碰玩法实体。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        Meshes.Clear();
        images.Clear();
        scene.Clear();
        shade?.Dispose();
        shade = null;
        PixelWorldSharedLayers.SetImages(ref imageLayer, null, null, images);
        SpatialSpriteMesh.Clear();
        SpatialCombatFeedback.Clear();
        SpatialVisualEffects.ClearWorldState();
        GoldenBellSpatialVisualCue.ClearWorldState();
        ArtifactSpatialVisualRuntime.ClearWorldState();
        TalismanVfxManager.ClearWorldState();
        CombatVisualAudio.ClearWorldState();
        if (view != null) Object.Destroy(view.gameObject);
        view = null;
        nativeBatch.Clear();
    }
}
