using Cultiway.Utils.Extension;
using System;
using System.Collections.Generic;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Content.Components;

namespace Cultiway.Content.Testing;

public sealed partial class SimulationLab
{
    /// <summary>仅实验跟踪从选址到首笔实收。弱引用不延长人物寿命，复用对象时重新核对身份。</summary>
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Actor, Arrival> trips = new();

    private sealed class Arrival
    {
        internal long Owner;
        internal double Started;
        internal bool Waiting, Reached, Reserved;
        internal string Offer;
    }

    /// <summary>只将同一人物下一份同岗位行程归于本次预约。自然重新选岗会撤销未到岗标记。</summary>
    internal void Booking(Actor unit, string offer)
    {
        if (!trips.TryGetValue(unit, out var visit))
        {
            if (offer == null) return;
            visit = trips.GetValue(unit, static _ => new Arrival());
        }
        if (visit.Owner != unit.id) visit.Waiting = false;
        visit.Owner = unit.id;
        visit.Offer = offer;
    }

    /// <summary>实际开始选址才登记。任务重选不会将上次路程计入新的工作。</summary>
    internal void DepartForWork(Actor unit)
    {
        var visit = trips.GetValue(unit, static _ => new Arrival());
        if (visit.Owner == unit.id && visit.Waiting)
            Session.Add(visit.Reached ? "training.replacedAtSite" : "training.replacedOnWay");
        visit.Reserved = visit.Owner == unit.id && visit.Offer != null && visit.Offer == unit.ai.job?.id;
        visit.Offer = null;
        if (visit.Reserved) Session.Add("activity.depart");
        visit.Owner = unit.id;
        visit.Started = WorldCalendar.Today;
        visit.Waiting = true;
        visit.Reached = false;
        Session.Add("training.depart");
        if (unit.asset.civ && unit.TryReadExtend(out var owner) && owner.TryGetComponent(out Xian current))
            Session.Add("activity.starts." + current.CurrLevel);
    }

    /// <summary>抵达与实际收入各记录一次，便于分离准备耗时。</summary>
    internal void ArriveAtWork(Actor unit, bool paid = false)
    {
        if (!trips.TryGetValue(unit, out var visit) || visit.Owner != unit.id || !visit.Waiting) return;
        double elapsed = Math.Max(0, WorldCalendar.Today - visit.Started);
        if (!visit.Reached)
        {
            visit.Reached = true;
            if (visit.Reserved) Session.Add("activity.arrive");
            Session.Add("training.arrive");
            Session.Add("training.approach", elapsed);
        }
        if (!paid) return;
        visit.Waiting = false;
        if (visit.Reserved) Session.Add("activity.first");
        Session.Add("training.first");
        if (unit.asset.civ && unit.TryReadExtend(out var owner) && owner.TryGetComponent(out Xian current))
            Session.Add("activity.receipts." + current.CurrLevel);
        Session.Add("training.latency", elapsed);
    }

    /// <summary>只在实验期间按真实到岗日数记账。按功法归组，不逐居民保留流水。</summary>
    internal void PracticeTime(ActorExtend actor, CultivateMethodAsset used, double days, float gained, CultibookAsset operated)
    {
        if (days <= 0 || !actor.Base.asset.civ) return;
        var main = actor.GetMainCultibook()?.GetCultivateMethod();
        string kind = main == null ? "untrained" : operated != null && operated != actor.GetMainCultibook() ? "aid" : used == main ? "main" :
            used == CultivateMethods.Standard ? "basic" : "aid";
        Session.Add("training.days." + kind, days);
        Session.Add("training.stage." + actor.GetCultisys<Xian>().CurrLevel, days);
        Session.Add("training.used." + used.id, days);
        Session.Add("training.earned." + used.id, gained);
        if (main != null) Session.Add("training.plan." + main.id + "." + kind, days);
        if (gained <= 0) Session.Add("training.empty", days);
        else
        {
            ArriveAtWork(actor.Base, true);
            Session.Add("training.productive." + kind, days);
            Session.Add("training.income." + kind, gained);
        }
    }

    /// <summary>起课只计一次。授课人和书分别记录，避免将课次当成学员人数。</summary>
    internal void RecordLesson(long town, long teacher, string book, bool first)
    {
        Session.Add("lesson.paid");
        if (!first) return;
        Session.Add($"lesson.teacher.{town}.{teacher}");
        Session.Add($"lesson.text.{town}.{book ?? "none"}");
    }

    private readonly Dictionary<long, double> fractions = new();

    /// <summary>只对正在吸收的地块补足实验供给。按固定本底提高供应下限，避免每次结算复利放大。</summary>
    internal void Supply(Actor actor, CultivationResourceAsset resource)
    {
        float factor = rules.Resolve("supply", actor);
        if (factor == 1) return;
        int id = actor.current_tile.tile_id;
        float minimum = (factor - 1) * 100;
        float supplied;
        if (resource == CultivationResources.WorldWakan)
            supplied = WorldWakanService.AddClean(id, Math.Max(0, minimum - WorldWakanService.GetClean(id)));
        else if (resource == CultivationResources.TileDirtyWakan)
            supplied = WorldWakanService.AddDirty(id, Math.Max(0, minimum - WorldWakanService.GetDirty(id)));
        else return;
        Session.Add("supply.added", supplied);
    }

    /// <summary>汇总实收，分开报告请求为零和有请求但未取得资源的情况。</summary>
    internal void Settled(ActorExtend practitioner, CultivationResourceAsset resource, float available,
        float requested, CultivationSettlementResult result)
    {
        Actor actor = practitioner.Base;
        float before = practitioner.GetCultisys<Xian>().wakan - result.WakanGained;
        bool full = before >= actor.stats[BaseStatses.MaxWakan.id];
        Session.Add("meditation.requested", requested);
        Session.Add("meditation.spent", result.ResourceSpent);
        Session.Add("meditation.gained", result.WakanGained);
        Session.Record(result.WakanGained > 0 ? "meditation.effective" :
            full ? "meditation.noDemand" : available <= 0 ? "meditation.dry" : "meditation.empty", actor.id, amount: result.WakanGained);
        if (!actor.asset.civ) return;
        Session.Add("resident.gained", result.WakanGained);
        if (resource != CultivationResources.WorldWakan) return;
        Session.Add("resident.settlements");
        Session.Add("resident.clean", result.WakanGained);
        if (!full && available <= 0) Session.Add("resident.dry");
    }

    /// <summary>定时修炼每增加一次都重新走原本的资格与支付，保留小数余量。</summary>
    internal int Periods(Actor actor)
    {
        float factor = rules.Resolve("period", actor);
        if (factor == 1) return 1;
        fractions.TryGetValue(actor.id, out double pending);
        double count = pending + factor;
        fractions[actor.id] = count - (int)count;
        return (int)count;
    }
}
