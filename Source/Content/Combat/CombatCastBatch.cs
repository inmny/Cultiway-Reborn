using System;
using Cultiway.Core.Skills;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;

namespace Cultiway.Content.Combat;

/// <summary>一个世界独占一组施放、地面法域和本步快照。只有逻辑线程可以登记和确认。</summary>
internal sealed class CombatCastBatch
{
    /// <summary>所有仍有动作或余势的施放。结束由施放自身摘除。</summary>
    internal readonly List<PixelWorldCast> Active = new();
    /// <summary>法域和前一拍脚点只在当前世界有效。</summary>
    internal readonly SpellFieldIndex Fields = new();
    /// <summary>接触中允许产生后招和撤销其他行动，固定本次推进成员。</summary>
    private readonly List<PixelWorldCast> scheduled = new();
    /// <summary>每场单独排触点。原版、洞天、演武都在这个批次内完成确认。</summary>
    internal readonly ContactTimeline Timeline = new();
    internal readonly CombatConstructionBatch Constructions = new();
    /// <summary>当轮世界动作采集完成才开放时间区间，动作可跨多个构造触点。</summary>
    private readonly List<(double From, Action<ContactTimeline, double, double> Collect)> motions = new();
    private double last = double.NegativeInfinity;

    /// <summary>复用逻辑系统的实体快照，同场所有运动都交给这一条时间线。</summary>
    internal void Include(double from, Action<ContactTimeline, double, double> collect) => motions.Add((from, collect));

    /// <summary>用固定段数划分这次采样。短段确认结束后才继续，避免浮点余数再次分段。</summary>
    private void CollectMotion(double from, double end, Action<ContactTimeline, double, double> collect)
    {
        int steps = Core.Performance.SimulationTime.MotionSteps((float)(end - from));
        if (steps <= 1)
        {
            collect(Timeline, from, end);
            return;
        }
        int index = 0;
        double begin = from;
        void Next()
        {
            index++;
            double until = index == steps ? end : from + (end - from) * index / steps;
            collect(Timeline, begin, until);
            begin = until;
            if (index < steps) Timeline.Schedule(until, ContactTimeline.Order.Finish, long.MaxValue, 0, Next);
        }
        Next();
    }

    /// <summary>本轮最后一个边界。实体快照到这里失效。</summary>
    internal void CompleteAt(double now)
    {
        try { AdvanceTo(now); }
        finally { motions.Clear(); }
    }
    /// <summary>跟随原动作的推进和归还，宿主只负责登记。收势后不再保留人物引用。</summary>
    private readonly List<(Action Advance, Func<bool> Done, IDisposable Owner)> actions = new();
    internal void Enroll(Action advance, Func<bool> done, IDisposable owner = null) => actions.Add((advance, done, owner));
    internal bool HasOwners => actions.Exists(static entry => entry.Owner != null);
    /// <summary>按本场时间收集只读画稿，工作池只计算本次推进的可见部分。</summary>
    internal readonly SpellInkBatch Ink = new();
    private bool advancing;
    private int generation;

    /// <summary>主图构造动作可用精确触时分段推进。相同时刻只处理一次。</summary>
    internal void AdvanceTo(double now)
    {
        if (advancing) return;
        if (now <= last)
        {
            // 构造的零时接触可以反复重算，但已经推进的运动不应重放。
            Timeline.ResolveThrough(now);
            return;
        }
        int entered = generation;
        advancing = true;
        try
        {
            Fields.BeginFrame(now);
            int count = actions.Count;
            for (int i = 0; i < count && entered == generation; i++) actions[i].Advance();
            if (entered != generation) return;
            scheduled.AddRange(Active);
            // 登记顺序可能因读档或交换删除而改变。按原动作号归并回执。
            for (int i = 1; i < scheduled.Count; i++)
                if (scheduled[i - 1].Id > scheduled[i].Id)
                {
                    scheduled.Sort(static (a, b) => a.Id.CompareTo(b.Id));
                    break;
                }
            foreach (var cast in scheduled)
            {
                if (entered != generation) return;
                if (cast.StartedAt > now) continue;
                try { cast.StepPart(now); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
            foreach (var motion in motions)
            {
                double from = Math.Max(last, motion.From);
                if (from < now) CollectMotion(from, now, motion.Collect);
            }
            Constructions.Advance(Timeline, now);
            Timeline.ResolveThrough(now);
            for (int i = count - 1; i >= 0 && entered == generation; i--)
            {
                if (!actions[i].Done()) continue;
                var owner = actions[i].Owner;
                actions.RemoveAt(i);
                owner?.Dispose();
            }
            foreach (var cast in scheduled)
            {
                if (entered != generation) return;
                if (cast.Ended || cast.StartedAt > now) continue;
                try { cast.SettleStep(); }
                catch (Exception error) { cast.Cancel(); UnityEngine.Debug.LogException(error); }
            }
            foreach (var cast in scheduled)
            {
                if (entered != generation) return;
                if (cast.StartedAt > now) continue;
                try { cast.PublishPart(); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
            if (entered == generation)
            {
                last = now;
                try { Ink.Draw(); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
        }
        finally
        {
            Ink.Reset();
            Timeline.Discard();
            scheduled.Clear();
            advancing = false;
        }
    }

    /// <summary>关场时释放每个借用和未决状态，其他世界继续推进。</summary>
    internal void Clear()
    {
        generation++;
        Ink.Reset(true);
        while (actions.Count > 0)
        {
            int index = actions.Count - 1;
            var owner = actions[index].Owner;
            actions.RemoveAt(index);
            owner?.Dispose();
        }
        last = double.NegativeInfinity;
        motions.Clear();
        Timeline.Discard();
        while (Active.Count > 0) Active[Active.Count - 1].Cancel();
        Constructions.Clear();
        Fields.Clear();
    }
}
