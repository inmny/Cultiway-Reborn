using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Performance;

namespace Cultiway.Content.Skills;

/// <summary>只保留可以证明输入相同的数值预测。实际资格、材料、阵营和承伤每次都由原规则复查。</summary>
public sealed partial class ConstructedAbilityService
{
    /// <summary>准备、段间、收势中没有任何外部作用的施放。每一拍重新判断当前输入。</summary>
    private readonly List<RunningCast> quiet = new();

    /// <summary>每个独立动作按自己的边界预定无作用区间。其它战团的提前接触只改变确认时刻。</summary>
    private bool ScheduleQuiet(RunningCast item, float remaining, ref float step)
    {
        AbilityCast cast = item.Cast;
        if (!item.BodyControlled || item.Movement != null || item.Connection != null || item.WeaponConstraint != null ||
            item.Carrier != null || item.HasTransfers || item.TrackSource != null || item.TrackTarget != null ||
            item.BodyGuardRemaining > 0f || item.WorldScope != null || !cast.QuietWindow(0f)) return false;
        float end = cast.Age + step;
        // 已知空档内的中间步仍按原浮点顺序记账。靠近边界用原规则重算，避免减法舍入越界。
        if (end + .000001f < item.QuietBoundary)
        {
            if (!FixedInputs(item)) return false;
            if (VerifyPredictions && (cast.NextStep(step) != step || !cast.QuietWindow(step)))
                throw new System.InvalidOperationException("独立区间越过了本地动作时点");
            quiet.Add(item);
            FrameWorkTrace.Count("island.covered");
            return true;
        }
        float own = cast.NextStep(remaining);
        if (!cast.QuietWindow(own) || !FixedInputs(item)) return false;
        item.QuietBoundary = cast.Age + own;
        step = UnityEngine.Mathf.Min(step, own);
        quiet.Add(item);
        return true;
    }

    /// <summary>每轮确认期间仍可发生受力、变形或瞬移。任一输入变化立即回到正常预测。</summary>
    private bool FixedInputs(RunningCast item)
    {
        if (!Stationary(item.SpatialSourceId)) return false;
        ActorMotion source = actors[actorIndices[item.SpatialSourceId]];
        if (!source.To.Equals(item.LastSourceFoot) || source.Height != item.LastSourceHeight) return false;
        if (item.Target == null) return true;
        if (!Stationary(item.TargetId)) return false;
        ActorMotion target = actors[actorIndices[item.TargetId]];
        return target.To.Equals(item.LastTargetFoot) && item.LastTarget.Equals(target.To + UnityEngine.Vector3.forward * target.Height * .5f);
    }

    /// <summary>保持原浮点相加顺序，实际结算和读取姿态之前兑现。</summary>
    private void ConfirmQuiet(double time, float seconds)
    {
        if (quiet.Count == 0) return;
        foreach (var running in quiet)
        {
            running.Cast.ConfirmQuiet(seconds, VerifyPredictions, running.LastTarget);
            running.LastWorldTime = time;
        }
        FrameWorkTrace.Count("island.quiet", quiet.Count);
        quiet.Clear();
    }

    /// <summary>本体与目标站定、没有连接且不参与当前结果时，可以直接定位到确认时点。</summary>
    private bool CanSeek(RunningCast running, in ContactChoice contact)
    {
        if (!running.Cast.AnalyticStep || running.Movement != null || running.Connection != null ||
            running.TrackSource != null || running.TrackTarget != null || running.BodyGuardRemaining > 0 ||
            contact.Left.Running == running || contact.Right?.Running == running ||
            contact.Actor.Id == running.SourceId || contact.Flight != null || contact.Environment.HasValue) return false;
        return Stationary(running.SpatialSourceId) && (running.Target == null || Stationary(running.TargetId));
    }

    /// <summary>前后位置相同但仍可能受携带、步法或径向运动控制。</summary>
    private bool Stationary(long id)
    {
        if (!actorIndices.TryGetValue(id, out int index)) return false;
        ActorMotion motion = actors[index];
        return motion.Turns == null && motion.From.Equals(motion.To) && motion.Height == motion.FromHeight && motion.Body?.Movement == null &&
               Carrying(id) == null && !ConstructedActorImpulse.TryBody(id, out _) &&
               !ConstructedActorImpulse.TryRadialFoot(id, sampleUntil, out _);
    }

    /// <summary>每次施放至多保留一个已经算完整的物理接触。不会持有人物、网格或世界对象。</summary>
    private sealed class StrikeForecast
    {
        internal ContactSweep Path;
        internal ContactSweepHit? Hit;
    }
}
