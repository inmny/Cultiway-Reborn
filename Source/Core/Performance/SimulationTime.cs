using System;

namespace Cultiway.Core.Performance;

/// <summary>
/// 当前世界的权威玩法时间。它只随模拟 tick 推进，不受渲染帧率和实际执行耗时影响。
/// </summary>
internal static class SimulationTime
{
    private static MapBox boundWorld;
    private static MapStats boundMapStats;
    private static int boundWorldSeedId = -1;
    private static int generation;
    private static bool tickActive;
    private static double committedTime;
    private static double pendingTime;
    /// <summary>上次交给模组逻辑的时间。原版一帧可先执行多个模拟步。</summary>
    private static double lastLogicTime;
    /// <summary>本次逻辑更新实际消费的世界秒数。</summary>
    internal static float LogicSeconds { get; private set; }
    /// <summary>这次逻辑更新跨过的日历月界。所有月度系统读同一个值。</summary>
    internal static int Months { get; private set; }

    /// <summary>只在完整逻辑轮开始时推进一次，渲染帧、地图初始化与重复同步不计时。</summary>
    internal static Friflo.Engine.ECS.UpdateTick BeginLogic()
    {
        double now = Now;
        LogicSeconds = (float)Math.Max(0, now - lastLogicTime);
        Months = LogicSeconds > 0 ? (int)Math.Max(0, WorldCalendar.MonthIndex(now) - WorldCalendar.MonthIndex(lastLogicTime)) : 0;
        lastLogicTime = now;
        var session = Testing.ExperimentSession.Current;
        session?.Add("clock.seconds", LogicSeconds);
        if (Months > 0) session?.Add("clock.months", Months);
        return new Friflo.Engine.ECS.UpdateTick(LogicSeconds, (float)now);
    }

    /// <summary>仅为存在运动实体的系统细分曲线，直线段仍走已有的扫掠检测。</summary>
    internal static int MotionSteps(float seconds) => Math.Min(40, Math.Max(1, (int)Math.Ceiling(seconds / .04f)));

    /// <summary>与寻路和小世界共用身份格式，重载同一地图也会换代。</summary>
    internal static Pathfinding.PathWorldKey WorldKey => Pathfinding.PathWorldKey.MainWorld(generation);

    public static int Generation => generation;
    public static int BoundWorldSeedId => boundWorldSeedId;
    public static bool IsBound => boundWorld != null;
    public static double DiagnosticTime => tickActive ? pendingTime : committedTime;

    public static double Now
    {
        get
        {
            ValidateBoundWorld(boundWorld);
            return tickActive ? pendingTime : committedTime;
        }
    }

    public static float NowFloat => (float)Now;

    public static void BindWorld(MapBox world)
    {
        if (world?.map_stats == null)
        {
            throw new InvalidOperationException("无法绑定尚未创建 MapStats 的世界");
        }

        int worldSeedId = MapBox.current_world_seed_id;
        if (ReferenceEquals(boundWorld, world) &&
            ReferenceEquals(boundMapStats, world.map_stats) &&
            boundWorldSeedId == worldSeedId)
        {
            SynchronizeFromWorld(world);
            return;
        }

        Testing.ExperimentSession.Current?.End("world");
        boundWorld = world;
        boundMapStats = world.map_stats;
        boundWorldSeedId = worldSeedId;
        committedTime = world.getCurWorldTime();
        pendingTime = committedTime;
        tickActive = false;
        lastLogicTime = committedTime;
        Months = 0;
        LogicSeconds = 0;
        generation++;
    }

    public static void UnbindWorld()
    {
        Testing.ExperimentSession.Current?.End("world");
        Months = 0;
        LogicSeconds = 0;
        tickActive = false;
        pendingTime = committedTime;
        boundWorld = null;
        boundMapStats = null;
        boundWorldSeedId = -1;
    }

    public static void BeginTick(MapBox world, float deltaTime)
    {
        ValidateBoundWorld(world);
        if (tickActive)
        {
            throw new InvalidOperationException("上一个模拟 tick 尚未结束");
        }

        committedTime = world.getCurWorldTime();
        pendingTime = committedTime + Math.Max(0f, deltaTime);
        tickActive = true;
    }

    public static void CompleteTick(MapBox world)
    {
        ValidateBoundWorld(world);
        if (!tickActive)
        {
            return;
        }

        committedTime = world.getCurWorldTime();
        pendingTime = committedTime;
        tickActive = false;
    }

    public static void CancelTick()
    {
        if (boundWorld != null && IsCurrentBoundWorld(boundWorld))
        {
            committedTime = boundWorld.getCurWorldTime();
        }

        tickActive = false;
        pendingTime = committedTime;
    }

    public static void SynchronizeFromWorld(MapBox world)
    {
        ValidateBoundWorld(world);
        if (tickActive)
        {
            throw new InvalidOperationException("模拟 tick 内不能同步玩法时间");
        }

        committedTime = world.getCurWorldTime();
        pendingTime = committedTime;
    }

    private static void ValidateBoundWorld(MapBox world)
    {
        if (world == null || boundWorld == null)
        {
            throw new InvalidOperationException("当前没有已绑定的模拟世界");
        }

        if (!ReferenceEquals(boundWorld, world) || !IsCurrentBoundWorld(world))
        {
            throw new InvalidOperationException("模拟时钟与当前世界不匹配");
        }
    }

    private static bool IsCurrentBoundWorld(MapBox world)
    {
        return ReferenceEquals(boundWorld, world) &&
               ReferenceEquals(boundMapStats, world.map_stats) &&
               boundWorldSeedId == MapBox.current_world_seed_id;
    }
}
