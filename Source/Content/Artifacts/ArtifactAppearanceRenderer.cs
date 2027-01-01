using Cultiway.Core.Visuals.Forms;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Utils;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>一次实际飞行共用的模型、原尺寸与刃段。</summary>
internal readonly struct ArtifactFlightGeometry(SpatialVisualMesh model, float span,
    ArtifactAppearanceTemplateDef template, Vector3 start, Vector3 end, float radius, AbilityMeshSurface blade)
{
    internal readonly SpatialVisualMesh Model = model;
    internal readonly float Span = span;
    internal readonly ArtifactAppearanceTemplateDef Template = template;
    internal readonly Vector3 Start = start, End = end;
    internal readonly float Radius = radius;
    internal readonly AbilityMeshSurface Blade = blade;

    internal ColliderSweptBody Contact(in SpatialVisualMeshInstance pose) => new(
        pose.TransformPoint(Start), pose.TransformPoint(End), Radius * pose.Scale.y, Blade, pose);
}

/// <summary>
/// 将法器外观 Instance 的组合模型烘焙为图标、静置世界表现和激活世界表现。
/// 三种输出共享模型与锚点，只允许模板中的视角、光照和画布规格不同。
/// </summary>
public static class ArtifactAppearanceRenderer
{
    private static readonly Dictionary<string, ArtifactAppearanceMesh> MeshCache = new();
    private static readonly Dictionary<string, RenderedAppearance> RenderCache = new();
    /// <summary>与二维烘焙共用外观编号和颜色解析的三维模型缓存。</summary>
    private static readonly Dictionary<string, SpatialVisualMesh> SpatialCache = new();
    private static readonly Dictionary<string, SpatialVisualMesh> BellWardCache = new();
    /// <summary>原版开口时复用按部件省去盖子的模型。</summary>
    private static readonly Dictionary<(string, string), SpatialVisualMesh> UncoveredCache = new();

    public static void ClearCache()
    {
        foreach (RenderedAppearance rendered in RenderCache.Values)
        {
            rendered.Destroy();
        }
        RenderCache.Clear();
        MeshCache.Clear();
        SpatialCache.Clear();
        BellWardCache.Clear();
        UncoveredCache.Clear();
    }

    /// <summary>取得用于物品栏和编辑器的法器图标。</summary>
    public static Sprite GetIconSprite(Entity item)
    {
        return GetRendered(item, ArtifactAppearanceRenderKind.Icon)?.Sprites.Main;
    }

    /// <summary>取得法器当前显化状态对应的扁平世界贴图。</summary>
    public static Sprite GetWorldSprite(Entity item)
    {
        ArtifactAppearanceRenderKind kind = item.TryGetComponent(out ArtifactManifestation manifestation) &&
                                            manifestation.active_visual
            ? ArtifactAppearanceRenderKind.WorldActive
            : ArtifactAppearanceRenderKind.WorldIdle;
        return GetRendered(item, kind)?.Sprites.Main;
    }

    /// <summary>在御器起手时取实际那件法宝的活动面和轴向。</summary>
    internal static InkToken TokenOf(Entity item) => item.IsNull?default:
        GetRendered(item,ArtifactAppearanceRenderKind.WorldActive)?.Token??default;

    /// <summary>取得法器施展能力时使用的扁平世界贴图。</summary>
    public static Sprite GetActiveWorldSprite(Entity item)
    {
        return GetRendered(item, ArtifactAppearanceRenderKind.WorldActive)?.Sprites.Main;
    }

    /// <summary>取得世界视图使用的本体、辉光、阴影和兼容扁平贴图。</summary>
    public static ArtifactWorldSpriteSet GetWorldSprites(Entity item, bool active)
    {
        ArtifactAppearanceRenderKind kind = active
            ? ArtifactAppearanceRenderKind.WorldActive
            : ArtifactAppearanceRenderKind.WorldIdle;
        return GetRendered(item, kind)?.Sprites ?? default;
    }

    /// <summary>取得完整组合模型的局部边界；结果按 Instance 缓存。</summary>
    internal static bool TryResolveBodyGeometry(Entity item, out ArtifactBodyGeometry geometry)
    {
        geometry = default;
        if (!TryGetMesh(item, out ArtifactAppearanceMesh mesh)) return false;
        geometry = new ArtifactBodyGeometry
        {
            local_min = mesh.Min,
            local_max = mesh.Max,
        };
        return true;
    }

    /// <summary>
    /// 将 Instance 中某个 slot 的 variant 锚点转换成当前世界贴图上的偏移。
    /// 换算复用世界贴图的实际投影，因此模板切换视角或画布后仍与可见模型一致。
    /// </summary>
    internal static bool TryResolveWorldAnchorOffset(
        Entity item,
        string slotKey,
        string anchorKey,
        out Vector3 worldOffset)
    {
        worldOffset = default;
        if (string.IsNullOrEmpty(slotKey) || string.IsNullOrEmpty(anchorKey) ||
            !item.TryGetComponent(out ArtifactAppearance appearance) ||
            !item.TryGetComponent(out ArtifactManifestation manifestation) ||
            !item.HasComponent<Rotation>())
        {
            return false;
        }

        ArtifactAppearanceCatalog catalog = ArtifactAppearanceCatalogLoader.Current;
        if (!catalog.Templates.TryGetValue(appearance.template_key, out ArtifactAppearanceTemplateDef template))
        {
            return false;
        }
        ArtifactAppearanceRenderKind kind = manifestation.active_visual
            ? ArtifactAppearanceRenderKind.WorldActive
            : ArtifactAppearanceRenderKind.WorldIdle;
        RenderedAppearance rendered = GetRendered(appearance, template, catalog, kind);
        if (rendered == null || rendered.Sprites.ScaleReference == null ||
            !ArtifactAppearanceGeometry.TryResolveAnchorPoint(
                appearance,
                template,
                catalog,
                slotKey,
                anchorKey,
                out Vector3 anchorPoint))
        {
            return false;
        }

        ArtifactAppearanceProjection projection = rendered.Projection;
        Vector3 cameraPoint = FormMath.RotateEuler(
            anchorPoint - projection.Target,
            projection.Rotation);
        Sprite sprite = rendered.Sprites.ScaleReference;
        float spriteSize = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        if (spriteSize <= 0f || manifestation.world_size <= 0f) return false;

        float viewScale = manifestation.world_size / spriteSize;
        Vector3 localOffset = new(
            cameraPoint.x * projection.Scale / sprite.pixelsPerUnit * viewScale,
            cameraPoint.y * projection.Scale / sprite.pixelsPerUnit * viewScale,
            0f);
        worldOffset = Quaternion.Euler(0f, 0f, item.GetComponent<Rotation>().z) * localOffset;
        return true;
    }

    private static RenderedAppearance GetRendered(Entity item, ArtifactAppearanceRenderKind kind)
    {
        return item.TryGetComponent(out ArtifactAppearance appearance) ? GetRendered(appearance, kind) : null;
    }

    /// <summary>从只读构造取得相同的原版图标，沿用器形和变体缓存。</summary>
    internal static Sprite HistoricalIcon(ArtifactAppearance appearance) =>
        GetRendered(appearance, ArtifactAppearanceRenderKind.Icon)?.Sprites.Main;

    private static RenderedAppearance GetRendered(ArtifactAppearance appearance, ArtifactAppearanceRenderKind kind)
    {
        if (string.IsNullOrEmpty(appearance.template_key)) return null;
        ArtifactAppearanceCatalog catalog = ArtifactAppearanceCatalogLoader.Current;
        return catalog.Templates.TryGetValue(appearance.template_key, out ArtifactAppearanceTemplateDef template)
            ? GetRendered(appearance, template, catalog, kind)
            : null;
    }

    private static RenderedAppearance GetRendered(
        ArtifactAppearance appearance,
        ArtifactAppearanceTemplateDef template,
        ArtifactAppearanceCatalog catalog,
        ArtifactAppearanceRenderKind kind)
    {
        string appearanceKey = appearance.GetCacheKey();
        string renderKey = $"{kind}|{appearanceKey}";
        if (RenderCache.TryGetValue(renderKey, out RenderedAppearance rendered)) return rendered;

        ArtifactAppearanceMesh mesh = GetMesh(appearance, template, catalog, appearanceKey);
        if (mesh == null) return null;
        ArtifactAppearancePixelFrame frame = ArtifactAppearanceRasterizer.Render(
            mesh,
            appearance,
            template,
            catalog,
            kind);
        rendered = new RenderedAppearance(CreateSprites(frame, renderKey, kind), frame.Projection);
        if(kind==ArtifactAppearanceRenderKind.WorldActive)
        {
            // 只取世界动作面。与实体同一份栅格化结果，不读回显卡或重复烘焙。
            var pixels=new global::PixelFx.Rgba32[frame.Body.Length];
            for(int j=0;j<pixels.Length;j++)
            {
                var c=frame.Body[j];
                pixels[j]=new(c.r,c.g,c.b,c.a);
            }
            var size=mesh.Max-mesh.Min;
            var longAxis=size.x>size.y && size.x>size.z?Vector3.right:size.y>size.z?Vector3.up:Vector3.forward;
            var dir=frame.Projection.Rotate(longAxis);
            rendered.Token=new InkToken(new global::PixelFx.PixelImage(frame.Size,frame.Size,pixels),Mathf.Atan2(dir.y,dir.x));
        }
        RenderCache.Add(renderKey, rendered);
        return rendered;
    }

    /// <summary>器谱沿用器身查看页的正面角度，取未叠加辉光的实体层。</summary>
    internal static Color32[] Imprint(ArtifactAppearance appearance)
    {
        var catalog = ArtifactAppearanceCatalogLoader.Current;
        if (string.IsNullOrEmpty(appearance.template_key) ||
            !catalog.Templates.TryGetValue(appearance.template_key, out var template)) return null;
        var mesh = GetMesh(appearance, template, catalog, appearance.GetCacheKey());
        return mesh == null ? null :
            ArtifactAppearanceRasterizer.Inspect(mesh, appearance, template, catalog, 48, 0).Body;
    }

    /// <summary>直接取得原始组合模型及材质色，不反推已经烘焙的图片。</summary>
    /// <param name="item">组合法宝实体。</param>
    /// <param name="model">返回未投影的共用模型。</param>
    /// <param name="span">返回原始模型的三个方向跨度。</param>
    internal static bool TryGetSpatialMesh(Entity item, out SpatialVisualMesh model, out Vector3 span)
    {
        model = null;
        span = default;
        if (!TryGetMesh(item, out ArtifactAppearanceMesh mesh)) return false;
        span = mesh.Max - mesh.Min;
        model = SpatialMesh(item.GetComponent<ArtifactAppearance>(), mesh);
        return true;
    }

    private static SpatialVisualMesh SpatialMesh(ArtifactAppearance appearance, ArtifactAppearanceMesh mesh)
    {
        string key = appearance.GetCacheKey();
        if (SpatialCache.TryGetValue(key, out var model)) return model;
        model = BuildSpatialMesh(mesh, appearance, key, ward: false);
        SpatialCache.Add(key, model);
        return model;
    }

    internal static bool TryGetBellWardMesh(Entity item, out SpatialVisualMesh model)
    {
        model = null;
        if (!TryGetMesh(item, out ArtifactAppearanceMesh mesh)) return false;
        var appearance = item.GetComponent<ArtifactAppearance>();
        string key = appearance.GetCacheKey();
        if (!BellWardCache.TryGetValue(key, out model))
        {
            model = BuildSpatialMesh(mesh, appearance, key + "_ward", ward: true);
            BellWardCache.Add(key, model);
        }
        return model != null;
    }

    /// <summary>保留原组合的颜色和其余部件，只在显示时露出指定盖子下的轮廓。</summary>
    internal static bool TryGetUncoveredSpatialMesh(Entity item, string cover, out SpatialVisualMesh model)
    {
        model = null;
        if (!TryGetMesh(item, out var mesh)) return false;
        var appearance = item.GetComponent<ArtifactAppearance>();
        var key = (appearance.GetCacheKey(), cover);
        if (!UncoveredCache.TryGetValue(key, out model))
        {
            model = BuildSpatialMesh(mesh, appearance, key.Item1 + "_open", ward: false, cover);
            UncoveredCache.Add(key, model);
        }
        return model != null;
    }

    private static SpatialVisualMesh BuildSpatialMesh(ArtifactAppearanceMesh mesh, ArtifactAppearance appearance, string key, bool ward, string cover = null)
    {
        ArtifactAppearanceCatalog catalog = ArtifactAppearanceCatalogLoader.Current;
        SpatialVisualMeshBuilder builder = new();
        bool hasFaces = false;
        foreach (FormFace face in mesh.Faces)
        {
            if (ward && face.Slot is not ("body" or "mouth")) continue;
            if (cover != null && face.Slot == cover) continue;
            Color32[] ramp = ArtifactAppearanceRasterizer.ResolveMaterialRamp(
                appearance, catalog, face.Slot, face.Material);
            builder.AddFace(face.Points, ramp[ramp.Length / 2], face.Normals);
            hasFaces = true;
        }
        return hasFaces ? builder.Build(key) : null;
    }

    /// <summary>当前本体是否仍使用人物随身布局的旧坐标表示。</summary>
    /// <param name="item">实际法宝。</param>
    internal static bool UsesFollowerLayout(Entity item) =>
        !item.HasComponent<ArtifactIndependentMotion>() && !item.HasComponent<SkillExecutionBodyLease>() &&
        item.TryGetComponent(out ArtifactAbilityRuntime runtime) && !runtime.controller.IsNull &&
        runtime.controller.TryGetComponent(out ActorBinder binder) && !binder.Actor.isRekt();

    /// <summary>实际在飞的组合模型直接使用未投影的空间位置。</summary>
    internal static bool UsesSpatialFlight(Entity item) => TryGetFlightGeometry(item, out _);

    /// <summary>具有真实部件落点的器身，以及活动中的飞行或俯冲器身，使用共用模型。</summary>
    internal static bool UsesSpatialPresentation(Entity item) =>
        UsesSpatialFlight(item) || ArtifactAbilities.IsMountainSealDeployment(item) || UsesModelBody(item) ||
        (ArtifactBodyDrawing.UsesActiveBody(item) && TryGetMesh(item, out _));

    /// <summary>有可用组合模型的器形才切换到真实器身。</summary>
    /// <param name="item">当前显化的法宝。</param>
    internal static bool UsesModelBody(Entity item) => PrefersModelBody(item) && TryGetMesh(item, out _);

    /// <summary>读取器形的共用显化决定，不依赖镜头和技能是否可用。</summary>
    /// <param name="item">当前显化的法宝。</param>
    private static bool PrefersModelBody(Entity item) => item.TryGetComponent(out ItemShape shape) &&
        shape.Type is ArtifactShapeAsset asset && asset.presentation.spatial_body;

    private static bool TryGetFlightGeometry(Entity item, out ArtifactFlightGeometry geometry)
    {
        if (item.TryGetComponent(out SkillExecutionBodyLease lease) && !lease.execution.IsNull &&
            lease.execution.TryGetComponent(out ArtifactSpatialAttackMotion flight) && flight.spatial_model &&
            !lease.execution.GetComponent<SkillExecution>().end_requested)
        {
            geometry = flight.geometry;
            return true;
        }
        geometry = default;
        return false;
    }

    /// <summary>随身显示将高度写在画面纵轴，飞行与跟随共用这一次转换。</summary>
    internal static Vector3 FollowerSpatialPosition(Entity item, Actor actor, Vector3 position,
        out Vector3 ground, out Actor body)
    {
        Vector3 local = position - actor.cur_transform_position;
        body = null;
        if (ArtifactYuanshenControlService.TryResolveOrigin(actor, item, out Vector3 remote))
        {
            local -= remote - actor.GetSimPos();
            ground = remote;
            return remote + new Vector3(local.x, local.z, local.y);
        }
        body = actor;
        ground = actor.current_position;
        return Combat.SpatialActorPose.Foot(actor) + new Vector3(local.x, local.z, local.y);
    }

    /// <summary>模型与锚点共同使用的三维姿态，只在显示边界拆开旧显化坐标。</summary>
    /// <param name="item">已经显化的法宝实体。</param>
    /// <param name="pose">返回三维姿态与颜色。</param>
    internal static bool TryGetSpatialPose(Entity item, out SpatialVisualMeshInstance pose) =>
        BuildSpatialPose(item, null, null, out pose);

    /// <summary>在下一次位置同步之前，用同一显示换算取得实际刃段姿态。</summary>
    internal static bool TryGetSpatialFlightPose(Entity item, Vector3 position, Rotation rotation,
        out SpatialVisualMeshInstance pose) => BuildSpatialPose(item, position, rotation, out pose);

    private static bool BuildSpatialPose(Entity item, Vector3? positionOverride, Rotation? rotationOverride,
        out SpatialVisualMeshInstance pose)
    {
        pose = default;
        if (!item.TryGetComponent(out ArtifactManifestation manifestation)) return false;
        bool flying = TryGetFlightGeometry(item, out var geometry);
        SpatialVisualMesh model = geometry.Model;
        float span = geometry.Span;
        ArtifactAppearanceTemplateDef template = geometry.Template;
        if (!flying)
        {
            if (!TryGetSpatialMesh(item, out model, out Vector3 dimensions)) return false;
            span = Span(dimensions);
            var appearance = item.GetComponent<ArtifactAppearance>();
            template = ArtifactAppearanceCatalogLoader.Current.Templates[appearance.template_key];
        }
        float size = manifestation.world_size / span;
        float pulse = 1f;
        double now = World.world.getCurWorldTime();
        Color tint = manifestation.control_state.GetStateColor((float)now);
        Vector3 position = positionOverride ?? item.GetComponent<Position>().value;
        Actor body = null;
        Vector3 groundAnchor = position;
        if (UsesFollowerLayout(item))
        {
            ArtifactAbilityRuntime runtime = item.GetComponent<ArtifactAbilityRuntime>();
            ActorBinder binder = runtime.controller.GetComponent<ActorBinder>();
            position = FollowerSpatialPosition(item, binder.Actor, position, out groundAnchor, out body);
        }
        else if (!flying)
        {
            position.y -= position.z;
            groundAnchor = position;
            foreach (Entity inventory in item.GetIncomingLinks<ArtifactSectInstallationRelation>().Entities)
            {
                Sect sect = inventory.GetComponent<SectInventoryBinder>().Sect;
                Building building = ArtifactSectService.ResolveInstallationBuilding(sect);
                if (building == null) continue;
                Vector3 displayed = item.GetComponent<Position>().value;
                groundAnchor = building.current_position;
                position = new Vector3(displayed.x, building.current_position.y, displayed.y - building.current_position.y);
                break;
            }
        }
        Rotation facing = rotationOverride ?? item.GetComponent<Rotation>();
        float yaw = facing.z;
        ArtifactModelPulseVisualState.Apply(item, now, ref pulse, ref tint, ref yaw);
        Vector3 scale = new Vector3(manifestation.flip_x ? -size : size, size, size) * pulse;
        Quaternion rotation = Quaternion.AngleAxis(yaw, Vector3.forward);
        if (flying) rotation *= Quaternion.AngleAxis(facing.x, Vector3.right);
        rotation *= Quaternion.Euler(FormMath.Vec3(template.SpatialRotation, Vector3.zero));
        bool fallingSeal = ArtifactAbilities.IsMountainSealDeployment(item);
        if (fallingSeal) rotation *= Quaternion.AngleAxis(180f, Vector3.right);
        rotation = Skills.ConstructedArtifactCarrier.Heading(item, rotation);
        if (template.SpatialOriginAtBase) position.z -= Bottom(model.Bounds, rotation, scale);
        pose = new SpatialVisualMeshInstance(model, position, rotation, scale, tint,
            drawNative: flying || fallingSeal || PrefersModelBody(item) || ArtifactBodyDrawing.UsesActiveBody(item),
            groundAnchor: groundAnchor);
        if (body != null) pose = pose.WithBodyAnchor(body);
        return true;
    }

    /// <summary>从原组合模型的刃部取得作用段，旧模板按可见本体外缘取样。</summary>
    internal static bool TryGetBladeGeometry(Entity item, out ArtifactFlightGeometry geometry)
    {
        geometry = default;
        return item.TryGetComponent(out ArtifactAppearance appearance) && TryGetBladeGeometry(appearance, out geometry);
    }

    /// <summary>演武的装备副本和主图原件按同一份构造及真实刃面建立碰撞数据。</summary>
    internal static bool TryGetBladeGeometry(ArtifactAppearance appearance, out ArtifactFlightGeometry geometry)
    {
        geometry = default;
        if (!TryGetMesh(appearance, out var mesh)) return false;
        var blade = mesh.Blade.FaceCount > 0 ? mesh.Blade : null;
        var definition = ArtifactAppearanceCatalogLoader.Current.Templates[appearance.template_key];
        geometry = BladeGeometry(SpatialMesh(appearance, mesh), Span(mesh.Max - mesh.Min), definition,
            blade?.Bounds.min ?? mesh.Min, blade?.Bounds.max ?? mesh.Max, blade);
        return true;
    }

    /// <summary>兼容仅有原版器身贴图的旧来源。两种视角与接触同样使用这件剑影的实际模型。</summary>
    internal static bool TryGetProjectionGeometry(Entity item, out ArtifactFlightGeometry geometry)
    {
        if (TryGetBladeGeometry(item, out geometry)) return true;
        Sprite sprite = ArtifactManifestationTools.ResolveWorldScaleSprite(item, true);
        if (sprite == null) return false;
        SpatialVisualMesh model = SpatialSpriteMesh.Get(sprite);
        Bounds bounds = model.Bounds;
        geometry = BladeGeometry(model, Span(bounds.size), null, bounds.min, bounds.max, null);
        return true;
    }

    private static ArtifactFlightGeometry BladeGeometry(SpatialVisualMesh model, float span,
        ArtifactAppearanceTemplateDef template, Vector3 min, Vector3 max, AbilityMeshSurface blade)
    {
        Vector3 size = max - min;
        float radius = Mathf.Min(size.y * .25f, Mathf.Max(size.x, size.z) * .5f);
        Vector3 start = (min + max) * .5f, end = start;
        start.y = min.y + radius;
        end.y = max.y - radius;
        return new ArtifactFlightGeometry(model, span, template, start, end, radius, blade);
    }

    /// <summary>一次阵中剑影的实际模型变换，取样后直接用于接触与画面。</summary>
    internal static SpatialVisualMeshInstance Project(in ArtifactFlightGeometry geometry, Vector3 position,
        Vector2 direction, float pitch, float size, float opacity)
    {
        float yaw = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        Quaternion rotation = Quaternion.AngleAxis(yaw, Vector3.forward) * Quaternion.AngleAxis(pitch, Vector3.right);
        if (geometry.Template != null)
            rotation *= Quaternion.Euler(FormMath.Vec3(geometry.Template.SpatialRotation, Vector3.zero));
        Vector3 scale = Vector3.one * (size / geometry.Span);
        return new SpatialVisualMeshInstance(geometry.Model, position, rotation, scale, new Color(1f, 1f, 1f, opacity),
            drawNative: true);
    }

    private static float Bottom(Bounds bounds, Quaternion rotation, Vector3 scale)
    {
        Vector3 min = bounds.min, max = bounds.max;
        float bottom = float.PositiveInfinity;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new((i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            bottom = Mathf.Min(bottom, (rotation * Vector3.Scale(corner, scale)).z);
        }
        return bottom;
    }

    private static float Span(Vector3 dimensions) => Mathf.Max(dimensions.x, dimensions.y, .001f);

    /// <summary>从原始组合锚点得到三维作用点，绝不经过烘焙图片的投影。</summary>
    /// <param name="item">已经显化的法宝实体。</param>
    /// <param name="slot">组合部件位置名。</param>
    /// <param name="anchor">部件内的锚点名。</param>
    /// <param name="position">返回未经过图片投影的世界位置。</param>
    internal static bool TryResolveSpatialAnchor(Entity item, string slot, string anchor, out Vector3 position)
    {
        position = default;
        if (!TryGetSpatialPose(item, out SpatialVisualMeshInstance pose)) return false;
        return TryResolveSpatialAnchor(item, slot, anchor, pose, out position);
    }

    /// <summary>使用当前帧已经取得的原模型姿态换算挂点。</summary>
    internal static bool TryResolveSpatialAnchor(Entity item, string slot, string anchor,
        in SpatialVisualMeshInstance pose, out Vector3 position)
    {
        position = default;
        ArtifactAppearance appearance = item.GetComponent<ArtifactAppearance>();
        ArtifactAppearanceCatalog catalog = ArtifactAppearanceCatalogLoader.Current;
        ArtifactAppearanceTemplateDef template = catalog.Templates[appearance.template_key];
        if (!ArtifactAppearanceGeometry.TryResolveAnchorPoint(appearance, template, catalog, slot, anchor,
                out Vector3 local)) return false;
        position = pose.TransformPoint(local);
        return true;
    }

    internal static bool TryGetMesh(Entity item, out ArtifactAppearanceMesh mesh)
    {
        mesh = null;
        return item.TryGetComponent(out ArtifactAppearance appearance) && TryGetMesh(appearance, out mesh);
    }

    /// <summary>图鉴和世界中的器物按相同外观共用网格，不创建物品实体。</summary>
    internal static bool TryGetMesh(ArtifactAppearance appearance, out ArtifactAppearanceMesh mesh)
    {
        mesh = null;
        ArtifactAppearanceCatalog catalog = ArtifactAppearanceCatalogLoader.Current;
        if (string.IsNullOrEmpty(appearance.template_key) || !catalog.Templates.TryGetValue(appearance.template_key, out var template))
            return false;
        mesh = GetMesh(appearance, template, catalog, appearance.GetCacheKey());
        return mesh != null;
    }

    private static ArtifactAppearanceMesh GetMesh(
        ArtifactAppearance appearance,
        ArtifactAppearanceTemplateDef template,
        ArtifactAppearanceCatalog catalog,
        string appearanceKey)
    {
        if (MeshCache.TryGetValue(appearanceKey, out ArtifactAppearanceMesh mesh)) return mesh;
        mesh = ArtifactAppearanceGeometry.Build(appearance, template, catalog);
        if (mesh != null) MeshCache.Add(appearanceKey, mesh);
        return mesh;
    }

    private static ArtifactWorldSpriteSet CreateSprites(
        ArtifactAppearancePixelFrame frame,
        string name,
        ArtifactAppearanceRenderKind kind)
    {
        bool trim = kind != ArtifactAppearanceRenderKind.Icon;
        Sprite composite = CreateSprite(frame.Composite, frame.Size, $"{name}.composite", trim);
        if (kind == ArtifactAppearanceRenderKind.Icon)
            return new ArtifactWorldSpriteSet(null, null, null, composite);
        return new ArtifactWorldSpriteSet(
            CreateSprite(frame.Body, frame.Size, $"{name}.body", true),
            CreateSprite(frame.Emission, frame.Size, $"{name}.emission", true),
            CreateSprite(frame.Shadow, frame.Size, $"{name}.shadow", true),
            composite);
    }

    private static Sprite CreateSprite(Color32[] source, int size, string name, bool trim)
    {
        if (!HasVisiblePixel(source)) return null;
        Rect rect = trim ? FindOpaqueRect(source, size) : new Rect(0f, 0f, size, size);
        Vector2 canvasCenter = new(size * 0.5f, size * 0.5f);
        Vector2 pivot = new(
            (canvasCenter.x - rect.x) / rect.width,
            (canvasCenter.y - rect.y) / rect.height);
        Texture2D texture = new(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        texture.SetPixels32(ToUnityPixels(source, size));
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(
            texture,
            rect,
            pivot);
        sprite.name = name;
        return sprite;
    }

    internal static bool HasVisiblePixel(Color32[] pixels)
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a != 0) return true;
        }
        return false;
    }

    internal static Rect FindOpaqueRect(Color32[] pixels, int size)
    {
        int minX = size;
        int minY = size;
        int maxX = -1;
        int maxY = -1;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (pixels[y * size + x].a == 0) continue;
                minX = Mathf.Min(minX, x);
                minY = Mathf.Min(minY, y);
                maxX = Mathf.Max(maxX, x);
                maxY = Mathf.Max(maxY, y);
            }
        }
        int unityY = size - 1 - maxY;
        return new Rect(minX, unityY, maxX - minX + 1, maxY - minY + 1);
    }

    internal static Color32[] ToUnityPixels(Color32[] source, int size)
    {
        Color32[] result = new Color32[source.Length];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                result[(size - 1 - y) * size + x] = source[y * size + x];
            }
        }
        return result;
    }

    private sealed class RenderedAppearance
    {
        internal InkToken Token;
        internal readonly ArtifactWorldSpriteSet Sprites;
        internal readonly ArtifactAppearanceProjection Projection;

        internal RenderedAppearance(
            ArtifactWorldSpriteSet sprites,
            ArtifactAppearanceProjection projection)
        {
            Sprites = sprites;
            Projection = projection;
        }

        internal void Destroy()
        {
            DestroySprite(Sprites.Body);
            DestroySprite(Sprites.Emission);
            DestroySprite(Sprites.Shadow);
            DestroySprite(Sprites.Composite);
        }

        private static void DestroySprite(Sprite sprite)
        {
            if (sprite == null) return;
            Texture texture = sprite.texture;
            Object.Destroy(sprite);
            Object.Destroy(texture);
        }
    }
}
