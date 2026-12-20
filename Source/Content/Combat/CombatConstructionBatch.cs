using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;

namespace Cultiway.Content.Combat;

/// <summary>动作提供姿态和接触候选，场地持有推进权。数值任务不能提交脚步或调用装备。</summary>
internal interface ICombatConstruction
{
    double Clock { get; set; }
    bool Available(double now);
    void CollectFlights(double now);
    float Boundary(float remaining);
    AbilityStep Prepare(float seconds, bool save);
    void Capture();
    void Collect(CombatConstructionBatch batch, double from, double until);
    void Restore();
    void Commit(double at);
    void Publish(double now);
}

/// <summary>场内构造与其他飞行、护面共用确认时间。一次只让整批走到最早触点。</summary>
internal sealed class CombatConstructionBatch : IAbilityPrediction<float>
{
    private readonly List<ICombatConstruction> members = new(), active = new();
    private readonly List<AbilityStep> steps = new();
    private readonly List<(ContactTimeline.Order Order, long Source, int Part, Action Confirm)> contacts = new();
    private float earliest;
    internal int Rewinds { get; private set; }
    internal void Add(ICombatConstruction motion) => members.Add(motion);

    internal void Offer(float fraction, long source, int part, Action confirm,
        ContactTimeline.Order order = ContactTimeline.Order.Contact)
    {
        if (fraction > earliest) return;
        if (fraction < earliest) contacts.Clear();
        earliest = fraction;
        contacts.Add((order, source, part, confirm));
    }

    internal void Advance(ContactTimeline timeline, double now)
    {
        // 已离弦的飞行段也能迫使动作提前取样。新箭从真正离弦的时点开始计时。
        foreach (var motion in members)
            if (motion.Available(now)) motion.CollectFlights(now);
        while (members.Count > 0)
        {
            double clock = now;
            for (int i = members.Count - 1; i >= 0; i--)
            {
                var motion = members[i];
                if (!motion.Available(now)) members.RemoveAt(i);
                else clock = Math.Min(clock, motion.Clock);
            }
            if (clock >= now) break;
            if (timeline.NextTime <= clock)
            {
                timeline.ResolveThrough(clock);
                continue;
            }
            double limit = Math.Min(now, timeline.NextTime);
            active.Clear();
            foreach (var motion in members)
            {
                if (motion.Clock <= clock) active.Add(motion);
                else limit = Math.Min(limit, motion.Clock);
            }
            float step = (float)(limit - clock);
            foreach (var motion in active) step = motion.Boundary(step);
            float advance = AbilityBatch.Predict(this, clock, ref step, out float? hit);
            // 浮点步长还原成双精度后，末端与场地给出的确切时刻对齐。
            double at = advance == (float)(limit - clock) ? limit : Math.Min(clock + advance, limit);
            for (int i = 0; i < active.Count; i++)
            {
                active[i].Clock = at;
                active[i].Commit(at);
            }
            if (!hit.HasValue && at <= clock) throw new InvalidOperationException("构造动作未越过时间边界");
            foreach (var contact in contacts)
                timeline.Schedule(at, contact.Order, contact.Source, contact.Part, contact.Confirm);
            contacts.Clear();
            timeline.ResolveThrough(at);
        }
        for (int i = 0; i < members.Count; i++) members[i].Publish(now);
        active.Clear();
        steps.Clear();
    }

    public float? Sample(double clock, ref float step, out double turn)
    {
        turn = double.PositiveInfinity;
        earliest = 1f;
        contacts.Clear();
        AdvanceSteps(step, true);
        foreach (var motion in active) motion.Capture();
        foreach (var motion in active) motion.Collect(this, clock, clock + step);
        return contacts.Count == 0 ? null : earliest;
    }

    public float Fraction(in float contact) => contact;
    public void Restore(float advance, float? contact)
    {
        Rewinds++;
        foreach (var motion in active) motion.Restore();
    }
    public void Replay(double until, float advance) => AdvanceSteps(advance, false);

    private void AdvanceSteps(float seconds, bool save)
    {
        steps.Clear();
        foreach (var motion in active) steps.Add(motion.Prepare(seconds, save));
        AbilityBatch.Advance(steps, steps.Count >= 2);
    }

    internal void Clear()
    {
        members.Clear();
        active.Clear();
        steps.Clear();
        contacts.Clear();
        Rewinds = 0;
    }
}
