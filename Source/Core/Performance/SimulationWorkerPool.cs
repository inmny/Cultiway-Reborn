using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cultiway.Const;

namespace Cultiway.Core.Performance;

/// <summary>
/// 模拟专用的长驻 worker 池。不同世界共享线程，每个批次独占进度、异常和完成屏障。
/// </summary>
internal sealed class SimulationWorkerPool
{
    internal static SimulationWorkerPool Instance { get; } = new();

    private readonly BlockingCollection<Operation> workQueue = new();
    private readonly Thread[] workers;
    private int active;
    [ThreadStatic] private static bool participating;

    internal sealed class Operation(int start, int end, Action<int> action, int slots, bool asynchronous)
    {
        internal readonly int Count = end - start, Slots = slots;
        internal readonly bool Asynchronous = asynchronous;
        internal readonly ManualResetEventSlim Done = new(false);
        internal readonly long Started = Stopwatch.GetTimestamp();
        internal long Finished, BusyTicks, WaitTicks;
        internal int Completed, Claimed;
        internal ExceptionDispatchInfo Failure;
        private int next = start - 1;
        private int remaining = slots + (asynchronous ? 0 : 1);
        private Action<int> execute = action;

        internal void Execute()
        {
            bool nested = participating;
            participating = true;
            long begin = Stopwatch.GetTimestamp();
            int finished = 0;
            try
            {
                while (Volatile.Read(ref Failure) == null)
                {
                    int index = Interlocked.Increment(ref next);
                    if (index >= end) break;
                    execute(index);
                    finished++;
                }
            }
            catch (Exception error)
            {
                Interlocked.CompareExchange(ref Failure, ExceptionDispatchInfo.Capture(error), null);
            }
            finally
            {
                participating = nested;
                Interlocked.Add(ref Completed, finished);
                Interlocked.Add(ref BusyTicks, Stopwatch.GetTimestamp() - begin);
                if (Interlocked.Decrement(ref remaining) == 0)
                {
                    execute = null;
                    Finished = Stopwatch.GetTimestamp();
                    Done.Set();
                }
            }
        }
    }

    private long completedOperations;
    private long completedAsynchronousOperations;
    private long completedItems;
    private long completedWallTicks;
    private long completedParticipantBusyTicks;
    private long completedMainWaitTicks;
    private long completedParticipantSlots;
    private long completedParticipantCapacityTicks;

    private SimulationWorkerPool()
    {
        int workerCount = Math.Max(0, PerformanceSettings.ForegroundParallelism - 1);
        workers = new Thread[workerCount];
        for (int i = 0; i < workers.Length; i++)
        {
            var worker = new Thread(WorkerLoop)
            {
                IsBackground = true,
                Name = "Cultiway Simulation Worker " + (i + 1),
                Priority = ThreadPriority.Normal
            };
            workers[i] = worker;
            worker.Start();
        }
    }

    internal bool Busy => Volatile.Read(ref active) != 0;

    internal WorkResult RunIndexed(int startIndex, int exclusiveEndIndex, Action<int> action)
    {
        WorkTicket ticket = Start(startIndex, exclusiveEndIndex, action, false);
        Wait(ticket);
        return Complete(ticket);
    }

    internal WorkTicket BeginIndexed(int startIndex, int exclusiveEndIndex, Action<int> action) =>
        Start(startIndex, exclusiveEndIndex, action, true);

    private WorkTicket Start(int start, int end, Action<int> action, bool background)
    {
        ValidateRange(start, end, action);
        // 池内嵌套批次本地做完，避免所有线程互相等待子任务。
        int count = end - start;
        int slots = participating ? 0 : Math.Min(workers.Length, Math.Max(0, background ? count : count - 1));
        var operation = new Operation(start, end, action, slots, background && slots > 0);
        Interlocked.Increment(ref active);
        for (int i = 0; i < slots; i++) workQueue.Add(operation);
        if (!operation.Asynchronous) operation.Execute();
        return new WorkTicket(operation);
    }

    internal bool IsCompleted(WorkTicket ticket) => ticket.Current.Done.IsSet;

    internal void Wait(WorkTicket ticket)
    {
        var group = ticket.Current;
        if (group.Done.IsSet) return;
        long start = Stopwatch.GetTimestamp();
        group.Done.Wait();
        Interlocked.Add(ref group.WaitTicks, Stopwatch.GetTimestamp() - start);
    }

    internal bool TryWait(WorkTicket ticket, double maximumMilliseconds)
    {
        var group = ticket.Current;
        if (group.Done.IsSet) return true;
        if (maximumMilliseconds <= 0) return false;
        long start = Stopwatch.GetTimestamp();
        long deadline = start + Math.Max(1L, (long)(maximumMilliseconds * Stopwatch.Frequency / 1000.0));
        while (!group.Done.IsSet && Stopwatch.GetTimestamp() < deadline) Thread.SpinWait(64);
        Interlocked.Add(ref group.WaitTicks, Stopwatch.GetTimestamp() - start);
        return group.Done.IsSet;
    }

    internal WorkResult Complete(WorkTicket ticket)
    {
        var group = ticket.Current;
        if (!group.Done.IsSet || Interlocked.Exchange(ref group.Claimed, 1) != 0)
            throw new InvalidOperationException("模拟任务未完成或重复提交");
        Interlocked.Decrement(ref active);
        var result = new WorkResult(group.Count, group.Completed, group.Started, group.Finished,
            group.BusyTicks, group.WaitTicks, group.Slots, group.Asynchronous);
        RecordCompletedOperation(result);
        group.Failure?.Throw();
        if (result.ExecutedItems != result.ScheduledItems) throw new InvalidOperationException("模拟任务未完整执行");
        return result;
    }

    /// <summary>工作完成时归账的累计数据，供显示帧间取差值。</summary>
    internal (long Operations, long AsynchronousOperations, long Items, long WallTicks, long BusyTicks,
        long WaitTicks, long Slots, long CapacityTicks) ReadActivity() => (
        Interlocked.Read(ref completedOperations),
        Interlocked.Read(ref completedAsynchronousOperations),
        Interlocked.Read(ref completedItems),
        Interlocked.Read(ref completedWallTicks),
        Interlocked.Read(ref completedParticipantBusyTicks),
        Interlocked.Read(ref completedMainWaitTicks),
        Interlocked.Read(ref completedParticipantSlots),
        Interlocked.Read(ref completedParticipantCapacityTicks));

    internal string GetDiagnostics()
    {
        var (operations, asynchronousOperations, items, wallTicks, busyTicks, waitTicks, participantSlots,
            participantCapacityTicks) = ReadActivity();
        double wallSeconds = wallTicks / (double)Stopwatch.Frequency;
        double busySeconds = busyTicks / (double)Stopwatch.Frequency;
        double waitSeconds = waitTicks / (double)Stopwatch.Frequency;
        double parallelism = wallTicks > 0L
            ? busyTicks / (double)wallTicks
            : 0.0;
        double averageSlots = operations > 0L
            ? participantSlots / (double)operations
            : 0.0;
        double utilization = participantCapacityTicks > 0L
            ? busyTicks / (double)participantCapacityTicks * 100.0
            : 0.0;
        double blockedShare = wallTicks > 0L
            ? waitTicks / (double)wallTicks * 100.0
            : 0.0;
        bool active = Busy;
        return string.Format(
            CultureInfo.InvariantCulture,
            "ops={0}(async={1}) items={2} wall={3:0.0}ms busy={4:0.0}ms wait={5:0.0}ms parallel={6:0.00}x slots={7:0.00} util={8:0.0}% blocked={9:0.0}% active={10}",
            operations,
            asynchronousOperations,
            items,
            wallSeconds * 1000.0,
            busySeconds * 1000.0,
            waitSeconds * 1000.0,
            parallelism,
            averageSlots,
            utilization,
            blockedShare,
            active);
    }

    internal void WaitAndDiscard(WorkTicket ticket)
    {
        if (!ticket.IsValid)
        {
            return;
        }

        Wait(ticket);
        try
        {
            Complete(ticket);
        }
        catch
        {
            // Abort 路径只负责确保后台不再访问本轮世界数据。
        }
    }

    private void WorkerLoop()
    {
        foreach (Operation group in workQueue.GetConsumingEnumerable()) group.Execute();
    }

    private void RecordCompletedOperation(WorkResult result)
    {
        Interlocked.Increment(ref completedOperations);
        if (result.RanAsynchronously)
        {
            Interlocked.Increment(ref completedAsynchronousOperations);
        }

        Interlocked.Add(ref completedItems, result.ExecutedItems);
        Interlocked.Add(ref completedWallTicks, result.WallTicks);
        Interlocked.Add(ref completedParticipantBusyTicks, result.ParticipantBusyTicks);
        Interlocked.Add(ref completedMainWaitTicks, result.MainWaitTicks);
        Interlocked.Add(ref completedParticipantSlots, result.ParticipantSlots);
        Interlocked.Add(
            ref completedParticipantCapacityTicks,
            result.WallTicks * result.ParticipantSlots);
    }

    private static void ValidateRange(
        int startIndex,
        int exclusiveEndIndex,
        Action<int> action)
    {
        if (startIndex < 0 || exclusiveEndIndex < startIndex)
        {
            throw new ArgumentOutOfRangeException(nameof(startIndex));
        }

        if (action == null)
        {
            throw new ArgumentNullException(nameof(action));
        }
    }

    internal readonly struct WorkTicket(Operation operation)
    {
        internal bool IsValid => operation != null;
        internal Operation Current => IsValid && Volatile.Read(ref operation.Claimed) == 0
            ? operation : throw new InvalidOperationException("模拟任务已失效");
    }

    internal readonly struct WorkResult
    {
        internal WorkResult(
            int scheduledItems,
            int executedItems,
            long startedAt,
            long completedAt,
            long participantBusyTicks,
            long mainWaitTicks,
            int workerSlots,
            bool ranAsynchronously)
        {
            ScheduledItems = scheduledItems;
            ExecutedItems = executedItems;
            StartedAt = startedAt;
            CompletedAt = completedAt;
            WallTicks = Math.Max(0L, completedAt - startedAt);
            WallSeconds = WallTicks / (double)Stopwatch.Frequency;
            ParticipantBusyTicks = participantBusyTicks;
            ParticipantBusySeconds = ParticipantBusyTicks / (double)Stopwatch.Frequency;
            MainWaitTicks = mainWaitTicks;
            MainWaitSeconds = MainWaitTicks / (double)Stopwatch.Frequency;
            WorkerSlots = workerSlots;
            RanAsynchronously = ranAsynchronously;
            ParticipantSlots = workerSlots + (ranAsynchronously ? 0 : 1);
        }

        internal int ScheduledItems { get; }
        internal int ExecutedItems { get; }
        internal long StartedAt { get; }
        internal long CompletedAt { get; }
        internal long WallTicks { get; }
        internal double WallSeconds { get; }
        internal long ParticipantBusyTicks { get; }
        internal double ParticipantBusySeconds { get; }
        internal long MainWaitTicks { get; }
        internal double MainWaitSeconds { get; }
        internal int WorkerSlots { get; }
        internal bool RanAsynchronously { get; }
        internal int ParticipantSlots { get; }
    }
}
