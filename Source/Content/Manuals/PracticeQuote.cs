using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>一次选择所需的篇章和近期运转缺口。纯值可供并行比较，不存回人物。</summary>
internal readonly struct PracticeGoal
{
    /// <summary>下一篇的真实来源与门槛，已读完时门槛为零。</summary>
    internal readonly PracticeEvent Source;
    /// <summary>当前缺口对应的作用。</summary>
    internal readonly Discipline Action;
    /// <summary>达到这一掌握度后不能再靠本篇经历提升。</summary>
    internal readonly int Threshold;
    /// <summary>尚未取得对应篇章。</summary>
    internal readonly bool Missing;
    /// <summary>有限的亲练价值，只参与取舍，不乘入实收。</summary>
    internal readonly float Value;

    internal PracticeGoal(ActorCultibookState state)
    {
        this = default;
        var notes = state.Notes;
        if (state.MainCultibook?.Pattern is not { } plan || notes?.Current is not { } study) return;
        int depth = study.Depth(plan, state.MainMastery);
        if (depth >= plan.Lines.Length) return;
        var line = plan.Lines[depth];
        Source = line.Source;
        Action = line.Action;
        Threshold = line.Threshold;
        Missing = study.Pages != 0 && (study.Pages & 1 << depth) == 0;
        float gap = Math.Max(0, Threshold - state.MainMastery);
        float deficit = Math.Clamp(notes.Substitute / Math.Max(30, notes.Sitting), 0, 1);
        float share = 1 - Math.Clamp(notes.External / Math.Max(1, notes.Received), 0, 1);
        if (!Missing && gap > 0)
            Value = (.12f + .18f * deficit * share + .15f / (1 + gap / 10));
    }
}

/// <summary>比较同一人在同一时间内的净收益，只在实际开始时重新取数支付。</summary>
internal readonly struct PracticeQuote
{
    /// <summary>本次真正使用的方式，决定资源及后果。</summary>
    internal readonly CultivateMethodAsset Method;
    /// <summary>实际运转的书。只借通用吐纳时为空，即使有同类辅本也不冒领。</summary>
    internal readonly CultibookAsset Book;
    /// <summary>供实际结算使用的效率。</summary>
    internal readonly CultivationEfficiencyResult Efficiency;
    /// <summary>一月可得量的估计，尚未算一次性外援。</summary>
    internal readonly float Yield;
    /// <summary>实际可见的余额，估算竞争时不将其与个人月产量混用。</summary>
    internal readonly float Stock;
    /// <summary>本次实际报价待扣的单位资源量。执行前由当前落点重新计算。</summary>
    internal readonly float Price;
    /// <summary>地点分数，兼顾危险和路程。</summary>
    internal readonly float Score;

    /// <summary>不访问人物与地图的数值部分。时间以标准月为单位。</summary>
    internal static float Demand(float available, float price, float rate, float months) =>
        available > 0 && price > 0 && rate > 0 && months > 0 ?
            (float)Math.Log10(1d + available / price) * rate * months * 6 : 0;

    /// <summary>只比较这一段能真正支撑的日均价值。有限库存不按月复制，路程只付一次。</summary>
    internal static float Value(float available, float price, float monthly, float days, float travel, float risk)
    {
        if (price <= 0 || monthly <= 0 || days <= 0 || available <= 0) return 0;
        float supported = Math.Min(days, 30 * (available / price) / monthly);
        // 回程无法保证还有货。把短缺部分的空档计入，不用极小余额诱发长途移动。
        return monthly * supported / (days * (1 + risk) + Math.Max(0, travel));
    }

    /// <summary>一次选址的停留上限。实际持续多久仍由每一段的作息、安全和库存决定。</summary>
    internal static float Duration(ActorExtend owner, GrowthOutlook outlook)
    {
        var plan = new Autonomy.TrainingPlan(owner.Base, owner.GetCultisys<Xian>().CurrLevel, outlook);
        return outlook.Urgent || owner.Base.isHungry() ? 30 : plan.Horizon;
    }

    /// <summary>场地读取留在本世界，有限资源按兑换率限制产出。</summary>
    private PracticeQuote(ActorExtend owner, WorldTile tile, CultivateMethodAsset method,
        CultivationEfficiencyResult efficiency, int radius, float travel, float stay, CultibookAsset book = null, float benefit = 0, float? balance = null, float price = 1)
    {
        Book = book;
        Method = method;
        Efficiency = efficiency;
        var rule = method.EnvironmentRule;
        var context = new CultivationResourceContext(owner, tile.x, tile.y, radius);
        float available = Stock = balance ?? (rule?.Resource ?? CultivationResources.WorldWakan).GetAvailable(in context);
        float cost = Price = price;
        Yield = cost > 0 ? Math.Min(available / cost, Demand(available, cost, efficiency.FinalMultiplier, 1)) : 0;
        float risk = tile.isOnFire() || tile.Type.damage_units ? .5f : 0;
        Score = Value(available, cost, Yield, stay, travel, risk) * (1 + benefit);
    }

    /// <summary>允许比较专长与基础运转。辅助途径只取其已知方法，不复制主修收益。</summary>
    internal static PracticeQuote At(ActorExtend owner, WorldTile tile, CultibookAsset book, int radius,
        bool companions = true)
    {
        if (owner?.Base?.current_tile == null || tile == null || ModClass.I.SubWorldManager?.IsAway(owner.Base) == true)
            return default;
        return new Comparison(owner, book, radius, companions).Evaluate(tile, travel: (float)Autonomy.PopulationRegister.TravelDays(owner.Base, tile, 0));
    }

    /// <summary>一次选址共用的个人条件。不得跨工作、跨人物或跨帧保存。</summary>
    internal readonly struct Comparison
    {
        /// <summary>当前空间实际人物。</summary>
        private readonly ActorExtend owner;
        /// <summary>本次采灵半径。</summary>
        private readonly int radius;
        /// <summary>在决定是否出发时按实际计划摊销旅时。</summary>
        private readonly float stay;
        /// <summary>不用特殊途径时的基础效率。</summary>
        private readonly CultivationEfficiencyResult basic;
        /// <summary>本人正在比较的主修。</summary>
        private readonly Route main;
        /// <summary>已掌握且未冲突的辅本。</summary>
        private readonly Route[] aids;

        /// <summary>只对已启用的途径读取一次灵根、负荷、掌握与寿命压力。</summary>
        internal Comparison(ActorExtend person, CultibookAsset book, int reach, bool companions)
        {
            this = default;
            owner = person;
            radius = reach;
            var method = book?.GetCultivateMethod() ?? CultivateMethods.Standard;
            basic = CultivationEfficiencyResolver.AtRate(owner, null, method == CultivateMethods.Standard ? 1 : .88f);
            var outlook = GrowthOutlook.Read(person);
            stay = person.HasCultisys<Xian>() ? Duration(person, outlook) : 30;
            if (book == null) return;
            bool urgent = outlook.Urgent;
            main = new Route(person, book, 1, urgent);
            if (!companions || !person.TryGetComponent(out ActorCultibookState state) ||
                state.Notes?.Aids is not { Length: > 0 } ids || state.MainCultibook != book ||
                !person.HasCultisys<Xian>()) return;
            var flow = new ManualFlow(person, book, state);
            if (flow.Load > flow.Capacity || flow.Clash > 0) return;
            aids = new Route[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                var aid = Libraries.Manager.CultibookLibrary.get(ids[i]);
                if (aid == null || aid == book) continue;
                float known = person.GetMaster(aid);
                if (known > 0) aids[i] = new Route(person, aid, .7f + .0025f * Math.Min(100, known), urgent);
            }
        }

        /// <summary>地块余额仅供当前候选共用，不提前扣除，也不复用其他地块的报价。</summary>
        internal PracticeQuote Evaluate(WorldTile tile, float days = -1, float travel = 0)
        {
            // 同一格只估一次路程。实际结算已在场，既不读移动任务也不增加时间。
            float span = days < 0 ? stay : Math.Max(.001f, days);
            var best = new PracticeQuote(owner, tile, CultivateMethods.Standard, basic, radius, travel, span);
            float clean = best.Stock;
            main.Select(ref best, owner, tile, radius, clean, days, travel, span);
            if (aids != null)
                foreach (var aid in aids) aid.Select(ref best, owner, tile, radius, clean, days, travel, span);
            return best;
        }
    }

    /// <summary>单本功法的固定输入。只在地块上调用原有环境规则。</summary>
    private readonly struct Route
    {
        /// <summary>本次运转的具体版本。</summary>
        private readonly CultibookAsset book;
        /// <summary>按此方式读取地块资源。</summary>
        private readonly CultivateMethodAsset method;
        /// <summary>不含地点差异的资质和运转效率。</summary>
        private readonly CultivationEfficiencyResult aptitude;
        /// <summary>实得折算及仅供择地的精进价值。</summary>
        private readonly float fraction, benefit, mastery, load;

        /// <summary>冻结个人一侧的常量，跳过不能主动行功的方式。</summary>
        internal Route(ActorExtend owner, CultibookAsset volume, float share, bool urgent)
        {
            this = default;
            var selected = volume.GetCultivateMethod();
            if (selected == null || !selected.Handles(CultivationTriggerKind.ActiveTick) ||
                selected.CanCultivate?.Invoke(owner) == false) return;
            book = volume;
            method = selected;
            fraction = share;
            aptitude = CultivationEfficiencyResolver.AtRate(owner, book, 1);
            float known = share == 1 && owner.GetMainCultibook() == volume
                ? owner.GetMainCultibookMastery() : owner.GetMaster(book);
            mastery = known;
            load = method.EnvironmentRule?.Load?.Invoke(owner) ?? 0;
            benefit = urgent ? 0 : .18f * (1 - Math.Clamp(known / 100, 0, 1));
            if (!urgent && share == 1 && owner.TryGetComponent(out ActorCultibookState state) && state.MainCultibook == volume)
                benefit += new PracticeGoal(state).Value;
            if (method.EnvironmentRule?.AfterSettlement != null) benefit -= (1 - owner.Base.getHealthRatio()) * .5f;
        }

        /// <summary>只读取当前落点的环境和可用余额，保留最合适的途径。</summary>
        internal void Select(ref PracticeQuote best, ActorExtend owner, WorldTile tile, int radius, float clean, float days, float travel, float span)
        {
            if (method == null) return;
            var rule = method.EnvironmentRule;
            bool trace = days > 0 && fraction == 1 && Testing.SimulationLab.Active != null && rule != null;
            if (rule != null && !CultivationEnvironmentService.IsCandidateUsable(owner, rule, tile))
            {
                if (trace) Testing.SimulationLab.Active.Session.Add("decision.terrain." + method.id, days);
                return;
            }
            var pool = rule?.Resource ?? CultivationResources.WorldWakan;
            var position = new CultivationResourceContext(owner, tile.x, tile.y, radius);
            float balance = pool == CultivationResources.WorldWakan ? clean : pool.GetAvailable(in position);
            float quality = rule?.AtStock(owner, tile, balance, days < 0) ?? 0;
            float rate = rule?.MultiplierAt(owner, tile, quality, days) ?? 1;
            var efficiency = new CultivationEfficiencyResult(aptitude.Intensity, aptitude.Purity,
                aptitude.MainCultibookAffinity, aptitude.AptitudeMultiplier, rate * fraction * aptitude.MethodMultiplier);
            var value = new PracticeQuote(owner, tile, method, efficiency, radius, travel, span, book, benefit,
                balance, rule?.Price(quality, mastery, load) ?? 1);
            bool wins = value.Score > best.Score || fraction == 1 && method == CultivateMethods.Standard;
            if (trace)
            {
                string reason = balance <= 0 ? "empty" : wins ? "preferred" : rate <= 0 ? "inactive" :
                    balance < value.Price * PracticeQuote.Demand(balance, value.Price, efficiency.FinalMultiplier, 1)
                        ? "limited" : "outbid";
                Testing.SimulationLab.Active.Session.Add("decision." + reason + "." + method.id, days);
            }
            if (wins) best = value;
        }
    }

    /// <summary>经历、岗位与实际资源支持的其他收益。只参与长期意向，绝不执行或提前支取。</summary>
    internal static float Opportunity(ActorExtend owner, CultivateMethodAsset method)
    {
        if (method == null || method.CanCultivate?.Invoke(owner) == false) return 0;
        float value = 0;
        if (method.Handles(CultivationTriggerKind.DamageTaken) || method.Handles(CultivationTriggerKind.DamageDealt))
            value = .45f * PracticeRoots.Weight(PracticeRoots.Read(owner).Combat) +
                (owner.Base.isWarrior() ? .25f : 0);
        if (method.Handles(CultivationTriggerKind.Kill))
            value += .3f * Math.Min(1, owner.Base.data.kills / 5f);
        if (method.Handles(CultivationTriggerKind.TimedTick))
        {
            var context = new CultivationResourceContext(owner);
            foreach (var input in method.ResolveResourceInputs(owner))
            {
                if (input?.GetAvailable == null || input.GetAvailable(in context) <= 0) continue;
                value += .35f;
                break;
            }
        }
        if (method.Handles(CultivationTriggerKind.HeavenlyLightningDamage))
            value += .3f * owner.Base.getHealthRatio() * Math.Clamp((method.GetSelectionScore?.Invoke(owner) ?? 0) / 6, 0, 1);
        return value;
    }
}
