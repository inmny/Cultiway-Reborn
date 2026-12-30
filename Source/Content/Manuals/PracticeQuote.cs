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
            Concentration(available / price) * rate * months * 6 : 0;

    /// <summary>保留计费原有的浮点运算顺序，比较多本时只复用取对数这一项。</summary>
    private static float Concentration(float value) => value > 0 ? (float)Math.Log10(1d + value) : 0;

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

    /// <summary>此次真正扣款的资源，区分体内暂存和足下地块。</summary>
    internal readonly CultivationResourceAsset Source;
    /// <summary>本段可由第一种资源支撑的天数。有剩余时间时继续同地吐纳。</summary>
    internal readonly float FirstDays;

    /// <summary>浓度控制取用速率，兑换价只限制实际能支付的时长和交割，不能重复削减速率。</summary>
    internal static float Flow(float stock, float price, float rate, float months, bool concentrated) =>
        Demand(stock, concentrated ? 1 : price, rate, months);

    /// <summary>估算来源能支持的时间，库存不同才允许把余时交给本地基础法。</summary>
    private PracticeQuote(WorldTile tile, CultivateMethodAsset method, CultivationEfficiencyResult efficiency,
        float travel, float stay, CultibookAsset book, float benefit, float balance, float price,
        CultivationResourceAsset source, in PracticeQuote fallback, float knownConcentration = -1)
    {
        Book = book;
        Method = method;
        Efficiency = efficiency;
        Stock = balance;
        Price = price;
        Source = source;
        bool concentrated = method.EnvironmentRule?.Concentration > 0 && source == method.EnvironmentRule.Resource;
        Yield = knownConcentration >= 0 && price == 1
            ? knownConcentration * Math.Max(0, efficiency.FinalMultiplier) * 6
            : Flow(balance, price, efficiency.FinalMultiplier, 1, concentrated);
        float risk = tile.isOnFire() || tile.Type.damage_units ? .5f : 0;
        FirstDays = stay;
        Score = Value(balance, price, Yield, stay, travel, risk) * (1 + benefit);
        if (Yield <= 0 || fallback.Source == null || source == fallback.Source) return;
        float supported = 30 * (balance / price) / Yield;
        if (supported <= .0001f) { Score = 0; return; }
        if (supported >= stay) return;
        FirstDays = supported;
        Score += Math.Min(fallback.Stock * 30 / fallback.Price, (stay - supported) * fallback.Yield) /
                 (stay * (1 + risk) + Math.Max(0, travel));
    }

    /// <summary>只换算选址价值，保留途径及来源，供竞争、可达和风险复核。</summary>
    private PracticeQuote(in PracticeQuote original, float score)
    {
        this = original;
        Score = score;
    }

    /// <summary>允许比较专长与基础运转。辅助途径只取其已知方法，不复制主修收益。</summary>
    internal static PracticeQuote At(ActorExtend owner, WorldTile tile, CultibookAsset book, int radius,
        bool companions = true)
    {
        if (owner?.Base?.current_tile == null || tile == null || ModClass.I.SubWorldManager?.IsAway(owner.Base) == true)
            return default;
        return new Comparison(owner, book, radius, companions).Evaluate(tile, travel: (float)Autonomy.PopulationRegister.TravelDays(owner.Base, tile, 0));
    }

    /// <summary>一次调查的同一脚点与吸收半径。常见的两个来源直接存，第三个起延迟建立表。</summary>
    internal struct Supply
    {
        private CultivationResourceAsset first, next;
        private float a, b;
        /// <summary>同一站位的基础流量只求一次对数。不同价格仍按实际兑换率另算。</summary>
        private float cleanRate;
        internal float CleanLog(float stock) => cleanRate > 0 ? cleanRate :
            cleanRate = Concentration(stock);
        private System.Collections.Generic.Dictionary<CultivationResourceAsset, float> extra;

        /// <summary>仅复用原始库存，报价、负荷和实际提款属于不同步骤。</summary>
        internal float Read(ActorExtend person, WorldTile tile, int radius, CultivationResourceAsset resource)
        {
            if (resource == first) return a;
            if (resource == next) return b;
            if (extra != null && extra.TryGetValue(resource, out float cached)) return cached;
            var where = new CultivationResourceContext(person, tile.x, tile.y, radius);
            float value = resource.GetAvailable(in where);
            if (first == null) { first = resource; a = value; }
            else if (next == null) { next = resource; b = value; }
            else (extra ??= new())[resource] = value;
            return value;
        }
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
        /// <summary>本轮报价共享一个日历瞬间。</summary>
        private readonly double at;
        /// <summary>同源时每单位库存、每单位基础流量能带来的最大分数。</summary>
        private readonly float stockWeight, rateLimit;
        /// <summary>不用特殊途径时的基础效率。</summary>
        private readonly CultivationEfficiencyResult basic;
        /// <summary>本人正在比较的主修。</summary>
        private readonly Route main;
        /// <summary>已掌握且未冲突的辅本。</summary>
        private readonly Route[] aids;
        /// <summary>一轮只交一门实际工课，旁修不可借用主篇这段时间。</summary>
        private readonly bool rotation;

        /// <summary>只对已启用的途径读取一次灵根、负荷、掌握与寿命压力。</summary>
        internal Comparison(ActorExtend person, CultibookAsset book, int reach, bool companions, GrowthOutlook? forecast = null, float duration = 0)
        {
            this = default;
            owner = person;
            radius = reach;
            var method = book?.GetCultivateMethod() ?? PracticeCourse.First(person) ?? CultivateMethods.Standard;
            basic = CultivationEfficiencyResolver.AtRate(owner, null, method == CultivateMethods.Standard ? 1 : .88f, book);
            var outlook = forecast ?? GrowthOutlook.Read(person);
            at = WorldCalendar.Today;
            stay = duration > 0 ? duration : person.HasCultisys<Xian>() ? Duration(person, outlook) : 30;
            stockWeight = 1;
            rateLimit = basic.FinalMultiplier;
            if (book == null && method.Course == null) return;
            bool urgent = outlook.Urgent;
            main = new Route(person, book, 1, urgent, method);
            stockWeight = main.StockWeight;
            rateLimit = Math.Max(rateLimit, main.RateLimit);
            if (book == null || !companions || !person.TryGetComponent(out ActorCultibookState state) ||
                state.Notes?.Aids is not { Length: > 0 } ids || state.MainCultibook != book ||
                !person.HasCultisys<Xian>()) return;
            var flow = new ManualFlow(person, book, state);
            if (flow.Load > flow.Capacity || flow.Clash > 0 && Ways.Read(person)?.Pace!=WayPace.Force) return;
            var scheduled=Ways.Turn(person,book,ids);
            rotation=method.Course!=null || scheduled!=book;
            aids = new Route[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                var aid = Libraries.Manager.CultibookLibrary.get(ids[i]);
                if (aid == null || aid == book || (rotation || aid.GetCultivateMethod()?.Course!=null) && aid!=scheduled)continue;
                float known = person.GetMaster(aid);
                if (known > 0) aids[i] = new Route(person, aid, .7f + .0025f * Math.Min(100, known), urgent);
            }
        }

        /// <summary>只在同一来源、没有其他辅本时按无损全取的上限剪枝。</summary>
        internal bool CanImprove(WorldTile tile, ref Supply supply, float travel, float threshold, out float multiplier)
        {
            multiplier = -1;
            if (threshold <= 0 || aids != null || !float.IsFinite(stockWeight)) return true;
            float amount = supply.Read(owner, tile, radius, CultivationResources.WorldWakan);
            float minimum = (stay + travel) * threshold * .99999f;
            if (30 * amount * stockWeight < minimum) return false;
            if (!float.IsFinite(rateLimit)) return true;
            float flow = supply.CleanLog(amount) * 6 * stay;
            if (flow * rateLimit < minimum) return false;
            // 同源时再用当前地貌收紧上限。只有可能胜出的脚点才构造完整报价。
            if (flow * basic.FinalMultiplier >= minimum) return true;
            return flow * main.PreviewRate(owner, tile, amount, at, out multiplier) >= minimum;
        }

        /// <summary>资源用尽后的余时只读一次当前净灵，仍采用该主修对应的回退效率。</summary>
        internal PracticeQuote Basic(WorldTile tile, float days)
        {
            Supply supply = default;
            var source = CultivationResources.WorldWakan;
            return new PracticeQuote(tile, CultivateMethods.Standard, basic, 0, days, null, 0,
                supply.Read(owner, tile, radius, source), 1, source, default);
        }

        /// <summary>地块余额仅供当前候选共用，不提前扣除，也不复用其他地块的报价。</summary>
        internal PracticeQuote Evaluate(WorldTile tile, float days = -1, float travel = 0)
        {
            Supply supply = default;
            return Evaluate(tile, ref supply, days, travel);
        }

        /// <summary>只复用同一地块的取样，实际执行时从空缓存开始。</summary>
        internal PracticeQuote Evaluate(WorldTile tile, ref Supply supply, float days, float travel, float multiplier = -1)
        {
            // 同一格只估一次路程。实际结算已在场，既不读移动任务也不增加时间。
            float span = days < 0 ? stay : Math.Max(.001f, days);
            var source = CultivationResources.WorldWakan;
            float stock = supply.Read(owner, tile, radius, source);
            var plain = new PracticeQuote(tile, CultivateMethods.Standard, basic, travel, span, null, 0,
                stock, 1, source, default, supply.CleanLog(stock));
            var best = main.Exclusive ? default : plain;
            main.Select(ref best, in plain, owner, tile, radius, ref supply, days, travel, span, at, multiplier);
            if (aids != null)
                foreach (var aid in aids) aid.Select(ref best, in plain, owner, tile, radius, ref supply, days, travel, span, at, scheduled:rotation);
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
        /// <summary>同一份询价使用同一日月相位。每个脚点另查实际的天象覆盖。</summary>
        private readonly float? light;

        /// <summary>冻结个人一侧的常量，跳过不能主动行功的方式。</summary>
        internal Route(ActorExtend owner, CultibookAsset volume, float share, bool urgent, CultivateMethodAsset active = null)
        {
            this = default;
            var selected = active ?? volume.GetCultivateMethod();
            if (selected == null || !selected.Handles(CultivationTriggerKind.ActiveTick) ||
                selected.CanCultivate?.Invoke(owner) == false) return;
            book = volume;
            method = selected;
            fraction = share;
            if (selected.EnvironmentRule is { Light: not 0 } rule)
                light = CultivationEnvironmentRule.Illumination(rule.Light, WorldCalendar.Today + 5, 5);
            aptitude = CultivationEfficiencyResolver.AtRate(owner, book, 1);
            float known = volume == null ? 0 : share != 1 ? owner.GetMaster(book) : owner.GetMainCultibook() == volume
                ? owner.GetMainCultibookMastery() : ActorExtendTools.TransferMastery(owner.GetMaster(book));
            mastery = known;
            load = method.EnvironmentRule?.Load?.Invoke(owner) ?? 0;
            benefit = urgent ? 0 : .18f * (1 - Math.Clamp(known / 100, 0, 1));
            if (!urgent && share == 1 && owner.TryGetComponent(out ActorCultibookState state) && state.MainCultibook == volume)
                benefit += new PracticeGoal(state).Value;
            if (method.EnvironmentRule?.AfterSettlement != null) benefit -= (1 - owner.Base.getHealthRatio()) * .5f;
        }

        /// <summary>独练有自己的节律，不以基础吐纳代替。</summary>
        internal bool Exclusive => method?.Course != null;

        /// <summary>同源路线即使零损耗，也不能超过实际库存。不同来源仍逐项询价。</summary>
        internal float StockWeight => method?.EnvironmentRule is { } rule &&
            (rule.Resource != null && rule.Resource != CultivationResources.WorldWakan ||
             rule.ResourcePerWakan < 1 || rule.Reserve != null) ? float.PositiveInfinity : Math.Max(1, 1 + benefit);

        /// <summary>对数取用上界与库存上界可以分别排除劣选，不用任何书名或地形名单。</summary>
        internal float RateLimit => aptitude.FinalMultiplier * (method?.EnvironmentRule?.UpperRate ?? 1) * StockWeight;

        /// <summary>限于固定单价、无储备的单一来源，复用相同的地貌与倍率规则。</summary>
        internal float PreviewRate(ActorExtend owner, WorldTile tile, float stock, double at, out float multiplier)
        {
            var rule = method?.EnvironmentRule;
            multiplier = -1;
            if (rule == null) return RateLimit;
            if (!CultivationEnvironmentService.IsCandidateUsable(owner, rule, tile)) return 0;
            multiplier = rule.MultiplierAt(owner, tile, rule.AtStock(owner, tile, stock, true, at));
            return aptitude.FinalMultiplier * multiplier * StockWeight;
        }

        /// <summary>只读取当前落点的环境和可用余额，保留最合适的途径。</summary>
        internal void Select(ref PracticeQuote best, in PracticeQuote plain, ActorExtend owner, WorldTile tile, int radius, ref Supply supply, float days, float travel, float span, double at, float multiplier = -1, bool scheduled = false)
        {
            if (method == null) return;
            var rule = method.EnvironmentRule;
            bool trace = days > 0 && fraction == 1 && Testing.SimulationLab.Active != null && rule != null;
            if (multiplier < 0 && rule != null && !CultivationEnvironmentService.IsCandidateUsable(owner, rule, tile))
            {
                if (trace) Testing.SimulationLab.Active.Session.Add("decision.terrain." + method.id, days);
                return;
            }
            var pool = rule?.Resource ?? CultivationResources.WorldWakan;
            float balance = CultivationField.Expected(pool, supply.Read(owner, tile, radius, pool), travel);
            float quality = multiplier >= 0 ? 0 : rule?.AtStock(owner, tile, balance, days < 0, at) ?? 0;
            float rate = multiplier >= 0 ? multiplier : rule?.MultiplierAt(owner, tile, quality, days, light) ?? 1;
            if (days > 0 && method.Course is { } rhythm)
                rate *= rhythm.Window(owner, method.id, days);
            var efficiency = new CultivationEfficiencyResult(aptitude.Intensity, aptitude.Purity,
                aptitude.MainCultibookAffinity, aptitude.AptitudeMultiplier, rate * fraction * aptitude.MethodMultiplier);
            var value = new PracticeQuote(tile, method, efficiency, travel, span, book, benefit, balance,
                rule?.Price(quality, mastery, load) ?? 1, pool, in plain,
                pool == plain.Source && balance == plain.Stock ? supply.CleanLog(balance) : -1);
            // 短差只估一次净入袋折算值，扣除采集工时和去程。真正到场重新检查。
            if (days < 0 && rule?.GatherPerDay > 0 && !tile.isOnFire() && !tile.Type.damage_units)
            {
                float work = (float)WorldCalendar.ShiftDays;
                float raw = rule.Collectible(owner, balance, work);
                float carrying = 30 * raw * rule.Recovery / (rule.ResourcePerWakan * (work + travel));
                if (carrying > value.Score && carrying > best.Score)
                    best = new PracticeQuote(in value, carrying);
            }
            // 储备随身携带，不作为外出选址的理由。转换从旧余额支付，不能当拍重复回收。
            if (days > 0 && rule?.Reserve is { } reserve && reserve != pool)
            {
                float held = supply.Read(owner, tile, radius, reserve);
                if (held > 0)
                {
                    var stored = new PracticeQuote(tile, method, aptitude, 0, span, book, benefit, held,
                        rule.ResourcePerWakan, reserve, in plain);
                    if (stored.Score > value.Score) value = stored;
                    // 储备无法在整段竞争中胜出时，允许主修占用一小段处理旧料。剩余时间仍按基础法付款。
                    if (fraction == 1 && best.Method == CultivateMethods.Standard && value.Score <= best.Score &&
                        rule.ProcessingShare > 0 && stored.Yield > 0 && stored.FirstDays > .0001f)
                    {
                        float window = span * Math.Clamp(rule.ProcessingShare, 0, 1);
                        best = new PracticeQuote(tile, method, aptitude, 0, window, book, benefit, held,
                            rule.ResourcePerWakan, reserve, in plain);
                        return;
                    }
                }
            }
            bool wins = scheduled ? value.Yield > 0 && value.FirstDays > 0 :
                Exclusive && fraction == 1 || value.Score > best.Score || fraction == 1 && method == CultivateMethods.Standard;
            if (trace)
            {
                string reason = wins ? "preferred" : balance <= 0 ? "empty" : rate <= 0 ? "inactive" :
                    balance < value.Price * value.Yield * span / 30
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
