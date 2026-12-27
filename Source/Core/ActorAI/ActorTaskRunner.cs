using System;
using System.Collections.Generic;
using Cultiway.Core.Performance;
using Cultiway.Const;

namespace Cultiway.Core.ActorAI;

/// <summary>动作在所属世界的执行反馈。</summary>
internal enum ActorMoveResult : byte { Arrived, Failed, Interrupted, Yielded }

/// <summary>所属世界在移动、开始工作和交割时复核同一份行程。</summary>
internal enum TravelState : byte { Travel, Reached, Pause, Release }

/// <summary>世界读写集中在逻辑线程。并行计算只收到从这里摘出的值。</summary>
internal interface IActorTaskWorld
{
    bool TryGetActorTile(long actor, out int tile);
    bool TryGetUseTile(long actor, long target, out int tile);
    bool StartMove(long actor, long version, int tile);
    void StopMove(long actor);
}

/// <summary>任务的可保存进度。路线与占用在恢复时重新登记。</summary>
internal sealed class ActorTaskSave
{
    public string Plan;
    public long Target;
    public int Origin;
    public int Priority;
    public int Step;
    public double Remaining;
    public bool Holding;
}

/// <summary>结束原因在共享框架内统一决定。</summary>
internal enum ActorTaskResult : byte { Completed, Cancelled, TargetUnavailable, MoveFailed }

/// <summary>一个世界的角色任务调度。计算阶段可并行，动作和共享占用在汇合后依序提交。</summary>
internal sealed class ActorTaskRunner
{
    private const int MaxBatchSize = 128;
    private const int ChunkSize = 16;
    private readonly IActorTaskWorld world;
    private readonly Dictionary<long, Order> orders = new();
    private readonly Dictionary<long, long> claims = new();
    private readonly Dictionary<long, SortedSet<long>> waiting = new();
    private readonly SortedSet<Wake> ready = new();
    private readonly Work[] inputs = new Work[MaxBatchSize];
    private readonly ActorTaskAction?[] results = new ActorTaskAction?[MaxBatchSize];
    /// <summary>实机对照可临时切换。正常仅对足够大的搜索批次分派后台计算。</summary>
    internal int ParallelThreshold { get; set; }
    private long sequence;
    private bool advancing;
    /// <summary>本空间下次需要查看有序队列的时刻。取消可以提前唤醒，不能推迟其他任务。</summary>
    private double nextWake = double.PositiveInfinity;
    private double now;

    /// <summary>任务结束后通知所在世界继续处理归还、轮休等行为。</summary>
    internal event Action<long, long, ActorTaskPlan, ActorTaskResult> Finished;
    /// <summary>通知岗位来源重新安排等待人员。</summary>
    internal event Action ClaimReleased;

    /// <summary>主线程结算使用位置产生的玩法结果。</summary>
    internal Func<long, long, bool> Interact { get; set; }

    /// <summary>最近结束的任务与原因，供检查行动或追踪异常。</summary>
    internal (long Actor, ActorTaskResult Result) LastResult { get; private set; }

    /// <summary>允许试点以相同输入比较单线程和多线程。</summary>
    internal ActorTaskRunner(IActorTaskWorld world, int threads = 0)
    {
        this.world = world;
        ParallelThreshold = (threads > 0 ? threads : PerformanceSettings.ForegroundParallelism) > 1 ? 64 : int.MaxValue;
    }

    /// <summary>向角色派发设施任务。同一个角色只有一个动作发出方。</summary>
    internal bool TryAssign(long actor, long target, int priority = 0) =>
        TryStart(ActorTaskPlan.FacilityVisit, actor, target, priority);

    /// <summary>使用指定的共用任务定义并登记初始位置。</summary>
    internal bool TryStart(ActorTaskPlan plan, long actor, long target, int priority = 0, bool reserve = false)
    {
        if (orders.ContainsKey(actor) || !world.TryGetActorTile(actor, out int origin) ||
            plan[0].NeedsTarget && !world.TryGetUseTile(actor, target, out _)) return false;
        var order = new Order(plan, actor, target, origin, priority, ++sequence);
        if (reserve)
        {
            if (claims.ContainsKey(target)) return false;
            claims.Add(target, actor);
            order.Step = plan[0].Next;
        }
        orders.Add(actor, order);
        Schedule(order, now);
        return true;
    }

    /// <summary>是否正在处理角色的任务。</summary>
    internal bool Owns(long actor) => orders.ContainsKey(actor);

    /// <summary>状态与行程检查使用同一份在途计划。</summary>
    internal bool Serves(long actor, TaskNeed need) =>
        orders.TryGetValue(actor, out var order) && order.Plan.Serves(need);

    /// <summary>核对角色正执行的任务定义。</summary>
    /// <summary>将用途和目标一起核对，战术切换仍可沿用原有安全地点。</summary>
    internal bool Destination(long actor, TaskNeed need, out long target)
    {
        if (orders.TryGetValue(actor, out var order) && order.Plan.Serves(need))
        {
            target = order.Target;
            return true;
        }
        target = -1;
        return false;
    }

    internal bool IsRunning(long actor, ActorTaskPlan plan) =>
        orders.TryGetValue(actor, out Order order) && order.Plan == plan;

    /// <summary>查看角色是否已经到岗，正在等待使用时间结束。</summary>
    internal bool IsUsing(long actor) =>
        orders.TryGetValue(actor, out Order order) && order.Scheduled.HasValue && order.Step > 0 &&
        order.Plan[order.Step - 1].Action == ActorTaskAction.Use;

    /// <summary>查询岗位当前占用者，空时返回零。</summary>
    internal long GetClaimOwner(long target) => claims.TryGetValue(target, out long owner) ? owner : 0;

    internal void WatchTravel(long actor, Func<TravelState> review) => orders[actor].Review = review;

    /// <summary>接收已签发的移动结果，忽略已经取消的旧动作。</summary>
    internal void PostMove(long actor, long version, ActorMoveResult result)
    {
        if (!orders.TryGetValue(actor, out Order order) || order.Version != version || !order.AwaitingMove) return;
        order.AwaitingMove = false;
        if (result == ActorMoveResult.Yielded)
        {
            End(order, ActorTaskResult.Cancelled);
            return;
        }
        if (result == ActorMoveResult.Interrupted && order.Review != null)
        {
            Schedule(order, now + .5);
            return;
        }
        if (result != ActorMoveResult.Arrived)
        {
            End(order, ActorTaskResult.MoveFailed);
            return;
        }
        order.Step = order.Plan[order.Step].Next;
        Schedule(order, now);
    }

    /// <summary>取消旧动作和使用位置。下一轮可派发新的任务。</summary>
    internal bool Cancel(long actor)
    {
        if (!orders.TryGetValue(actor, out Order order)) return false;
        End(order, ActorTaskResult.Cancelled);
        return true;
    }

    /// <summary>设施拆除后停止所有仍依赖该设施的任务。</summary>
    internal void RemoveTarget(long target)
    {
        if (waiting.TryGetValue(target, out SortedSet<long> actors))
        {
            waiting.Remove(target);
            foreach (long actor in actors)
                if (orders.TryGetValue(actor, out Order pending)) End(pending, ActorTaskResult.TargetUnavailable);
        }
        if (claims.TryGetValue(target, out long owner)) End(orders[owner], ActorTaskResult.TargetUnavailable);
        // 还未申请占用的角色将在自己这一轮取得目标失效反馈。
    }

    /// <summary>按逻辑时间收集已就绪任务，分块并行计算，再应用本轮结果。</summary>
    internal void Tick(double time)
    {
        if (advancing) return;
        now = time;
        if (time < nextWake) return;
        advancing = true;
        try
        {
            // 到场、占位和交付可同拍衔接。移动及值守仍需真实回执，由统一预算限制回调重派。
            int remaining = inputs.Length;
            for (int wave = 0; wave < 8 && remaining > 0 && ready.Count > 0 && ready.Min.At <= time; wave++)
                remaining -= AdvanceReady(time, remaining);
        }
        finally
        {
            nextWake = ready.Count == 0 ? double.PositiveInfinity : ready.Min.At;
            advancing = false;
        }
    }

    private int AdvanceReady(double time, int budget)
    {
        int count = 0;
        while (count < budget && ready.Count > 0)
        {
            Wake wake = ready.Min;
            if (wake.At > time) break;
            ready.Remove(wake);
            Order order = orders[wake.Actor];
            order.Scheduled = null;
            bool exists = world.TryGetActorTile(order.Actor, out _);
            bool needsTarget = order.Plan[order.Step].NeedsTarget;
            int tile = order.Origin;
            bool target = !needsTarget || world.TryGetUseTile(order.Actor, order.Target, out tile);
            inputs[count++] = new Work(order.Actor, order.Version, order.Plan, order.Step, tile, exists && target);
        }

        // 取下一项动作只需一次数组访问。把线程池留给跨人物选岗和评分。
        EvaluateRange(0, count);

        for (int i = 0; i < count; i++)
        {
            Work input = inputs[i];
            if (orders.TryGetValue(input.Actor, out Order order) && order.Version == input.Version)
                Commit(order, input.Tile, results[i]);
        }
        return count;
    }

    /// <summary>共用同一组线程额度和分块方式计算独立角色的建议。</summary>
    internal void ComputeRanges(int count, Action<int, int> evaluate)
    {
        PersonBatch.Compute(count, ChunkSize, count >= ParallelThreshold ? Environment.ProcessorCount : 1, evaluate);
    }

    /// <summary>保存角色当前进度及剩余的值守时间。</summary>
    internal ActorTaskSave Capture(long actor, double time)
    {
        if (!orders.TryGetValue(actor, out Order order)) return null;
        double remaining = order.Scheduled.HasValue ? Math.Max(0, order.Scheduled.Value.At - time) : 0;
        return new ActorTaskSave
        {
            Plan = order.Plan.Id, Target = order.Target, Origin = order.Origin, Priority = order.Priority,
            Step = order.Step, Remaining = remaining, Holding = GetClaimOwner(order.Target) == actor
        };
    }

    /// <summary>先恢复原占用者，再恢复其它已排队任务。</summary>
    internal void Restore(long actor, ActorTaskSave data, double time)
    {
        if (data == null || orders.ContainsKey(actor) || !(data.Remaining >= 0) || double.IsInfinity(data.Remaining) ||
            !world.TryGetActorTile(actor, out _)) return;
        ActorTaskPlan plan = ActorTaskPlan.Find(data.Plan);
        if (plan == null || !plan.Contains(data.Step)) return;
        now = time;
        var order = new Order(plan, actor, data.Target, data.Origin, data.Priority, ++sequence) { Step = data.Step };
        if (data.Holding)
        {
            if (!world.TryGetUseTile(actor, data.Target, out _) || claims.ContainsKey(data.Target)) return;
            claims.Add(data.Target, actor);
        }
        orders.Add(actor, order);
        Schedule(order, now + Math.Max(0, data.Remaining));
    }

    /// <summary>准备释放世界时结束该世界所有任务。</summary>
    internal void Clear()
    {
        while (orders.Count > 0)
        {
            using var items = orders.Values.GetEnumerator();
            items.MoveNext();
            End(items.Current, ActorTaskResult.Cancelled);
        }
        nextWake = double.PositiveInfinity;
        now = 0;
        LastResult = default;
    }

    /// <summary>独立计算同一区间的角色建议。</summary>
    private void EvaluateRange(int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            Work input = inputs[i];
            results[i] = input.Valid ? input.Plan[input.Step].Action : null;
        }
    }

    /// <summary>唯一可以执行动作并写入共享占用的位置。</summary>
    private void Commit(Order order, int tile, ActorTaskAction? action)
    {
        if (order.Review != null && action.HasValue)
        {
            var state = order.Review();
            if (state == TravelState.Release)
            {
                End(order, ActorTaskResult.Cancelled);
                return;
            }
            if (state == TravelState.Pause)
            {
                // 放弃未完成工时。只有恢复原地工作后才重新计满一次，不挪用其他任务的时间。
                if (order.ResumeUntil == 0) order.ResumeUntil = now + 24;
                if (now >= order.ResumeUntil) { End(order, ActorTaskResult.Cancelled); return; }
                order.Step = 0;
                Schedule(order, now + .75);
                return;
            }
            if (order.ResumeUntil > 0)
            {
                Testing.ExperimentSession.Current?.Add("move.resumed");
                order.ResumeUntil = 0;
            }
            if (state == TravelState.Travel && action != ActorTaskAction.Travel)
            {
                if (++order.Reapproaches > 2) { End(order, ActorTaskResult.TargetUnavailable); return; }
                order.Step = 0;
                action = ActorTaskAction.Travel;
            }
            if (state == TravelState.Reached && action == ActorTaskAction.Travel)
            {
                order.Step = order.Plan[order.Step].Next;
                Schedule(order, now);
                return;
            }
        }
        switch (action)
        {
            case ActorTaskAction.Claim:
                if (!world.TryGetUseTile(order.Actor, order.Target, out _))
                {
                    End(order, ActorTaskResult.TargetUnavailable);
                    return;
                }
                if (claims.ContainsKey(order.Target))
                {
                    if (!waiting.TryGetValue(order.Target, out SortedSet<long> queue))
                        waiting.Add(order.Target, queue = new SortedSet<long>());
                    queue.Add(order.Actor);
                    return;
                }
                claims.Add(order.Target, order.Actor);
                order.Step = order.Plan[order.Step].Next;
                Schedule(order, now);
                break;
            case ActorTaskAction.Approach:
                Move(order, tile);
                break;
            case ActorTaskAction.Travel:
                Move(order, (int)order.Target);
                break;
            case ActorTaskAction.Interact:
                bool success = GetClaimOwner(order.Target) == order.Actor &&
                               world.TryGetUseTile(order.Actor, order.Target, out int useTile) &&
                               world.TryGetActorTile(order.Actor, out int location) && useTile == location &&
                               Interact?.Invoke(order.Actor, order.Target) == true;
                End(order, success ? ActorTaskResult.Completed : ActorTaskResult.TargetUnavailable);
                break;
            case ActorTaskAction.Use:
                int useTileIndex = order.Plan[order.Step].NeedsTarget ? tile : (int)order.Target;
                if (order.Review == null && (!world.TryGetActorTile(order.Actor, out int current) || current != useTileIndex))
                {
                    End(order, ActorTaskResult.TargetUnavailable);
                    return;
                }
                order.Step = order.Plan[order.Step].Next;
                Schedule(order, now + order.Plan.UseSeconds);
                break;
            case ActorTaskAction.Return:
                Release(order);
                Move(order, order.Origin);
                break;
            case ActorTaskAction.Complete:
                End(order, ActorTaskResult.Completed);
                break;
            default:
                End(order, ActorTaskResult.TargetUnavailable);
                break;
        }
    }

    /// <summary>签发移动，已经到位时直接登记反馈。</summary>
    private void Move(Order order, int tile)
    {
        order.Version = ++sequence;
        order.AwaitingMove = true;
        if (order.Plan != ActorTaskPlan.Withdraw &&
            world.TryGetActorTile(order.Actor, out int current) && current == tile)
            PostMove(order.Actor, order.Version, ActorMoveResult.Arrived);
        else if (!world.StartMove(order.Actor, order.Version, tile))
            End(order, ActorTaskResult.MoveFailed);
    }

    /// <summary>结束任务，清除等待、行动和占用。</summary>
    private void End(Order order, ActorTaskResult result)
    {
        orders.Remove(order.Actor);
        if (order.Scheduled.HasValue) ready.Remove(order.Scheduled.Value);
        if (waiting.TryGetValue(order.Target, out SortedSet<long> actors))
        {
            actors.Remove(order.Actor);
            if (actors.Count == 0) waiting.Remove(order.Target);
        }
        Release(order);
        world.StopMove(order.Actor);
        LastResult = (order.Actor, result);
        Finished?.Invoke(order.Actor, order.Target, order.Plan, result);
    }

    /// <summary>释放岗位并唤醒在同一岗位排队的角色。</summary>
    private void Release(Order order)
    {
        if (!claims.TryGetValue(order.Target, out long owner) || owner != order.Actor) return;
        claims.Remove(order.Target);
        ClaimReleased?.Invoke();
        if (!waiting.TryGetValue(order.Target, out SortedSet<long> actors)) return;
        waiting.Remove(order.Target);
        foreach (long actor in actors)
            if (orders.TryGetValue(actor, out Order pending)) Schedule(pending, now);
    }

    /// <summary>登记单个唤醒时间。并行结束后仍按这个顺序裁决。</summary>
    private void Schedule(Order order, double at)
    {
        if (order.Scheduled.HasValue) ready.Remove(order.Scheduled.Value);
        var wake = new Wake(at, order.Priority, order.Actor);
        ready.Add(wake);
        nextWake = Math.Min(nextWake, at);
        order.Scheduled = wake;
    }

    /// <summary>仅逻辑线程持有的任务进度。</summary>
    private sealed class Order(ActorTaskPlan plan, long actor, long target, int origin, int priority, long version)
    {
        internal readonly ActorTaskPlan Plan = plan;
        internal readonly long Actor = actor;
        internal readonly long Target = target;
        internal readonly int Origin = origin;
        internal readonly int Priority = priority;
        internal long Version = version;
        internal int Step;
        internal Wake? Scheduled;
        internal bool AwaitingMove;
        internal Func<TravelState> Review;
        internal double ResumeUntil;
        internal int Reapproaches;
    }

    /// <summary>到期时间相同时先考虑优先级，再按角色编号裁决。</summary>
    private readonly struct Wake(double at, int priority, long actor) : IComparable<Wake>
    {
        internal readonly double At = at;
        private readonly int Priority = priority;
        internal readonly long Actor = actor;

        public int CompareTo(Wake other)
        {
            int result = At.CompareTo(other.At);
            if (result == 0) result = other.Priority.CompareTo(Priority);
            return result == 0 ? Actor.CompareTo(other.Actor) : result;
        }
    }

    /// <summary>角色在一个批次的只读输入。</summary>
    private readonly struct Work(long actor, long version, ActorTaskPlan plan, int step, int tile, bool valid)
    {
        internal readonly long Actor = actor;
        internal readonly long Version = version;
        internal readonly ActorTaskPlan Plan = plan;
        internal readonly int Step = step;
        internal readonly int Tile = tile;
        internal readonly bool Valid = valid;
    }

}
