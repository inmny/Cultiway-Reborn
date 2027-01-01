using System;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.Autonomy;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Core.Progression;
using Cultiway.Core.SubWorlds;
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
    /// <summary>首次调制和服用可能在同一轮发生，人物只排一次。</summary>
    private static readonly HashSet<long> queued = new();
    /// <summary>主图工作、交易和落地物使用主图时间，随身状态读取所在空间。</summary>
    internal static double Now => World.world.getCurWorldTime();

    /// <summary>随人物读当前空间的时钟，城册未出行者沿用主图。</summary>
    internal static double TimeOf(Actor actor) => ModClass.I.SubWorldManager?.TimeOf(actor) ?? Now;

    /// <summary>保留跨界前已经过的日数和不足一日的零头。</summary>
    internal static int Today(Actor actor, Drinker p) =>
        (int)Math.Max(0, Math.Floor(WorldCalendar.DayAt(TimeOf(actor)) + (p?.DayBias ?? 0) + 1e-8));

    /// <summary>过门时只换算已有截止时刻，读档恢复访客不重放。</summary>
    private static void Shift(ActorExtend owner, double delta)
    {
        var actor = owner.Base;
        PotionSources.Forget(actor.id);
        var p = Get(actor);
        if (p == null) return;
        double Due(double at) => at <= 0 ? 0 : Math.Max(0, at + delta);
        // 目的地时钟较早时，负时间段的灵性先结清，余下部分继续按当地秒数恢复。
        if (p.Updated + delta < 0) p.Spirit = p.Balance(-delta);
        p.Updated = Math.Max(0, p.Updated + delta);
        p.Next = Due(p.Next);
        p.FormUntil = Due(p.FormUntil);
        p.HiddenUntil = Due(p.HiddenUntil);
        p.CheckAt = Due(p.CheckAt);
        p.FrenzyUntil = Due(p.FrenzyUntil);
        foreach (int key in new List<int>(p.Ready.Keys)) p.Ready[key] = Due(p.Ready[key]);
        p.Duty = null;
        p.RetryAt = 0;
    }

    /// <summary>只有确需在场的行动锁住本人。普通特性与留瓶由稳定编号关联。</summary>
    internal static bool HoldsBody(Actor actor)
    {
        long id = actor.id;
        var p = Get(actor);
        return Book.Guards.ContainsKey(id) || PotionRivalry.InDuel(id) ||
            PotionHeist.Plans.TryGetValue(id, out var plan) && plan.until > Now ||
            p != null && (p.Wild || p.Active || p.Divine || p.Attuning || p.FrenzyUntil > Now ||
                p.Duty?.Until > Now || p.FormUntil > Now || p.HiddenUntil > Now ||
                Core.Skills.SkillCastPayment.IsPending(actor.GetExtend())) ||
            Book.Packs.TryGetValue(id, out var bag) && bag.Exists(item => item.Pending);
    }

    /// <summary>接入世界资料、能力和修炼互斥。人物恢复之前先恢复所属途径。</summary>
    internal static void Initialize()
    {
        var saves = ModClass.I.WorldSaves;
        saves.World.Register(new SaveSection<MapBox, PotionLedger>("external_potions", "外物魔药", 8,
            _ => Book, (_, book) => Reset(book), book => book.Validate(), new ISaveMigration[] { new AddStores(), new AddItems(), new AddOffices(), new AddDigestion(), new AddWild(), new AddSocieties(), new AddAuthority() }) { BeforeActors = true });
        CircleNames.Initialize();
        PotionSociety.RegisterActs();
        saves.WorldRestored += PotionSociety.Restore;
        saves.WorldRestored += PotionSources.Restore;
        SettlementStock.Departed += (carrier, from, to) =>
        {
            if (Cultiway.Const.GeneralSettings.EnableSkillSystems) Book.Dispatch(carrier.id, from.id, to.id);
        };
        SettlementStock.Arrived += (carrier, city, delivered) => Book.Receive(carrier.id, city.id, delivered);
        SubWorldManager.Removed += id => Book.ReleaseGround(id);
        Core.SubWorlds.Runtime.SubWorldRuntime.StepCompleted += PotionSources.CollectLocal;
        SubWorldManager.PersonalClockShifted += Shift;
        SubWorldManager.PersonalCalendarShifted += (owner, delta) =>
        {
            if (Get(owner.Base) is { } p) p.DayBias -= delta;
        };
        saves.WorldCleared += () => Reset(new PotionLedger());
        ProgressionService.ExcludesPractice = owner => PotionEffects.Awakening || PotionEffects.Summoning || Has(owner.Base);
        Systems.Render.RealmDisplayRenderSystem.RegisterAppearance(PotionAspects.Read);
        ActiveAbilityService.Register(new PotionAbilities());
        ActorExtend.RegisterActionBeforeBeAttacked(Evade);
        Core.Combat.Tactical.CombatWorldService.PriorityOpponent = PotionRivalry.PriorityTarget;
    }

    /// <summary>奇迹途径沿用受击前闪避判定，不影响饥饿、衰老和环境伤害。</summary>
    /// <param name="self">受击者。</param>
    /// <param name="attacker">攻击来源。</param>
    /// <param name="elements">本次伤害的元素组成。</param>
    /// <param name="type">原版攻击类型。</param>
    /// <param name="damage">闪避成功后清零本次伤害。</param>
    /// <param name="ignoreReduction">本次攻击是否无视减伤。</param>
    private static void Evade(ActorExtend self, BaseSimObject attacker, ref ElementComposition elements,
        ref AttackType type, ref float damage, ref bool ignoreReduction)
    {
        if (damage <= 0 || type != AttackType.Weapon || attacker?.a == null || self.Base.is_unconscious) return;
        var p = Get(self.Base);
        if (p == null || p.Evasion <= 0 || !Fortune.Chance(self, FortuneUse.Defense, p.Evasion)) return;
        damage = 0;
        if (self.Base.is_visible)
            EffectsLibrary.spawnAt("fx_dodge", self.Base.current_position, self.Base.actor_scale)?.attachTo(self.Base);
    }

    /// <summary>旧档持有人仍可自行选择容纳，未开始时沿用字段默认值。</summary>
    private sealed class AddAuthority : ISaveMigration
    {
        /// <inheritdoc/>
        public int FromVersion => 7;
        /// <inheritdoc/>
        public JObject Apply(JObject data) => data;
    }

    /// <summary>旧真神和支柱释放原来锁定的两份序列一，未完成的仪式保持原状。</summary>
    private sealed class AddSocieties : ISaveMigration
    {
        /// <inheritdoc/>
        public int FromVersion => 6;
        /// <inheritdoc/>
        public JObject Apply(JObject data)
        {
            data[nameof(PotionLedger.Societies)] = new JObject();
            if (data["People"] is not JObject people || data["Packs"] is not JObject packs) return data;
            foreach (var pair in people.Properties())
            {
                if (pair.Value.Value<bool>("Divine") != true || pair.Value["Pledged"] is not JArray items ||
                    items.Count != (pair.Value.Value<bool>("Pillar") ? 5 : 3)) continue;
                if (packs[pair.Name] == null) packs[pair.Name] = new JArray();
                var bag = (JArray)packs[pair.Name];
                for (int i = 0; i < 2; i++)
                {
                    var item = items[1];
                    item.Remove();
                    bag.Add(item);
                }
            }
            return data;
        }
    }

    /// <summary>旧档没有吞噬记录，原有人物和携带主材的生物保持原状。</summary>
    private sealed class AddWild : ISaveMigration
    {
        /// <inheritdoc/>
        public int FromVersion => 5;
        /// <inheritdoc/>
        public JObject Apply(JObject data) => data;
    }

    /// <summary>旧档保留进度，不把存档此前经过的年份算成消化时间。</summary>
    private sealed class AddDigestion : ISaveMigration
    {
        /// <inheritdoc/>
        public int FromVersion => 4;
        /// <inheritdoc/>
        public JObject Apply(JObject data)
        {
            if (data["People"] is JObject people)
                foreach (var pair in people.Properties())
                {
                    pair.Value[nameof(Drinker.AdaptedDay)] = -1;
                    pair.Value[nameof(Drinker.DutyDay)] = -1;
                }
            return data;
        }
    }

    /// <summary>旧人物均从九起步，没有预留特性和仪式投入。</summary>
    private sealed class AddOffices : ISaveMigration
    {
        /// <inheritdoc/>
        public int FromVersion => 3;
        /// <inheritdoc/>
        public JObject Apply(JObject data)
        {
            if (data["People"] is JObject people)
                foreach (var pair in people.Properties()) pair.Value["First"] = 9;
            return data;
        }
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

    /// <summary>二版的未服主材仍在原城仓。背包、药架与掉落均从空开始。</summary>
    private sealed class AddItems : ISaveMigration
    {
        /// <inheritdoc/>
        public int FromVersion => 2;
        /// <inheritdoc/>
        public JObject Apply(JObject data)
        {
            data[nameof(PotionLedger.Packs)] = new JObject();
            data[nameof(PotionLedger.Shelves)] = new JObject();
            data[nameof(PotionLedger.Ground)] = new JObject();
            return data;
        }
    }

    /// <summary>登记有晋升或服用需求的人。</summary>
    internal static void Track(long id)
    {
        if (queued.Add(id)) roster.Enqueue(id);
    }

    /// <summary>读档只恢复待办和归属，不重复调制。</summary>
    private static void Reset(PotionLedger book)
    {
        Book = book;
        Cultiway.Content.Patch.PatchPotionBody.Pending = default;
        PotionSources.Clear();
        PotionRaid.Clear();
        book.IndexSocieties();
        book.IndexFreight();
        PotionRivalry.Clear();
        PotionRites.Clear();
        roster.Clear();
        queued.Clear();
        PotionSearch.Clear();
        PotionAffinity.Cursor = 0;
        PotionHeist.Plans.Clear();
        foreach (long id in book.People.Keys) Track(id);
        foreach (var pair in book.Packs)
            if (pair.Value.Exists(item => item.Pending)) Track(pair.Key);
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
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems || ModClass.I.WorldSaves.Restoring ||
            !Present(actor) || Get(actor)?.Wild == true || actor.hasStatus("sleeping") || actor.hasStatus("stunned") || !actor.asset.civ || actor.isBaby()) return "Absent";
        if (Cultisyses.HasAnyCultisys(actor.GetExtend())) return "Conflict";
        var p = Get(actor);
        if (p == null && PotionAffinity.Strength(actor) < PotionAffinity.Threshold) return "Weak";
        if (p != null && p.Path != path) return "Conflict";
        if (rank != (p?.Rank ?? 10) - 1) return "Wrong";
        if (rank < PotionLedger.Last) return "Limit";
        if (p != null && p.Digestion < 100) return "Learning";
        if (Book.Held(actor.id, path, rank, true) != null) return null;
        if (actor.city?.isAlive() != true || actor.current_tile.zone?.city != actor.city) return "NoCity";
        long city = actor.city.id;
        return Book.Ready(actor.id, city, path, rank) != null || Book.HasMaterial(actor.id, city, path, rank)
            ? null : "Empty";
    }

    /// <summary>核对调制条件，玩家可以留瓶或存入本城交给其他居民。</summary>
    internal static bool CanBrew(Actor actor, Pathway path, int rank)
    {
        if (Block(actor, path, rank) != null || actor.city?.isAlive() != true || actor.current_tile.zone?.city != actor.city ||
            Book.Held(actor.id, path, rank, true) != null || !Book.HasMaterial(actor.id, actor.city.id, path, rank)) return false;
        var (first, second) = PotionFormula.For(actor, path, rank);
        return PotionFormula.HasWater(actor) && first.Available(actor) >= first.Count &&
               second.Available(actor) >= second.Count;
    }

    /// <summary>先核对配方，装瓶未成交时原路退料。留瓶不会让尚未服药的人入门。</summary>
    internal static bool Brew(Actor actor, Pathway path, int rank, bool keep)
    {
        if (!CanBrew(actor, path, rank)) return false;
        var (first, second) = PotionFormula.For(actor, path, rank);
        var city = actor.city;
        if (!SettlementStock.Supply(actor,
                () => actor.city == city && Book.Brew(actor.id, city.id, path, rank, keep),
                first.Ingredient, second.Ingredient)) return false;
        if (!keep) Track(actor.id);
        return true;
    }

    /// <summary>优先使用已有成品。仅明确赐药才能免辅料现调现喝，居民自行调制后下一轮再服用。</summary>
    internal static bool Drink(Actor actor, Pathway path, int rank, bool gift)
    {
        if (Block(actor, path, rank) != null) return false;
        long city = actor.city?.id ?? 0;
        var bottle = Book.Ready(actor.id, city, path, rank);
        if (bottle == null)
        {
            if (!gift) return Brew(actor, path, rank, keep: false);
            if (!Book.Brew(actor.id, city, path, rank, false)) return false;
        }
        else if (!gift && bottle.Keep) return false;
        if (!Book.Drink(actor.id, city, path, rank, Now)) return false;
        Get(actor).Adapt(Today(actor, Get(actor)));
        Track(actor.id);
        actor.setStatsDirty();
        if (rank == 1) Book.Manifest(actor.id, path);
        if (rank <= 4) PotionTitle.Announce(actor);
        return true;
    }

    /// <summary>玩家只交回本人持有且仍在显示的那件物品。</summary>
    internal static bool Deposit(Actor actor, PotionItem item) => Present(actor) &&
        actor.city?.isAlive() == true && actor.current_tile.zone?.city == actor.city && Book.Deposit(actor.id, actor.city.id, item);

    /// <summary>只有有效扮演提高消化进度时才请求重算。</summary>
    /// <param name="actor">实际执行者。</param>
    /// <param name="p">执行者的魔药记录。</param>
    /// <param name="rank">正在扮演的序列。</param>
    /// <param name="day">结算的世界日。</param>
    /// <param name="source">实际完成的行为。</param>
    internal static void Performed(Actor actor, Drinker p, int rank, int day, DigestionSource source = DigestionSource.Skill)
    {
        int before = p.Digestion;
        p.Performed(rank, day, source);
        if (before != p.Digestion) actor.setStatsDirty();
    }

    /// <summary>只接受本人播种或实际收获。批量生产不替任何人消化。</summary>
    internal static void Farm(Actor actor, string harvest = null)
    {
        var p = Get(actor);
        if (p != null && Present(actor) && (p.Path == Pathway.Life && p.Rank == 9 || p.Path == Pathway.Chaos && p.Rank == 5))
            Performed(actor, p, p.Rank, Today(actor, p), DigestionSource.Farm);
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
        long warehouse = actor.current_tile.zone?.city == actor.city ? actor.city.id : 0;
        int roll = Randy.randomInt(0, 128);
        var p = Get(actor);
        bool found = p != null && p.Path == path.Value && p.Digestion == 100 &&
            p.Rank is >= 1 and <= 7 && roll < Math.Max(1, p.Rank - 1) &&
            Book.Discover(warehouse, p.Path, Math.Max(1, p.Rank - 1), actor.id);
        if (!found && roll < 13) Book.Discover(warehouse, path.Value, roll < 9 ? 9 : roll < 12 ? 8 : 7, actor.id);
        if (!AvailableForWork(actor) || actor.isStarving()) return;
        if (p == null)
        {
            if (PotionAffinity.Strength(actor) < PotionAffinity.Threshold) return;
            PotionAffinity.Choose(actor);
            return;
        }
        else if (p.Path != path.Value || p.Digestion < 100 || p.Rank <= PotionLedger.Last) return;
        Drink(actor, path.Value, (p?.Rank ?? 10) - 1, gift: false);
    }

    /// <summary>附体、战斗和睡眠时不自动调制或施放技能。</summary>
    internal static bool AvailableForWork(Actor actor) => !ControllableUnit.isControllingUnit(actor) &&
        !actor.isFighting() && !actor.has_attack_target &&
        !actor.hasStatus("sleeping") && !actor.hasStatus("stunned");

    /// <summary>会自行催生或救治的途径。</summary>
    private static bool NeedsWork(Drinker p) => p.Path == Pathway.Life || p.Path == Pathway.Miracle && p.Rank <= 7;

    /// <summary>按批次检查消化完毕者的调制条件，避免为每次仓库变动扫描全城。离场和死亡分开，不能因跨界查不到人就发放遗物。</summary>
    internal static void Update()
    {
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems || ModClass.I.WorldSaves.Restoring) return;
        PotionRivalry.MaintainDuels();
        if (Book.Guards.Count > 0)
        {
            var remove = new List<long>();
            foreach (var pair in Book.Guards)
            {
                var guard = World.world.units.get(pair.Value.Unit);
                if (guard == null || !guard.isAlive() || pair.Value.Until <= Now || !Book.People.ContainsKey(pair.Key))
                    remove.Add(pair.Key);
                else PotionRivalry.Assist(World.world.units.get(pair.Key), guard);
            }
            foreach (long owner in remove)
            {
                var guard = World.world.units.get(Book.Guards[owner].Unit);
                PotionRivalry.Forget(Book.Guards[owner].Unit);
                Book.Guards.Remove(owner);
                if (Present(guard)) guard.die(pDestroy: true, pCountDeath: false, pLogFavorite: false);
            }
        }
        PotionSearch.PickUpNearby();
        PotionSources.RecoverMissing();
        PotionAffinity.Visit();
        // 普通规模下约六秒轮到一遍。超大名册仍限制每秒工作量，轮到时补算经过的日数。
        int count = Math.Min(roster.Count, Math.Min(64, Math.Max(16, (roster.Count + 5) / 6)));
        if (count == 0) return;
        for (int i = 0; i < count; i++)
        {
            long id = roster.Dequeue();
            queued.Remove(id);
            if (!Book.People.TryGetValue(id, out var p))
            {
                if (!Book.Packs.TryGetValue(id, out var pack)) continue;
                var pending = pack.Find(item => item.Pending);
                if (pending == null) continue;
                Track(id);
                Actor rookie = World.world.units.get(id);
                if (Present(rookie) && AvailableForWork(rookie) && !rookie.isStarving())
                    Drink(rookie, (Pathway)(pending.Key / 10), 9, gift: false);
                continue;
            }
            Actor actor = World.world.units.get(id);
            Track(id);
            if (actor == null || actor.isRekt() || !actor.isAlive())
            {
                PotionSources.CheckLater(id);
                continue;
            }
            if (actor.isBaby()) continue;
            int today = Today(actor, p);
            if (ModClass.I.SubWorldManager.Locate(actor, out var local, out _) &&
                (local.Clock.IsPaused || local.Evacuating)) continue;
            p.AdvanceAuthority(today);
            if (p.Wild)
            {
                if (Present(actor))
                {
                    PotionWildlife.Tick(actor, p);
                    if (Present(actor) && p.FrenzyUntil <= Now && !PotionRivalry.Seek(actor, p))
                        PotionSearch.Attract(actor, p);
                }
                continue;
            }
            int before = p.Digestion;
            p.Adapt(today);
            if (before != p.Digestion) actor.setStatsDirty();
            if (!Present(actor)) continue;
            if (p.Rank <= 4 || p.BoundAuthority)
            {
                PotionWildlife.Tick(actor, p);
                if (p.FrenzyUntil > Now) continue;
            }
            if (PotionRivalry.InDuel(actor.id)) continue;
            if (AvailableForWork(actor)) PotionCongregation.Tick(actor, p);
            if (p.Rank <= 1 && PotionRaid.Seek(actor, p)) continue;
            if (p.Rank <= 6) PotionRites.Tick(actor, p);
            if (p.Active && PotionRites.Act(actor, p)) continue;
            if (PotionRivalry.Seek(actor, p)) continue;
            PotionSearch.Attract(actor, p);
            bool advance = p.Digestion == 100 && p.Rank > PotionLedger.Last;
            if (!advance && (!NeedsWork(p) || p.Next > Now)) continue;
            if (!AvailableForWork(actor)) continue;
            if (advance && !actor.isStarving() && (Book.HasMaterial(id, actor.city?.id ?? 0, p.Path, p.Rank - 1) ||
                Book.Ready(id, actor.city?.id ?? 0, p.Path, p.Rank - 1) != null))
                Drink(actor, p.Path, p.Rank - 1, gift: false);
            if (NeedsWork(p) && p.Next <= Now) PotionAbilities.Work(actor, p);
        }
    }
}
