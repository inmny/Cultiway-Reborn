using System;
using System.Collections.Generic;
using System.Diagnostics;
using Cultiway.Core.Performance;
using Newtonsoft.Json.Linq;

namespace Cultiway.Core.Testing;

/// <summary>当前地图的一次观测。仅在启动时建立，结束时取消所有订阅并还原控制项。</summary>
public sealed class ExperimentSession : IDisposable
{
    /// <summary>正在接受正式事件的会话，普通游戏为空。</summary>
    public static ExperimentSession Current { get; private set; }
    private readonly MapStats world;
    private readonly int generation;
    private readonly ExperimentGoal goal;
    private readonly double start;
    private readonly double duration;
    private readonly double interval;
    private readonly int detail;
    private readonly Stopwatch clock = new();
    private readonly int initialGc;
    private readonly Queue<object> recent = new();
    private readonly List<object> samples = new();
    private readonly Dictionary<string, double> counters = new();
    private readonly Dictionary<string, double> state = new();
    private readonly Dictionary<string, HashSet<long>> participants = new();
    private readonly Queue<double> frameTimes = new();
    private double lastFrame;
    private int frameCount;
    private int frame = -1;
    private long steps;
    private double nextSample;
    private bool changed;
    private double nextGoalCheck;

    /// <summary>配置中的观察对象。零代表观察全局。</summary>
    public long Focus { get; }
    /// <summary>最近一次达成事件的主体。</summary>
    public long LastActor { get; private set; }
    /// <summary>已提交的模拟秒。</summary>
    public double Elapsed { get; private set; }
    /// <summary>完成原因，运行中为空。</summary>
    public string Result { get; private set; }
    /// <summary>详细诊断由内容层在普查时填入。</summary>
    public Action<Dictionary<string, double>> Census { get; set; }
    /// <summary>退出时归还实验临时资源。</summary>
    public event Action Stopped;
    /// <summary>只供测试工具查看上次普查。</summary>
    public IReadOnlyDictionary<string, double> State => state;
    /// <summary>轻量模式跳过人物逐项诊断。</summary>
    public bool Diagnose => detail > 0;

    /// <summary>准备参数。绑定实际输入地图，拒绝嵌套会话和无时限运行。</summary>
    public ExperimentSession(JObject plan)
    {
        if (Current != null || !SimulationTime.IsBound || !CooperativeSimulationRunner.Instance.IsAtCycleBoundary)
            throw new InvalidOperationException("请在当前世界的完整模拟步结束后开始实验");
        world = World.world.map_stats;
        generation = SimulationTime.Generation;
        start = World.world.getCurWorldTime();
        duration = (double?)plan["seconds"] ?? 60;
        interval = (double?)plan["sample"] ?? 15;
        detail = (int?)plan["detail"] ?? 1;
        Focus = (long?)plan["focus"] ?? 0;
        if (!(duration > 0 && duration < double.MaxValue && interval > 0 && interval < double.MaxValue) || detail is < 0 or > 2)
            throw new ArgumentException("实验时长、采样间隔或精度无效");
        if (plan["goal"] is JObject condition) goal = new ExperimentGoal(condition);
        initialGc = GC.CollectionCount(0);
    }

    /// <summary>装入观察者后再开始，准备世界产生的事件不计入运行。</summary>
    public void Start()
    {
        if (Current != null || Result != null || !SameWorld) throw new InvalidOperationException("会话无法启动");
        Current = this;
        clock.Start();
        try
        {
            Sample();
            if (goal?.Check(0, state) == true) End("goal");
        }
        catch { End("error"); throw; }
    }

    private bool SameWorld => generation == SimulationTime.Generation && ReferenceEquals(World.world?.map_stats, world);

    /// <summary>累加独立的数量指标，例如投料总量。</summary>
    public void Add(string key, double amount = 1)
    {
        counters.TryGetValue(key, out var previous);
        counters[key] = previous + amount;
    }

    /// <summary>同一事件计一次，另记主体和物品。详细追踪最多保存最近 256 条。</summary>
    public void Record(string key, long actor = 0, long item = 0, double amount = 1)
    {
        Add(key);
        if (actor > 0)
        {
            LastActor = actor;
            if (Diagnose && (key.StartsWith("job.", StringComparison.Ordinal) || key.StartsWith("made.", StringComparison.Ordinal)
                || key.StartsWith("resident.", StringComparison.Ordinal) || key.StartsWith("start.", StringComparison.Ordinal)))
            {
                if (!participants.TryGetValue(key, out var actors)) participants[key] = actors = new();
                if (actors.Add(actor)) Add("people." + key);
            }
        }
        if (Focus != 0 && actor == Focus) Add("focus." + key);
        goal?.Record(key, actor, item);
        changed = true;
        if (detail < 2 || Focus != 0 && actor != Focus) return;
        if (recent.Count == 256) recent.Dequeue();
        recent.Enqueue(new { time = SimulationTime.DiagnosticTime - start, key, actor, item, amount });
    }

    /// <summary>在游戏循环的提交点检查事件和截止。跨图不读取旧人物。</summary>
    internal void Step()
    {
        if (!SameWorld) { End("world"); return; }
        try
        {
            steps++;
            Elapsed = World.world.getCurWorldTime() - start;
            int currentFrame = UnityEngine.Time.frameCount;
            if (currentFrame != frame)
            {
                frameCount++;
                double now = clock.Elapsed.TotalMilliseconds;
                if (frame >= 0)
                {
                    if (frameTimes.Count == 8192) frameTimes.Dequeue();
                    frameTimes.Enqueue(now - lastFrame);
                }
                frame = currentFrame;
                lastFrame = now;
            }
            bool sampled = Elapsed >= nextSample || Elapsed >= duration;
            if (sampled) Sample();
            if (goal != null && (sampled || changed || Elapsed >= nextGoalCheck))
            {
                changed = false;
                nextGoalCheck = Elapsed + .1;
                if (goal.Check(Elapsed, state))
                {
                    if (!sampled)
                    {
                        // 两次采样之间达标时复核当前状态，防止旧人口或旧境界提前触发。
                        Sample();
                        if (!goal.Check(Elapsed, state)) return;
                    }
                    End("goal");
                    return;
                }
            }
            if (Elapsed >= duration) End("time");
        }
        catch (Exception e)
        {
            End("error");
            ModClass.LogError($"实验中止 {e}");
        }
    }

    private void Sample()
    {
        state.Clear();
        Census?.Invoke(state);
        if (samples.Count >= 2048) samples.RemoveRange(1, 1024);
        samples.Add(new { time = Elapsed, values = new Dictionary<string, double>(state) });
        nextSample = Elapsed + interval;
    }

    /// <summary>报告只包含普通数据，允许在游戏释放后序列化。</summary>
    public object Report()
    {
        var sorted = frameTimes.ToArray();
        Array.Sort(sorted);
        return new { result = Result, elapsed = Elapsed, realSeconds = clock.Elapsed.TotalSeconds, steps,
            gc = GC.CollectionCount(0) - initialGc, frames = frameCount, frameWindow = sorted.Length,
            p95 = sorted.Length == 0 ? 0 : sorted[(int)(sorted.Length * .95)],
            goal = goal?.Describe(), counters, samples, recent = recent.ToArray() };
    }

    /// <summary>结束时先移除会话，避免清场时再次收到事件。</summary>
    public void End(string reason)
    {
        if (Result != null) return;
        Result = reason;
        if (Current == this) Current = null;
        clock.Stop();
        if (reason != "world" && SameWorld) Config.paused = true;
        Census = null;
        Stopped?.Invoke();
        Stopped = null;
        participants.Clear();
    }

    /// <summary>脚本异常退出与窗口主动终止共用。</summary>
    public void Dispose() => End("cancelled");
}
