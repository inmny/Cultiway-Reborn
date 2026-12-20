using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>供原版实机招式读取的施放要求。</summary>
public readonly struct PixelWorldCastInput
{
    /// <summary>来源、目标地面、出招朝哪一侧，以及可选的目标阵营。</summary>
    public readonly Actor Source;
    public readonly Vector2 Target;
    public readonly bool Right;
    public readonly Kingdom Opponents;
    /// <summary>本次定义需要的额外输入。</summary>
    public readonly object Options;
    internal readonly float? PowerLevel;

    /// <summary>记录本次的世界请求。</summary>
    public PixelWorldCastInput(Actor source, Vector2 target, bool right = true, Kingdom opponents = null, object options = null)
        : this(source, target, right, opponents, options, null) { }

    internal PixelWorldCastInput(Actor source, Vector2 target, bool right, Kingdom opponents, object options, float? powerLevel)
    {
        Source = source;
        Target = target;
        Right = right;
        Opponents = opponents;
        Options = options;
        PowerLevel = powerLevel;
    }
}

/// <summary>同世界的专属 C# 招式共用时钟、生命周期、图层和观测。</summary>
public abstract class PixelWorldCast
{
    private static readonly List<PixelWorldCast> Active = new();
    private static readonly List<PixelWorldCast> Scheduled = new();
    private static PixelWorldCastHost host;
    private static long nextId;
    private readonly List<IDisposable> layers = new();
    private readonly List<PixelWorldFact> facts = new();
    private double started;
    /// <summary>恢复到原来的模拟时点，首次更新只推进读档后经过的时间。</summary>
    protected void ResumeClock(float seconds) => started = Map.getCurWorldTime() - seconds;
    private ActorData sourceData;
    private long sourceId;
    private bool stopped;
    private int resultGroup;

    /// <summary>接续配方接收战斗结果，其余施放只保留原有实机记录。</summary>
    internal Action<SpellResult> ResultObserver { get; set; }
    protected bool ObservesResults => ResultObserver != null;

    /// <summary>专属施放的登记入口。创建函数可拒绝不支持的目标。</summary>
    public static AlgorithmCatalog<Func<PixelWorldCastInput, PixelWorldCast>> Algorithms { get; } = new();

    /// <summary>本次施放的独立编号与定义编号。</summary>
    public long Id { get; protected set; }
    public string Definition { get; private set; }

    /// <summary>已经发生的实机事实与自然结束状态。</summary>
    public IReadOnlyList<PixelWorldFact> Facts => facts;
    public bool Finished { get; private set; }
    internal bool Ended => stopped;

    /// <summary>实际来源、所属世界和当前画布根。</summary>
    protected Actor Source { get; private set; }
    protected MapBox Map { get; private set; }
    protected Transform Root { get; private set; }

    /// <summary>当前对象仍是原来的人物并存活。</summary>
    protected bool SourceAlive => Source?.data == sourceData && Source.isAlive();

    /// <summary>独立离手的招式可自行结束；默认随来源退出。</summary>
    protected virtual bool SurvivesSource => false;

    /// <summary>已离手并被反弹的投射物不占用接手人物的施法动作。</summary>
    protected virtual bool HoldsCaster => true;
    /// <summary>退出世界或结束时，一同归还额外登记。</summary>
    protected virtual void OnCancel() { }

    /// <summary>查询同人物已经启动的专属招式。</summary>
    internal static T Find<T>(Actor actor) where T : PixelWorldCast
    {
        foreach (var item in Active)
            if (item is T cast && item.Source == actor && item.SourceAlive) return cast;
        return null;
    }

    /// <summary>同一个人物的专属动作在本次运转期间保持独占。</summary>
    internal static bool IsBusy(Actor actor)
    {
        foreach (var item in Active)
            if (item.Source == actor && item.SourceAlive && item.HoldsCaster) return true;
        return false;
    }

    /// <summary>登记后所有专属招式从此受理并取得唯一施放编号。</summary>
    public static PixelWorldCast Start(string id, PixelWorldCastInput input) =>
        Algorithms.TryGet(id, out var create) ? Start(id, input, create) : null;

    /// <summary>已有能力支付时，按它提供的实际载体受理同一招式。</summary>
    internal static PixelWorldCast Start(string id, PixelWorldCastInput input, Func<PixelWorldCastInput, PixelWorldCast> create,
        bool ownsCaster = true, bool allowDistant = false)
    {
        Actor source = input.Source;
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || (!allowDistant && !MapBox.isRenderGameplay())) return null;
        if (ownsCaster && IsBusy(source)) return null;

        var cast = create(input);
        if (cast == null) return null;
        cast.Open(id, input, map, WorldEffectRoot(map));
        if (!cast.stopped) Active.Add(cast);
        return cast;
    }

    /// <summary>让招式和随身效果在同一个世界节点下共用画层。</summary>
    internal static Transform WorldEffectRoot(MapBox map)
    {
        if (host == null)
        {
            var node = new GameObject("Cultiway.WorldEffects");
            node.transform.SetParent(map.transform, false);
            host = node.AddComponent<PixelWorldCastHost>();
        }
        return host.transform;
    }

    /// <summary>由已受理的整组招式启动一份独立作用，沿用该组的世界和画根。</summary>
    internal PixelWorldCast StartPart(string id, PixelWorldCast part, PixelWorldCastInput input, int? group = null)
    {
        part.ResultObserver ??= ResultObserver;
        part.resultGroup = group ?? resultGroup;
        part.Open(id, input, Map, Root);
        return part;
    }

    /// <summary>只从真实战斗结算点传回结果。编号可标明同一招中的实际阵位。</summary>
    protected void ReportResult(SpellResultKind kind, Vector2 point, Vector2 direction, long target = 0,
        float amount = 0f, int? group = null, float height = 0f) =>
        ReportResult(kind, point, direction, target, amount, group, null, height);

    private protected void ReportResult(SpellResultKind kind, Vector2 point, Vector2 direction, long target,
        float amount, int? group, Func<Vector2, SpellFrontContact> frontContact, float height = 0f) =>
        ResultObserver?.Invoke(new SpellResult(kind, point, direction, Map.getCurWorldTime(), group ?? resultGroup,
            target, amount, frontContact, height));

    /// <summary>同一套来源、世界时间和失败回收也用于组内招式。</summary>
    private void Open(string id, PixelWorldCastInput input, MapBox map, Transform root)
    {
        // 读档保留原动作号，并让新动作跳过已恢复的编号。
        if (Id >= 0) Id = --nextId;
        else nextId = Math.Min(nextId, Id);
        Definition = id;
        Source = input.Source;
        sourceData = Source.data;
        sourceId = Source.data.id;
        Map = map;
        Root = root;
        started = map.getCurWorldTime();
        try
        {
            Begin(input);
        }
        catch
        {
            Cancel();
            throw;
        }
    }

    /// <summary>初始化本招专属坐标和画层。</summary>
    protected abstract void Begin(PixelWorldCastInput input);

    /// <summary>推进已经过去的实际世界秒数。</summary>
    protected abstract void Advance(float elapsed);
    protected virtual void Present() { }

    /// <summary>把本招持有的资源挂到同一个回收入口。</summary>
    protected T Own<T>(T layer) where T : IDisposable
    {
        layers.Add(layer);
        return layer;
    }

    /// <summary>记录真实接触及其后续结算，游戏内导出与回放共用编号。</summary>
    protected void Report(string phase, Vector2 point, float time, Vector2 direction, long target = 0,
        int health = 0, float shield = 0, EffectEventKind kind = EffectEventKind.Marker, float? strength = null,
        float height = 0f)
    {
        double now = Map.getCurWorldTime();
        facts.Add(new PixelWorldFact(phase, time, now, target, point, health, shield, height, strength ?? health));
        var value = new EffectEvent(kind == EffectEventKind.Marker && target != 0 ? EffectEventKind.Contact : kind,
            now, new Point(point.x, point.y, height), new Point(direction.x, direction.y, 0), strength ?? health, -1, facts.Count,
            sourceId, target, phase);
        PixelFxExport.Note(Definition, Id, in value);
    }

    /// <summary>自然完成后结束绘制与控制。</summary>
    protected void Complete()
    {
        Finished = true;
        Cancel();
    }

    /// <summary>立即退出本次施放。</summary>
    public void Cancel()
    {
        if (stopped) return;
        stopped = true;
        Active.Remove(this);
        OnCancel();
        foreach (IDisposable layer in layers) layer.Dispose();
        layers.Clear();
    }

    /// <summary>世界时间只从一个原版回调推进。</summary>
    internal static void Tick()
    {
        if (World.world != null) Combat.SkillV4.SpellFieldIndex.Main.BeginFrame(World.world.getCurWorldTime());
        Scheduled.AddRange(Active);
        try
        {
            foreach (var cast in Scheduled)
            {
                try { cast.StepPart(); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
            foreach (var cast in Scheduled)
            {
                try { cast.PublishPart(); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
        }
        finally { Scheduled.Clear(); }
    }

    /// <summary>从同一个世界时钟推进单招，并统一处理退出。</summary>
    internal void TickPart()
    {
        StepPart();
        PublishPart();
    }

    private void PublishPart()
    {
        if (stopped) return;
        try { Present(); }
        catch { Cancel(); throw; }
    }

    private void StepPart()
    {
        if (stopped) return;
        if (Map != World.world || !SourceAlive && !SurvivesSource)
        {
            Cancel();
            return;
        }

        try { Advance((float)(Map.getCurWorldTime() - started)); }
        catch
        {
            Cancel();
            throw;
        }
    }

    /// <summary>换世界时立即清掉当前施放和展示物件。</summary>
    internal static void Clear()
    {
        while (Active.Count > 0) Active[Active.Count - 1].Cancel();
        Combat.SkillV4.SpellFieldIndex.Main.Clear();
        if (host != null) UnityEngine.Object.Destroy(host.gameObject);
        host = null;
    }
}

/// <summary>专属招式的唯一原版帧回调。</summary>
internal sealed class PixelWorldCastHost : MonoBehaviour
{
    private void LateUpdate()
    {
        PixelWorldCast.Tick();
    }
}

/// <summary>实机观察到的一次接触、出手或地图结果。</summary>
public readonly struct PixelWorldFact
{
    public readonly string Phase;
    public readonly float Time;
    public readonly double WorldTime;
    public readonly long Target;
    public readonly Vector2 Point;
    public readonly int HealthLost;
    public readonly float ShieldAbsorbed;
    /// <summary>高于实际地表的接触高度，默认位于地面。</summary>
    public readonly float Height;
    public readonly float Strength;

    internal PixelWorldFact(string phase, float time, double worldTime, long target, Vector2 point,
        int healthLost, float shieldAbsorbed, float height, float strength)
    {
        Phase = phase;
        Time = time;
        WorldTime = worldTime;
        Target = target;
        Point = point;
        HealthLost = healthLost;
        ShieldAbsorbed = shieldAbsorbed;
        Height = height;
        Strength = strength;
    }
}
