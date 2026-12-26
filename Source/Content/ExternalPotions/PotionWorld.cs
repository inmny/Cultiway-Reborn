using System;
using System.Collections.Generic;
using Cultiway.Content.FamilyFarming;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>按真实人物编号关联魔药。药品不进入自动疗伤的丹药候选。</summary>
internal static class PotionWorld
{
    /// <summary>当前世界的独立账本。</summary>
    internal static PotionLedger Book { get; private set; } = new();
    /// <summary>轮流检查在场人物，换图或读档时重建。</summary>
    private static readonly Queue<long> roster = new();
    /// <summary>技能、冷却和恢复共用模拟秒。</summary>
    internal static double Now => World.world.getCurWorldTime();

    /// <summary>接入世界资料、能力和修炼互斥。人物恢复之前先恢复所属途径。</summary>
    internal static void Initialize()
    {
        var saves = ModClass.I.WorldSaves;
        saves.World.Register(new SaveSection<MapBox, PotionLedger>("external_potions", "外物魔药", 1,
            _ => Book, (_, book) => Reset(book), book => book.Validate()) { BeforeActors = true });
        saves.WorldCleared += () => Reset(new PotionLedger());
        ProgressionService.ExcludesPractice = owner => Has(owner.Base);
        ActiveAbilityService.Register(new PotionAbilities());
    }

    /// <summary>只登记实际服药者，不因恢复而重新服药。</summary>
    private static void Reset(PotionLedger book)
    {
        Book = book;
        roster.Clear();
        foreach (var entry in book.People) if (NeedsWork(entry.Value)) roster.Enqueue(entry.Key);
    }

    /// <summary>仅按名册实际归属判断，不要求创建人物扩展。</summary>
    internal static bool Has(Actor actor) => actor?.data != null && Book.People.ContainsKey(actor.id);

    /// <summary>本人已服药的状态。</summary>
    internal static Drinker Get(Actor actor) => actor?.data != null && Book.People.TryGetValue(actor.id, out var p) ? p : null;

    /// <summary>附体操作、自动施放和服药都只对真实在场的清醒人物开放。</summary>
    internal static bool Present(Actor actor) => actor != null && !actor.isRekt() && actor.data != null && actor.isAlive() && actor.current_tile != null &&
        !actor.is_unconscious && !actor.isInMagnet() && !actor.isInsideSomething() &&
        ModClass.I.SubWorldManager?.IsAway(actor) != true;

    /// <summary>返回本次无法服药的具体原因，空值表示资格有效。</summary>
    internal static string Block(Actor actor, Pathway path, int rank)
    {
        if (!Present(actor) || !actor.asset.civ || actor.isBaby()) return "Absent";
        if (Cultisyses.HasAnyCultisys(actor.GetExtend())) return "Conflict";
        var p = Get(actor);
        if (p != null && p.Path != path) return "Conflict";
        if (rank != (p?.Rank ?? 10) - 1) return "Wrong";
        if (rank < PotionLedger.Last) return "Limit";
        if (p != null && p.Digestion < 100) return "Learning";
        return Book.Remaining(path, rank) > 0 ? null : "Empty";
    }

    /// <summary>玩家免普通材料，居民用本人刚收获的一份作物调制，二者消耗相同的真实特性。</summary>
    internal static bool Drink(Actor actor, Pathway path, int rank, string ingredient = null)
    {
        if (Block(actor, path, rank) != null) return false;
        if (ingredient != null && actor.inventory.getResource(ingredient) < 1) return false;
        if (!Book.Drink(actor.id, path, rank, Now)) return false;
        if (ingredient != null) actor.takeFromInventory(ingredient, 1);
        if (rank == 9 && path == Pathway.Life || rank == 7 && path == Pathway.Miracle) roster.Enqueue(actor.id);
        return true;
    }

    /// <summary>只接受本人播种或实际收获。批量生产不替任何人消化。</summary>
    internal static void Farm(Actor actor, string harvest = null)
    {
        var p = Get(actor);
        if (p?.Path == Pathway.Life) p.Performed(9, (int)WorldCalendar.Today);
        if (harvest != null) Gather(actor, harvest);
    }

    /// <summary>首批配方只使用本次真正采得的材料，不截取仓库、商队和家庭间的转交。</summary>
    internal static Pathway? Recipe(string material) => material switch
    {
        FamilyFarmService.RawGrainId or "wheat" or "herbs" => Pathway.Life,
        "berries" or "bananas" => Pathway.Beast,
        "peppers" or "snow_cucumbers" => Pathway.Calamity,
        "evil_beets" or "desert_berries" => Pathway.Demon,
        "mushrooms" or "stone" => Pathway.Chaos,
        "coconut" or "lemons" => Pathway.Miracle,
        _ => null
    };

    /// <summary>入门者只调本途径下一阶。未入门者按稳定的人物编号限流。</summary>
    internal static void Gather(Actor actor, string harvest)
    {
        var path = Recipe(harvest);
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems || path == null || !Present(actor) || ControllableUnit.isControllingUnit(actor) ||
            actor.isStarving() || actor.isFighting() || actor.has_attack_target) return;
        var p = Get(actor);
        if (p == null)
        {
            // 同一个人只按固定编号抽选，避免多年收成后整城都被动转入魔药。
            if (actor.id % 32 != 0) return;
        }
        else if (p.Path != path.Value || p.Digestion < 100 || p.Rank <= PotionLedger.Last) return;
        Drink(actor, path.Value, (p?.Rank ?? 10) - 1, harvest);
    }

    private static bool NeedsWork(Drinker p) => p.Path == Pathway.Life || p.Path == Pathway.Miracle && p.Rank <= 7;

    /// <summary>只轮询有非战斗能力的人。离场和死亡分开，不能因跨界查不到人就发放遗物。</summary>
    internal static void Update()
    {
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems) return;
        int count = Math.Min(16, roster.Count);
        for (int i = 0; i < count; i++)
        {
            long id = roster.Dequeue();
            if (!Book.People.TryGetValue(id, out var p)) continue;
            roster.Enqueue(id);
            if (!NeedsWork(p) || p.Next > Now) continue;
            Actor actor = World.world.units.get(id);
            if (!Present(actor) || ControllableUnit.isControllingUnit(actor) || actor.isFighting() ||
                actor.has_attack_target || actor.hasStatus("sleeping") || actor.hasStatus("stunned")) continue;
            PotionAbilities.Work(actor, p);
        }
    }
}
