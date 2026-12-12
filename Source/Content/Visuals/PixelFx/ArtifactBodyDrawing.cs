using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Utils.Extension;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>用人物身高定出力时的尺寸，可从模型指定一个可露出的开口。</summary>
internal sealed class ArtifactBodyProfile(float openingHeight, float heldHeight, Vector3 tilt,
    ArtifactBodyAnchorRef? outlet = null, string cover = null, float aperture = 0f, float fill = .12f,
    ArtifactBodyMotion motion = null, ArtifactBodyAnchorRef? pivot = null, ArtifactBodyAnchorRef? reverseOutlet = null)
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
    internal readonly ArtifactBodyMotion Motion = motion;
    /// <summary>转轴可以落在与出力点不同的模型部件上。</summary>
    internal readonly ArtifactBodyAnchorRef? Pivot = pivot;
    /// <summary>两边都能发力的器形可给出第二个真实部件挂点。</summary>
    internal readonly ArtifactBodyAnchorRef? ReverseOutlet = reverseOutlet;
}

/// <summary>相对于部署位置的器身姿态。升降以人物身高为单位。</summary>
internal readonly struct ArtifactBodyPose(Vector3 angle, float height)
{
    internal readonly Vector3 Angle = angle;
    internal readonly float Height = height;

    /// <summary>用相邻两段姿态连续求出本拍的角度和升降。</summary>
    internal static ArtifactBodyPose Blend(ArtifactBodyPose from, ArtifactBodyPose to, float amount) =>
        new(Vector3.Lerp(from.Angle, to.Angle, amount), Lerp(from.Height, to.Height, amount));
}

/// <summary>器身预备、发力和稳定三拍共用的姿态和材料出力参数。</summary>
internal sealed class ArtifactBodyMotion(ArtifactBodyPose ready, ArtifactBodyPose strike,
    ArtifactBodyPose held, ArtifactAreaEmission emission = null, float readyTime = .20f, float pulseDrop = 0f)
{
    /// <summary>给器身在第一拍显化的时间。长前摇继续保持预备姿势。</summary>
    internal readonly float ReadyTime = readyTime;
    /// <summary>发力后的三拍姿态及从器身到实际落区的铺开方式。</summary>
    internal readonly ArtifactBodyPose Ready = ready, Strike = strike, Held = held;
    internal readonly ArtifactAreaEmission Emission = emission;
    /// <summary>每次确认发力时下沉的高度，以人物身高为单位。</summary>
    internal readonly float PulseDrop = pulseDrop;

    /// <summary>尺寸先显出来，发力加快，之后让器身保持清楚的稳定朝向。</summary>
    internal ArtifactBodyPose Sample(float age, float sinceRelease)
    {
        if (sinceRelease < 0f)
            return ArtifactBodyPose.Blend(default, Ready, SmoothStep(0f, 1f, Clamp01(age / ReadyTime)));
        if (sinceRelease < .13f)
            return ArtifactBodyPose.Blend(Ready, Strike, Clamp01(sinceRelease / .13f));
        return ArtifactBodyPose.Blend(Strike, Held, SmoothStep(0f, 1f, InverseLerp(.13f, .46f, sinceRelease)));
    }
}

/// <summary>出力沿多少束材料、往哪个方向、铺多远和怎样弯曲。范围以实际法域为参照。</summary>
internal sealed class ArtifactAreaEmission(int count, float angle, float spread, float reach, float width, float curl)
{
    internal readonly int Count = count;
    internal readonly float Angle = angle, Spread = spread, Reach = reach, Width = width, Curl = curl;
}

/// <summary>同一原件共享一份显示姿态，持续范围、随身短招和受击回应都可使用。</summary>
internal static class ArtifactBodyDrawing
{
    private static readonly Dictionary<Entity, Body> bodies = new();
    private static readonly List<Entity> expired = new();

    /// <summary>活动及其退场使用原模型投影。</summary>
    internal static bool UsesActiveBody(Entity item) => bodies.ContainsKey(item);

    /// <summary>取得现有器身供已确认的事件读取。</summary>
    internal static Body Find(Entity item) => bodies.TryGetValue(item, out var body) ? body : null;

    /// <summary>活动取得主姿态，短反应只在空闲时拥有自己的姿态。</summary>
    internal static Body Begin(ArtifactAbilityExecutionContext context, ArtifactAbilityAsset asset, string instance,
        ArtifactBodyAnchorRef anchor, Color light, float duration = 0f, Vector3? aim = null, bool accent = false)
    {
        var profile = asset.area_body;
        if (profile == null || World.world == null || !context.artifact.IsAvailable()) return null;
        double now = World.world.getCurWorldTime();
        if (bodies.TryGetValue(context.artifact, out var previous) && !previous.Closing && !previous.Finished(now))
        {
            if (accent)
            {
                if (previous.Instance == instance) previous.Extend(now + duration);
                return previous;
            }
            if (previous.Instance == instance) return previous;
            if (context.artifact.TryGetComponent(out ArtifactDeployment deployment) &&
                previous.Instance == deployment.ability_instance_id) return previous;
        }
        Actor carrier = context.ResolveCarrierActor();
        float height = carrier == null ? 1f : Max(1f, Cultiway.Content.Combat.SpatialActorPose.Height(carrier));
        SpatialVisualMesh open = null;
        if (profile.Cover is { } cover) ArtifactAppearanceRenderer.TryGetUncoveredSpatialMesh(context.artifact, cover, out open);
        var body = new Body(context.artifact, instance, profile, anchor, light, height, now, open, aim, duration);
        bodies[body.Item] = body;
        return body;
    }

    /// <summary>同一浮器在原版地图和独立场地共用升降与倾角。</summary>
    internal static ArtifactBodyProfile BorrowedProfile(bool expanded) =>
        new ArtifactBodyProfile(expanded ? 5.9f : 4.5f, expanded ? 5.1f : 3.85f, new Vector3(0f, 0f, -25f),
            pivot: ArtifactBodyAnchorRef.Center, motion: new ArtifactBodyMotion(
                new(new(0f, 0f, -18f), 2.2f), new(new(0f, 0f, -48f), 1.87f),
                new(new(0f, 0f, -32f), 2.1f), pulseDrop: .18f));

    /// <summary>自创术借用空闲器身和模型的实际前端，施法期间保留原本的装备关系。</summary>
    internal static Body Borrow(Entity item, Actor actor, Color light, Vector3 aim, bool expanded)
    {
        if (!item.IsAvailable() || bodies.ContainsKey(item)) return null;
        var profile = BorrowedProfile(expanded);
        var body = new Body(item, "spell-source", profile, ArtifactBodyAnchorRef.ForwardTip, light,
            Max(1f, Cultiway.Content.Combat.SpatialActorPose.Height(actor)), World.world.getCurWorldTime(), null, aim, 0f);
        bodies.Add(item, body);
        return body;
    }

    /// <summary>活动退出只结束对应实例，后来的原件动作可继续播放。</summary>
    internal static void End(Entity item, string instance)
    {
        var body = Find(item);
        if (body?.Instance == instance && World.world != null) body.End(World.world.getCurWorldTime());
    }

    /// <summary>每帧按真实世界时间回收已归还的器身。</summary>
    internal static void Update(double now)
    {
        foreach (var entry in bodies)
        {
            var body = entry.Value;
            if (!entry.Key.IsAvailable() || body.Finished(now)) expired.Add(entry.Key);
            else if (body.Expires <= now && !body.Closing) body.End(body.Expires);
        }
        foreach (var item in expired) bodies.Remove(item);
        expired.Clear();
    }

    /// <summary>原版模型和可见挂点使用同一次姿态计算。</summary>
    internal static SpatialVisualMeshInstance Paint(Entity item, in SpatialVisualMeshInstance pose, double now) =>
        Find(item) is { } body ? PaintActiveBody(body, pose, now) : pose;

    /// <summary>换世界后清掉旧器身。</summary>
    internal static void Clear()
    {
        bodies.Clear();
        expired.Clear();
    }

    /// <summary>一次器身显化的时钟与当前可见位置。</summary>
    internal sealed class Body(Entity item, string instance, ArtifactBodyProfile profile, ArtifactBodyAnchorRef anchor,
        Color light, float referenceHeight, double started, SpatialVisualMesh open, Vector3? aim, float duration)
    {
        internal readonly Entity Item = item;
        internal readonly string Instance = instance;
        internal readonly ArtifactBodyProfile Profile = profile;
        internal readonly ArtifactBodyAnchorRef Anchor = anchor;
        internal readonly Color BrightColor = light;
        internal readonly float ReferenceHeight = referenceHeight;
        internal readonly double Started = started;
        internal readonly SpatialVisualMesh OpenModel = open;
        internal Vector3? Aim { get; private set; } = aim;
        internal double Expires { get; private set; } = duration > 0f ? started + duration : double.PositiveInfinity;
        internal float Tail => duration > 0f ? .24f : .46f;
        internal double Ended { get; private set; } = double.NaN;
        internal bool Closing => !double.IsNaN(Ended);
        internal double LastPulse { get; private set; } = double.NegativeInfinity;
        internal double LastAccent { get; private set; } = double.NegativeInfinity;
        private double firstPulse = double.PositiveInfinity;
        internal BodyFrame Frame;

        /// <summary>从本拍器身姿态取挂点，离屏时也不依赖上次绘制留下的坐标。</summary>
        internal bool TrySampleOutlet(double now, out Vector3 point, float projection = 1f)
        {
            point = default;
            if (Closing || !ArtifactAppearanceRenderer.TryGetSpatialPose(Item, out var pose)) return false;
            PaintActiveBody(this, pose, now);
            point = Frame.Anchor;
            // 原版模型把高度一比一投到屏幕。借给有纵深压缩的法体时，保留脚点和可见出口。
            if (projection != 1f) point.z = (point.z - pose.NativeGround) / projection;
            return true;
        }

        /// <summary>真实发力事件点亮器身并可更新瞄准方向。</summary>
        internal void Pulse(double now, Vector3? point = null)
        {
            if (Closing) return;
            LastPulse = now;
            firstPulse = System.Math.Min(firstPulse, now);
            if (point.HasValue) Aim = point;
        }

        /// <summary>出手之前用原有预备姿态。</summary>
        internal float TimeSinceRelease(double now) =>
            (float)(now - System.Math.Max(Started + (Profile.Motion?.ReadyTime ?? 0f), firstPulse));

        /// <summary>其他能力可借原件闪一下，主动作仍等自己的发力信号。</summary>
        internal void Accent(double now) => LastAccent = now;

        internal void Extend(double until) => Expires = System.Math.Max(Expires, until);
        internal void End(double at) { if (!Closing) Ended = at; }
        internal bool Finished(double now) => Closing && now >= Ended + Tail;
    }

    /// <summary>算出本帧器身和可见挂点。玩法继续读取原模型坐标。</summary>
    private static SpatialVisualMeshInstance PaintActiveBody(Body body, in SpatialVisualMeshInstance pose, double now)
    {
        var profile = body.Profile;
        if (body.Closing && !body.Frame.Sampled) return pose;
        var outlet = profile.Outlet ?? body.Anchor;
        Vector3 point = ArtifactManifestationTools.ResolveSpatialBodyAnchor(body.Item, outlet, pose);
        Vector3 pivot = profile.Pivot is { } rootAnchor
            ? ArtifactManifestationTools.ResolveSpatialBodyAnchor(body.Item, rootAnchor, pose) : point;
        double time = body.Closing ? body.Ended : now;
        float age = (float)(time - body.Started);
        float beat = 1f - Clamp01((float)(time - System.Math.Max(body.LastPulse, body.LastAccent)) / .20f);
        float lift = SmoothStep(0f, 1f, Clamp01(age / Min(.155f, profile.Motion?.ReadyTime ?? .155f)));
        float opening = 1f - SmoothStep(0f, 1f, InverseLerp(.17f, .55f, age));
        float returning = body.Closing ? SmoothStep(0f, 1f, InverseLerp(body.Tail * .45f, body.Tail, (float)(now - body.Ended))) : 0f;
        var action = profile.Motion?.Sample(age, body.TimeSinceRelease(time)) ??
            new ArtifactBodyPose(profile.Tilt * (lift * (.77f + .23f * opening + .05f * beat)), .49f * lift);
        Vector3 angles = action.Angle;
        if (body.Aim is { } aim)
        {
            float side = Clamp((aim.x - pivot.x) * .6f, -1f, 1f);
            angles.z *= side;
            angles.z += side * 13f * beat;
            angles.y += side * 12f * lift;
        }
        Quaternion tilt = Quaternion.Euler(angles);
        var model = lift >= .40f && returning < .76f ? body.OpenModel : null;
        float extent = ProjectedHeight((model ?? pose.Model).Bounds, tilt * pose.Rotation, pose.Scale);
        float desired = body.ReferenceHeight * Lerp(profile.HeldHeight, profile.OpeningHeight, opening);
        float scale = Lerp(1f, Max(1f, desired / Max(.05f, extent)), lift);
        float recoil = profile.Motion == null ? 0f :
            profile.Motion.PulseDrop * Max(0f, 1f - (float)(time - body.LastPulse) / .14f);
        Vector3 center = pivot + Vector3.forward * (body.ReferenceHeight * (action.Height - recoil));
        if (body.Closing)
        {
            // 留住部署姿态直到余雾收口，再把显示平滑交回随身模型。
            tilt = Quaternion.Slerp(body.Frame.Rotation * Quaternion.Inverse(pose.Rotation), Quaternion.identity, returning);
            scale = Lerp(body.Frame.WorldScale / Max(.001f, pose.Scale.y), 1f, returning);
            center = Vector3.Lerp(body.Frame.Pivot, pivot, returning);
        }
        Color shine = body.BrightColor;
        shine.a = (.29f + lift * (.22f * opening + .24f * beat)) * (1f - returning);
        var picture = pose.WithPixelBody(new SpatialPixelBody(shine, pivot, scale, center - pivot, tilt, model,
            profile.Fill * lift * (1f - returning)));
        if (!body.Closing)
        {
            Vector3 normal = (tilt * pose.Rotation) * Vector3.up;
            if (profile.Aperture > 0f && outlet.UsesAppearanceAnchor && ArtifactAppearanceRenderer.TryResolveSpatialAnchor(body.Item,
                outlet.slot, "base", pose, out Vector3 root) && (point - root).sqrMagnitude > .0001f)
                normal = (picture.ProjectNative(point) - picture.ProjectNative(root)).normalized;
            Vector3 reverse = profile.ReverseOutlet is { } reverseAnchor
                ? picture.ProjectNative(ArtifactManifestationTools.ResolveSpatialBodyAnchor(body.Item, reverseAnchor, pose))
                : picture.ProjectNative(point);
            body.Frame = new BodyFrame(picture.ProjectNative(point), center, normal, tilt * pose.Rotation,
                pose.Scale.y * scale, extent * scale, reverse);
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

    /// <summary>绘制器身和贴身特效共享的本帧可见挂点，以及收尾要保留的姿态。</summary>
    internal readonly struct BodyFrame(Vector3 anchor, Vector3 pivot, Vector3 normal, Quaternion rotation, float worldScale,
        float height, Vector3 reverse)
    {
        internal bool Sampled => WorldScale > 0f;
        internal readonly Vector3 Anchor = anchor, Pivot = pivot, Normal = normal, Reverse = reverse;
        internal readonly Quaternion Rotation = rotation;
        internal readonly float WorldScale = worldScale, Height = height;
    }
}
