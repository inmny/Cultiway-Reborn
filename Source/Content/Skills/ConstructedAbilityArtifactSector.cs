using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.Forms;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>从器口释放的波前。扇形和圆形共用实际落区与接触时钟。</summary>
internal sealed class ArtifactAreaSector
{
    internal const float Strike = .15f;
    internal const float SwingScale = 1.38f;
    /// <summary>地面作用中心，仍使用原能力约定的位置。</summary>
    internal readonly Vector3 Mouth;
    /// <summary>原器身上的实际出光点。圆形波面的中心另由原作用决定。</summary>
    internal readonly Vector3 Outlet;
    internal readonly Vector2 Direction;
    internal readonly float Radius, Angle;
    internal bool IsRadial => Angle >= 360f;
    internal readonly GroundCoverageV4.Field Coverage;
    internal readonly ArtifactSectorDrawing Drawing;
    private bool released, frontFinished;
    private long prediction;
    private readonly List<SpellEvent> followResults = new();
    private List<SpellEvent> followCandidates;
    private ArtifactSpellFollow follow;
    private Action<SpellEvent, SpellEvent> showFollow;
    /// <summary>从本次施放开始算起的波前偏移。</summary>
    internal readonly float Delay;
    /// <summary>本次施放中的发波序号，用于同步原器身摆向。</summary>
    internal readonly int Beat;
    internal readonly float Travel, Tail;
    internal float Front { get; private set; }
    internal float FrontEnd => Strike + Travel;
    private readonly float speed;
    private Mesh spatialView;
    private int spatialStep;
    private bool spatialFinal;
    private float stoppedAt;

    private ArtifactAreaSector(Entity item, string ability, long source, in SpatialVisualMeshInstance pose,
        Vector3 mouth, Vector3 pivot, Quaternion turn, bool swings, Vector2 direction, float radius, float angle,
        ArtifactSectorMaterial material, ConstructionWorldScope scope, Vector3? outlet = null, float delay = 0f, int beat = 0)
    {
        Delay = delay;
        Beat = beat;
        Mouth = mouth;
        Outlet = outlet ?? mouth;
        Direction = direction;
        Angle = Mathf.Clamp(angle, 0f, 360f);
        Radius = radius;
        speed = material.FrontSpeed;
        Travel = TravelTime(radius, speed);
        Tail = material.TailSeconds;
        var footprint = IsRadial ? SpellGroundFootprint.Circle(mouth, radius, direction) :
            SpellGroundFootprint.Sector(mouth, radius, direction, Angle);
        Coverage = new GroundCoverageV4.Field(footprint,
            tile => scope?.Allows(ability, tile) != false, material.StopsAtWalls
                ? GroundCoverageV4.Surface.OpenAir : GroundCoverageV4.Surface.ThroughWalls);
        Drawing = new ArtifactSectorDrawing(this, item, ability, source, pose, pivot, turn, swings, material);
    }

    /// <summary>独立场地只替换格网与绘制根，前沿到时、相对扫掠和实际落区由同一份扇面计算。</summary>
    internal ArtifactAreaSector(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector3 mouth, Vector2 direction,
        float radius, float angle, ArtifactSectorMaterial material, int beat)
    {
        Beat = beat;
        Mouth = Outlet = mouth;
        Radius = radius;
        Direction = direction;
        Angle = angle;
        speed = material.FrontSpeed;
        Travel = TravelTime(radius, speed);
        Tail = material.TailSeconds;
        var area = IsRadial ? SpellGroundFootprint.Circle(mouth, radius, direction) :
            SpellGroundFootprint.Sector(mouth, radius, direction, angle);
        Coverage = new GroundCoverageV4.Field(area, null, material.StopsAtWalls ?
            GroundCoverageV4.Surface.OpenAir : GroundCoverageV4.Surface.ThroughWalls, scene);
    }

    /// <summary>从实际模型读取出口。有转轴的器形先把挥动后的转轴至外缘对准瞄点。</summary>
    internal static ArtifactAreaSector Prepare(Entity item, string ability, long source, Vector2 target,
        float radius, float angle, ArtifactSectorMaterial material, ConstructionWorldScope scope,
        string slot, string outlet, string pivotAnchor = null, string alternateOutlet = null)
    {
        if (!ArtifactAppearanceRenderer.TryGetSpatialPose(item, out var pose) ||
            !ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, slot, outlet, pose, out Vector3 edge) &&
            (alternateOutlet == null || !ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, slot,
                alternateOutlet, pose, out edge))) return null;
        Vector3 pivot = pose.Position;
        Quaternion turn = Quaternion.identity;
        bool swings = pivotAnchor != null;
        if (swings)
        {
            if (!ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, slot, pivotAnchor, pose, out pivot)) return null;
            Quaternion tilt = Quaternion.AngleAxis(27f, pose.Rotation * Vector3.right);
            Vector3 span = tilt * (edge - pivot);
            Vector2 aim = target - (Vector2)pivot;
            float yaw = aim.sqrMagnitude > .0001f ? Vector2.SignedAngle(span, aim) : 0f;
            turn = Quaternion.AngleAxis(yaw, Vector3.forward) * tilt;
            edge = pivot + turn * (edge - pivot) * SwingScale;
        }
        Vector2 offset = target - (Vector2)edge;
        if (offset.sqrMagnitude < .0001f) offset = edge - pivot;
        Vector2 direction = offset.sqrMagnitude > .0001f ? offset.normalized : Vector2.up;
        return new ArtifactAreaSector(item, ability, source, pose, edge, pivot, turn, swings, direction,
            radius, angle, material, scope);
    }

    /// <summary>把原器身移到真实圆心上方，随后各拍都从同一钟口发出。</summary>
    internal static ArtifactSectorWaves PrepareCircle(Entity item, string ability, long source, Vector2 centre,
        float radius, ArtifactSectorMaterial material, ConstructionWorldScope scope, string slot, string anchor,
        in ArtifactWaveCadence cadence)
    {
        Vector3 outlet = centre;
        ArtifactAppearanceRenderer.TryGetSpatialPose(item, out var pose);
        if (pose.Model != null && ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, slot, anchor, pose, out var lip))
        {
            Vector3 shift = (Vector3)(centre - (Vector2)pose.Position);
            shift.z = Mathf.Max(0f, 1.45f - lip.z);
            outlet = pose.Position + shift + (lip - pose.Position) * ArtifactSectorDrawing.RadialBodyScale;
            pose = new SpatialVisualMeshInstance(pose.Model, pose.Position + shift, pose.Rotation, pose.Scale,
                pose.Tint, pose.DrawNative, groundAnchor: centre, groundActor: pose.GroundActor);
        }
        var clock = new SpellReleaseCadence(0d);
        var fronts = new ArtifactAreaSector[cadence.Count];
        for (int index = 0; index < fronts.Length; index++)
        {
            fronts[index] = new ArtifactAreaSector(item, ability, source, pose, centre, pose.Position,
                Quaternion.identity, false, Vector2.right, radius, 360f, material, scope, outlet,
                clock.At(0f), clock.Sequence);
            clock.Commit(cadence.Interval);
        }
        return new ArtifactSectorWaves(fronts, cadence.Interval);
    }

    /// <summary>圆形波的受力与接续沿实际触点向外。</summary>
    internal Vector2 DirectionAt(Vector2 point)
    {
        Vector2 offset = point - (Vector2)Mouth;
        return IsRadial && offset.sqrMagnitude > .0001f ? offset.normalized : Direction;
    }

    internal bool Contains(Vector2 point)
    {
        return (point - (Vector2)Mouth).sqrMagnitude <= Radius * Radius && Coverage.WithinArc(point) &&
               Coverage.HasCellAt(point);
    }

    internal static float TravelTime(float distance, float speed) =>
        Mathf.Min(5f, distance) / (.67f * speed) + Mathf.Max(0f, distance - 5f) / speed;

    internal static float Lifetime(float radius, ArtifactSectorMaterial material, float duration) =>
        Mathf.Max(duration, Strike + TravelTime(radius, material.FrontSpeed) + material.TailSeconds + .14f);

    internal float ArrivedAt(float distance) => Strike + TravelTime(distance, speed);

    internal float FrontAtAge(float age) => FrontAtAge(age, Radius, speed);

    /// <summary>按相同的近段加速和远段速度换算实际前沿。</summary>
    internal static float FrontAtAge(float age, float radius, float speed)
    {
        float elapsed = Mathf.Max(0f, age - Strike);
        float near = 5f / (.67f * speed);
        return Mathf.Min(radius, elapsed <= near ? elapsed * .67f * speed : 5f + (elapsed - near) * speed);
    }

    /// <summary>用同一步的人物脚点路径与传播前沿求交，取第一次能到达的交点。</summary>
    internal bool SweepFoot(Vector3 before, Vector3 after, float startAge, float step, float from, float until,
        long evaluation, out float fraction, out Vector3 foot)
    {
        fraction = 0f;
        foot = default;
        if (frontFinished || step <= 0f) return false;
        float start = Mathf.Max(from, (Strike - startAge) / step);
        float end = Mathf.Min(until, (FrontEnd - startAge) / step);
        if (end < start) return false;
        if (prediction != evaluation)
        {
            prediction = evaluation;
            Coverage.BeginFrontCheck();
        }
        float transition = Mathf.Clamp((ArrivedAt(5f) - startAge) / step, start, end);
        return transition > start && Cross(start, transition, out fraction, out foot) ||
               Cross(transition, end, out fraction, out foot);

        bool Cross(float low, float high, out float time, out Vector3 point)
        {
            time = 0f;
            point = default;
            Vector2 origin = (Vector2)Vector3.Lerp(before, after, low) - (Vector2)Mouth;
            Vector2 path = (Vector2)Vector3.Lerp(before, after, high) - (Vector2)Mouth - origin;
            float radius = FrontAtAge(startAge + low * step), growth = FrontAtAge(startAge + high * step) - radius;
            float a = path.sqrMagnitude - growth * growth;
            float b = 2f * (Vector2.Dot(origin, path) - radius * growth);
            float c = origin.sqrMagnitude - radius * radius;
            if (Mathf.Abs(a) < .000001f)
                return Accept(Mathf.Abs(b) < .000001f ? Mathf.Abs(c) < .00001f ? 0f : -1f : -c / b,
                    out time, out point);
            float delta = b * b - 4f * a * c;
            if (delta < 0f) return false;
            float root = Mathf.Sqrt(delta);
            float first = (-b - root) / (2f * a);
            float second = (-b + root) / (2f * a);
            return Accept(Mathf.Min(first, second), out time, out point) ||
                   Accept(Mathf.Max(first, second), out time, out point);

            bool Accept(float t, out float at, out Vector3 contact)
            {
                at = Mathf.Lerp(low, high, t);
                contact = Vector3.Lerp(before, after, at);
                return t >= -.0001f && t <= 1.0001f && Coverage.CanReachFront(contact);
            }
        }
    }

    /// <summary>每波保存自己的已命中名单，整次用同一个实伤闸门。</summary>
    internal void ConnectFollow(ArtifactSpellFollow source)
    {
        follow = source;
        followCandidates = new List<SpellEvent>();
        showFollow = (contact, release) => Drawing.Follow(contact, release);
    }

    /// <summary>点触发当下交接，地面编排等这一道前沿走完。</summary>
    internal void SubmitContact(SpellEventKind kind, Vector3 point, long target, float amount)
    {
        if (follow == null) return;
        Vector2 direction = IsRadial ? DirectionAt(point) : Direction;
        var result = new SpellEvent(kind, point, target, amount, direction, SpellSubject.Actor,
            recipientFoot: point);
        SubmitContact(result);
    }

    /// <summary>已经含有触点和实际结果时直接共用该回执。</summary>
    internal void SubmitContact(in SpellEvent result)
    {
        if (follow == null || !ArtifactSpellFollow.Accepts(result)) return;
        followResults.Add(result);
        follow.Submit(result, result.Direction, showFollow: showFollow, waveCandidates: followCandidates);
    }

    internal void Advance(float age, double time, bool contactsConfirmed = false)
    {
        if (age < Strike || frontFinished) return;
        if (!released)
        {
            released = true;
            Drawing.Release(time, age);
        }
        Front = FrontAtAge(age);
        int priorStops = Coverage.Stops.Count;
        Coverage.AdvanceFront(Front);
        for (int i = priorStops; i < Coverage.Stops.Count; i++)
            Drawing.HitWall(Coverage.Stops[i].Point, age, time);
        if (!contactsConfirmed || age <= FrontEnd && !Coverage.StopsAcrossFront(Front)) return;
        frontFinished = true;
        stoppedAt = age;
        Drawing.FinishFront(time);
        if (followResults.Count != 0)
            follow.SubmitArea(followResults, Coverage.Footprint, Direction, showFollow, followCandidates);
    }

    /// <summary>空间视角也使用实际格子。原版以同一地面区域裁切像素稿。</summary>
    internal void AppendSpatialView(FormResource resource, AbilityHeightField terrain, float age, List<FormVisualInstance> views)
    {
        float tailEnd = (frontFinished ? stoppedAt : FrontEnd) + Tail;
        if (!released || Coverage.Active.Count == 0 || age >= tailEnd) return;
        // 波前停下来后，余势仍从走得最早的位置开始退出。
        int step = Mathf.FloorToInt(age * 30f);
        if (spatialView == null || step != spatialStep || frontFinished && !spatialFinal)
        {
            if (spatialView != null) UnityEngine.Object.Destroy(spatialView);
            spatialView = CreateSpatialMesh(terrain, age);
            spatialStep = step;
            spatialFinal = frontFinished;
        }
        float alpha = Mathf.Clamp01((tailEnd - age) / Tail);
        Color tint = Drawing.Material.SpatialColor;
        tint.a *= alpha;
        views.Add(new FormVisualInstance(resource, spatialView, Matrix4x4.identity, tint, terrain,
            Drawing.Material.Surface, pixelPainter: ArtifactCombatDrawing.ExternalGroundPainter));
    }

    private Mesh CreateSpatialMesh(AbilityHeightField terrain, float age)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        // 逐格保留实际轮廓。相邻地格的采样点一致，墙后不生成形体。
        const int divisions = 2;
        foreach (var site in Coverage.Active)
        {
            for (int row = 0; row < divisions; row++)
            for (int column = 0; column < divisions; column++)
            {
                Vector2 lower = (Vector2)site.Cell + new Vector2(column, row) / divisions;
                Vector2 middle = lower + Vector2.one * (.5f / divisions);
                float passed = age - ArrivedAt(Vector2.Distance(middle, Mouth));
                if (!Contains(middle) || passed < 0f || passed > Tail) continue;
                int first = vertices.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 point = lower + new Vector2(corner & 1, corner >> 1) / divisions;
                    float phase = Vector2.Distance(Mouth, point) / Radius;
                    float height = (terrain?.Sample(point.x, point.y) ?? 0f) + .035f;
                    height += Mathf.Max(0f, 1f - phase) * .22f;
                    vertices.Add(new Vector3(point.x, point.y, height));
                }
                triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                triangles.Add(first + 2); triangles.Add(first + 1); triangles.Add(first + 3);
            }
        }
        var mesh = new Mesh { name = "Cultiway Artifact Sector", hideFlags = HideFlags.DontSave };
        if (vertices.Count > ushort.MaxValue) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    internal void Dispose()
    {
        Drawing.Dispose();
        if (spatialView != null) UnityEngine.Object.Destroy(spatialView);
    }
}

/// <summary>按出波间隔与持续窗口计算发波次数，含第一拍。</summary>
internal readonly struct ArtifactWaveCadence(float interval, float window)
{
    internal readonly float Interval = interval;
    internal int Count => 1 + Mathf.FloorToInt(window / Interval + .0001f);
    internal float Last => (Count - 1) * Interval;
}

/// <summary>一组相继释放的区域形体，按接触部位取各自的波前。</summary>
internal sealed class ArtifactSectorWaves(ArtifactAreaSector[] fronts, float interval = 0f)
{
    internal readonly ArtifactAreaSector[] Fronts = fronts;
    internal readonly float Interval = interval;
    internal int Count => Fronts.Length;
    private Dictionary<long, int> cleared;
    private HashSet<long> impacted;

    internal int Node(int index) => Count == 1 ? index : index + 1;
    internal ArtifactAreaSector AtNode(int node)
    {
        int index = Count == 1 ? node : node - 1;
        return (uint)index < (uint)Count ? Fronts[index] : null;
    }

    /// <summary>第一次接触保留完整震退和眩晕，之后的波仍独立结算伤害。</summary>
    internal bool FirstImpact(long target) => Count == 1 || (impacted ??= new HashSet<long>()).Add(target);

    /// <summary>先逐波洗去状态，最后一波可用完单人剩余的解除额度。</summary>
    internal int CleanseLimit(long target, int count, int node)
    {
        int remaining = count - (cleared != null && cleared.TryGetValue(target, out int used) ? used : 0);
        return node == Node(Count - 1) ? remaining : Mathf.Min(1, remaining);
    }

    internal void RecordCleanse(long target, int count)
    {
        if (Count == 1 || count <= 0) return;
        cleared ??= new Dictionary<long, int>();
        cleared.TryGetValue(target, out int total);
        cleared[target] = total + count;
    }

    /// <summary>只由首道波的画法持有全程器身，后续波只画各自的前沿。</summary>
    internal void Begin()
    {
        double now = World.world.getCurWorldTime();
        for (int index = 0; index < Count; index++) Fronts[index].Drawing.Begin(now, index == 0 ? this : null);
    }

    internal void Dispose()
    {
        foreach (var wave in Fronts) wave.Dispose();
    }
}

public sealed partial class ConstructedAbilityService
{
    private void AppendArtifactAreaVisuals(RunningCast running)
    {
        if (running.ArtifactArea?.Waves is not { } waves)
        {
            running.Cast.AppendVisuals(visuals);
            return;
        }
        for (int index = 0; index < waves.Count; index++)
        {
            var wave = waves.Fronts[index];
            if (running.Replaced || running.Cast.Phase == AbilityCastPhase.Interrupted)
            {
                wave.Drawing.Hide();
                continue;
            }
            float localAge = running.Cast.Age - wave.Delay;
            wave.Drawing.Draw(localAge);
            var resource = running.Cast.Plan.Nodes[waves.Node(index)].Resource;
            wave.AppendSpatialView(resource, terrain, localAge, visuals);
        }
    }
}
