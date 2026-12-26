using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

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
    /// <summary>地点分数，兼顾危险和路程。</summary>
    internal readonly float Score;

    /// <summary>不访问人物与地图的数值部分。时间以标准月为单位。</summary>
    internal static float Demand(float available, float price, float rate, float months) =>
        available > 0 && price > 0 && rate > 0 && months > 0 ?
            (float)Math.Log10(1d + available / price) * rate * months * 6 : 0;

    /// <summary>场地读取留在本世界，有限资源按兑换率限制产出。</summary>
    private PracticeQuote(ActorExtend owner, WorldTile tile, CultivateMethodAsset method,
        CultivationEfficiencyResult efficiency, int radius, CultibookAsset book = null, float benefit = 0, float? balance = null)
    {
        Book = book;
        Method = method;
        Efficiency = efficiency;
        var rule = method.EnvironmentRule;
        var context = new CultivationResourceContext(owner, tile.x, tile.y, radius);
        float available = Stock = balance ?? (rule?.Resource ?? CultivationResources.WorldWakan).GetAvailable(in context);
        float cost = rule?.ResourcePerWakan ?? 1;
        Yield = cost > 0 ? Math.Min(available / cost, Demand(available, cost, efficiency.FinalMultiplier, 1)) : 0;
        float distance = Vector2Int.Distance(owner.Base.current_tile.pos, tile.pos);
        float risk = tile.isOnFire() || tile.Type.damage_units ? .5f : 0;
        Score = Yield * (1 + benefit) / (1 + distance * .035f + risk);
    }

    /// <summary>允许比较专长与基础运转。辅助途径只取其已知方法，不复制主修收益。</summary>
    internal static PracticeQuote At(ActorExtend owner, WorldTile tile, CultibookAsset book, int radius,
        bool companions = true)
    {
        if (owner?.Base?.current_tile == null || tile == null || ModClass.I.SubWorldManager?.IsAway(owner.Base) == true)
            return default;
        return new Comparison(owner, book, radius, companions).Evaluate(tile);
    }

    /// <summary>一次选址共用的个人条件。不得跨工作、跨人物或跨帧保存。</summary>
    internal readonly struct Comparison
    {
        /// <summary>当前空间实际人物。</summary>
        private readonly ActorExtend owner;
        /// <summary>本次采灵半径。</summary>
        private readonly int radius;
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
            if (book == null) return;
            bool urgent = GrowthOutlook.Read(person).Urgent;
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
        internal PracticeQuote Evaluate(WorldTile tile)
        {
            var best = new PracticeQuote(owner, tile, CultivateMethods.Standard, basic, radius);
            float clean = best.Stock;
            main.Select(ref best, owner, tile, radius, clean);
            if (aids != null)
                foreach (var aid in aids) aid.Select(ref best, owner, tile, radius, clean);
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
        private readonly float fraction, benefit;

        /// <summary>冻结个人一侧的常量，跳过不能主动行功的方式。</summary>
        internal Route(ActorExtend owner, CultibookAsset volume, float share, bool urgent)
        {
            this = default;
            var selected = volume.GetCultivateMethod();
            if (selected == null || !selected.Handles(CultivationTriggerKind.ActiveTick)) return;
            book = volume;
            method = selected;
            fraction = share;
            aptitude = CultivationEfficiencyResolver.AtRate(owner, book, 1);
            benefit = urgent ? 0 : .18f * (1 - Math.Clamp(owner.GetMaster(book) / 100, 0, 1));
            if (method.EnvironmentRule?.AfterSettlement != null) benefit -= (1 - owner.Base.getHealthRatio()) * .5f;
        }

        /// <summary>只读取当前落点的环境和可用余额，保留最合适的途径。</summary>
        internal void Select(ref PracticeQuote best, ActorExtend owner, WorldTile tile, int radius, float clean)
        {
            if (method == null) return;
            var rule = method.EnvironmentRule;
            float rate = rule == null ? 1 : rule.GetMultiplier(owner, rule.ResolveQuality(owner, tile));
            var efficiency = new CultivationEfficiencyResult(aptitude.Intensity, aptitude.Purity,
                aptitude.MainCultibookAffinity, aptitude.AptitudeMultiplier, rate * fraction * aptitude.MethodMultiplier);
            float? stock = rule?.Resource == null || rule.Resource == CultivationResources.WorldWakan ? clean : null;
            var value = new PracticeQuote(owner, tile, method, efficiency, radius, book, benefit, stock);
            if (value.Score > best.Score || fraction == 1 && method == CultivateMethods.Standard) best = value;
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
