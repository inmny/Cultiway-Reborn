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
    ArtifactBodyAnchorRef? outlet = null, string cover = null, float aperture = 0f, float fill = .12f,
    ArtifactAreaBodyMotion motion = null, ArtifactBodyAnchorRef? pivot = null)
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
    /// <summary>指定起手及发力的姿态。默认维持原先的露口动作。</summary>
    internal readonly ArtifactAreaBodyMotion Motion = motion;
    /// <summary>转轴可以落在与出力点不同的模型部件上。</summary>
    internal readonly ArtifactBodyAnchorRef? Pivot = pivot;
}

/// <summary>相对于部署位置的器身姿态。升降以人物身高为单位。</summary>
internal readonly struct ArtifactAreaBodyPose(Vector3 angle, float height)
{
    internal readonly Vector3 Angle = angle;
    internal readonly float Height = height;

    /// <summary>用相邻两段姿态连续求出本拍的角度和升降。</summary>
    internal static ArtifactAreaBodyPose Blend(ArtifactAreaBodyPose from, ArtifactAreaBodyPose to, float amount) =>
        new(Vector3.Lerp(from.Angle, to.Angle, amount), Lerp(from.Height, to.Height, amount));
}

/// <summary>器身预备、发力和稳定三拍共用的姿态和材料出力参数。</summary>
internal sealed class ArtifactAreaBodyMotion(ArtifactAreaBodyPose ready, ArtifactAreaBodyPose strike,
    ArtifactAreaBodyPose held, ArtifactAreaEmission emission)
{
    /// <summary>给器身在第一拍显化的时间。长前摇继续保持预备姿势。</summary>
    internal const float ReadyTime = .20f;
    /// <summary>发力后的三拍姿态及从器身到实际落区的铺开方式。</summary>
    internal readonly ArtifactAreaBodyPose Ready = ready, Strike = strike, Held = held;
    internal readonly ArtifactAreaEmission Emission = emission;

    /// <summary>尺寸先显出来，发力加快，之后让器身保持清楚的稳定朝向。</summary>
    internal ArtifactAreaBodyPose Sample(float age, float sinceRelease)
    {
        if (sinceRelease < 0f)
            return ArtifactAreaBodyPose.Blend(default, Ready, SmoothStep(0f, 1f, Clamp01(age / ReadyTime)));
        if (sinceRelease < .13f)
            return ArtifactAreaBodyPose.Blend(Ready, Strike, Clamp01(sinceRelease / .13f));
        return ArtifactAreaBodyPose.Blend(Strike, Held, SmoothStep(0f, 1f, InverseLerp(.13f, .46f, sinceRelease)));
    }
}

/// <summary>出力沿多少束材料、往哪个方向、铺多远和怎样弯曲。范围以实际法域为参照。</summary>
internal sealed class ArtifactAreaEmission(int count, float angle, float spread, float reach, float width, float curl)
{
    internal readonly int Count = count;
    internal readonly float Angle = angle, Spread = spread, Reach = reach, Width = width, Curl = curl;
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
        Vector3 point = ArtifactManifestationTools.ResolveSpatialBodyAnchor(area.Item, outlet, pose);
        Vector3 pivot = profile.Pivot is { } rootAnchor
            ? ArtifactManifestationTools.ResolveSpatialBodyAnchor(area.Item, rootAnchor, pose) : point;
        double time = area.Closing ? area.Ended : now;
        float age = (float)(time - area.Started);
        float beat = 1f - Clamp01((float)(time - area.LastPulse) / .20f);
        float lift = SmoothStep(0f, 1f, Clamp01(age / .155f));
        float opening = 1f - SmoothStep(0f, 1f, InverseLerp(.17f, .55f, age));
        float returning = area.Closing ? SmoothStep(0f, 1f, InverseLerp(.21f, BodyTail, (float)(now - area.Ended))) : 0f;
        var action = profile.Motion?.Sample(age, area.TimeSinceRelease(time)) ??
            new ArtifactAreaBodyPose(profile.Tilt * (lift * (.77f + .23f * opening + .05f * beat)), .49f * lift);
        Quaternion tilt = Quaternion.Euler(action.Angle);
        var model = lift >= .40f && returning < .76f ? area.OpenModel : null;
        float extent = ProjectedHeight((model ?? pose.Model).Bounds, tilt * pose.Rotation, pose.Scale);
        float desired = area.ReferenceHeight * Lerp(profile.HeldHeight, profile.OpeningHeight, opening);
        float scale = Lerp(1f, Max(1f, desired / Max(.05f, extent)), lift);
        Vector3 center = pivot + Vector3.forward * (area.ReferenceHeight * action.Height);
        if (area.Closing)
        {
            // 留住部署姿态直到余雾收口，再把显示平滑交回随身模型。
            tilt = Quaternion.Slerp(area.Body.Rotation * Quaternion.Inverse(pose.Rotation), Quaternion.identity, returning);
            scale = Lerp(area.Body.WorldScale / Max(.001f, pose.Scale.y), 1f, returning);
            center = Vector3.Lerp(area.Body.Pivot, pivot, returning);
        }
        Color shine = area.BrightColor;
        shine.a = (.29f + lift * (.22f * opening + .24f * beat)) * (1f - returning);
        var picture = pose.WithPixelBody(new SpatialPixelBody(shine, pivot, scale, center - pivot, tilt, model,
            profile.Fill * lift * (1f - returning)));
        if (!area.Closing)
        {
            Vector3 normal = (tilt * pose.Rotation) * Vector3.up;
            if (profile.Aperture > 0f && outlet.UsesAppearanceAnchor && ArtifactAppearanceRenderer.TryResolveSpatialAnchor(area.Item,
                outlet.slot, "base", pose, out Vector3 root) && (point - root).sqrMagnitude > .0001f)
                normal = (picture.ProjectNative(point) - picture.ProjectNative(root)).normalized;
            area.Body = new AreaBodyFrame(picture.ProjectNative(point), center, normal, tilt * pose.Rotation,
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
    internal readonly struct AreaBodyFrame(Vector3 anchor, Vector3 pivot, Vector3 normal, Quaternion rotation, float worldScale,
        float height)
    {
        internal bool Sampled => WorldScale > 0f;
        internal readonly Vector3 Anchor = anchor, Pivot = pivot, Normal = normal;
        internal readonly Quaternion Rotation = rotation;
        internal readonly float WorldScale = worldScale, Height = height;
    }
}
