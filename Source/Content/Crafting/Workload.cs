using System;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>按日历和真实材料给工序定价。后续仍由装备和法器修改时间及进度。</summary>
internal static class Workload
{
    /// <summary>按一月可投入的完整工次核算工人和工位。实际行动包含在途时间。</summary>
    internal const int MonthlyShifts = WorldCalendar.ShiftsPerMonth;

    /// <summary>按供给、可用容量与预算中的最小值交割。只读数值，可在工作线程处理人口段。</summary>
    internal static int Deliverable(long supply, long room, int shifts, int rate)
    {
        if (supply <= 0 || room <= 0 || shifts <= 0 || rate <= 0) return 0;
        return (int)Math.Min(int.MaxValue, Math.Min(Math.Min(supply, room), (long)shifts * rate));
    }

    /// <summary>一个工次对应的日历天数。行动与批次共用同一折算。</summary>
    internal const double ShiftDays = WorldCalendar.ShiftDays;

    internal static int Throughput(int shifts, int places, int rate) =>
        Deliverable((long)places * MonthlyShifts * rate, int.MaxValue, shifts, rate);

    internal static float WaitSeconds(double due) => (float)(Math.Max(0, due - WorldCalendar.Today) * TimeScales.SecPerDay);

    /// <summary>工序交给制作会话，行动计时器只负责下次检查。</summary>
    internal static void BeginWait(Actor actor, Entity item, float seconds)
    {
        actor.timer_action = Math.Max(.15f, seconds);
        if (item.HasComponent<CraftSession>())
            item.GetComponent<CraftSession>().ready_day = WorldCalendar.Today + Math.Max(0, seconds) / TimeScales.SecPerDay;
    }

    /// <summary>活动人物和归档共用截止日。使用物件上已有的制作记录。</summary>
    internal static double Due(Actor actor)
    {
        foreach (var item in actor.GetExtend().GetItems())
            if (item.TryGetComponent(out CraftSession session) && session.actor_id == actor.id && session.ready_day > 0)
                return session.ready_day;
        return WorldCalendar.Today + Math.Max(0, actor.timer_action) / TimeScales.SecPerDay;
    }

    /// <summary>被观察、服药或重载提早唤醒，继续等待剩余工时。</summary>
    internal static bool Waiting(Actor actor, Entity item)
    {
        if (!item.TryGetComponent(out CraftSession session) || session.ready_day <= 0) return false;
        double remaining = session.ready_day - WorldCalendar.Today;
        if (remaining <= .000001) return false;
        actor.timer_action = WaitSeconds(session.ready_day);
        return true;
    }

    /// <summary>完成作品积累熟练度，收益递减。</summary>
    internal static float Proficiency(Actor actor, string kind)
    {
        actor.data.get("Cultiway.Work.Done." + kind, out int completed, 0);
        return 1 + Math.Min(1, (float)Math.Log(1 + completed) * .18f);
    }

    /// <summary>仅正式提交后计入个人经历。</summary>
    internal static void Complete(Actor actor, string kind)
    {
        string key = "Cultiway.Work.Done." + kind;
        actor.data.get(key, out int count, 0);
        if (actor.TryGetExtend(out var artisan)) ManualTraining.Progress(artisan, PracticeEvent.Make, .8f);
        actor.data.set(key, Math.Min(10000, count + 1));
    }

    /// <summary>用材料实际品阶和份数计算单步世界秒。第一步承担准备时间。</summary>
    internal static float Step(Actor actor, Entity item, int progress, bool forging)
    {
        var batch = item.GetRelations<CraftOccupyingRelation>();
        int quality = 0;
        for (int i = 0; i < batch.Length; i++)
            if (batch[i].item.TryGetComponent(out ItemLevel level)) quality = Math.Max(quality, level);
        float heat = SpiritVeins.WonderField.Strength(actor.current_tile, SpiritVeins.SiteBenefit.Heat);
        return Days(actor,quality,progress,forging,heat)*TimeScales.SecPerDay;
    }

    /// <summary>工坊和随身工序使用同一份材料、熟练度和本地炉火折算。</summary>
    internal static float Days(Actor actor,int quality,int progress,bool forging,float heat)
    {
        float days = forging ? 1.4f : .55f;
        if (progress == 0) days += forging ? 1.6f : .45f;
        float difficulty = 1 + quality * quality / (forging ? 45f : 38f);
        return days * difficulty / (Proficiency(actor, forging ? "forge" : "brew") * (1 + heat * .25f));
    }
}
