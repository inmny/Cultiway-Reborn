using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Cultiway.Const;

namespace Cultiway.Core.Performance;

internal sealed class CooperativeBatchRunner<TBatch, TObject> where TBatch : Batch<TObject>, new()
{
    private enum RunnerStage
    {
        Idle,
        Pre,
        ClearParallelResults,
        Parallel,
        ApplyParallelResults,
        Post,
        Finish
    }

    private readonly List<TBatch> batches = new();
    private readonly string phasePrefix;
    private readonly ICooperativeBatchPostRunner<TBatch, TObject> postRunner;
    private readonly Action<int> runCurrentParallelJob;
    /// <summary>显示容器每帧只刷新一次。容器增删和换图强制刷新，不合并时间相关的动画回调。</summary>
    private sealed class ViewStamp
    {
        internal int Frame = -1, Generation;
        internal bool Refresh;
    }
    private readonly Func<TBatch, ObjectContainer<TObject>> display;
    private readonly Func<TBatch, ObjectContainer<TObject>> localAfterPrepare;
    private readonly ConditionalWeakTable<TBatch, ViewStamp> stamps = new();
    private readonly Dictionary<(RunnerStage, int, int), string> labels = new();
    private readonly Dictionary<int, double> unitCosts = new();
    private bool fusePreparation;
    private int viewIndex = -1;

    /// <summary>按同类工作最近的串行毫秒数决定是否值得唤醒工作线程。定期用小批量重新取样。</summary>
    private void Dispatch()
    {
        if (activeParallelBatchCount == 0) return;
        unitCosts.TryGetValue(parallelJobIndex, out double cost);
        if (activeParallelBatchCount > 1 && cost * activeParallelBatchCount >= .12 &&
            (SimulationTime.Generation + UnityEngine.Time.frameCount) % 64 != 0)
        {
            SimulationWorkerPool.Instance.RunIndexed(0, activeParallelBatchCount, runCurrentParallelJob);
            return;
        }
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < activeParallelBatchCount; i++) RunCurrentParallelJob(i);
        double sample = (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency / activeParallelBatchCount;
        unitCosts[parallelJobIndex] = cost == 0 ? sample : cost * .75 + sample * .25;
    }
    private int[] activeParallelBatchIndices = Array.Empty<int>();
    private JobManagerBase<TBatch, TObject> manager;
    private RunnerStage stage;
    private float elapsed;
    private int batchIndex;
    private int parallelJobIndex;
    private int activeParallelBatchCount;
    private bool parallelEnabled;
    private int parallelGroupSize;
    private bool collectJobBenchmarks;
    private bool useCustomPostRunner;

    public CooperativeBatchRunner(
        string phasePrefix,
        ICooperativeBatchPostRunner<TBatch, TObject> postRunner = null,
        Func<TBatch, ObjectContainer<TObject>> display = null,
        Func<TBatch, ObjectContainer<TObject>> localAfterPrepare = null)
    {
        this.phasePrefix = phasePrefix;
        this.postRunner = postRunner;
        this.display = display;
        this.localAfterPrepare = localAfterPrepare;
        runCurrentParallelJob = RunCurrentParallelJob;
    }

    public bool Active => stage != RunnerStage.Idle;
    public bool WaitingForBackgroundWork =>
        stage == RunnerStage.Post &&
        useCustomPostRunner &&
        postRunner.WaitingForBackgroundWork;
    public bool IsBackgroundWorkCompleted =>
        WaitingForBackgroundWork &&
        postRunner.IsBackgroundWorkCompleted;

    public bool TryJoinBackgroundWork(double maximumMilliseconds)
    {
        return !WaitingForBackgroundWork ||
               postRunner.TryJoinBackgroundWork(maximumMilliseconds);
    }

    public void Start(
        JobManagerBase<TBatch, TObject> jobManager,
        IEnumerable<TBatch> activeBatches,
        float cycleElapsed,
        ParallelOptions cycleParallelOptions,
        Comparison<TBatch> comparison = null)
    {
        manager = jobManager;
        elapsed = cycleElapsed;
        parallelEnabled = Config.parallel_jobs_updater;
        parallelGroupSize = parallelEnabled
            ? Math.Max(1, PerformanceSettings.ForegroundParallelism * 4)
            : 1;
        useCustomPostRunner = parallelEnabled && postRunner != null;
        if (parallelEnabled && cycleParallelOptions == null)
        {
            throw new InvalidOperationException("并行批处理缺少 ParallelOptions");
        }

        batches.Clear();
        batches.AddRange(activeBatches);
        if (comparison != null)
        {
            batches.Sort(comparison);
        }

        collectJobBenchmarks = SimulationTickBenchmark.IsCapturing;
        fusePreparation = false;
        viewIndex = -1;
        if (parallelEnabled && display != null && batches.Count > 0)
        {
            var first = batches[0];
            var jobs = first.jobs_parallel;
            var view = display(first);
            for (int i = 0; i < jobs.Count; i++)
                if (view != null && ReferenceEquals(jobs[i].container, view)) viewIndex = i;
            fusePreparation = !collectJobBenchmarks && localAfterPrepare != null && jobs.Count > 1 &&
                jobs[0].id == "prepare" && ReferenceEquals(jobs[1].container, localAfterPrepare(first));
            int frame = UnityEngine.Time.frameCount;
            foreach (var batch in batches)
            {
                var stamp = stamps.GetOrCreateValue(batch);
                stamp.Refresh = stamp.Frame != frame || stamp.Generation != SimulationTime.Generation ||
                    display(batch).isDirtyContainer();
            }
        }
        if (collectJobBenchmarks)
        {
            manager.clearJobBenchmarks();
        }

        batchIndex = 0;
        parallelJobIndex = 0;
        activeParallelBatchCount = 0;
        stage = RunnerStage.Pre;
    }

    public string GetNextPhaseName()
    {
        if (!Active)
        {
            return phasePrefix + ".idle";
        }

        if (stage == RunnerStage.Parallel)
        {
            if (parallelEnabled)
            {
                int nextJobIndex = parallelJobIndex;
                int nextBatchIndex = batchIndex;
                int jobCount = batches.Count == 0
                    ? 0
                    : batches[0].jobs_parallel.Count;
                while (nextJobIndex < jobCount &&
                       nextBatchIndex >= batches.Count)
                {
                    nextJobIndex++;
                    nextBatchIndex = 0;
                }

                if (nextJobIndex < jobCount)
                {
                    Job<TObject> job = batches[0].jobs_parallel[nextJobIndex];
                    var key = (stage, nextJobIndex, nextBatchIndex);
                    if (!labels.TryGetValue(key, out string label))
                        labels[key] = label = phasePrefix + ".parallel." + job.id + ".batch_group." + nextBatchIndex;
                    return label;
                }
            }
            else if (batchIndex < batches.Count)
            {
                return phasePrefix + ".parallel.batch." + batchIndex;
            }

            return phasePrefix + ".applyparallelresults";
        }

        if (stage is RunnerStage.Pre or RunnerStage.Post)
        {
            if (stage == RunnerStage.Post && useCustomPostRunner)
            {
                return postRunner.GetNextPhaseName(phasePrefix);
            }

            int nextBatchIndex = FindNextMainThreadBatchIndex(stage);
            if (nextBatchIndex >= 0)
            {
                var key = (stage, -1, nextBatchIndex);
                if (!labels.TryGetValue(key, out string label))
                    labels[key] = label = phasePrefix + (stage == RunnerStage.Pre ? ".pre.batch." : ".post.batch.") + nextBatchIndex;
                return label;
            }

            return stage == RunnerStage.Pre
                ? phasePrefix + ".clearparallelresults"
                : phasePrefix + ".finish";
        }

        var phase = (stage, -1, -1);
        if (!labels.TryGetValue(phase, out string text))
            labels[phase] = text = phasePrefix + "." + stage.ToString().ToLowerInvariant();
        return text;
    }

    public bool Step()
    {
        while (true)
        {
            switch (stage)
            {
                case RunnerStage.Idle:
                    return true;
                case RunnerStage.Pre:
                    if (TryRunNextMainThreadBatch(RunnerStage.Pre))
                    {
                        return false;
                    }

                    stage = RunnerStage.ClearParallelResults;
                    batchIndex = 0;
                    parallelJobIndex = 0;
                    continue;
                case RunnerStage.ClearParallelResults:
                    manager.clearParallelResults();
                    stage = RunnerStage.Parallel;
                    return false;
                case RunnerStage.Parallel:
                    if (parallelEnabled
                            ? TryRunNextParallelJobGroup()
                            : TryRunNextParallelBatch())
                    {
                        return false;
                    }

                    stage = RunnerStage.ApplyParallelResults;
                    batchIndex = 0;
                    continue;
                case RunnerStage.ApplyParallelResults:
                    manager.applyParallelResults();
                    stage = RunnerStage.Post;
                    if (useCustomPostRunner)
                    {
                        postRunner.Start(batches, elapsed);
                    }

                    return false;
                case RunnerStage.Post:
                    if (useCustomPostRunner
                            ? !postRunner.Step()
                            : TryRunNextMainThreadBatch(RunnerStage.Post))
                    {
                        return false;
                    }

                    stage = RunnerStage.Finish;
                    continue;
                case RunnerStage.Finish:
                    if (collectJobBenchmarks)
                    {
                        SimulationTickBenchmark.RecordBatchJobs<TBatch, TObject>(
                            manager.benchmark_id,
                            batches);
                    }

                    batches.Clear();
                    manager = null;
                    parallelEnabled = false;
                    parallelGroupSize = 0;
                    activeParallelBatchCount = 0;
                    collectJobBenchmarks = false;
                    useCustomPostRunner = false;
                    stage = RunnerStage.Idle;
                    return true;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }

    public void Abort()
    {
        batches.Clear();
        postRunner?.Abort();
        manager = null;
        parallelEnabled = false;
        parallelGroupSize = 0;
        activeParallelBatchCount = 0;
        collectJobBenchmarks = false;
        useCustomPostRunner = false;
        stage = RunnerStage.Idle;
        batchIndex = 0;
        parallelJobIndex = 0;
    }

    public void WaitForBackgroundWork()
    {
        if (WaitingForBackgroundWork)
        {
            postRunner.WaitForBackgroundWork();
        }
    }

    private bool TryRunNextMainThreadBatch(RunnerStage jobStage)
    {
        while (batchIndex < batches.Count)
        {
            TBatch batch = batches[batchIndex++];
            List<Job<TObject>> jobs = GetJobs(batch, jobStage);
            if (jobs.Count == 0)
            {
                continue;
            }

            // 原版按 batch 顺序完整执行全部主线程 job；batch 本身已经是可跨帧的安全边界。
            if (jobStage == RunnerStage.Pre)
            {
                batch.updateJobsPre(elapsed);
            }
            else
            {
                batch.updateJobsPost(elapsed);
            }

            return true;
        }

        return false;
    }

    private bool TryRunNextParallelJobGroup()
    {
        int jobCount = batches.Count == 0 ? 0 : batches[0].jobs_parallel.Count;
        while (parallelJobIndex < jobCount)
        {
            if (batchIndex >= batches.Count)
            {
                parallelJobIndex++;
                batchIndex = 0;
                continue;
            }

            int scannedCount = Math.Min(parallelGroupSize, batches.Count - batchIndex);
            EnsureActiveParallelBatchCapacity(scannedCount);
            activeParallelBatchCount = 0;
            int endIndex = batchIndex + scannedCount;
            for (; batchIndex < endIndex; batchIndex++)
            {
                if (HasParallelJobWork(batchIndex, parallelJobIndex))
                {
                    activeParallelBatchIndices[activeParallelBatchCount++] = batchIndex;
                }
            }

            if (activeParallelBatchCount == 0) continue;
            Dispatch();
            if (parallelJobIndex == viewIndex)
            {
                for (int i = 0; i < activeParallelBatchCount; i++)
                {
                    var stamp = stamps.GetOrCreateValue(batches[activeParallelBatchIndices[i]]);
                    stamp.Frame = UnityEngine.Time.frameCount;
                    stamp.Generation = SimulationTime.Generation;
                }
            }
            return true;
        }

        return false;
    }

    private bool HasParallelJobWork(int batchListIndex, int jobListIndex)
    {
        if (fusePreparation && jobListIndex == 1) return false;
        if (jobListIndex == viewIndex && !stamps.GetOrCreateValue(batches[batchListIndex]).Refresh) return false;
        Job<TObject> job = batches[batchListIndex].jobs_parallel[jobListIndex];
        ObjectContainer<TObject> container = job.container;
        return container == null ||
               container.Count > 0 ||
               container.isDirtyContainer();
    }

    private void EnsureActiveParallelBatchCapacity(int capacity)
    {
        if (activeParallelBatchIndices.Length < capacity)
        {
            Array.Resize(ref activeParallelBatchIndices, capacity);
        }
    }

    private bool TryRunNextParallelBatch()
    {
        if (batchIndex >= batches.Count)
        {
            return false;
        }

        TBatch batch = batches[batchIndex++];
        batch._elapsed = elapsed;
        batch.updateJobsParallel(elapsed);
        return true;
    }

    private void RunParallelJob(int batchListIndex, int jobListIndex)
    {
        TBatch batch = batches[batchListIndex];
        Job<TObject> job = batch.jobs_parallel[jobListIndex];
        batch._elapsed = elapsed;
        batch._cur_container = job.container;
        job.job_updater();
    }

    private void RunCurrentParallelJob(int activeBatchIndex)
    {
        int index = activeParallelBatchIndices[activeBatchIndex];
        RunParallelJob(index, parallelJobIndex);
        // 仅融合已声明为批内独立的第一道操作。它仍更新全部实际动画、结束通知和移除列表。
        if (fusePreparation && parallelJobIndex == 0)
        {
            var container = batches[index].jobs_parallel[1].container;
            if (container.Count > 0 || container.isDirtyContainer()) RunParallelJob(index, 1);
        }
    }

    private static List<Job<TObject>> GetJobs(TBatch batch, RunnerStage jobStage)
    {
        return jobStage switch
        {
            RunnerStage.Pre => batch.jobs_pre,
            RunnerStage.Parallel => batch.jobs_parallel,
            RunnerStage.Post => batch.jobs_post,
            _ => throw new ArgumentOutOfRangeException(nameof(jobStage))
        };
    }

    private int FindNextMainThreadBatchIndex(RunnerStage jobStage)
    {
        for (int i = batchIndex; i < batches.Count; i++)
        {
            if (GetJobs(batches[i], jobStage).Count > 0)
            {
                return i;
            }
        }

        return -1;
    }
}
