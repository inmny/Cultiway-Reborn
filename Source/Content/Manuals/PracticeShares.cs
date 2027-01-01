using System;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>从一笔已经取到的资源中分出附文所用份额。余额和代价归本人。</summary>
internal static partial class PracticeShares
{
    /// <summary>主图与小世界都以本地已提交的时间为准。</summary>
    internal static double Today(ActorExtend owner) =>
        WorldCalendar.DayAt(ModClass.I.SubWorldManager.TimeOf(owner.Base));

    /// <summary>人物交接后换算日历原点，不跨界结算两次。</summary>
    internal static void Shift(ActorExtend owner, double delta)
    {
        if (!owner.HasComponent<PracticeReserve>()) return;
        owner.GetComponent<PracticeReserve>().Day += delta;
    }

    /// <summary>只读查看当日的余额。存档、面板和回到现场沿用同一算法。</summary>
    internal static PracticeReserve? Read(ActorExtend owner) =>
        owner.TryGetComponent(out PracticeReserve stored) ? stored.At(Today(owner)) : null;

    /// <summary>仅从本次实际运转的一本书取附文。回退吐纳和重复作用都不能再分一次。</summary>
    internal static float Assign(ActorExtend actor, CultibookAsset book, CultivationResourceAsset source,
        float income, float maximum)
    {
        if (book?.Clause is not { } clause || !(income > 0) || !float.IsFinite(income) ||
            !GeneralSettings.EnableCultibookSystems || clause.Source != (source.Origin ?? source).id ||
            !actor.TryGetComponent(out ActorCultibookState state) || state.MainCultibook?.Pattern == null ||
            !new ManualFlow(actor, state.MainCultibook, state, book).IncludesClause) return 0;
        double today = Today(actor);
        var balance = actor.TryGetComponent(out PracticeReserve stored) ? stored.At(today) :
            new PracticeReserve { Day = today };
        float offered = clause.Offer(income, balance);
        if (!(offered > 0)) return 0;
        float accepted;
        switch (clause.Use)
        {
            case PracticeUse.Guard:
                accepted = Math.Min(offered, (float)(maximum * .2 - balance.Guard - balance.Pending));
                if (accepted <= 0) return 0;
                balance.Pending += accepted;
                break;
            case PracticeUse.Charge:
                accepted = Crafting.InscribedDevices.Contribute(actor, offered);
                if (accepted <= 0) return 0;
                balance.Delivered += accepted;
                break;
            default: return 0;
        }
        balance.Burden = Math.Min(100, balance.Burden + accepted * clause.Residue);
        actor.GetOrAddComponent<PracticeReserve>() = balance;
        ResultArt.Show(PracticeArt.Intake(clause), actor.Base);
        return accepted;
    }

    /// <summary>只在正式防护阶段花掉已经炼成的份额，合并上限交给原护体阶段。</summary>
    internal static float Protect(ActorExtend owner, float limit)
    {
        if (limit <= 0 || !owner.TryGetComponent(out PracticeReserve stored)) return 0;
        var balance = stored.At(Today(owner));
        float paid = (float)Math.Floor(Math.Min(limit, balance.Guard));
        balance.Guard = Math.Max(0, balance.Guard - paid);
        owner.GetComponent<PracticeReserve>() = balance;
        if (paid > 0) ResultArt.Show(PracticeArt.Guard, owner.Base);
        return paid;
    }
}

/// <summary>只合并已经到期的随身加工，工作线程不接触人物和库存。</summary>
internal sealed class RefinementBatch(int capacity)
{
    /// <summary>主线程按决策顺序冻结的余额。</summary>
    internal readonly PracticeReserve[] Inputs = new PracticeReserve[capacity];
    /// <summary>各输入位的独立结果。</summary>
    internal readonly PracticeReserve[] Results = new PracticeReserve[capacity];
    /// <summary>仅供游戏线程交还时复核。</summary>
    private readonly long[] owners = new long[capacity];
    /// <summary>当前批次的有效输入数。</summary>
    private int count;

    /// <summary>只对有未完进度的个人取值。</summary>
    internal void Add(ActorExtend owner)
    {
        if (!owner.TryGetComponent(out PracticeReserve value) || value.Pending <= 0 && value.Raw <= 0 && value.Unsettled <= 0 && value.Lot.Count == 0 && value.Stomach <= 0 && value.Burden <= 0) return;
        owners[count] = owner.Base.id;
        Inputs[count++] = value;
    }

    /// <summary>固定分片，线程池忙时使用相同的本地运算。</summary>
    internal void Evaluate(int length, double today, int lanes) =>
        PersonBatch.Compute(length, 16, lanes, (start, end) =>
        {
            for (int i = start; i < end; i++) Results[i] = Inputs[i].At(today);
        });

    /// <summary>同一主图决策步内同步收回，忽略已经离场或余额变动的人。</summary>
    internal void Finish(double today)
    {
        int length = count;
        count = 0;
        if (length == 0) return;
        Evaluate(length, today, length < 32 ? 1 : Environment.ProcessorCount);
        for (int i = 0; i < length; i++)
        {
            var actor = World.world.units.get(owners[i]);
            if (actor == null || !actor.isAlive() || ModClass.I.SubWorldManager.IsAway(actor) ||
                !actor.TryGetExtend(out var owner) || !owner.TryGetComponent(out PracticeReserve current) ||
                !current.Matches(in Inputs[i])) continue;
            owner.GetComponent<PracticeReserve>() = Results[i];
            if (Results[i].Lot is { Count: > 0, Days: <= 0 }) PracticeShares.CompleteLot(owner);
        }
    }
}
