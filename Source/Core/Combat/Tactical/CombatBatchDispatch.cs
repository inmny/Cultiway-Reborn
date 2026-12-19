using System.Collections.Generic;
using Cultiway.Core.Performance;

namespace Cultiway.Core.Combat.Tactical;

/// <summary>在游戏已有批量任务中接入战斗，避免短人物方法的调用绕过接管；每批只绑定一次。</summary>
internal static class CombatBatchDispatch
{
    /// <summary>只记录当前世界中已经处理的批次。</summary>
    private static readonly HashSet<BatchActors> bound = new();

    /// <summary>沿用已有任务、容器和调度间隔，不另外遍历全世界人物。</summary>
    /// <param name="batches">游戏当前的活动批次。</param>
    internal static void Bind(List<BatchActors> batches)
    {
        foreach (BatchActors batch in batches)
        {
            if (!bound.Add(batch)) continue;
            var prepare = batch.jobs_parallel.Find(job => job.id == "update_timers");
            var move = batch.jobs_post.Find(job => job.id == "u10_checkSmoothMovement");
            if (prepare != null && move != null && prepare.job_updater.Target is not Patch.PatchAboutPathfinding.MotionBatch)
            {
                var motion = new Patch.PatchAboutPathfinding.MotionBatch(batch, prepare.job_updater);
                prepare.job_updater = motion.Prepare;
                move.job_updater = motion.Commit;
            }
            foreach (Job<Actor> job in batch.jobs_post)
            {
                if (job.id == "b2_checkCurrentEnemyTarget")
                    job.job_updater = () => CheckTargets(batch, job.container);
                else if (job.id == "b3_findEnemyTarget")
                    job.job_updater = () => FindTargets(batch, job.container);
            }
        }
    }

    /// <summary>保持原版容器刷新和暂停条件，再逐项调用共同执行判断。</summary>
    /// <param name="batch">当前人物批次。</param><param name="container">原任务使用的容器。</param>
    private static void CheckTargets(BatchActors batch, ObjectContainer<Actor> container)
    {
        if (!batch.check(container) || World.world.isPaused()) return;
        Actor[] actors = batch._array;
        int count = batch._count;
        for (int i = 0; i < count; i++)
        {
            Actor actor = actors[i];
            if (TacticalCombatSettings.Enabled && !CombatWorldService.HasTargetWork(actor)) continue;
            if (!CombatWorldService.TryUpdateEnemyTarget(actor, batch._elapsed)) actor.b2_checkCurrentEnemyTarget(batch._elapsed);
        }
    }

    /// <summary>普通批量路径直接准备共同计划；不接管的人物继续调用原入口。</summary>
    /// <param name="batch">当前人物批次。</param><param name="container">原任务使用的容器。</param>
    private static void FindTargets(BatchActors batch, ObjectContainer<Actor> container)
    {
        if (!batch.check(container) || World.world.isPaused()) return;
        Actor[] actors = batch._array;
        int count = batch._count;
        if (!TacticalCombatSettings.Enabled || !Config.parallel_jobs_updater)
        {
            for (int i = 0; i < count; i++)
            {
                Actor actor = actors[i];
                if (!actor._update_done && !CombatWorldService.TryUpdateEnemySearch(actor))
                    actor.b3_findEnemyTarget(batch._elapsed);
            }
            return;
        }

        var plans = new ListPool<CombatPlanningWorkItem>();
        try
        {
            for (int i = 0; i < count; i++)
            {
                Actor actor = actors[i];
                if (!CombatWorldService.SearchDue(actor)) continue;
                if (!CombatWorldService.ShouldTakeOver(actor))
                {
                    // 原版搜索可能改动行为和阵营，先兑现前面的计划。
                    Submit(plans);
                    actor.b3_findEnemyTarget(batch._elapsed);
                    continue;
                }
                var plan = CombatWorldService.PrepareOwned(actor);
                if (plan != null) plans.Add(plan);
            }
            Submit(plans);
        }
        finally { plans.Dispose(); }
    }

    /// <summary>沿用协作模式的不可变快照和提交时复验。小批直接计算。</summary>
    private static void Submit(ListPool<CombatPlanningWorkItem> plans)
    {
        if (plans.Count == 0) return;
        FrameWorkTrace.Count("plans.ready", plans.Count);
        if (plans.Count <= 8)
        {
            for (int i = 0; i < plans.Count; i++) plans[i].Plan();
        }
        else
        {
            FrameWorkTrace.Count("plans.parallel", plans.Count);
            SimulationRange.Run(plans.Count, 8, i => plans[i].Plan());
        }
        for (int i = 0; i < plans.Count; i++) plans[i].Commit();
        plans.Clear();
    }

    /// <summary>结束世界时释放批次引用，新世界按自己的任务重新绑定。</summary>
    internal static void Clear() => bound.Clear();
}