using System;
using Newtonsoft.Json.Linq;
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
        saves.World.Register(new SaveSection<MapBox, PotionLedger>("external_potions", "外物魔药", 2,
            _ => Book, (_, book) => Reset(book), book => book.Validate(), new[] { new AddStores() }) { BeforeActors = true });
        saves.WorldCleared += () => Reset(new PotionLedger());
        ProgressionService.ExcludesPractice = owner => Has(owner.Base);
        ActiveAbilityService.Register(new PotionAbilities());
    }

    /// <summary>旧档保留已服用原件与散落遗物。没有城市可凭空补领库存。</summary>
    private sealed class AddStores : ISaveMigration
    {
        /// <inheritdoc/>
        public int FromVersion => 1;
        /// <inheritdoc/>
        public JObject Apply(JObject data)
        {
            data[nameof(PotionLedger.Stores)] = new JObject();
            return data;
        }
    }

    /// <summary>只登记实际服药者，不因恢复而重新服药。</summary>
    private static void Reset(PotionLedger book)
    {
        Book = book;
        roster.Clear();
        foreach (var entry in book.People) roster.Enqueue(entry.Key);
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
        if (!Present(actor) || actor.hasStatus("sleeping") || actor.hasStatus("stunned") || !actor.asset.civ || actor.isBaby()) return "Absent";
        if (Cultisyses.HasAnyCultisys(actor.GetExtend())) return "Conflict";
        var p = Get(actor);
        if (p != null && p.Path != path) return "Conflict";
        if (rank != (p?.Rank ?? 10) - 1) return "Wrong";
        if (rank < PotionLedger.Last) return "Limit";
        if (p != null && p.Digestion < 100) return "Learning";
        if (actor.city?.isAlive() != true) return "NoCity";
        return Book.Stock(actor.city.id, path, rank) > 0 ? null : "Empty";
    }

    /// <summary>赐药可免辅料和取水。无论来自哪个入口，最后都要转移一件本城的同阶原件。</summary>
    internal static bool Drink(Actor actor, Pathway path, int rank, bool gift)
    {
        if (Block(actor, path, rank) != null) return false;
        var (first, second) = PotionFormula.For(actor, path, rank);
        if (!gift && (!PotionFormula.HasWater(actor) || first.Available(actor) < first.Count ||
            second.Available(actor) < second.Count)) return false;
        if (!Book.Drink(actor.id, actor.city.id, path, rank, Now)) return false;
        if (!gift)
        {
            first.Spend(actor);
            second.Spend(actor);
        }
        if (rank == 9) roster.Enqueue(actor.id);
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
        FamilyFarmService.RawGrainId or "wheat" or "herbs" or "honey" => Pathway.Life,
        "berries" or "bananas" => Pathway.Beast,
        "peppers" or "snow_cucumbers" => Pathway.Calamity,
        "evil_beets" or "desert_berries" => Pathway.Demon,
        "mushrooms" or "stone" => Pathway.Chaos,
        "coconut" or "lemons" => Pathway.Miracle,
        _ => null
    };

    /// <summary>全体居民都能发现特殊药材，只有首次自动入门需要满足个人意向。</summary>
    internal static void Gather(Actor actor, string harvest)
    {
        var path = Recipe(harvest);
        if (!path.HasValue || !Cultiway.Const.GeneralSettings.EnableSkillSystems || !Present(actor) ||
            actor.city?.isAlive() != true || !actor.asset.civ || ModClass.I.WorldSaves.Restoring) return;
        int roll = Randy.randomInt(0, 128);
        if (roll < 13) Book.Discover(actor.city.id, path.Value, roll < 9 ? 9 : roll < 12 ? 8 : 7);
        if (!AvailableForWork(actor) || actor.isStarving()) return;
        var p = Get(actor);
        if (p == null)
        {
            if (actor.id % 32 != 0) return;
        }
        else if (p.Path != path.Value || p.Digestion < 100 || p.Rank <= PotionLedger.Last) return;
        Drink(actor, path.Value, (p?.Rank ?? 10) - 1, gift: false);
    }

    /// <summary>附体、战斗和睡眠时不自动调制或施放技能。</summary>
    private static bool AvailableForWork(Actor actor) => !ControllableUnit.isControllingUnit(actor) &&
        !actor.isFighting() && !actor.has_attack_target &&
        !actor.hasStatus("sleeping") && !actor.hasStatus("stunned");

    /// <summary>会自行催生或救治的途径。</summary>
    private static bool NeedsWork(Drinker p) => p.Path == Pathway.Life || p.Path == Pathway.Miracle && p.Rank <= 7;

    /// <summary>按批次检查消化完毕者的调制条件，避免为每次仓库变动扫描全城。离场和死亡分开，不能因跨界查不到人就发放遗物。</summary>
    internal static void Update()
    {
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems) return;
        int count = Math.Min(16, roster.Count);
        for (int i = 0; i < count; i++)
        {
            long id = roster.Dequeue();
            if (!Book.People.TryGetValue(id, out var p)) continue;
            roster.Enqueue(id);
            bool advance = p.Digestion == 100 && p.Rank > PotionLedger.Last;
            if (!advance && (!NeedsWork(p) || p.Next > Now)) continue;
            Actor actor = World.world.units.get(id);
            if (!Present(actor) || !AvailableForWork(actor)) continue;
            if (advance && !actor.isStarving() && actor.city != null && Book.Stock(actor.city.id, p.Path, p.Rank - 1) > 0)
                Drink(actor, p.Path, p.Rank - 1, gift: false);
            if (NeedsWork(p) && p.Next <= Now) PotionAbilities.Work(actor, p);
        }
    }
}
