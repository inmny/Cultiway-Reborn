#if PIXELFX_LIBRARY
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using System.Reflection;

namespace PixelFx;

/// <summary>玩法确认后的呈现事件。</summary>
public enum EffectEventKind
{
    /// <summary>动作出手。</summary>
    Released,
    /// <summary>实际接触已经确认。</summary>
    Contact,
    /// <summary>人物伤害已经结算。</summary>
    Damage,
    /// <summary>抵挡、吸收或相撞。</summary>
    Clash,
    /// <summary>真实反射。</summary>
    Reflected,
    /// <summary>世界、建筑或功能效果的结果。</summary>
    WorldResult,
    /// <summary>施放结束或取消。</summary>
    Ended,
    /// <summary>施放已受理，尚未到达实际出手时点。</summary>
    Accepted,
    /// <summary>动作正在蓄势。</summary>
    Preparing,
    /// <summary>实际作用窗口已经开始。</summary>
    Active,
    /// <summary>有效窗口结束后的收势。</summary>
    Recovering,
    /// <summary>动作自然完成。</summary>
    Completed,
    /// <summary>动作被中断。</summary>
    Interrupted,
    /// <summary>制作动作中的命名时点。</summary>
    Marker
}

/// <summary>带实际时点和位置的显示输入，不携带游戏对象。</summary>
public readonly struct EffectEvent
{
    /// <summary>确认类别。</summary>
    public readonly EffectEventKind Kind;
    /// <summary>世界秒数。</summary>
    public readonly double Time;
    /// <summary>位置和实际作用方向。</summary>
    public readonly Vector3 Point, Direction;
    /// <summary>本次结果的可选强度。</summary>
    public readonly float Strength;
    /// <summary>实际部位及同一部位的动作轮次或接触顺序。</summary>
    public readonly int Node, Sequence;
    /// <summary>存在时提供本次来源和目标。</summary>
    public readonly long Source, Target;
    /// <summary>可选的制作动作标记。</summary>
    public readonly string Marker;

    /// <summary>构造一份已经确认的结果。</summary>
    public EffectEvent(EffectEventKind kind, double time, Vector3 point, Vector3 direction, float strength = 1)
        : this(kind, time, point, direction, strength, -1, 0, 0, 0, null) { }

    /// <summary>构造可与实际部位、交锋顺序和人物关联的结果。</summary>
    public EffectEvent(EffectEventKind kind, double time, Vector3 point, Vector3 direction, float strength,
        int node, int sequence, long source, long target, string marker)
    {
        Kind = kind;
        Time = time;
        Point = point;
        Direction = direction;
        Strength = strength;
        Node = node;
        Sequence = sequence;
        Source = source;
        Target = target;
        Marker = marker;
    }
}

/// <summary>游戏持续发布的部位外形，位置和大小来自实际姿态。</summary>
public readonly struct EffectPose
{
    /// <summary>中心位置和实际前进方向。</summary>
    public readonly Vector3 Center, Forward;
    /// <summary>实际宽、长、高，单位为地块。</summary>
    public readonly Vector3 Size;
    /// <summary>显示染色。</summary>
    public readonly Rgba32 Tint;
    /// <summary>从零到一的成形进度。</summary>
    public readonly float Build;
    /// <summary>同轮世界时间。</summary>
    public readonly double Time;
    /// <summary>是否使用相对地面高度。</summary>
    public readonly bool RelativeHeight;
    /// <summary>当前表面或材料编号，供同一轮廓切换画法。</summary>
    public readonly string Material;

    /// <summary>创建只读空间快照。</summary>
    public EffectPose(Vector3 center, Vector3 forward, Vector3 size, Rgba32 tint, float build, double time,
        bool relativeHeight)
        : this(center, forward, size, tint, build, time, relativeHeight, null) { }

    /// <summary>创建包含表面资料的空间快照。</summary>
    public EffectPose(Vector3 center, Vector3 forward, Vector3 size, Rgba32 tint, float build, double time,
        bool relativeHeight, string material)
    {
        Center = center;
        Forward = forward;
        Size = size;
        Tint = tint;
        Build = build;
        Time = time;
        RelativeHeight = relativeHeight;
        Material = material;
    }
}

/// <summary>实际作用中的可替换形体画法。</summary>
public delegate void EffectPainter(in EffectPose pose, List<PixelDraw> output);

/// <summary>可由作者自由实现的运行时效果。</summary>
public abstract class EffectInstance
{
    /// <summary>自然结束后让 Runtime 回收状态。</summary>
    public virtual bool Completed => false;

    /// <summary>收到结束事件后仍可按自己的寿命播放余势。</summary>
    public virtual bool KeepAfterEnd => false;

    /// <summary>接收已确认的事实。</summary>
    public virtual void OnEvent(in EffectEvent value) { }

    /// <summary>推进至实际世界时间，两个视角读取同一次结果。</summary>
    public virtual void Update(double time) { }

    /// <summary>把一个或多个部件添加到同一帧。</summary>
    public abstract void Draw(List<PixelDraw> output);

    /// <summary>一次完成时回收自有状态。</summary>
    public virtual void Dispose() { }
}

/// <summary>构造新实例时可用的正式参数。</summary>
public readonly struct EffectStart
{
    /// <summary>本次开始的事件与时间。</summary>
    public readonly EffectEvent Event;
    /// <summary>当前色彩与随机种子。</summary>
    public readonly Rgba32 Tint;
    /// <summary>每次施放固定的随机种子。</summary>
    public readonly int Seed;
    /// <summary>作者或游戏内创作传入的自由参数。</summary>
    public readonly object Options;
    /// <summary>本次实例可用的子效果入口。</summary>
    public readonly EffectPlayback Playback;

    /// <summary>以已确认的事件发起一次播放。</summary>
    public EffectStart(EffectEvent value, Rgba32 tint, int seed, object options = null)
        : this(value, tint, seed, options, null) { }

    internal EffectStart(EffectEvent value, Rgba32 tint, int seed, object options, EffectPlayback playback)
    {
        Event = value;
        Tint = tint;
        Seed = seed;
        Options = options;
        Playback = playback;
    }
}

/// <summary>效果使用同一个运行时创建子效果，可随父部件结束或独立收尾。</summary>
public sealed class EffectPlayback
{
    private readonly EffectRuntime runtime;
    private readonly long parent;

    internal EffectPlayback(EffectRuntime runtime, long parent)
    {
        this.runtime = runtime;
        this.parent = parent;
    }

    /// <summary>直接用 C# 工厂创建子效果。</summary>
    public long Spawn(Func<EffectStart, EffectInstance> factory, EffectStart input, bool independent = false) =>
        runtime.Play(factory, input, independent ? 0 : parent);

    /// <summary>复用已登记的效果。</summary>
    public long Spawn(string id, EffectStart input, bool independent = false)
    {
        if (!runtime.Registry.TryFactory(id, out var factory)) throw new KeyNotFoundException(id);
        return Spawn(factory, input, independent);
    }
}

/// <summary>第三方与内置程序集共用的登记入口。</summary>
public interface IPixelFxModule
{
    /// <summary>将这个模块的 C# 工厂和绘制函数登记到目录。</summary>
    void Register(EffectRegistry registry);
}

/// <summary>稳定编号所对应的当前绘制函数与构造函数。</summary>
public sealed class EffectRegistry
{
    /// <summary>作者公开给游戏内创作的 C# 算法，包括运行中加载的模块。</summary>
    public PixelComposition Compositions { get; private set; } = new();
    /// <summary>当前可用的工厂。</summary>
    private Dictionary<string, Func<EffectStart, EffectInstance>> factories = new(StringComparer.Ordinal);
    /// <summary>当前可用的连续画法。</summary>
    private Dictionary<string, EffectPainter> painters = new(StringComparer.Ordinal);

    /// <summary>登记或替换一项效果。已经开始的实例留用原对象。</summary>
    public void Add(string id, Func<EffectStart, EffectInstance> factory)
    {
        if (string.IsNullOrWhiteSpace(id) || factory == null) throw new ArgumentException(nameof(id));
        factories[id] = factory;
    }

    /// <summary>登记一个读取当前实际姿态的画法。</summary>
    public void AddPainter(string id, EffectPainter painter)
    {
        if (string.IsNullOrWhiteSpace(id) || painter == null) throw new ArgumentException(nameof(id));
        painters[id] = painter;
    }

    /// <summary>查找稳定编号对应的工厂。</summary>
    public bool TryFactory(string id, out Func<EffectStart, EffectInstance> factory) =>
        factories.TryGetValue(id, out factory);

    /// <summary>查找一个可以直接采样的画法。</summary>
    public bool TryPainter(string id, out EffectPainter painter) => painters.TryGetValue(id, out painter);

    /// <summary>冻结当前画法，已经出手的能力可继续使用这一版。</summary>
    public IReadOnlyDictionary<string, EffectPainter> CapturePainters() =>
        new ReadOnlyDictionary<string, EffectPainter>(new Dictionary<string, EffectPainter>(painters, StringComparer.Ordinal));

    /// <summary>把模块先装入独立目录，完成后一起替换。</summary>
    public int LoadModule(Assembly assembly)
    {
        var candidate = new EffectRegistry
        {
            factories = new(factories, StringComparer.Ordinal),
            painters = new(painters, StringComparer.Ordinal),
            Compositions = Compositions.Copy()
        };
        int loaded = 0;
        foreach (Type type in assembly.GetExportedTypes())
        {
            if (!type.IsClass || type.IsAbstract || !typeof(IPixelFxModule).IsAssignableFrom(type)) continue;
            ((IPixelFxModule)Activator.CreateInstance(type)).Register(candidate);
            loaded++;
        }

        if (loaded == 0) throw new InvalidOperationException("程序集没有公开的 PixelFX 登记类");
        factories = candidate.factories;
        painters = candidate.painters;
        Compositions = candidate.Compositions;
        return loaded;
    }
}

/// <summary>保存效果实例并发布完整一帧，显示端可以多次读取。</summary>
public sealed class EffectRuntime
{
    /// <summary>本世界的活动效果。</summary>
    private readonly Dictionary<long, EffectInstance> active = new();
    /// <summary>跟随父效果的部件。</summary>
    private readonly Dictionary<long, long> parents = new();
    private bool clearing;
    /// <summary>每次收尾时复用的编号列表。</summary>
    private readonly List<long> finished = new();
    /// <summary>冻结当前要推进的编号，运行中新增的子效果从下一轮进入。</summary>
    private readonly List<long> scheduled = new();
    /// <summary>最近一次完整发布的只读画面。</summary>
    private PixelDraw[] frame = Array.Empty<PixelDraw>();
    /// <summary>每帧复用的构建缓冲。</summary>
    private readonly List<PixelDraw> work = new();
    /// <summary>本次运行使用的单调实例编号。</summary>
    private long nextId;

    /// <summary>可在游戏运行中登记效果。</summary>
    public EffectRegistry Registry { get; } = new();

    /// <summary>最近一次完整的共同画面。</summary>
    public IReadOnlyList<PixelDraw> Frame => frame;

    /// <summary>绘制或模块运行异常反馈给宿主。</summary>
    public event Action<Exception> Error;

    /// <summary>由稳定编号开始已登记的效果。</summary>
    public long Play(string id, EffectStart input)
    {
        if (!Registry.TryFactory(id, out var factory)) throw new KeyNotFoundException(id);
        return Play(factory, input);
    }

    /// <summary>由调用者直接创建的 C# 工厂开始效果。</summary>
    public long Play(Func<EffectStart, EffectInstance> factory, EffectStart input)
        => Play(factory, input, 0);

    internal long Play(Func<EffectStart, EffectInstance> factory, EffectStart input, long parent)
    {
        if (clearing) return 0;
        long id = ++nextId;
        if (parent != 0) parents.Add(id, parent);
        try
        {
            var start = new EffectStart(input.Event, input.Tint, input.Seed, input.Options, new EffectPlayback(this, id));
            active.Add(id, factory(start) ?? throw new InvalidOperationException("效果工厂未创建实例"));
            return id;
        }
        catch
        {
            Stop(id);
            throw;
        }
    }

    /// <summary>把已确认的事实交给指定的实例。</summary>
    public void Send(long id, in EffectEvent value)
    {
        if (!active.TryGetValue(id, out var instance)) return;
        try { instance.OnEvent(value); }
        catch (Exception error)
        {
            Stop(id);
            Error?.Invoke(error);
        }
    }

    /// <summary>马上结束一次播放。</summary>
    public void Stop(long id)
    {
        var children = new List<long>();
        foreach (var link in parents)
            if (link.Value == id) children.Add(link.Key);
        parents.Remove(id);
        foreach (long child in children) Stop(child);
        if (!active.TryGetValue(id, out var instance)) return;
        active.Remove(id);
        try { instance.Dispose(); }
        catch (Exception error) { Error?.Invoke(error); }
    }

    /// <summary>发送结束原因并释放默认实例；声明了余势的实例由自己完成。</summary>
    public void End(long id, in EffectEvent value)
    {
        Send(id, in value);
        if (active.TryGetValue(id, out var instance) && !instance.KeepAfterEnd) Stop(id);
    }

    /// <summary>推进一次世界时间，与外部提供的同轮形体一起发布。</summary>
    public void Publish(double time, IReadOnlyList<PixelDraw> poses)
    {
        work.Clear();
        for (int index = 0; index < poses.Count; index++) work.Add(poses[index]);
        finished.Clear();
        scheduled.Clear();
        scheduled.AddRange(active.Keys);
        foreach (long id in scheduled)
        {
            if (!active.TryGetValue(id, out var instance)) continue;
            int first = work.Count;
            try
            {
                instance.Update(time);
                if (instance.Completed) finished.Add(id);
                else instance.Draw(work);
            }
            catch (Exception error)
            {
                work.RemoveRange(first, work.Count - first);
                finished.Add(id);
                Error?.Invoke(error);
            }
        }

        foreach (long id in finished) Stop(id);
        frame = work.Count == 0 ? Array.Empty<PixelDraw>() : work.ToArray();
    }

    /// <summary>更换世界时丢弃本世界的全部画面和实例。</summary>
    public void Clear()
    {
        clearing = true;
        finished.Clear();
        finished.AddRange(active.Keys);
        foreach (long id in finished) Stop(id);
        work.Clear();
        frame = Array.Empty<PixelDraw>();
        clearing = false;
    }
}
#endif
