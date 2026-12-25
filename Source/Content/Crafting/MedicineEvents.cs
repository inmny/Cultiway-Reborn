using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>只在本人通过资格、完成自然尝试或受到真实致命伤时查询体内药芯。</summary>
internal static class MedicineEvents
{
    /// <summary>事件持有当事人，不为每个世界或每丸药注册回调。</summary>
    internal static void Attach()
    {
        NaturalAttempt.Sources.Add(static (owner, system) => system == Cultisyses.Xian && owner.HasComponent<ElixirCourse>());
        NaturalAttempt.Prepare += Prepare;
        NaturalAttempt.Settled += Settle;
        ActorExtend.RegisterActionOnFinalDamage(FinalDamageStage.Survival, Preserve);
    }

    /// <summary>按药力换算，外部助力合计仍由进阶规则封顶。</summary>
    private static float Strength(float share) => Math.Min(.5f, share * .035f);

    /// <summary>只读采样。尚未真正使用的辅助不会因查看境界、授予等级而消耗。</summary>
    private static void Prepare(NaturalAttempt turn)
    {
        if (turn.System != Cultisyses.Xian || !turn.Actor.TryGetComponent(out ElixirCourse course)) return;
        var actor = turn.Actor.Base;
        turn.Before = turn.Actor.GetCultisys<Xian>().wakan;
        double now = DoseTrack.Now(actor);
        foreach (var track in course.Tracks)
            for (int i = 0; i < track.Parts.Length; i++)
                if (track.Ready(i, now, EffectMoment.Attempt, actor))
                    turn.Strength += Strength(track.Parts[i].Share);
    }

    /// <summary>按实耗恢复，成功与失败的护持分别计费，不能产生超过原本消耗的灵力。</summary>
    private static void Settle(NaturalAttempt turn, ProgressionResult result)
    {
        var owner = turn.Actor;
        if (turn.System != Cultisyses.Xian || !owner.TryGetComponent(out ElixirCourse course) ||
            !owner.HasCultisys<Xian>() || !owner.Base.isAlive()) return;
        bool success = result.Code is ProgressionResultCode.MinorAdvanced or ProgressionResultCode.MajorAdvanced;
        if (!success && result.Code != ProgressionResultCode.Failed) return;
        float bonus = turn.Used ? Math.Min(.5f, turn.Strength) : 0;
        var outcome = success ? EffectMoment.Success : EffectMoment.Failure;
        double now = DoseTrack.Now(owner.Base);
        float loss = Math.Max(0, turn.Before - owner.GetCultisys<Xian>().wakan);
        float room = loss * .6f;
        foreach (var track in course.Tracks)
        {
            for (int i = 0; i < track.Parts.Length; i++)
            {
                var part = track.Parts[i];
                if (bonus > 0 && track.Ready(i, now, EffectMoment.Attempt, owner.Base))
                {
                    float used = Math.Min(bonus, Strength(part.Share));
                    bonus -= used;
                    track.Commit(i, used);
                    track.NextAt = now;
                }
                if (room <= 0 || !track.Ready(i, now, outcome, owner.Base)) continue;
                float request = Math.Min(room, loss * Strength(part.Share));
                float paid = WakanResourceService.Gain(owner, ref owner.GetCultisys<Xian>(), request);
                if (paid <= 0) continue;
                room -= paid;
                track.Commit(i, paid);
                track.NextAt = now;
            }
        }
        course.Settle(owner);
    }

    /// <summary>只有一枚药芯承担一次致命伤，过强的伤害不会无效扣药。伤害链结束后再收尾。</summary>
    private static void Preserve(ActorExtend owner, BaseSimObject source, ElementComposition elements,
        AttackType type, ref float damage)
    {
        var actor = owner.Base;
        int health = actor.getHealth();
        if (health <= 0 || Mathf.RoundToInt(damage) < health || actor.is_invincible ||
            !owner.TryGetComponent(out ElixirCourse course)) return;
        double now = DoseTrack.Now(actor);
        foreach (var track in course.Tracks)
            for (int i = 0; i < track.Parts.Length; i++)
            {
                if (!track.Ready(i, now, EffectMoment.Lethal, actor)) continue;
                float needed = damage - (health - 1);
                if (needed > track.Parts[i].Share * DosePlan.Capacity) continue;
                damage = health - 1;
                track.Commit(i, needed);
                track.NextAt = now;
                ElixirCourseSystem.Schedule(owner, now);
                return;
            }
    }
}
