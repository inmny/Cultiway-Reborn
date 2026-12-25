using System;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Testing;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>会进入个人档案的用途编号，新增项只向后追加。</summary>
public enum FortuneUse { Practice = 1, Breakthrough, Study, Craft, Defense, Survival, Contest, Blood, Growth, Discovery, Blessing, Inherit, Reaction }

/// <summary>一次正式机会的主线程上下文。只读检查不会取号。线程只接收 FortuneSample。</summary>
public readonly struct Fortune
{
    private readonly FortuneWorld world;
    private readonly FortuneWorld.Pool land, organization, sky;
    private readonly ActorExtend owner;
    private readonly Qiyun personal;
    private readonly long person, space;
    private readonly float price, allowed;
    private readonly FortuneUse use;
    private readonly OpportunityWorld.Destiny patron;
    private readonly FortuneAction action;
    public readonly double Influence;
    public readonly float Capacity;
    public readonly double Environment, Patronage;
    public double SkyRatio => sky?.Full ?? 0;
    public double LandRatio => land?.Full ?? 0;
    public double SocietyRatio => organization?.Full ?? 0;

    /// <summary>只允许在实际所在位置向地运借取余量。角色满额、跨月前已借或地运不足时保持原样。</summary>
    public static double Bless(ActorExtend actor)
    {
        var site = new Fortune(actor, FortuneUse.Blessing);
        var q = site.personal;
        if (q.Blessed || site.land == null || q.Value >= site.Capacity) return 0;
        float paid = (float)site.land.Stock.Take(Math.Min(10, site.Capacity - q.Value));
        if (paid <= 0) return 0;
        q.Value += paid;
        q.Blessed = true;
        q.LastCost = -paid;
        q.LastPurpose = (int)FortuneUse.Blessing;
        q.LastYear = WorldCalendar.Year(World.world.getCurWorldTime());
        actor.E.GetComponent<Qiyun>() = q;
        Systems.Render.CultivationPulseRenderSystem.ShowFortune(actor.Base);
        return paid;
    }

    /// <summary>大境界自然突破产生新的组织收益，按实际晋升者所在位置返还。</summary>
    internal static void OnAdvance(Core.Progression.ProgressionCommittedEvent evt)
    {
        if (evt.Kind != Core.Progression.ProgressionKind.Major || evt.Mode != Core.Progression.ProgressionMode.Natural ||
            evt.ToLevel <= evt.FromLevel) return;
        OpportunityWorld.Current.Record(evt.Actor, false, 1 + evt.ToLevel);
        OpportunityWorld.Current.Sustain(evt.Actor,true);
        var source = new Fortune(evt.Actor, FortuneUse.Breakthrough);
        var pool = source.organization ?? source.land;
        if (pool != null) pool.Stock.RefillAndMeasure(1 + evt.ToLevel);
    }

    /// <summary>真实贡献产生有限回馈。归属、地运与个人按比例接收，容量不足的部分消散。</summary>
    internal static void Repay(ActorExtend owner, double value)
    {
        var context = new Fortune(owner, FortuneUse.Study);
        var q = context.personal;
        q.Value = Math.Min(context.Capacity, q.Value + (float)(value * .5));
        owner.E.GetComponent<Qiyun>() = q;
        context.organization?.Stock.RefillAndMeasure(value * .3);
        context.land?.Stock.RefillAndMeasure(value * .2);
    }

    /// <summary>真死才归还已积累余额，不在降层、附体和迁居时生成遗泽。</summary>
    internal static void Depart(ActorExtend actor)
    {
        OpportunityWorld.Current.Release(actor);
        OpportunityWorld.Current.Record(actor, true, 1);
        OpportunityWorld.Current.Deposit(actor, false);
        if (!actor.TryGetComponent(out Qiyun q) || q.MaxValue <= 0 || q.Value <= 0) return;
        var source = new Fortune(actor, FortuneUse.Growth);
        if (source.land == null) return;
        source.world.Returned += source.land.Stock.RefillAndMeasure(source.personal.Value * .25);
        actor.E.GetComponent<Qiyun>().Value = 0;
    }

    /// <summary>从真实地点和现有八维灵根取得相合程度。没有对应元素时保留普通影响。</summary>
    private static double Affinity(ActorExtend owner, FortuneWorld.Pool pool)
    {
        if (pool == null) return 0;
        double value = pool.Full;
        if (pool.Element >= 0 && owner.TryGetComponent(out ElementRoot root))
            value *= .75 + .5 * Math.Min(1, Math.Abs(root[pool.Element]));
        return value;
    }

    /// <summary>实际支出有上限，战斗和日常分别只能用少量运势，大事保留余额。</summary>
    public Fortune(ActorExtend actor, FortuneUse kind)
    {
        owner = actor;
        world = FortuneWorld.Current;
        use = kind;
        var a = actor.Base;
        person = a.id;
        personal = Qiyun.Read(actor, out Capacity);
        var manager = ModClass.I.SubWorldManager;
        if (manager != null && manager.TryGetVisitor(person, out long local, out _))
        {
            space = local;
            if (world.Spaces.TryGetValue(local, out var region))
            {
                sky = region.Sky;
                land = region.Land;
            }
        }
        else
        {
            sky = world.Heaven;
            land = world.Land(a.current_tile);
            if (owner.sect != null) world.Sects.TryGetValue(owner.sect.getID(), out organization);
            if (organization == null && a.city != null) world.Cities.TryGetValue(a.city.id, out organization);
            if (a.kingdom != null && world.Nations.TryGetValue(a.kingdom.id, out var nation) &&
                (organization == null || a.kingdom.king == a)) organization = nation;
        }
        (price, double scale) = kind switch
        {
            FortuneUse.Breakthrough => (24f, .9),
            FortuneUse.Survival => (40f, 1d),
            FortuneUse.Inherit => (24f, 1d),
            FortuneUse.Contest => (32f, .9),
            FortuneUse.Defense or FortuneUse.Reaction => (.4f, .12),
            FortuneUse.Practice => (1f, .32),
            FortuneUse.Craft => (2f, .35),
            FortuneUse.Blood => (6f, .55),
            _ => (4f, .55)
        };
        Environment = .12 * Affinity(owner, sky) + .18 * Affinity(owner, land);
        Patronage = .16 * Affinity(owner, organization);
        double personalShare = 1.25 * personal.Value / (70 + Capacity);
        double luck = personalShare + Environment + Patronage - .016 * personal.Burden;
        if (space == 0) luck += OpportunityWorld.Current.Resonance(actor, kind);
        patron = null;
        if (kind is FortuneUse.Study or FortuneUse.Discovery or FortuneUse.Breakthrough or FortuneUse.Practice or FortuneUse.Growth or FortuneUse.Craft &&
            OpportunityWorld.Current.Chosen.TryGetValue(person,out var fate) && fate.Credit>0 && fate.Until>world.Month)
        {
            patron = fate;
            luck += Math.Min(.32, fate.Credit*.04) * (kind == fate.Direction ? 1 : .65) * (OpportunityWorld.Element(actor)==fate.Element ? 1 : .6);
        }
        double budget = Math.Min(personal.Value, Math.Max(0, .10 * Capacity - personal.Spent));
        if (kind is FortuneUse.Defense or FortuneUse.Reaction)
            budget = Math.Min(budget, Math.Max(0, .025 * Capacity - personal.GuardSpent));
        if (price >= 20) budget = personal.Value;
        if (luck < 0) budget = personal.Burden;
        action = kind is FortuneUse.Defense or FortuneUse.Reaction or FortuneUse.Craft ? FortuneAction.Current : null;
        allowed = action?.Available(person) == false ? 0 : (float)Math.Min(price, budget);
        Influence = Math.Max(-1, Math.Min(1, luck)) * scale * allowed / price;
    }

    private FortuneSample Sample(double strength) => new(World.world.map_stats.life_dna, space,
        person, personal.Sequence, (int)use, strength);

    /// <summary>不推进随机序号、不预扣的面板读数。</summary>
    public double Probability(double chance) => Sample(Influence).Probability(chance);

    /// <summary>沿用原命中分位。无可保护的整点伤害、无敌或同一环境已受助时，仍按普通概率执行反应。</summary>
    internal static bool Deflect(ActorExtend owner, double probability, float damage, AttackType kind, bool environmental)
    {
        if (probability <= 0 || probability >= 1) return probability >= 1;
        var attempt = new Fortune(owner, FortuneUse.Defense);
        uint bit = environmental && (uint)kind < 32 ? 1u << (int)kind : 0;
        bool useful = damage >= 1 && !owner.Base.is_invincible;
        bool repeat = (attempt.personal.Hazards & bit) != 0;
        double strength = useful && !repeat ? attempt.Influence : 0;
        bool result = attempt.Sample(strength).Chance(probability, out bool changed);
        attempt.Settle(changed);
        var stats = ExperimentSession.Current;
        if (!useful || repeat) stats?.Add(repeat ? "hit.covered" : "hit.neutral");
        if (changed)
        {
            if (bit != 0) owner.E.GetComponent<Qiyun>().Hazards |= bit;
            // 这是免去的入射量，特殊反应与原版扣血不能执行两次。
            stats?.Add(result ? "impact.deflected" : "impact.exposed");
            stats?.Add(result ? "impact.incomingSaved" : "impact.incomingAdded", Math.Floor(damage));
        }
        return result;
    }

    /// <summary>抽取一次有实际后果的结果，双方只比较同一分位。作用方和承受方须在同一世界。</summary>
    public static bool Chance(ActorExtend actor, FortuneUse use, double p, ActorExtend rival = null,
        bool positive = true, bool possession = false)
    {
        if (!(p > 0) || p >= 1) return p >= 1;
        var a = new Fortune(actor,use);
        bool contest = rival != null && rival != actor;
        var b = contest ? new Fortune(rival,use) : default;
        if (contest && a.space != b.space) throw new InvalidOperationException("双方不在同一场地");
        double net = a.Influence - b.Influence;
        bool result = a.Sample(net).Chance(p, out bool changed, positive);
        // 同向贡献只由实际较强的一方承担；反向厄运可以单独造成转折。
        bool payOther = contest && Math.Abs(b.Influence) > Math.Abs(a.Influence);
        a.Settle(changed && !payOther);
        if (possession && contest && result)
        {
            ref var winner = ref actor.E.GetComponent<Qiyun>();
            winner.Burden = Math.Min(100, winner.Burden + 24);
        }
        if (contest) b.Settle(changed && payOther);
        return result;
    }

    /// <summary>沿用原来的适合度和候选范围，只有实际接下的研究才提交。相同分数之间不收费。</summary>
    internal static T Choose<T>(ActorExtend actor, IReadOnlyList<T> candidates, int count,
        Func<T, float> score, out Action commit)
    {
        commit = null;
        if (count == 1) return candidates[0];
        var offer = new Fortune(actor, FortuneUse.Discovery);
        var weights = new double[count];
        var utility = new double[count];
        double max = 0;
        for (int i = 0; i < count; i++)
        {
            weights[i] = Math.Max(.01, score(candidates[i]));
            max = Math.Max(max, weights[i]);
        }
        for (int i = 0; i < count; i++) utility[i] = weights[i] / max;
        int index = offer.Sample(offer.Influence).Choose(weights, utility, out bool changed);
        commit = offer.Payment(changed);
        return candidates[index];
    }

    /// <summary>原正态门槛不变。比较两个候选是否过关，避免只因数字变化就扣运。</summary>
    public bool NormalGate(double threshold, bool absolute, out bool changed)
    {
        var roll = Sample(Influence);
        bool Pass(double value) => absolute ? Math.Abs(value) < threshold : value <= threshold;
        bool first = Pass(roll.Normal(0,6));
        changed = false;
        if (!roll.NeedsAlternative) return first;
        bool other = Pass(roll.Normal(0,6,1));
        changed = roll.Prefers(first ? 1 : 0, other ? 1 : 0);
        return changed ? other : first;
    }

    /// <summary>正态与单次概率都将支出延迟到正式进阶尝试，质量区间仍服从原有边界。</summary>
    internal bool Test(double p, out bool changed) => Sample(Influence).Chance(p, out changed);
    internal float Quality(float minimum) => (float)new FortuneSample(World.world.map_stats.life_dna,
        space, person, personal.Sequence, (int)use, Influence * .25, 1).Range(minimum,1,1,1,out _);
    internal Action Payment(bool changed)
    {
        var attempt = this;
        return () => attempt.Settle(changed);
    }

    /// <summary>进阶的正式受理和判定分开，可在判定后用同一份机会结算。</summary>
    internal void Settle(bool changed)
    {
        if (world != FortuneWorld.Current || owner.Base?.data?.id != person ||
            (ModClass.I.SubWorldManager.TryGetVisitor(person,out long local,out _) ? local : 0) != space)
            throw new InvalidOperationException("气运机会已离场");
        ref var result = ref owner.E.GetComponent<Qiyun>();
        if (result.Sequence != personal.Sequence || result.Blessed && !personal.Blessed && result.Settled == personal.Settled) throw new InvalidOperationException("重复提交气运机会");
        result = personal;
        result.Sequence++;
        var experiment = ExperimentSession.Current;
        experiment?.Add("fortune.roll." + use);
        if (!changed) return;
        experiment?.Add("fortune.turn." + use);
        action?.Mark(person);
        bool adverse = Influence < 0;
        float cost = allowed;
        if (adverse) result.Burden -= cost;
        else
        {
            // 组织和地脉对已发生的转机提供有限分担，余额不足由本人支付。
            double help = organization == null ? 0 : organization.Stock.Take(cost * Patronage);
            if (land != null) help += land.Stock.Take(cost * Environment);
            if (patron!=null)
            {
                double extra = Math.Min(patron.Credit,(cost-help)*.45);
                patron.Credit -= extra;
                patron.Invested += extra;
                experiment?.Add("omen.invested." + use, extra);
                help += extra;
            }
            result.Value = Math.Max(0, result.Value - (float)(cost - help));
            result.Spent += cost;
            if (use is FortuneUse.Defense or FortuneUse.Reaction) result.GuardSpent += cost;
            if (sky != null) world.Returned += sky.Stock.RefillAndMeasure(cost * .1);
        }
        world.Turned++;
        result.LastPurpose = (int)use;
        result.LastYear = WorldCalendar.Year(World.world.getCurWorldTime());
        result.LastCost = adverse ? -cost : cost;
        experiment?.Add((adverse ? "fortune.harm." : "fortune.help.") + use);
        experiment?.Add("fortune.cost", cost);
        experiment?.Add("fortune.cost." + use, cost);
        if (price >= 20)
        {
            ActorChronicle.Add(owner.Base, adverse ? "IllFortune" : "Fortune",use.ToString());
            if (!adverse) Systems.Render.CultivationPulseRenderSystem.ShowFortune(owner.Base);
        }
    }
}
