using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>让沿真实姿态运动的器身、地面和触点共用像素绘制时钟。</summary>
internal static class ArtifactCombatDrawing
{
    /// <summary>标记由共用地面画法接管的形体。空间视角还可读取原网格。</summary>
    internal const string ExternalGroundPainter = "cultiway:external_ground_feedback";
    private static readonly Dictionary<int, Motion> bodies = new();
    private static readonly Dictionary<int, Motion> projectedBlades = new();
    private static readonly List<int> finished = new();
    private static readonly List<Feedback> feedback = new();
    private static PixelWorldCanvas ground, air;
    /// <summary>阵图按普通法术的颗粒落笔，仍与阵旗和法宝共用地图坐标。</summary>
    private static PixelWorldCanvas arrayFloor, arraySky;
    /// <summary>共用的离地拖尾层，画在原版模型背后。</summary>
    private static PixelWorldCanvas wake;
    private static Rect area;
    private static long nextId;
    internal const int Density = 16;
    /// <summary>飞剑器身在完整飞行时相对原版投影的倍率。</summary>
    private const float BladeScale = 4f;
    private static readonly Palette Stone = new("#4e3330", "#98704c", "#e1a25c", "#ffdb98", "#fff0c4");
    private static readonly Palette Steel = new("#26394a", "#4c7888", "#83cbdd", "#b9f1ef", "#f0ffed");
    private static readonly Palette Ice = new("#293c58", "#577ca0", "#8ecbed", "#c6f2ff", "#f2ffff");

    /// <summary>部署已受理，读取实际落点和这次会使用的接触半径。</summary>
    internal static void BeginFall(Entity artifact, string ability, long source, Vector3 foot, Vector3 launch, float radius,
        GroundImpactMarks groundMarks)
    {
        var motion = new Motion(artifact, default, ability, source, foot, radius, groundMarks);
        bodies[artifact.Id] = motion;
        motion.SampleFall(launch, motion.Started);
        motion.Note("出手", EffectEventKind.Released, launch, default);
    }

    /// <summary>真实器身已借出，轨迹从这把刃的初始位置开始。</summary>
    internal static void BeginBlade(Entity artifact, Entity flight, string ability, long source, Vector2 forward, bool release)
    {
        var blade = flight.GetComponent<ColliderSweptBody>().After(1f);
        var motion = new Motion(artifact, flight, ability, source, blade.B, 0f);
        bodies[artifact.Id] = motion;
        if (release) ReleaseBlade(flight, forward);
        else motion.Note("绕身蓄势", EffectEventKind.Active, blade.B, forward);
    }

    internal static void ReleaseBlade(Entity flight, Vector2 forward, long source = 0, long target = 0,
        bool newPassage = false)
    {
        var blade = flight.GetComponent<ColliderSweptBody>().After(1f);
        Motion motion = Flying(flight);
        if (flight.HasComponent<ArtifactSpatialProjection>())
        {
            if (motion == null)
            {
                string ability = newPassage ? ArtifactAbilities.SplittingSwordArray.id : ArtifactAbilities.FlyingSwordAttack.id;
                if (source == 0) source = flight.GetComponent<SkillContext>().SourceId;
                motion = new Motion(flight, default, ability, source, blade.B, 0f, projection: true);
                projectedBlades[flight.Id] = motion;
            }
            motion.ResetTrail();
            motion.AddPoint(blade.A, blade.B, World.world.getCurWorldTime());
        }
        if (newPassage)
            motion?.Note("阵剑出阵", EffectEventKind.Released, flight.GetComponent<Position>().value, forward, target);
        else
            motion?.Emit(SpellEventKind.Released, blade.B, forward, default, size: blade.Radius);
    }

    internal static Motion ProjectedBlade(Entity blade) => projectedBlades.TryGetValue(blade.Id, out Motion motion) &&
        motion.Artifact == blade ? motion : null;

    internal static bool IsProjectedBladeLive(Entity blade) =>
        !blade.Tags.Has<TagRecycle>() && blade.TryGetComponent(out SkillExecutionBodyLease lease) &&
        !lease.execution.IsNull && !lease.execution.GetComponent<SkillExecution>().end_requested &&
        (!blade.TryGetComponent(out SkillExecution shot) || !shot.end_requested);

    internal static void ArrayBladeReturned(Entity blade, Vector3 point) =>
        ProjectedBlade(blade)?.Note("阵剑归队", EffectEventKind.Contact, point, default);

    /// <summary>取得本次部署的视觉记录。</summary>
    internal static Motion Find(Entity item) =>
        !item.IsNull && bodies.TryGetValue(item.Id, out Motion motion) && motion.Artifact == item ? motion : null;

    /// <summary>只有当前借出原件的执行实例能给这一段轨迹提交反馈。</summary>
    internal static Motion Flying(Entity flight) =>
        flight.HasComponent<ArtifactSpatialProjection>() ? ProjectedBlade(flight) :
        SkillExecutionLifecycle.TryGetPrimaryBody(flight, out Entity item) && Find(item) is { } motion &&
        motion.Flight == flight ? motion : null;

    /// <summary>原模型仍参与空间显示，像素面色和贴身亮缘读取同一帧的实际姿态。</summary>
    internal static SpatialVisualMeshInstance PaintBody(Entity item, in SpatialVisualMeshInstance pose)
    {
        Motion motion = Find(item);
        if (motion == null || !motion.Live) return ArtifactAreaDrawing.PaintBody(item, pose);
        double now = World.world.getCurWorldTime();
        Vector3 centre = pose.TransformPoint(pose.Model.Bounds.center);
        float age = (float)(now - motion.Started);
        float contact = 1f - InverseLerp(0f, .21f, (float)(now - motion.LastContact));
        if (motion.IsFall)
        {
            var deployment = item.GetComponent<ArtifactDeployment>();
            var anchor = deployment.ResolveBodyAnchor();
            if (!ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, anchor.slot, anchor.anchor, pose, out Vector3 face))
                face = pose.Position;
            Vector3 span = Vector3.Scale(pose.Model.Bounds.size, pose.Scale);
            float projectionScale = Max(1f, Clamp(motion.Reach * .54f, 3.50f, 4.85f) /
                Max(.06f, Max(Abs(span.x), Max(Abs(span.y), Abs(span.z)))));
            motion.SurfacePoint = face;
            motion.BodyRadius = Max(.36f, Abs(span.x) * .5f * projectionScale);
            float speed = motion.SampleFall(Vector3.LerpUnclamped(face, centre, projectionScale), now);
            float gleam = Max(.72f * InverseLerp(1f, 18f, speed), .87f * contact);
            return pose.WithPixelBody(new SpatialPixelBody(new Color(1f, .68f, .31f, gleam), face, projectionScale));
        }

        ref var sweep = ref motion.Flight.GetComponent<ColliderSweptBody>();
        var blade = sweep.After(1f);
        var actual = sweep.StoppedPose ?? pose;
        centre = actual.TransformPoint(actual.Model.Bounds.center);
        ref var flight = ref motion.Flight.GetComponent<ArtifactSpatialAttackMotion>();
        bool returning = flight.phase == ArtifactSpatialAttackPhase.Returning;
        float flightSpan = Min(flight.flight_age / .16f, returning ? flight.return_span : 1f);
        float bladeScale = flight.opening_ring != null && flight.phase == ArtifactSpatialAttackPhase.Opening
            ? 1.15f : SmoothStep(1f, BladeScale, flightSpan);
        // 取刃段外沿作剑尖。挡实后放大的器身与尾迹一起退到挡面外侧。
        var edge = flight.geometry.Contact(actual).After(1f);
        Vector3 tip = edge.B + (edge.B - edge.A).normalized * edge.Radius;
        Vector3 offset = motion.BladeBlockOffset(actual, centre, tip, bladeScale, now);
        motion.EdgePower = returning ? .50f : Lerp(.42f, 1f, InverseLerp(1f, 14f, flight.current_speed));
        float gloss = Max(motion.EdgePower * .55f, (1f - InverseLerp(0f, .18f, age)) * .88f);
        var picture = actual.WithPixelBody(new SpatialPixelBody(
            new Color(.62f, .92f, 1f, Max(gloss, .72f * contact)), tip, bladeScale, offset));
        motion.BodyRadius = Max(.20f, Abs(actual.Model.Bounds.extents.x * actual.Scale.x) * bladeScale);
        motion.EdgeFrom = picture.ProjectNative(edge.A);
        motion.EdgeTo = picture.ProjectNative(tip);
        motion.AddPoint(motion.EdgeFrom, blade.B + offset, now);
        return picture;
    }

    /// <summary>各地面的影子、器身后方的轨迹和器身前方的闪光分别合批。</summary>
    internal static void Draw(double now)
    {
        ArtifactBodyDrawing.Update(now);
        if (bodies.Count == 0 && projectedBlades.Count == 0 && feedback.Count == 0 && !ArtifactAreaDrawing.Any &&
            Crafting.InscribedDevices.Active.Count == 0)
        {
            ground?.Hide();
            air?.Hide();
            arrayFloor?.Hide();
            arraySky?.Hide();
            return;
        }
        EnsureCanvases();
        ground.Clear();
        air.Clear();
        wake?.Clear();
        bool drewWake = false;
        foreach (var entry in bodies)
        {
            Motion motion = entry.Value;
            if (motion.Live)
            {
                float reach = motion.IsFall ? motion.Reach : (motion.EdgeTo - motion.EdgeFrom).magnitude + .8f;
                if (SpatialVisualEffects.IsRelevant(motion.LastPoint, Max(3f, reach)))
                    drewWake |= PaintMotion(motion, now);
                continue;
            }
            motion.Note("收势", EffectEventKind.Ended, motion.LastPoint, default);
            finished.Add(entry.Key);
        }
        foreach (int id in finished) bodies.Remove(id);
        finished.Clear();
        foreach (var entry in projectedBlades)
        {
            Motion motion = entry.Value;
            if (!motion.Live) finished.Add(entry.Key);
            else if (SpatialVisualEffects.IsRelevant(motion.LastPoint, 2.5f)) drewWake |= motion.DrawTrail(now);
        }
        foreach (int id in finished) projectedBlades.Remove(id);
        finished.Clear();
        for (int index = feedback.Count - 1; index >= 0; index--)
        {
            Feedback item = feedback[index];
            float age = (float)(now - item.At);
            if (age >= item.Duration) feedback.RemoveAt(index);
            else if (SpatialVisualEffects.IsRelevant(item.Result.Point, Max(2f, item.Size)))
                PaintFeedback(item, Max(0f, age));
        }
        var behind = ArtifactAreaDrawing.HasFields ? WakeCanvas() : wake ?? ground;
        bool drewAreas = ArtifactAreaDrawing.Draw(ground, behind, air, now, out bool drewBehind);
        bool drewArrays = false;
        arrayFloor?.Clear();
        arraySky?.Clear();
        foreach (var item in Crafting.InscribedDevices.Active)
        {
            if (item.IsNull || !item.TryGetComponent(out Crafting.InscribedDevice device) || !device.Deployed) continue;
            if (device.Pattern == null)
            {
                drewAreas |= Combat.SkillV4.SpellSourceRuntime.DrawDevice(ground, air, device, now);
                continue;
            }
            if (arrayFloor == null) CreateLayers(Combat.SkillV4.WorldSpellBrush.Density, "阵图", out arrayFloor, out arraySky);
            drewArrays |= Combat.SkillV4.SpellSourceRuntime.DrawDevice(arrayFloor, arraySky, device, now);
        }
        if (drewArrays)
        {
            arrayFloor.PublishGeometry(Density);
            arraySky.PublishGeometry(Density);
        }
        else
        {
            arrayFloor?.Hide();
            arraySky?.Hide();
        }
        if (drewWake || drewBehind) wake?.Publish();
        else wake?.Hide();
        if (bodies.Count == 0 && feedback.Count == 0 && !drewAreas)
        {
            ground.Hide();
            air.Hide();
            return;
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>退出原世界时，清掉尚未收完的轨迹和余波。</summary>
    internal static void Clear()
    {
        ArtifactAreaDrawing.Clear();
        bodies.Clear();
        projectedBlades.Clear();
        finished.Clear();
        feedback.Clear();
        ground?.Dispose();
        ground = null;
        air?.Dispose();
        air = null;
        arrayFloor?.Dispose();
        arrayFloor = null;
        arraySky?.Dispose();
        arraySky = null;
        wake?.Dispose();
        wake = null;
    }

    private static void EnsureCanvases()
    {
        if (ground != null) return;
        area = Sheet;
        CreateLayers(Density, "法宝", out ground, out air);
    }

    /// <summary>两层覆盖相同的世界范围，采样密度只决定像素大小。</summary>
    private static void CreateLayers(float density, string name, out PixelWorldCanvas floor, out PixelWorldCanvas sky)
    {
        Transform root = PixelWorldCast.WorldEffectRoot(World.world);
        int width = CeilToInt(area.width * density), height = CeilToInt(area.height * density);
        floor = new PixelWorldCanvas(root, name + " · 地影与触地", RenderSortingLayerNames.Objects_4, -102, width, height, density);
        sky = new PixelWorldCanvas(root, name + " · 刃光与触点", RenderSortingLayerNames.EffectsTop_5, 8,
            width, height, density, spatial: true);
        floor.Place(area.center, false);
        sky.Place(area.center, false);
    }

    /// <summary>画飞行主体以外的效果，并返回本拍是否提交了拖尾。</summary>
    private static bool PaintMotion(Motion motion, double now)
    {
        Vector2 foot = motion.Foot;
        float radius = motion.BodyRadius;
        if (motion.IsFall)
        {
            float speed = InverseLerp(2f, 18f, motion.FallSpeed);
            float rest = motion.Grounded ? (float)(now - motion.LastContact) : 0f;
            if (rest > .40f) return false;
            float shadow = Lerp(.39f, .77f, speed) * (1f - InverseLerp(.18f, .40f, rest));
            ground.Disc(Pixel(foot), radius * 1.08f * Density, radius * .54f * Density, Stone.Dark, shadow);
            if (motion.Grounded) return false;
            MarkLanding(foot, motion.Reach);
            Vector3 centre = motion.LastPoint;
            for (int line = 0; line < 7; line++)
            {
                float spread = (line / 6f * 2f - 1f) * radius;
                float pattern = PixelMotion.Noise(motion.Seed, line + 12);
                Vector3 edge = centre + new Vector3(spread, 0f, .09f + pattern * radius * .30f);
                Vector3 tail = edge + Vector3.forward * ((.33f + pattern * .90f) * speed);
                Line(air, tail, edge, .10f + pattern * .065f, Stone.Shade, speed * .87f);
                Line(air, Vector3.Lerp(tail, edge, .32f), edge, .055f, Stone.Light, speed * .94f);
            }
            Vector3 lip = motion.SurfacePoint;
            Line(air, lip - Vector3.right * radius * .83f, lip + Vector3.right * radius * .83f,
                .0625f, Stone.White, speed * .87f);
            return false;
        }

        Vector3 span = motion.EdgeTo - motion.EdgeFrom;
        ground.ShadowEdge(motion.EdgeFrom - span * .24f, motion.EdgeTo, radius, blade: true);
        // 挡点当帧仍用拦截反馈，下一帧再从真实回线生长新尾迹。
        if (now <= motion.BlockedAt) return false;
        Vector3 start = Vector3.Lerp(motion.EdgeFrom, motion.EdgeTo, .67f);
        Line(air, start, Vector3.Lerp(start, motion.EdgeTo, .92f), .063f, Steel.Light, .63f * motion.EdgePower);
        return motion.DrawTrail(now);
    }

    /// <summary>飞剑拖尾和法域雾流共用器身后方的画层。</summary>
    private static PixelWorldCanvas WakeCanvas()
    {
        if (wake != null) return wake;
        wake = new PixelWorldCanvas(PixelWorldCast.WorldEffectRoot(World.world), "法宝 · 器身后方",
            RenderSortingLayerNames.EffectsTop_5, SpatialNativeMeshView.SortingOrder - 1,
            CeilToInt(area.width * Density), CeilToInt(area.height * Density), Density, spatial: true);
        wake.Place(area.center, false);
        return wake;
    }
    private static void PaintFeedback(in Feedback item, float age)
    {
        float phase = age / item.Duration;
        float fade = 1f - phase;
        Vector3 point = item.Result.Point;
        switch (item.Result.Kind)
        {
            case SpellEventKind.Arrived:
                Vector3 from = item.Result.From ?? point;
                if ((point - from).sqrMagnitude > .04f)
                {
                    Vector3 frontPoint = Vector3.Lerp(from, point, PixelMotion.EaseOut(phase));
                    Line(air, Vector3.Lerp(from, frontPoint, .36f), frontPoint, .12f, item.Colors.Dark, fade * .83f);
                    Line(air, Vector3.Lerp(from, frontPoint, .66f), frontPoint, .065f, item.Colors.Light, fade);
                }
                air.Disc(Pixel(point), Density * .15f * fade, Density * .105f * fade, item.Colors.White, fade * .70f);
                break;
            default:
                bool clash = item.Result.Kind is SpellEventKind.Intercepted or SpellEventKind.Blocked;
                Vector2 direction = item.Result.DirectionOr(Vector2.right);
                Vector3 spread = (Vector3)(clash ? Vector2.Perpendicular(direction) : direction) * (clash ? .38f : .27f);
                float flash = fade * fade;
                Line(air, point - spread * (1f + phase), point + spread * (1f + phase), .16f,
                    item.Colors.Mid, flash * .9f);
                Line(air, point - spread * .51f, point + spread * .64f,
                    .075f, item.Colors.White, flash);
                Scatter(point, age, item, clash ? 13 : 9, clash ? .95f : .73f);
                break;
        }
    }

    /// <summary>只在下落期间用四道短刻度提示真实影响半径。</summary>
    private static void MarkLanding(Vector2 foot, float radius)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2 axis = Polar(i * PI * .5f, 1f);
            Vector2 mark = foot + axis * radius;
            Vector2 cross = Vector2.Perpendicular(axis) * Min(.32f, radius * .12f);
            Line(ground, mark - cross, mark + cross, .17f, Stone.Dark, .58f);
            Line(ground, mark - cross * .6f, mark + cross * .6f, .069f, Stone.Light, .46f);
            Line(ground, mark - axis * Min(.24f, radius * .10f), mark, .077f, Stone.Mid, .52f);
        }
    }

    internal static Vector2 Polar(float angle, float radius) => new(Cos(angle) * radius, Sin(angle) * radius);

    private static void Scatter(Vector3 origin, float age, in Feedback item, int count, float spread)
    {
        float phase = age / item.Duration;
        for (int index = 0; index < count; index++)
        {
            float seed = PixelMotion.Noise(item.Seed, index * 17 + 2);
            float travel = PixelMotion.EaseOut(Clamp01((phase - seed * .16f) / .84f));
            float alpha = (1f - travel) * Lerp(.61f, 1f, seed);
            Vector2 ray = Polar(index * 2.39996f + seed, spread * Lerp(.35f, .96f, seed)) +
                          item.Result.DirectionOr(Vector2.right) * spread * .36f;
            float lift = Sin(travel * PI) * Lerp(.10f, .32f, seed);
            Vector3 tip = origin + (Vector3)(ray * travel) + Vector3.forward * lift;
            Vector3 tail = tip - (Vector3)(ray * (.13f * alpha));
            float width = index % 5 == 0 ? .12f : .063f;
            Line(air, tail, tip, width * 1.75f, item.Colors.Dark, alpha);
            Line(air, Vector3.Lerp(tail, tip, .34f), tip, width, index % 3 == 0 ? item.Colors.White : item.Colors.Mid, alpha);
        }
    }

    /// <summary>法体可先于实物展开，坐标不依赖载体的画布是否已经建立。</summary>
    internal static Rect Sheet => new(-16f, -24f, MapBox.width + 32f, MapBox.height + 96f);

    internal static Vector2 Pixel(Vector3 world) => new((world.x + 16f) * Density,
        ((ground == null ? Sheet.yMax : area.yMax) - world.y - world.z) * Density);

    internal static void Line(PixelWorldCanvas canvas, Vector3 from, Vector3 to, float width, string tint, float alpha)
    {
        canvas.Bind(WorldPlane.Along(from, to, 1));
        canvas.Bar(Pixel(from), Pixel(to), width * Density * .5f, tint, alpha);
    }

    /// <summary>两次取样的真实位置；只保留很短一段历史。</summary>
    private readonly struct TrailPoint(Vector3 point, double at)
    {
        internal readonly Vector3 Point = point;
        internal readonly double At = at;
    }

    /// <summary>一次独立的已确认反馈，随世界时间自然退场。</summary>
    private readonly struct Feedback(SpellEvent result, double at, float size, float duration, Palette colors, int seed)
    {
        internal readonly SpellEvent Result = result;
        internal readonly double At = at;
        internal readonly float Size = size, Duration = duration;
        internal readonly Palette Colors = colors;
        internal readonly int Seed = seed;
    }

    /// <summary>同一材料从暗边到最亮芯的色阶。</summary>
    private readonly struct Palette(string dark, string shade, string mid, string light, string white)
    {
        internal readonly string Dark = dark, Shade = shade, Mid = mid, Light = light, White = white;
    }

    /// <summary>同一件真实借出或部署的原件与它的绘制资料。</summary>
    internal sealed class Motion(Entity artifact, Entity flight, string ability, long source, Vector3 foot, float reach,
        GroundImpactMarks groundMarks = default, bool projection = false)
    {
        internal readonly Entity Artifact = artifact, Flight = flight;
        internal readonly Vector3 Foot = foot;
        internal readonly float Reach = reach;
        internal readonly double Started = World.world.getCurWorldTime();
        private readonly long id = long.MinValue + ++nextId;
        private readonly double deploymentAt = reach > 0f ? artifact.GetComponent<ArtifactDeployment>().started_at : 0d;
        private readonly TrailPoint[] trail = new TrailPoint[20];
        private int first, count, sequence;
        private double sampledAt = double.NegativeInfinity;
        internal double LastContact = double.NegativeInfinity, BlockedAt = double.NegativeInfinity;
        private Vector3 blockPoint, blockInward;
        internal Vector3 LastPoint = foot, EdgeFrom, EdgeTo, SurfacePoint = foot;
        internal float BodyRadius = .46f, EdgePower, FallSpeed;
        internal bool Grounded { get; private set; }
        internal bool IsFall => Reach > 0f;
        internal int Seed => unchecked((int)id);
        internal bool Live => !Artifact.IsNull && !Artifact.Tags.Has<TagRecycle>() &&
            (projection ? IsProjectedBladeLive(Artifact) : IsFall ? Artifact.TryGetComponent(out ArtifactDeployment deployment) && deployment.started_at == deploymentAt :
                !Flight.IsNull && Artifact.TryGetComponent(out SkillExecutionBodyLease lease) && lease.execution == Flight &&
                !Flight.GetComponent<SkillExecution>().end_requested);

        internal float SampleFall(Vector3 centre, double now)
        {
            if (now <= sampledAt) return FallSpeed;
            FallSpeed = sampledAt > Started ? Max(0f, (LastPoint.z - centre.z) / (float)(now - sampledAt)) : 0f;
            sampledAt = now;
            LastPoint = centre;
            return FallSpeed;
        }

        internal void ResetTrail()
        {
            count = first = 0;
            sampledAt = BlockedAt = double.NegativeInfinity;
            blockInward = Vector3.zero;
        }

        /// <summary>拖尾取样沿实际姿态下的刃根，收势和镜头仍读取实际刃部位置。</summary>
        internal void AddPoint(Vector3 point, Vector3 reference, double now)
        {
            if (now <= BlockedAt || now <= sampledAt) return;
            while (count > 0 && (now - trail[first].At > .28d || count == trail.Length))
            {
                first = (first + 1) % trail.Length;
                count--;
            }
            sampledAt = now;
            LastPoint = reference;
            trail[(first + count++) % trail.Length] = new TrailPoint(point, now);
        }

        /// <summary>让拖尾从刃根向后退光，由前面的原模型挡住重合处。</summary>
        internal bool DrawTrail(double now)
        {
            if (count < 2 || now - trail[(first + count - 1) % trail.Length].At > .27d) return false;
            PixelWorldCanvas canvas = WakeCanvas();
            // 快速横贯时沿实际刃根轨迹逆向截取，避免一帧的位移就拉出跨屏直线。
            float length = projection ? 2.6f : 4.2f;
            float remaining = length;
            for (int i = count - 1; i > 0 && remaining > 0f; i--)
            {
                TrailPoint last = trail[(first + i - 1) % trail.Length], current = trail[(first + i) % trail.Length];
                float distance = Vector3.Distance(last.Point, current.Point);
                if (distance < .001f) continue;
                float age = (float)(now - current.At);
                float strength = (1f - InverseLerp(0f, .26f, age)) * remaining / length;
                Vector3 tip = current.Point;
                Vector3 tail = Vector3.Lerp(tip, last.Point, remaining / distance);
                float width = Lerp(.045f, projection ? .14f : .26f, strength);
                Line(canvas, tail, tip, width * 1.55f, Steel.Mid, strength * .55f);
                Line(canvas, Vector3.Lerp(tail, tip, .16f), tip, width * .62f, Steel.Light, strength * .89f);
                remaining -= distance;
            }
            return true;
        }

        internal void Ground(Vector3 point)
        {
            if (Grounded) return;
            Grounded = true;
            LastContact = World.world.getCurWorldTime();
            var contact = new SpellEvent(SpellEventKind.Ground, point, direction: Vector2.right);
            GroundImpactDrawing.Play(contact, Vector2.one * Reach, groundMarks, Seed);
            Note("触地", EffectEventKind.Contact, point, Vector2.right);
        }

        internal void Settled(in SpellEvent contact, in DamageSettlement settlement, bool moved = false)
        {
            if (settlement.ShieldAbsorbed > 0f)
                Emit(SpellEventKind.Blocked, contact.Point, contact.Direction, contact, settlement.ShieldAbsorbed);
            if (settlement.HealthLost > 0 || moved && settlement.ShieldAbsorbed <= 0f)
                Emit(settlement.HealthLost > 0 ? SpellEventKind.Damage : SpellEventKind.Pulled,
                    contact.Point, contact.Direction, contact, settlement.HealthLost);
        }

        /// <summary>剑尖先落在实际挡点，折返到挡面外侧后恢复正常投影。</summary>
        internal Vector3 BladeBlockOffset(in SpatialVisualMeshInstance pose, Vector3 centre, Vector3 tip,
            float scale, double now)
        {
            if (now <= BlockedAt) return blockPoint - tip;
            if (blockInward == Vector3.zero) return Vector3.zero;
            Vector3 axis = Vector3.Scale(Quaternion.Inverse(pose.Rotation) * blockInward, pose.Scale);
            Vector3 extents = pose.Model.Bounds.extents;
            float half = Abs(axis.x) * extents.x + Abs(axis.y) * extents.y + Abs(axis.z) * extents.z;
            Vector3 displayedCentre = Vector3.LerpUnclamped(tip, centre, scale);
            float through = Vector3.Dot(displayedCentre - blockPoint, blockInward) + half * scale;
            if (through < -.06f) blockInward = Vector3.zero;
            return -blockInward * Max(0f, through);
        }

        /// <summary>实际挡实后清掉入射尾迹，留下挡点和折返要贴合的表面。</summary>
        internal void Block(Vector3 point, Vector2 path, float force, Vector3 inward = default,
            SpellEventKind kind = SpellEventKind.Intercepted)
        {
            BlockedAt = World.world.getCurWorldTime();
            blockPoint = point;
            blockInward = inward;
            count = 0;
            LastPoint = point;
            Emit(kind, point, path, default, force);
        }

        internal void Follow(in SpellEvent contact, in SpellEvent release)
        {
            var handoff = new SpellEvent(SpellEventKind.Arrived, release.Point, contact.Target, direction: release.Direction,
                from: contact.Point);
            feedback.Add(new Feedback(handoff, World.world.getCurWorldTime(), .3f, .25f, IsFall ? Stone : Steel, Seed));
            Note("后招释放", EffectEventKind.Released, release.Point, release.Direction, contact.Target);
        }

        internal void Emit(SpellEventKind kind, Vector3 point, Vector2 direction, in SpellEvent original,
            float amount = 0f, float size = .5f)
        {
            double now = World.world.getCurWorldTime();
            bool clash = kind is SpellEventKind.Blocked or SpellEventKind.Intercepted or SpellEventKind.Obstacle;
            if (kind != SpellEventKind.Released) LastContact = now;
            var result = new SpellEvent(kind, point, original.Target, amount, direction);
            feedback.Add(new Feedback(result, now, size, clash ? .36f : .26f,
                kind == SpellEventKind.Obstacle ? Stone : clash ? Ice : IsFall ? Stone : Steel, Seed + sequence));
            string phase = kind switch
            {
                SpellEventKind.Released => "出手",
                SpellEventKind.Damage => "扣血",
                SpellEventKind.Pulled => "受力",
                SpellEventKind.Obstacle => "撞墙",
                _ => "挡实",
            };
            Note(phase, clash ? EffectEventKind.Clash : kind switch
            {
                SpellEventKind.Released => EffectEventKind.Released,
                SpellEventKind.Damage => EffectEventKind.Damage,
                _ => EffectEventKind.Contact,
            }, point, direction, original.Target, amount);
        }

        internal void Note(string phase, EffectEventKind kind, Vector3 point, Vector2 direction, long target = 0, float amount = 0f)
        {
            int eventNumber = ++sequence;
            if (!PixelFxExport.Recording) return;
            var value = new EffectEvent(kind, World.world.getCurWorldTime(), PixelFxMeshView.Shared(point),
                PixelFxMeshView.Shared(direction), amount, -1, eventNumber, source, target, "法宝像素 " + phase);
            PixelFxExport.Note(ability, id, in value);
        }
    }
}
