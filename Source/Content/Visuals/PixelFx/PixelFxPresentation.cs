using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Cultiway.Abstract;
using Cultiway.Content.Combat.RiceField;
using Cultiway.Content.Skills;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Patch;
using PixelFx;
using PixelFx.Cultiway;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>把真实施放的姿态与已确认的结果交给像素效果，保留实际形体供玩法读取。</summary>
public sealed partial class PixelFxPresentation : ICanInit
{
    /// <summary>同一世界共用一个效果时钟。</summary>
    private static readonly EffectRuntime runtime = new();
    /// <summary>本轮从能力姿态生成的像素主体。</summary>
    private static readonly List<PixelDraw> shapes = new();
    /// <summary>原版身体、装备等仍使用原来的表面。</summary>
    private static readonly List<FormVisualInstance> retained = new();
    /// <summary>旧稳定形体编号已解析出的共用画法。</summary>
    private static readonly Dictionary<string, string> shapeKeys = new(StringComparer.Ordinal);
    /// <summary>正式施放对应的可持续运行的作者效果。</summary>
    private static readonly Dictionary<long, long> effects = new();
    /// <summary>内建画法保留到整个会话，供缺失或异常的模块画法回退。</summary>
    private static IReadOnlyDictionary<string, EffectPainter> officialPainters;
    /// <summary>模块热换只改变之后受理的施放。</summary>
    private static IReadOnlyDictionary<string, EffectPainter> currentPainters;
    private static readonly Dictionary<long, IReadOnlyDictionary<string, EffectPainter>> castPainters = new();
    /// <summary>自主画法从本次受理时点开始推进。</summary>
    private static readonly Dictionary<long, double> castStarts = new();
    /// <summary>延迟伤害回到原始的接触位置。</summary>
    private static readonly Dictionary<(long, int, long, int), Vector3> pendingDamage = new();
    /// <summary>同一次世界推进合并邻近地块的视觉余势。</summary>
    private static readonly HashSet<(long, int, int, int)> worldBursts = new();
    /// <summary>与当前共同画面配对的世界地表。</summary>
    private static AbilityHeightField terrain;
    /// <summary>运行中替换的模块版本供导出记录。</summary>
    private static readonly List<string> modules = new();
    /// <summary>记录过异常的效果工厂。</summary>
    private static readonly HashSet<string> failed = new();
    /// <summary>记录本轮出现异常的画法，保留同编号其他版本的执行资格。</summary>
    private static readonly HashSet<EffectPainter> failedPainters = new();

    /// <summary>已装载的特效程序集及版本。</summary>
    public static IReadOnlyList<string> Modules => modules;

    /// <summary>编辑器可选的当前 C# 画法编号。</summary>
    internal static IEnumerable<string> Painters => currentPainters.Keys;

    /// <summary>最近一次共用画面里的像素片数。</summary>
    public static int PublishedCount => runtime.Frame.Count;

    /// <summary>运行时贡献新算法，并供修士在后续请求中选用。</summary>
    public static PixelComposition CreationAlgorithms => runtime.Registry.Compositions;

    /// <summary>让游戏已构造的短时表现沿用同一个时钟与回收入口。</summary>
    internal static void Play(EffectInstance effect) =>
        runtime.Play(static start => (EffectInstance)start.Options, new EffectStart(default, default, 0, effect));

    /// <summary>让游戏侧的特效部件共用已登记的画法。</summary>
    internal static bool TryPaint(string id, in EffectPose pose, List<PixelDraw> output)
    {
        int first = output.Count;
        return (TryDraw(currentPainters, id, in pose, output) || TryDraw(officialPainters, id, in pose, output)) &&
               output.Count > first;
    }

    private static bool TryDraw(IReadOnlyDictionary<string, EffectPainter> painters, string id, in EffectPose pose, List<PixelDraw> output)
    {
        if (painters == null || !painters.TryGetValue(id, out var painter) || failedPainters.Contains(painter)) return false;
        int first = output.Count;
        try
        {
            painter(in pose, output);
            return true;
        }
        catch (Exception error)
        {
            output.RemoveRange(first, output.Count - first);
            failedPainters.Add(painter);
            UnityEngine.Debug.LogError($"PixelFX 画法 {id} 执行失败\n{error}");
            return false;
        }
    }

    /// <summary>从实际技能事件登记显示，绘制不改变游戏结果。</summary>
    public void Init()
    {
        RiceArtCast.Register();
        CityArtCast.Register();
        PixelFxCreationDraw.Init(CreationAlgorithms);
        new OfficialEffects().Register(runtime.Registry);
        officialPainters = currentPainters = runtime.Registry.CapturePainters();
        TrackModule(typeof(OfficialEffects).Assembly);
        runtime.Error += error => UnityEngine.Debug.LogException(error);
        ConstructedAbilityService.CastStarted += Started;
        ConstructedAbilityService.ActionConfirmed += Action;
        ConstructedAbilityService.ContactConfirmed += Contact;
        ConstructedAbilityService.ClashConfirmed += Clash;
        ConstructedAbilityService.ReflectionConfirmed += Reflection;
        ConstructedAbilityService.WorldContactConfirmed += WorldContact;
        ConstructedAbilityService.QueuedDamageConfirmed += Damage;
        ConstructedAbilityService.CastEnded += Ended;
        PatchMapBox.RegisterActionOnClearWorld(Clear);
    }

    /// <summary>游戏内显式装载作者选择的本地程序集，失败时旧目录仍能使用。</summary>
    public static int LoadModule(string path)
    {
        Assembly assembly = Assembly.Load(File.ReadAllBytes(path));
        int count = runtime.Registry.LoadModule(assembly);
        currentPainters = runtime.Registry.CapturePainters();
        TrackModule(assembly);
        failed.Clear();
        failedPainters.Clear();
        return count;
    }

    private static void TrackModule(Assembly assembly) =>
        modules.Add(assembly.FullName + " / " + assembly.ManifestModule.ModuleVersionId);

    /// <summary>将已完成的像素画面提交给原版绘制。</summary>
    internal static void Append(List<SpatialVisualMeshInstance> output) =>
        PixelFxMeshView.Append(runtime.Frame, terrain, output);

    /// <summary>读取已计算完成的能力形体，交回仍需按原样绘制的器物。</summary>
    internal static FormVisualInstance[] Publish(double time, AbilityHeightField ground, FormVisualInstance[] sources)
    {
        shapes.Clear();
        retained.Clear();
        foreach (FormVisualInstance instance in sources)
            if (!TryPaint(instance, time, shapes)) retained.Add(instance);

        terrain = ground;
        SpatialVisualEffects.BeginFrame();
        runtime.Publish(time, shapes);
        worldBursts.Clear();
        return retained.Count == sources.Length ? sources : retained.ToArray();
    }

    /// <summary>用同一实际朝向计算长宽，避免斜飞时因为包围盒旋转而忽大忽小。</summary>
    internal static bool TryPaint(in FormVisualInstance instance, double time, List<PixelDraw> output)
    {
        if ((instance.BodySegment != BodyVisualSegment.None || instance.GroundActorId != 0) &&
            instance.Resource.Meshes.Length != 0) return false;
        string id = instance.Resource.Description.Id;

        string appearance = instance.SurfaceFor(0) ?? instance.Matter?.Id ?? id;
        Rgba32 palette = OfficialEffects.ColorFor(appearance);
        if ((instance.Dye ?? instance.Tint) is Color explicitTint)
        {
            Color32 color = explicitTint;
            palette = Rgba32.Mix(palette, Rgba(color), .73f).WithAlpha(color.a);
        }

        Matrix4x4 transform = instance.Transform;
        Bounds bounds = instance.Layer?.Bounds ?? instance.PoseBounds ??
                        (instance.Geometry != null ? instance.Geometry.bounds : instance.Resource.RestBounds);
        if (bounds.size.sqrMagnitude < .000001f) return true;
        Vector3 forward = transform.MultiplyVector(instance.Resource.Facing * Vector3.forward);
        forward.z = 0;
        if (forward.sqrMagnitude < .00001f) forward = Vector3.right;
        else forward.Normalize();
        var side = new Vector3(-forward.y, forward.x);
        var size = new Vector3(Width(transform, bounds.size, side), Width(transform, bounds.size, forward),
            Width(transform, bounds.size, Vector3.forward));
        var pose = new EffectPose(PixelFxMeshView.Shared(transform.MultiplyPoint3x4(bounds.center)),
            PixelFxMeshView.Shared(forward), PixelFxMeshView.Shared(size), palette, instance.BuildProgress, time,
            instance.Terrain == null && instance.Geometry == null, appearance);

        if (!castPainters.TryGetValue(instance.CastId, out var painters)) painters = currentPainters;
        string chosen = instance.PixelPainter ?? id;
        double age = castStarts.TryGetValue(instance.CastId, out double started) ? time - started : time;
        if (PixelFxCreationDraw.Draw(CreationAlgorithms, chosen, age, in pose, output)) return true;
        if (TryDraw(painters, chosen, in pose, output)) return true;
        if (instance.Layer != null)
        {
            PixelFxGroundLayers.Append(instance.Layer, palette, output);
            return true;
        }

        if (!shapeKeys.TryGetValue(id, out string key)) shapeKeys.Add(id, key = OfficialEffects.ShapeFor(id));
        if (key != chosen && TryDraw(painters, key, in pose, output)) return true;
        TryDraw(officialPainters, key, in pose, output);
        return true;
    }

    /// <summary>形体沿指定世界方向的实际投影尺寸。</summary>
    private static float Width(Matrix4x4 matrix, Vector3 size, Vector3 axis) =>
        Mathf.Abs(Vector3.Dot(matrix.GetColumn(0), axis)) * size.x +
        Mathf.Abs(Vector3.Dot(matrix.GetColumn(1), axis)) * size.y +
        Mathf.Abs(Vector3.Dot(matrix.GetColumn(2), axis)) * size.z;

    /// <summary>保留实际颜色和透明度。</summary>
    private static Rgba32 Rgba(Color32 color) => new(color.r, color.g, color.b, color.a);

    /// <summary>支持与正式能力编号绑定的作者工厂。</summary>
    private static void Started(ConstructedCastStarted value)
    {
        castPainters[value.CastId] = currentPainters;
        castStarts[value.CastId] = value.WorldTime;
        string key = "cast:" + value.AbilityId;
        Actor source = World.world.units.get(value.SourceId);
        Vector3 point = source == null ? default : Combat.SpatialActorPose.Foot(source);
        var input = new EffectEvent(EffectEventKind.Accepted, value.WorldTime, PixelFxMeshView.Shared(point),
            default, 1, -1, 0, value.SourceId, 0, null);
        PixelFxExport.Note(value.AbilityId, value.CastId, in input);
        if (!runtime.Registry.TryFactory(key, out var factory)) return;
        try
        {
            effects[value.CastId] = runtime.Play(factory,
                new EffectStart(input, OfficialEffects.ColorFor(value.AbilityId), unchecked((int)value.CastId)));
        }
        catch (Exception error)
        {
            if (failed.Add(key)) UnityEngine.Debug.LogException(error);
        }
    }

    /// <summary>身体出手使用已经确认的手点，其它主体由持续姿态绘制。</summary>
    private static void Action(ConstructedActionEvent value)
    {
        EffectEventKind? kind = value.Fact.Kind switch
        {
            AbilityActionEventKind.Preparing => EffectEventKind.Preparing,
            AbilityActionEventKind.Released => EffectEventKind.Released,
            AbilityActionEventKind.Active => EffectEventKind.Active,
            AbilityActionEventKind.Recovering => EffectEventKind.Recovering,
            AbilityActionEventKind.Completed => EffectEventKind.Completed,
            AbilityActionEventKind.Interrupted => EffectEventKind.Interrupted,
            AbilityActionEventKind.Marker => EffectEventKind.Marker,
            _ => null
        };
        if (!kind.HasValue) return;
        Signal(value.CastId, value.AbilityId, value.WorldTime, value.Fact.Point, Vector3.zero,
            kind.Value, kind == EffectEventKind.Released && value.Fact.Node < 0, 1, value.Fact.Node,
            value.Fact.Instance, value.SourceId, value.Fact.TargetId, value.Fact.Marker);
    }

    /// <summary>接触与真正扣血是两个事实，分别按实际时点交付。</summary>
    private static void Contact(ConstructedContact value)
    {
        bool blocked = value.Result is ApplyAttackState.Block or ApplyAttackState.Deflect;
        Signal(value.CastId, value.AbilityId, value.WorldTime, value.Position, value.Normal,
            blocked ? EffectEventKind.Clash : EffectEventKind.Contact, true, 1f, value.Node,
            value.TargetContactNumber, value.SourceId, value.TargetId);
        if (value.DamagePending)
            pendingDamage[(value.CastId, value.Node, value.TargetId, value.TargetContactNumber)] = value.Position;
        if (value.Damage.HealthLost > 0)
            Signal(value.CastId, value.AbilityId, value.WorldTime, value.Position, value.Normal,
                EffectEventKind.Damage, false, value.Damage.HealthLost, value.Node,
                value.TargetContactNumber, value.SourceId, value.TargetId);
    }

    /// <summary>队列伤害确实发生后在同一个接触点交付。</summary>
    private static void Damage(ConstructedQueuedDamage value)
    {
        var key = (value.CastId, value.Node, value.TargetId, value.TargetContactNumber);
        if (!pendingDamage.TryGetValue(key, out Vector3 point)) return;
        pendingDamage.Remove(key);
        if (value.Damage.HealthLost > 0)
            Signal(value.CastId, value.AbilityId, value.WorldTime, point, Vector3.zero,
                EffectEventKind.Damage, false, value.Damage.HealthLost, value.Node, value.TargetContactNumber,
                target: value.TargetId);
    }

    /// <summary>同一次交锋只绘制一份共用接触余势。</summary>
    private static void Clash(ConstructedClash value)
    {
        Signal(value.LeftCast, "clash", value.WorldTime, value.Position, value.Normal, EffectEventKind.Clash, true, 2f);
        Signal(value.RightCast, "clash", value.WorldTime, value.Position, -value.Normal, EffectEventKind.Clash, false, 2f);
    }

    /// <summary>反射使用正式的反射方向。</summary>
    private static void Reflection(ConstructedReflection value) =>
        Signal(value.CastId, value.AbilityId, value.WorldTime, value.Position, value.OutgoingVelocity,
            EffectEventKind.Reflected, true, 1.3f);

    /// <summary>真实地块接触后才开始显示地面余势。</summary>
    private static void WorldContact(ConstructedWorldContact value)
    {
        if (!value.TriggerOnly && !value.Result.Changed) return;
        bool draw = worldBursts.Add((value.CastId, value.Node, value.X >> 2, value.Y >> 2));
        Signal(value.CastId, value.AbilityId, value.WorldTime, value.Position, value.Normal,
            EffectEventKind.WorldResult, draw, .8f);
    }

    /// <summary>结束消息可交付余势，清掉对应施放的持续实例。</summary>
    private static void Ended(ConstructedCastEnded value)
    {
        castPainters.Remove(value.CastId);
        castStarts.Remove(value.CastId);
        var input = new EffectEvent(EffectEventKind.Ended, value.WorldTime, default, default, value.Cancelled ? 0 : 1);
        PixelFxExport.Note(value.AbilityId, value.CastId, in input);
        if (!effects.TryGetValue(value.CastId, out long effect)) return;
        effects.Remove(value.CastId);
        runtime.End(effect, in input);
    }

    /// <summary>分发给一次施放与可独立结束的局部效果。</summary>
    private static void Signal(long cast, string ability, double time, Vector3 point, Vector3 direction,
        EffectEventKind kind, bool local, float strength, int node = -1, int sequence = 0,
        long source = 0, long target = 0, string marker = null)
    {
        var value = new EffectEvent(kind, time, PixelFxMeshView.Shared(point), PixelFxMeshView.Shared(direction),
            strength, node, sequence, source, target, marker);
        PixelFxExport.Note(ability, cast, in value);
        if (effects.TryGetValue(cast, out long effect)) runtime.Send(effect, in value);
        if (!local) return;
        try
        {
            runtime.Play("cultiway:contact", new EffectStart(value, OfficialEffects.ColorFor(ability),
                unchecked((int)cast + (int)(time * 879) + Mathf.RoundToInt(point.x * 137 + point.y * 31))));
        }
        catch (Exception error)
        {
            if (failed.Add("cultiway:contact")) UnityEngine.Debug.LogException(error);
        }
    }

    /// <summary>切换世界时丢掉全部状态和等待确认的旧结果。</summary>
    private static void Clear()
    {
        PixelWorldCast.Clear();
        PixelFxCreationDraw.Clear();
        PixelFxExport.Clear();
        runtime.Clear();
        shapes.Clear();
        retained.Clear();
        effects.Clear();
        castPainters.Clear();
        castStarts.Clear();
        pendingDamage.Clear();
        worldBursts.Clear();
        failed.Clear();
        failedPainters.Clear();
        terrain = null;
        PixelFxMeshView.Clear();
    }
}
