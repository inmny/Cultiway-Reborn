using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Crafting;

/// <summary>运功炼化、强行催发、压制或排出。未主动处理时按原有时钟吸收。</summary>
public enum RefiningMode { Meditate, Force, Hold, Expel }

/// <summary>每次只处理一丸，改变余量的时间和风险，绝不复制已消耗份额。</summary>
public static class Refining
{
    /// <summary>当前药渣按个人时间代谢。</summary>
    public static float Waste(Actor actor) => DoseTrack.Residue(actor, DoseTrack.Waste);

    /// <summary>选出最值得先处理的一丸，危急时优先催动疗伤，药性冲突时优先排浊。</summary>
    internal static void Consider(ActorExtend owner)
    {
        if (!owner.TryGetComponent(out ElixirCourse course)) return;
        bool danger = owner.Base.getHealthRatio() < .3f;
        foreach (var track in course.Tracks)
        {
            if (danger && Remaining(track, DoseAction.Health) && Try(owner, RefiningMode.Force, track.Formula)) return;
            if (track.Interaction < -.2f && track.Impurity >= .25f && Try(owner, RefiningMode.Expel, track.Formula)) return;
        }
    }

    /// <summary>只检查尚未释放的实际作用。</summary>
    private static bool Remaining(DoseTrack track, DoseAction action)
    {
        for (int i = 0; i < track.Parts.Length; i++)
            if (track.Parts[i].Action == action && track.Parts[i].Moment == EffectMoment.Timed &&
                track.Progress[i].Done < track.Parts[i].Count) return true;
        return false;
    }

    /// <summary>选项与执行共用定时余量，压制有上限。</summary>
    internal static bool Available(ActorExtend owner, DoseTrack track, RefiningMode mode, out double last)
    {
        double now = DoseTrack.Now(owner.Base);
        last = 0;
        for (int i = 0; i < track.Parts.Length; i++)
        {
            var part = track.Parts[i];
            if (part.Moment == EffectMoment.Timed && track.Progress[i].Done < part.Count)
                last = Math.Max(last, track.Since + part.Start + part.Count - 1 - now - track.Acceleration);
        }
        if (mode != RefiningMode.Expel && last <= 0) return false;
        return now - track.WorkedAt >= .25 && (mode != RefiningMode.Hold || track.Acceleration > -5) &&
            (mode != RefiningMode.Meditate || owner.HasCultisys<Xian>());
    }

    /// <summary>催动和运功只能提前定时层，不能提前领取遇险、冲关或封存原术。</summary>
    public static bool Try(ActorExtend owner, RefiningMode mode, string formula = null, float elapsed = 1)
    {
        if (owner?.Base?.data == null || !owner.Base.isAlive() || !owner.TryGetComponent(out ElixirCourse course) ||
            !(elapsed > 0 && elapsed <= float.MaxValue)) return false;
        double now = DoseTrack.Now(owner.Base);
        foreach (var track in course.Tracks)
        {
            if (formula != null && formula != track.Formula) continue;
            if (!Available(owner, track, mode, out double last)) continue;
            switch (mode)
            {
                case RefiningMode.Expel:
                    for (int i = 0; i < track.Parts.Length; i++) track.Progress[i].Done = track.Parts[i].Count;
                    // 排出只放弃余量，不清除已经积累的药渣。
                    track.Impurity = 0;
                    break;
                case RefiningMode.Hold:
                    track.Acceleration = Math.Max(-5, track.Acceleration - 2);
                    break;
                case RefiningMode.Meditate:
                    track.Acceleration += Math.Min(last, elapsed * .75);
                    break;
                case RefiningMode.Force:
                    track.Acceleration += last;
                    track.Impurity = Math.Min(1, track.Impurity + .3f);
                    DoseTrack.Store(owner.Base, DoseTrack.Waste, Waste(owner.Base) + .3f);
                    break;
                default: return false;
            }
            track.WorkedAt = now;
            track.NextAt = now;
            course.Settle(owner);
            if (owner.Base.isAlive() && !ModClass.I.SubWorldManager.IsAway(owner.Base))
                Core.Visuals.ActorActions.ActorActions.Play(owner.Base,
                    mode == RefiningMode.Force ? Core.Visuals.ActorActions.ActorActionId.Channel :
                    Core.Visuals.ActorActions.ActorActionId.Meditate, Core.Visuals.ActorActions.ActorActionSource.Activity,
                    duration: .45f);
            return true;
        }
        return false;
    }
}
