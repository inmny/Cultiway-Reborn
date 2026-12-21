using System;
using Cultiway.Core.Performance;
using Cultiway.Core.Pathfinding;
using UnityEngine;

namespace Cultiway.Patch;

/// <summary>借用原版批次的并行准备时点算好直行段，提交仍在各批次原来的移动时点。</summary>
internal static partial class PatchAboutPathfinding
{
    /// <summary>一个批次一份连续缓冲。准备和写回相隔多个 AI 任务，写回前逐值检查。</summary>
    internal sealed class MotionBatch(BatchActors batch, JobUpdater prepare)
    {
        private Segment[] segments = Array.Empty<Segment>();
        private int prepared;
        private bool ready;

        /// <summary>原版已经给这一批独占的容器完成增删。只读取该批自身的数字字段。</summary>
        internal void Prepare()
        {
            ready = false;
            prepare();
            if (!Config.parallel_jobs_updater) return;
            var moving = batch.c_update_movement;
            int count = moving.Count;
            if (segments.Length < count) Array.Resize(ref segments, Math.Max(count, JobConst.MAX_ELEMENTS));
            var actors = moving.getFastSimpleArray();
            for (int i = 0; i < count; i++)
            {
                Actor actor = actors[i];
                segments[i] = new Segment(actor, batch._elapsed);
            }
            if (prepared > count) Array.Clear(segments, count, prepared - count);
            prepared = count;
            ready = true;
        }

        /// <summary>保留原版提交顺序。跨节点、校准改路、状态改变和外力沿用实时处理。</summary>
        internal void Commit()
        {
            int available = ready ? prepared : 0;
            ready = false;
            if (!batch.check(batch.c_update_movement) || World.world.isPaused()) return;
            using var timer = FrameWorkTrace.Measure("world", "u10_checkSmoothMovement");
            int accepted = 0, straight = 0, skipped = 0, stale = 0;
            var actors = batch._array;
            int count = batch._count;
            for (int i = 0; i < count; i++)
            {
                Actor actor = actors[i];
                if (i >= available || !segments[i].Straight)
                {
                    actor.u10_checkSmoothMovement(batch._elapsed);
                    continue;
                }
                straight++;
                if (actor._update_done || actor.is_immovable) { skipped++; continue; }
                if (!Config.time_scale_asset.sonic) CheckCalibrateTargetPositionOptimized(actor);
                if (segments[i].Apply(actor, batch._elapsed)) accepted++;
                else
                {
                    if (!segments[i].SamePerson(actor)) stale++;
                    UpdateMovementOptimized(actor, batch._elapsed, 0f);
                }
            }
            FrameWorkTrace.Count("motion.accepted", accepted);
            FrameWorkTrace.Count("motion.straight", straight);
            FrameWorkTrace.Count("motion.skipped", skipped);
            FrameWorkTrace.Count("motion.reordered", stale);
            FrameWorkTrace.Count("motion.rows", count);
        }
    }

    /// <summary>只保留输入和计算出的落点，路径、状态和技能回调仍由当前人持有。</summary>
    private readonly struct Segment
    {
        private readonly SimulationActor identity;
        private readonly Vector2 from, target, destination;
        private readonly float speed, seconds;
        internal readonly bool Straight;

        internal Segment(Actor actor, float elapsed)
        {
            identity = new SimulationActor(actor);
            from = actor.current_position;
            target = actor.next_step_position;
            speed = actor._current_combined_movement_speed;
            seconds = elapsed;
            float budget = speed * elapsed;
            float x = target.x - from.x, y = target.y - from.y;
            float squared = x * x + y * y;
            Straight = budget > 0f && squared > 0f && squared >= budget * budget;
            if (Straight) destination = MoveWithinSegment(from, x, y, budget, squared);
        }

        /// <summary>回收或改路只丢弃当前槽的结果。屏障按确认版本复查。</summary>
        internal bool SamePerson(Actor actor) => identity.Matches(actor);
        internal bool Apply(Actor actor, float elapsed)
        {
            if (!identity.Matches(actor) || !actor.current_position.Equals(from) ||
                !actor.next_step_position.Equals(target) || speed != actor._current_combined_movement_speed || elapsed != seconds)
                return false;
            if (Core.Combat.Tactical.CombatWorldService.ShouldPauseMovement(actor)) return true;
            if (actor.asset.can_flip && actor.checkFlip()) actor.setFlip(from.x < target.x);
            var barriers = Core.Skills.SkillRuntime.Barriers;
            if (barriers?.HasGroundBarriers == true && ClipMovement(actor, barriers, from, destination)) return true;
            actor.current_position = destination;
            return true;
        }
    }

    /// <summary>直行、跨格和回退都在实际消耗路径节点前检查同一面墙。</summary>
    private static bool ClipMovement(Actor actor, Core.Skills.ISkillBarrierBridge barriers, Vector2 from, Vector2 to)
    {
        Vector2 allowed = barriers.RestrictGroundActor(actor, from, to);
        if (allowed == to) return false;
        actor.current_position = allowed;
        actor.dirty_current_tile = true;
        // moveTo 可能已经把逻辑格设在墙后。只允许当前实走路线从最后安全脚点改道。
        if (actor.tile_target != null && !actor.isFollowingLocalPath() && actor.current_path_global == null &&
            PathFinder.Instance.IsActorPathing(actor))
        {
            var foot = World.world.GetTile(Mathf.FloorToInt(allowed.x), Mathf.FloorToInt(allowed.y));
            if (foot != null)
            {
                actor.setCurrentTile(foot);
                if (PathFinder.Instance.ScheduleRecovery(actor, PathFailureReason.BarrierContact))
                {
                    actor.setNotMoving();
                    return true;
                }
            }
        }
        actor.stopMovement();
        return true;
    }
}
