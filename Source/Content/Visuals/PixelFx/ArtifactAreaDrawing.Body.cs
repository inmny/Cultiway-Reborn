using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>用人物身高定出力时的尺寸，可从模型指定一个可露出的开口。</summary>
internal sealed class ArtifactAreaBodyProfile(float openingHeight, float heldHeight, Vector3 tilt,
    ArtifactBodyAnchorRef? outlet = null, string cover = null, float aperture = 0f, float fill = .12f)
{
    /// <summary>起手和维持时的器身高度，以人物身高为单位。</summary>
    internal readonly float OpeningHeight = openingHeight, HeldHeight = heldHeight;
    /// <summary>绕着器口或其他出力挂点偏转。</summary>
    internal readonly Vector3 Tilt = tilt;
    /// <summary>可单独为表现选择的器口。</summary>
    internal readonly ArtifactBodyAnchorRef? Outlet = outlet;
    /// <summary>活动期间让开器口的模型部件。</summary>
    internal readonly string Cover = cover;
    /// <summary>暗口的半宽占器身高度的比例。</summary>
    internal readonly float Aperture = aperture;
    /// <summary>暗面借器身颜色提多少亮。</summary>
    internal readonly float Fill = fill;
}

internal static partial class ArtifactAreaDrawing
{
    /// <summary>第一段收尾留给近端特效，随后同一个模型回到随身位置。</summary>
    private const float FieldTail = .28f, BodyTail = .46f;
    private static readonly Dictionary<Entity, Area> bodyAreas = new();
    private static readonly Vector2[] apertureOutline = new Vector2[16];

    /// <summary>活动画面可让平时用精灵的器物临时显示原组合模型。</summary>
    internal static bool UsesActiveBody(Entity item) => bodyAreas.ContainsKey(item);

    /// <summary>算出本帧器身和可见挂点。玩法继续读取原模型坐标。</summary>
    private static SpatialVisualMeshInstance PaintActiveBody(Area area, in SpatialVisualMeshInstance pose, double now)
    {
        var profile = area.BodyProfile;
        if (area.Closing && !area.Body.Sampled) return pose;
        var outlet = profile.Outlet ?? area.BodyAnchor;
        Vector3 pivot = ArtifactManifestationTools.ResolveSpatialBodyAnchor(area.Item, outlet, pose);
        double time = area.Closing ? area.Ended : now;
        float age = (float)(time - area.Started);
        float beat = 1f - Clamp01((float)(time - area.LastPulse) / .20f);
        float lift = SmoothStep(0f, 1f, Clamp01(age / .155f));
        float opening = 1f - SmoothStep(0f, 1f, InverseLerp(.17f, .55f, age));
        float returning = area.Closing ? SmoothStep(0f, 1f, InverseLerp(.21f, BodyTail, (float)(now - area.Ended))) : 0f;
        Quaternion tilt = Quaternion.Euler(profile.Tilt * (lift * (.77f + .23f * opening + .05f * beat)));
        var model = lift >= .40f && returning < .76f ? area.OpenModel : null;
        float extent = ProjectedHeight((model ?? pose.Model).Bounds, tilt * pose.Rotation, pose.Scale);
        float desired = area.ReferenceHeight * Lerp(profile.HeldHeight, profile.OpeningHeight, opening);
        float scale = Lerp(1f, Max(1f, desired / Max(.05f, extent)), lift);
        Vector3 anchor = pivot + Vector3.forward * (area.ReferenceHeight * .49f * lift);
        if (area.Closing)
        {
            // 留住部署姿态直到余雾收口，再把显示平滑交回随身模型。
            tilt = Quaternion.Slerp(area.Body.Rotation * Quaternion.Inverse(pose.Rotation), Quaternion.identity, returning);
            scale = Lerp(area.Body.WorldScale / Max(.001f, pose.Scale.y), 1f, returning);
            anchor = Vector3.Lerp(area.Body.Anchor, pivot, returning);
        }
        Color shine = area.BrightColor;
        shine.a = (.29f + lift * (.22f * opening + .24f * beat)) * (1f - returning);
        var picture = pose.WithPixelBody(new SpatialPixelBody(shine, pivot, scale, anchor - pivot, tilt, model,
            profile.Fill * lift * (1f - returning)));
        if (!area.Closing)
        {
            Vector3 normal = (tilt * pose.Rotation) * Vector3.up;
            if (outlet.UsesAppearanceAnchor && ArtifactAppearanceRenderer.TryResolveSpatialAnchor(area.Item,
                outlet.slot, "base", pose, out Vector3 root) && (pivot - root).sqrMagnitude > .0001f)
                normal = (picture.ProjectNative(pivot) - picture.ProjectNative(root)).normalized;
            area.Body = new AreaBodyFrame(picture.ProjectNative(pivot), normal, tilt * pose.Rotation,
                pose.Scale.y * scale, extent * scale);
        }
        return picture;
    }

    /// <summary>原版屏幕的纵轴同时包含地图纵坐标和离地高度。</summary>
    private static float ProjectedHeight(Bounds bounds, Quaternion rotation, Vector3 scale)
    {
        Vector3 vertical = Quaternion.Inverse(rotation) * new Vector3(0f, 1f, 1f);
        Vector3 span = Vector3.Scale(bounds.size, scale);
        return Abs(span.x * vertical.x) + Abs(span.y * vertical.y) + Abs(span.z * vertical.z);
    }

    /// <summary>暗口和两段口沿贴在已打开的模型表面，留出能看到入口的暗面。</summary>
    private static void PaintAperture(PixelWorldCanvas front, Area area, float age, float opacity, float catchLight)
    {
        var profile = area.BodyProfile;
        if (profile == null || !area.Body.Sampled || profile.Aperture <= 0f || age < .075f) return;
        Vector3 normal = area.Body.Normal;
        Vector2 direction = new Vector2(normal.x, normal.y + normal.z).normalized;
        if (direction.sqrMagnitude < .01f) direction = Vector2.up;
        Vector2 across = Vector2.Perpendicular(direction);
        float width = area.Body.Height * profile.Aperture;
        float depth = width * .54f;
        Vector3 center = area.Body.Anchor;
        float strength = opacity * SmoothStep(0f, 1f, InverseLerp(.075f, .16f, age));
        for (int i = 0; i < apertureOutline.Length; i++)
        {
            float angle = i * (2f * PI / apertureOutline.Length);
            apertureOutline[i] = Pixel(center + (Vector3)(across * (Cos(angle) * width) + direction * (Sin(angle) * depth)));
        }
        front.Poly("#182529", strength * .97f, apertureOutline);
        for (int i = 0; i < apertureOutline.Length; i++)
        {
            Vector2 a = apertureOutline[i], b = apertureOutline[(i + 1) % apertureOutline.Length];
            bool raised = i < 7;
            float alpha = strength * (raised ? .73f + .24f * catchLight : .45f);
            front.Bar(a, b, (raised ? .066f : .039f) * Density, raised ? area.Palette.Core : area.Palette.Mid, alpha);
        }
    }

    /// <summary>绘制器身和贴身特效共享的本帧可见挂点，以及收尾要保留的姿态。</summary>
    internal readonly struct AreaBodyFrame(Vector3 anchor, Vector3 normal, Quaternion rotation, float worldScale, float height)
    {
        internal bool Sampled => WorldScale > 0f;
        internal readonly Vector3 Anchor = anchor, Normal = normal;
        internal readonly Quaternion Rotation = rotation;
        internal readonly float WorldScale = worldScale, Height = height;
    }
}
