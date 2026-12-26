using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.ControlledTasks;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Autonomy;

/// <summary>同城需求按实物用途汇总，领用和交付时仍要重新查人、物与库存。</summary>
internal enum Goods { Growth, Recovery, Buff, Longevity, Artifact, Seal, Scroll, Count }

/// <summary>城内物资需求。按日轮换候选人，工单和城市库存共享同一份余量。</summary>
internal sealed class FinishedGoods
{
    private static readonly Dictionary<long, FinishedGoods> markets = new();
    private readonly List<long> residents = new();
    private readonly int[] stock = new int[(int)Goods.Count];
    private readonly int[] requests = new int[(int)Goods.Count];
    private readonly HashSet<long> commissioned = new();
    private readonly HashSet<long> dispatched = new();
    private double next;
    private int cursor;
    private int population;
    /// <summary>已投入时间而缺供给的修士，按既有城库周期重算。</summary>
    private int shortages;

    /// <summary>优先使用当前空间真实库存。人物只在资格复验时被解析。</summary>
    internal static FinishedGoods In(City city)
    {
        if (!markets.TryGetValue(city.id, out var market)) markets[city.id] = market = new FinishedGoods();
        return market;
    }

    internal static void Clear() => markets.Clear();

    /// <summary>丹方和成品共用同一用途。</summary>
    internal static Goods Kind(ElixirAsset recipe) =>
        recipe.ExtendsLife || recipe.Weave?.Any(p => p.Action == DoseAction.Longevity) == true ? Goods.Longevity :
        recipe.Weave?.Any(p => p.Action is DoseAction.Mend or DoseAction.Detox or DoseAction.ClearMind) == true ? Goods.Recovery :
        recipe.Weave?.Any(p => p.Action is DoseAction.Wash or DoseAction.Temper or DoseAction.Focus or DoseAction.Conserve or DoseAction.Anchor) == true ? Goods.Growth :
        recipe.effect_type switch
    {
        ElixirEffectType.Restore => Goods.Recovery,
        ElixirEffectType.StatusGain => recipe.ExtendsLife ? Goods.Longevity : Goods.Buff,
        _ => Goods.Growth
    };

    internal static Goods Kind(Entity item)
    {
        if (item.TryGetComponent(out Elixir dose) && dose.Type != null) return Kind(dose.Type);
        if (item.HasComponent<Artifact>()) return Goods.Artifact;
        if (item.HasComponent<Talisman>()) return Goods.Seal;
        if (item.HasComponent<MagicScroll>()) return Goods.Scroll;
        return Goods.Count;
    }

    private static bool Eligible(Actor actor, City city) => actor?.data != null && actor.isAlive() &&
        actor.city == city && !actor.isBaby() && actor.current_tile != null && !ControllableUnit.isControllingUnit(actor) &&
        !ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) &&
        ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out _, out _) != true;

    /// <summary>每个本地周期只汇总一次。普通居民无须创建个人计划。</summary>
    internal bool Refresh(City city, IEnumerable<Entity> items, double now)
    {
        if (now < next) return false;
        next = now + Cultiway.Const.TimeScales.SecPerDay * (2 + city.id % 3);
        dispatched.Clear();
        commissioned.Clear();
        residents.Clear();
        Array.Clear(stock, 0, stock.Length);
        Array.Clear(requests, 0, requests.Length);
        foreach (var item in items)
        {
            if (!item.IsAvailable()) continue;
            Goods kind = Kind(item);
            if (kind != Goods.Count) stock[(int)kind]++;
        }
        shortages = 0;
        LabourGroup workforce = default;
        foreach (var actor in city.units)
        {
            if (!Eligible(actor, city) || !actor.TryGetExtend(out var owner)) continue;
            workforce.Add(actor);
            // 在制品也占用补库额度，避免一批工匠反复认领同一缺口。
            var inventory = owner.E.GetRelations<InventoryRelation>();
            for (int i = 0; i < inventory.Length; i++)
            {
                Entity work = inventory[i].item;
                if (work.IsNull || !work.TryGetComponent(out CraftSession session)) continue;
                Started(work, session.customer_id);
            }
            residents.Add(actor.id);
            if (Medicine.NearLifespan(actor)) requests[(int)Goods.Longevity]++;
            bool practitioner = owner.HasCultisys<Xian>();
            bool mage = owner.HasCultisys<Magic>();
            if (practitioner && !owner.HasItem<Elixir>() && GrowthOutlook.Read(owner).NeedsSupply) shortages++;
            if (actor.getHealth() < actor.getMaxHealth() || practitioner &&
                owner.GetCultisys<Xian>().wakan < owner.GetWakanRestoreLimit()) requests[(int)Goods.Recovery]++;
            if (practitioner || mage || actor.isWarrior())
            {
                if (!owner.HasItem<Artifact>()) requests[(int)Goods.Artifact]++;
                if (!owner.HasItem<Elixir>()) requests[(int)Goods.Buff]++;
            }
            if (TalismanActiveAbilityProvider.CanCarry(owner) && !owner.HasItem<Talisman>()) requests[(int)Goods.Seal]++;
            if (MagicScrollActiveAbilityProvider.CanCarry(owner) && !owner.HasItem<MagicScroll>()) requests[(int)Goods.Scroll]++;
        }
        population = workforce.Total;
        requests[(int)Goods.Recovery] += workforce.Group / 20;
        Testing.SimulationLab.Active?.Session.Add("goods.group.reviewed", workforce.Group);
        requests[(int)Goods.Growth] = Math.Max(1, population / 10) + shortages;
        return true;
    }

    /// <summary>有使用者时补足缺口。按人口留少量公共储备，避免同类积压。</summary>
    internal int Shortage(Goods kind)
    {
        int reserve = 1 + population / 50;
        int extra = kind == Goods.Growth ? Math.Min(reserve, shortages) : 0;
        int target = Math.Min(requests[(int)kind] + 1, reserve * 2 + extra);
        return target - stock[(int)kind];
    }

    /// <summary>缺口足以签发生产工作时才继续补料。</summary>
    internal bool NeedsFormula(ActorExtend owner)
    {
        foreach (var entry in owner.GetAllMaster<ElixirAsset>())
            if (entry.Item1 != null && Shortage(Kind(entry.Item1)) > 0) return true;
        return false;
    }

    /// <summary>前往工位的器师先为自己补齐首件，其后选择确有空位的同城使用者。</summary>
    internal Actor Commission(Actor maker)
    {
        if (!maker.GetExtend().HasItem<Artifact>()) return maker;
        Actor customer = null;
        int best = 0;
        for (int i = 0; i < Math.Min(32, residents.Count); i++)
        {
            if (cursor >= residents.Count) cursor = 0;
            var target = World.world.units.get(residents[cursor++]);
            if (!Eligible(target, maker.city) || target == maker || commissioned.Contains(target.id) ||
                SupplyOrders.Assigned(target.id) ||
                !maker.current_tile.isSameIsland(target.current_tile)) continue;
            var owner = target.GetExtend();
            if (owner.HasItem<Artifact>() || !owner.HasCultisys<Xian>() && !owner.HasCultisys<Magic>() && !target.isWarrior()) continue;
            int score = (owner.sect != null && owner.sect == maker.GetExtend().sect ? 20 : 0) +
                (target.isWarrior() ? 15 : 0) + DivineSenseBudgetService.Resolve(owner).AvailableArtifactThreads;
            if (score <= best) continue;
            best = score;
            customer = target;
        }
        return customer;
    }

    /// <summary>只有正式占料才占本轮份额。下轮以实际库存及存读后的会话校正。</summary>
    internal void Started(Entity item, long customer)
    {
        if (customer != 0) commissioned.Add(customer);
        if (item.TryGetComponent(out CraftingElixir brewing))
        {
            var recipe = Libraries.Manager.ElixirLibrary.get(brewing.elixir_id);
            if (recipe != null) stock[(int)Kind(recipe)]++;
        }
    }

    /// <summary>预定的使用者离场或已有更好装备时，成品重新入库。只转交本次新制的无主器物。</summary>
    internal static void DeliverArtifact(ActorExtend maker, Entity item, long customer)
    {
        if (customer == 0 || customer == maker.Base.id || maker.Base.city == null ||
            item.TryGetComponent(out ArtifactAttunement attuned) && attuned.life_bound)
        {
            maker.EquipArtifact(item);
            return;
        }
        var city = maker.Base.city;
        city.GetExtend().AddSpecialItem(item);
        var recipient = World.world.units.get(customer);
        if (Eligible(recipient, city) && !SupplyOrders.Assigned(customer) && Fit(recipient.GetExtend(), item) > 0)
            SupplyOrders.Collect(recipient, item);
    }

    /// <summary>按用途缺口选当前有材料的配方，保留研究所需的原料。</summary>
    internal static ElixirAsset Order(ActorExtend owner)
    {
        var city = owner.Base.city;
        if (city == null) return null;
        var market = In(city);
        ElixirAsset best = null;
        int score = 0;
        foreach (var entry in owner.GetAllMaster<ElixirAsset>())
        {
            var recipe = entry.Item1;
            if (recipe == null) continue;
            int value = market.Shortage(Kind(recipe));
            if (value <= score || !recipe.QueryInventoryForIngredients(owner, out var batch) ||
                !DosePlan.CanBrew(owner, batch, recipe)) continue;
            best = recipe;
            score = value;
        }
        return best;
    }

    /// <summary>一件新器物必须放得进接收者预算。已装备时只接受明显改善。</summary>
    internal static int Fit(ActorExtend owner, Entity item)
    {
        if (!item.HasComponent<ArtifactControlProfile>() || !item.HasComponent<ItemLevel>() ||
            item.TryGetComponent(out ArtifactAttunement binding) && binding.life_bound && binding.owner_actor_id != owner.Base.id)
            return 0;
        var budget = DivineSenseBudgetService.Resolve(owner);
        ArtifactControlRules.ResolveLoads(item, owner.Base.id, out float load, out _, out int threads);
        if (load > budget.PreparedHardLimit || threads > budget.AvailableArtifactThreads) return 0;
        var profile = ArtifactAbilityDispatcher.ResolveUseProfile(item);
        float value = profile.defensive + profile.support + (owner.Base.isWarrior() ? profile.offensive * 2 : profile.cultivate);
        if (owner.HasMaster<ElixirAsset>()) value += profile.production * 2;
        var equipped = owner.E.GetRelations<EquippedArtifactRelation>();
        int rank = item.GetComponent<ItemLevel>();
        for (int i = 0; i < equipped.Length; i++)
        {
            var current = equipped[i];
            if (current.locked || current.artifact.TryGetComponent(out ItemLevel level) && level >= rank - 1) return 0;
        }
        return (equipped.Length == 0 ? 50 : 10) + (int)(10 * value);
    }

    /// <summary>库存、藏宝阁与实际交接共用适配判断。</summary>
    internal static int Value(Actor actor, Entity item)
    {
        if (!item.IsAvailable() || actor.isBaby()) return 0;
        var owner = actor.GetExtend();
        if (item.HasComponent<Artifact>()) return Fit(owner, item);
        if (item.HasComponent<Elixir>())
        {
            foreach (Entity held in owner.GetItems())
                if (held.TryGetComponent(out Elixir other) && other.elixir_id == item.GetComponent<Elixir>().elixir_id) return 0;
            return Medicine.Value(owner, item, actor.ai.job?.id, true);
        }
        if (item.HasComponent<MagicScroll>()) return MagicScrollActiveAbilityProvider.CanCarry(owner) && !owner.HasItem<MagicScroll>() ? 40 : 0;
        if (item.HasComponent<Talisman>() && TalismanActiveAbilityProvider.CanCarry(owner) && !owner.HasItem<Talisman>())
            return actor.isWarrior() ? 60 : 40;
        return 0;
    }

    /// <summary>每批限量看人，一人同时只认一份。真正交付前物品留在原处。</summary>
    internal bool Match(City city, Entity item)
    {
        if (residents.Count == 0 || SupplyOrders.Reserved(item) ||
            Kind(item) == Goods.Longevity && requests[(int)Goods.Longevity] == 0) return false;
        int highest = 0;
        Actor best = null;
        int n = Math.Min(16, residents.Count);
        for (int i = 0; i < n; i++)
        {
            if (cursor >= residents.Count) cursor = 0;
            long id = residents[cursor++];
            if (dispatched.Contains(id) || SupplyOrders.Assigned(id)) continue;
            var actor = World.world.units.get(id);
            if (!Eligible(actor, city) || !actor.current_tile.isSameIsland(city.getTile())) continue;
            int score = Value(actor, item);
            if (score <= highest) continue;
            best = actor;
            highest = score;
        }
        if (best == null) return false;
        dispatched.Add(best.id);
        SupplyOrders.Collect(best, item);
        return true;
    }
}
