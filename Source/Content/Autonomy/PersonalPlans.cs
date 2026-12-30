using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Performance;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Autonomy;

/// <summary>传承筹备当前缺失的第一项。已具备所有条件时才累积让出的机会。</summary>
internal enum FoundingStep { None, Study, Recruit, Site, Found }

/// <summary>各自保留尚未兑现的成长机会。</summary>
internal enum GrowthPath { Xian, Magic, Knight, Research }

/// <summary>一次换工所需的成长事实。从当事人已有进阶规则推导，不另存一份境界。</summary>
internal readonly struct GrowthPreparation
{
    internal readonly ProgressionQuery Next;
    internal readonly float Deficit;
    internal readonly float Support;
    internal bool Preparing => Next.Approaching && Next.Available &&
        Next.Gate.State is not (ProgressionGateState.Blocked or ProgressionGateState.InProgress);
    internal bool Priority => Preparing || Support > 0 && Deficit > 0;

    internal GrowthPreparation(ProgressionQuery next, float deficit, float support)
    {
        Next = next;
        Deficit = Math.Max(0, deficit);
        Support = Next.Available ? support : 0;
    }

    /// <summary>仅在修士换工、主动支付或查看人物时查询。</summary>
    internal static GrowthPreparation Read(ActorExtend owner, in Xian xian)
    {
        float maximum = owner.Base.stats[BaseStatses.MaxWakan.id];
        if (maximum <= 0) return default;
        var next = Cultisyses.Xian.QueryProgression(owner);
        var help = OpportunityWorld.Current.PracticeSupport(owner);
        return new GrowthPreparation(next, maximum - xian.wakan, help?.Affinity(owner, FortuneUse.Practice) ?? 0);
    }

    /// <summary>只约束可以推迟的生产，不改变战斗、伤病、挑战的实际可用资源。</summary>
    internal static float Discretionary(ActorExtend owner, in Xian xian) =>
        Read(owner, xian).Preparing ? 0 : xian.wakan;
}

/// <summary>本次入场以来的事实。稳定意愿和未兑现的机会随原版人物存读。</summary>
internal sealed class PersonalPlan
{
    /// <summary>传承的下一步。</summary>
    internal FoundingStep Founding;
    /// <summary>本轮入场后的自然换工次数。</summary>
    internal int Turn = int.MinValue;
    /// <summary>同一次竞争中的活动共用一次本地成本估计。</summary>
    internal WorkPeriod Period;
    /// <summary>离屏人物下次需要完整评估的本地时刻。库存变化会提前唤醒。</summary>
    internal double Reconsider;
    /// <summary>预约只催促重新竞争。出行、在制工作和控制权仍在原调度器。</summary>
    internal double ReviewDay = double.PositiveInfinity;
    /// <summary>一次自由交接尝试失败后，等待下一班而非每个行为拍重试。</summary>
    internal double Retry;
    /// <summary>到期意图一直有效到成功评估、取消或离场。忙碌期间只等一次安全交接。</summary>
    internal bool Pending;
    /// <summary>原版工作刚接单时保护第一道工序，避免空任务被同班再次派单。</summary>
    internal double AssignedUntil;
    /// <summary>下一次日常岗位检查。当外部事件提前唤醒时仍沿用原日历相位。</summary>
    internal double RoutineDay = double.PositiveInfinity;
    internal bool Waiting(double now) => now >= Retry && (now >= ReviewDay || now >= RoutineDay || TrainingDue || StudyWait >= 4);
    /// <summary>只记录尚在关注的来源，不保留场景地块或人物引用。附近余额本轮必复查。</summary>
    internal Libraries.CultivationResourceAsset Interest;

    /// <summary>最近一次计划的岗位和效用，用于定向调查和避免反复选择同一份长工。</summary>
    internal string RecentJob;
    /// <summary>同一工作近期连续尝试的次数。</summary>
    internal int Repeats;
    private static readonly string[] Keys = { "Cultiway.AI.TrainingWait", "Cultiway.AI.MagicWait",
        "Cultiway.AI.KnightWait", "Cultiway.AI.ResearchWait" };
    /// <summary>待办第一次可行的日历日。用加一编码保留第零天。</summary>
    private readonly int[] waitingSince = new int[Keys.Length];
    private static readonly string[] Dates = Array.ConvertAll(Keys, key => key + ".Day");
    private int offered;

    /// <summary>等待每满一个月上升一级。当天多次选工作不会增加权重。</summary>
    private int Wait(int index)
    {
        int first = waitingSince[index];
        return first == 0 ? 0 : Math.Min(6, Math.Max(0, (1 + (int)WorldCalendar.Today - first) / TimeScales.DaysPerMonth));
    }

    /// <summary>长期没能修炼的人可在保留轮次参加目标竞争。</summary>
    internal bool TrainingDue => Wait((int)GrowthPath.Xian) >= 4 ||
        Wait((int)GrowthPath.Magic) >= 4 || Wait((int)GrowthPath.Knight) >= 4;
    internal int StudyWait => Wait((int)GrowthPath.Research);

    /// <summary>每个可行目标独立参选。越接近突破，越值得连续完成。</summary>
    internal void OfferTraining(ref WorkChoice choice, GrowthPath path, string job, float ratio, int value, bool train, GrowthPreparation preparation = default, bool overdue = false)
    {
        if (string.IsNullOrEmpty(job) || value < 0) return;
        int index = (int)path;
        offered |= 1 << index;
        int wait = Wait(index);
        int finish = (int)(Math.Max(0, Math.Min(1, (ratio - .6f) / .4f)) * 32);
        if (!train && wait < 2 && finish < 16 && !preparation.Priority) return;
        value += (int)(preparation.Support * 24) - Period.Cost(TimeScales.DaysPerMonth);
        choice.Offer(job, value + (train ? 10 : -6) + wait * 6 + finish,
            preparation.Preparing || overdue || wait >= 4 || finish >= 28 ? WorkTier.Goal : WorkTier.Routine);
    }

    /// <summary>只累计确实能做的工作，选中尚未获得收益时继续保留。</summary>
    internal void FinishRound(Actor actor, bool research)
    {
        if (research) offered |= 1 << (int)GrowthPath.Research;
        for (int i = 0; i < waitingSince.Length; i++)
            if ((offered & (1 << i)) != 0 && waitingSince[i] == 0)
                actor.data.set(Dates[i], waitingSince[i] = 1 + (int)WorldCalendar.Today);
        offered = 0;
    }

    /// <summary>清偿对应体系的等待，其他目标继续排队。</summary>
    internal void Advanced(Actor actor, GrowthPath path)
    {
        int i = (int)path;
        if (waitingSince[i] == 0) return;
        waitingSince[i] = 0;
        actor.data.set(Dates[i], 0);
    }

    /// <summary>最近一轮到期评价的结果。</summary>
    internal WorkPriorities Priorities;

    /// <summary>只在主线程读取人物状态。</summary>
    internal WorkNeeds Snapshot(ActorExtend owner)
    {
        var actor = owner.Base;
        float ratio = owner.TryGetComponent(out Xian xian)
            ? xian.wakan / Math.Max(1, actor.stats[BaseStatses.MaxWakan.id]) : 1;
        return new WorkNeeds(actor.id, ratio, actor.hasTrait(ActorTraits.Cultivator.id),
            actor.data.health < actor.getMaxHealth() * .5f, actor.city != null && actor.current_tile?.zone?.city != actor.city, Passed);
    }
    /// <summary>已让给其他事务的可行次数。</summary>
    internal int Passed;
    /// <summary>是否已具备独立开宗的意愿。</summary>
    internal bool WantsSect;
    /// <summary>下一次可重用选址结果的截止时刻。</summary>
    internal double SiteUntil;
    /// <summary>上次评估所在区域。</summary>
    internal TileZone Zone;
    /// <summary>选择是否继续开宗，社会关系变化可令原本无意开宗的散修改变主意。</summary>
    internal void Consider(ActorExtend owner, double now)
    {
        Actor actor = owner.Base;
        var old = Founding;
        Founding = FoundingStep.None;
        if (owner.sect != null)
        {
            if (WantsSect) actor.data.set(Desire, false);
            WantsSect = false;
            SetPassed(actor, 0);
            return;
        }
        if (!GeneralSettings.EnableSectSystems || !GeneralSettings.EnableCultibookSystems ||
            !owner.TryGetComponent(out Xian xian) || xian.CurrLevel < XianLevels.Yuanying) return;
        bool apprentice = SectRules.HasAvailableFounderApprentice(owner);
        if (!WantsSect && (apprentice || actor.hasTrait(ActorTraits.OpenSource) || actor.id % 4 == 0))
        {
            WantsSect = true;
            actor.data.set(Desire, true);
            HistoryFacts.Membership(actor, "FoundingPlan");
            Testing.SimulationLab.Active?.Session.Record("ai.founding.intent", actor.id);
        }
        if (!WantsSect) return;
        if (owner.GetMainCultibook() == null) Founding = FoundingStep.Study;
        else if (!apprentice) Founding = FoundingStep.Recruit;
        else if (Zone == actor.current_tile?.zone && now < SiteUntil && old is FoundingStep.Site or FoundingStep.Found)
            Founding = old;
        else
        {
            Zone = actor.current_tile?.zone;
            Founding = SectRules.CanFoundSect(owner) ? FoundingStep.Found : FoundingStep.Site;
            SiteUntil = now + (Founding == FoundingStep.Found ? 8 : 45);
        }
        if (Founding != FoundingStep.Found) SetPassed(actor, 0);
        if (old != Founding) Testing.SimulationLab.Active?.Session.Record("ai.founding." + Founding, actor.id);
    }

    /// <summary>意愿保存在原版人物的自定义数据中。</summary>
    private const string Desire = "Cultiway.AI.FoundSect";
    /// <summary>只在计数变化时写回。</summary>
    private const string Missed = "Cultiway.AI.Passed";
    /// <summary>读档与跨界时重新绑定。</summary>
    internal PersonalPlan(Actor actor)
    {
        actor.data.get(Desire, out WantsSect, false);
        actor.data.get(Missed, out Passed, 0);
        for (int i = 0; i < Keys.Length; i++) actor.data.get(Dates[i], out waitingSince[i], 0);
        Priorities = Snapshot(actor.GetExtend()).Evaluate();
    }

    /// <summary>实际让出机会或完成计划后更新。</summary>
    internal void SetPassed(Actor actor, int count)
    {
        if (count == Passed) return;
        Passed = count;
        actor.data.set(Missed, count);
        Priorities = Snapshot(actor.GetExtend()).Evaluate();
    }
}

/// <summary>主世界只保留已参与决策的生灵。按库存变化或到期时间更新事实。</summary>
internal sealed partial class PersonalPlans : BaseSystem
{
    /// <summary>主图入口，洞天各自持有队列。</summary>
    internal static readonly PersonalPlans Main = new();
    /// <summary>主世界活动只按日历日预约，改日长时无需重排，战斗仍使用独立秒钟。</summary>
    internal readonly DecisionSpace Space = new();
    /// <summary>执行与重估分别排期。两类通知使用同一套有序去重、取消和换图规则。</summary>
    private readonly DecisionSpace available = new();
    /// <summary>按稳定人物号绑定。</summary>
    private readonly Dictionary<long, PersonalPlan> records = new();

    /// <summary>绑定真实库存事件和换图边界。</summary>
    internal void Attach()
    {
        Core.Pathfinding.PathRequest.ExposureFor = SettlementWatch.Route;
        InventoryLifecycle.RegisterAfterItemAdded(InventoryChanged);
        InventoryLifecycle.RegisterAfterItemAdded((inventory, item) =>
        {
            if (inventory is ActorExtend owner) Testing.SimulationLab.Active?.Received(item, owner.Base);
        });
        InventoryLifecycle.RegisterAfterItemExtracted(InventoryChanged);
        MainWorldActorTasks.Instance.Departed += Depart;
        ModClass.I.WorldSaves.WorldCleared += ClearWorld;
        ModClass.I.WorldSaves.ActorRestored += PopulationRegister.RestoreVisit;
        ModClass.I.GeneralLogicSystems.Add(this);
    }

    /// <summary>已入场的人物才需要提前唤醒。</summary>
    private void InventoryChanged(IHasInventory inventory, Entity item)
    {
        if (inventory is ActorExtend owner && owner.Base?.data != null && records.TryGetValue(owner.Base.id, out var plan))
        {
            plan.Reconsider = 0;
            Space.Schedule(owner.Base.id, WorldCalendar.Today);
            Prompt(owner.Base, plan);
        }
    }

    /// <summary>离屏只推迟昂贵的工作评估。紧急响应、履约、已就绪的长期目标不等待。</summary>
    internal bool Deferred(Actor actor) => records.TryGetValue(actor.id, out var plan) &&
        plan.Founding != FoundingStep.Found && plan.Reconsider > WorldCalendar.Today && !plan.Waiting(WorldCalendar.Today);

    /// <summary>由真实的自由决策入口检查，无需轮询人物的任务是否刚好为空。</summary>
    internal bool Waiting(Actor actor, out PersonalPlan plan)
    {
        if (!records.TryGetValue(actor.id, out plan)) return false;
        double today = WorldCalendar.Today;
        if (today < plan.Retry) return false;
        if (plan.Waiting(today)) return true;
        if (plan.Interest == null || !CultivationField.Nearby(actor.current_tile, plan.Interest)) return false;
        Testing.SimulationLab.Active?.Session.Add("ecology.awaken");
        return true;
    }

    /// <summary>在安全的工作边界更新目标。</summary>
    internal PersonalPlan Get(ActorExtend owner)
    {
        long id = owner.Base.id;
        if (!records.TryGetValue(id, out var plan)) records[id] = plan = new PersonalPlan(owner.Base);
        double now = SimulationTime.DiagnosticTime;
        plan.Consider(owner, now);
        // 在途工作和受击由原版照常更新。离屏只降低下轮长期目标评估频率。
        double days = LabourGroup.Detail(owner.Base, true) == DecisionDetail.Scheduled ? 20 : 10;
        days += id % 31 / 6d;
        if (owner.TryGetComponent(out Xian student))
        {
            var appointment = new TrainingPlan(owner.Base, student.CurrLevel, GrowthOutlook.Read(owner));
            appointment.Enroll(owner.Base);
            var source = owner.GetMainCultibook()?.GetCultivateMethod()?.EnvironmentRule?.Resource;
            plan.Interest = source?.Local == null ? null : source;
            plan.ReviewDay = appointment.ReviewDay;
            // 已到期只等自然交接，不能每班重做全量评估。将来到期的事件才需要提前叫醒。
            double until = plan.ReviewDay - WorldCalendar.Today;
            if (until > 0) days = Math.Min(days, until);
        }
        // 城内普通居民每月有一次错峰复核。已被占用时不额外调用原版 AI。
        if (owner.Base.city != null && owner.Base.asset.civ && double.IsPositiveInfinity(plan.RoutineDay))
            plan.RoutineDay = NextRound(id, WorldCalendar.Today);
        Space.Schedule(id, Math.Min(WorldCalendar.Today + days, plan.RoutineDay > WorldCalendar.Today ?
            plan.RoutineDay : double.PositiveInfinity));
        return plan;
    }

    /// <summary>绝对日期避免把延迟累加到下次检查，每人每月一个相位。</summary>
    internal static double NextRound(long actor, double today)
    {
        double period = WorldCalendar.ShiftDays * WorldCalendar.ShiftsPerMonth;
        double phase = ((actor * 633) & 1023) * (period / 1024);
        return (Math.Floor((today - phase) / period) + 1) * period + phase;
    }

    /// <summary>任务在同一班内已经开始时，不会重复取得新机会。</summary>
    internal void Accepted(Actor actor, PersonalPlan plan)
    {
        double now = WorldCalendar.Today;
        plan.Pending = false;
        plan.AssignedUntil = now + WorldCalendar.ShiftDays;
        plan.RoutineDay = NextRound(actor.id, now);
        available.Remove(actor.id);
        Space.Schedule(actor.id, plan.RoutineDay);
    }

    /// <summary>完成动作与库存变化只发通知。主线程稍后复查人、任务、危险和承诺。</summary>
    private void Prompt(Actor actor, PersonalPlan plan)
    {
        double now = WorldCalendar.Today;
        if (now < plan.AssignedUntil || !plan.Pending && !plan.Waiting(now)) return;
        plan.Pending = true;
        available.Schedule(actor.id, Math.Max(now, plan.Retry));
    }

    /// <summary>在实际动作边界唤醒，避免每个动作都重做完整的工作选择。</summary>
    internal void Completed(Actor actor)
    {
        if (!WorkClock.Finished(actor)) return;
        if (records.TryGetValue(actor.id, out var plan)) Prompt(actor, plan);
        else if (actor.city != null && actor.isAdult() && actor.isSapient())
            Space.Enroll(actor.id, WorldCalendar.Today);
    }

    /// <summary>不等待原版 make_decision。忙碌时保留意图，在安全交接点或下一次日历检查继续。</summary>
    private void Dispatch(double today)
    {
        for (int i = 0; i < batch.Inputs.Length && available.Take(today, out long id); i++)
        {
            if (!records.TryGetValue(id, out var plan) || !plan.Pending) continue;
            var actor = World.world.units.get(id);
            if (actor?.data == null || !actor.isAlive() || ModClass.I.SubWorldManager?.IsAway(actor) == true)
            {
                plan.Pending = false;
                continue;
            }
            if (today < plan.Retry || today < plan.AssignedUntil)
            {
                available.Schedule(id, Math.Max(plan.Retry, plan.AssignedUntil));
                continue;
            }
            if (!WorkClock.Finished(actor))
            {
                Testing.SimulationLab.Active?.Session.Add("activity.inProgress");
                continue;
            }
            plan.Pending = false;
            if (!DailyWork.TryAppointment(actor) && plan.Waiting(today))
            {
                plan.Pending = true;
                available.Schedule(id, today + WorldCalendar.ShiftDays);
            }
        }
    }

    /// <summary>每轮复用同一批缓冲，避免按人物申请任务。</summary>
    private readonly WorkBatch batch = new(128);
    /// <summary>复用同批到期人物，只取有未完成随身进度的成员。</summary>
    private readonly RefinementBatch refinement = new(128);

    /// <summary>每次只推进一小批到期人物，保留未到期的计划。</summary>
    protected override void OnUpdateGroup()
    {
        double now = SimulationTime.DiagnosticTime;
        ResidentActivity.Tick(World.world.getCurWorldTime());
        SupplyOrders.Expire(now);
        int count = 0;
        double today = WorldCalendar.Today;
        int generation = Space.Generation;
        for (int i = 0; i < batch.Inputs.Length && Space.Take(today, out long id); i++)
        {
            var actor = World.world.units.get(id);
            if (actor == null || !actor.isAlive() || !actor.TryGetExtend(out var owner) ||
                ModClass.I.SubWorldManager?.TryGetVisitor(id, out _, out _) == true)
            {
                records.Remove(id);
                continue;
            }
            if (!ControllableUnit.isControllingUnit(actor) &&
                !Core.ControlledTasks.ControlledTaskOrderService.TryGetActiveOrderId(id, out _))
                Medicine.TryUse(owner, actor.ai.job?.id);
            var plan = Get(owner);
            if (plan.ReviewDay <= WorldCalendar.Today)
                Testing.SimulationLab.Active?.Session.Add("activity.due");
            refinement.Add(owner);
            batch.Inputs[count++] = plan.Snapshot(owner);
        }
        if (count == 0) { Dispatch(today); return; }
        refinement.Finish(today);
        bool parallel = batch.Evaluate(count, true);
        if (generation != Space.Generation) return;
        for (int i = 0; i < count; i++)
        {
            long id = batch.Inputs[i].Actor;
            if (!records.TryGetValue(id, out var plan)) continue;
            plan.Priorities = batch.Results[i];
            var actor = World.world.units.get(id);
            if (actor != null && (plan.Pending || plan.Waiting(today) || plan.Interest != null && Waiting(actor, out _)))
            {
                plan.Pending = true;
                Prompt(actor, plan);
            }
        }
        Dispatch(today);
        Testing.SimulationLab.Active?.Session.Add(parallel ? "ai.parallel" : "ai.local", count);
    }

    /// <summary>上一次清偿后立即撤回过期的通知，不重复向同一人派已完成的工量。</summary>
    internal void Reschedule(Actor actor, double next)
    {
        if (!records.TryGetValue(actor.id, out var plan)) return;
        plan.ReviewDay = next;
        if (!plan.Waiting(WorldCalendar.Today))
        {
            plan.Pending = false;
            available.Remove(actor.id);
        }
        if (next > WorldCalendar.Today && !double.IsInfinity(next))
            Space.Schedule(actor.id, next);
    }

    /// <summary>正式收益回执不会为未入场人物创建计划。</summary>
    internal void Advanced(Actor actor, GrowthPath path)
    {
        if (records.TryGetValue(actor.id, out var plan)) plan.Advanced(actor, path);
    }

    /// <summary>人员离场时意愿随原人物保留，当前工作预留归还本地。</summary>
    internal void Depart(long id)
    {
        var actor = World.world?.units?.get(id);
        if (actor != null)
        {
            ResidentActivity.Wake(actor);
            WorkClock.Depart(actor);
        }
        records.Remove(id);
        Space.Remove(id);
        available.Remove(id);
        SupplyOrders.Cancel(id);
    }

    /// <summary>世界卸载后不得沿用旧人物和位置。</summary>
    private void ClearWorld()
    {
        PopulationRegister.Clear();
        SupplyOrders.Clear();
        Space.Clear();
        available.Clear();
        records.Clear();
    }
}
