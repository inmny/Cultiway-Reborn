using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Content.Persistence;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Autonomy;

/// <summary>无特殊身份的城镇新生人口按出生年和亚种合计。已经有身份的居民始终保留个人记录。</summary>
internal static partial class PopulationRegister
{
    private const string Key = "Cultiway.Residents.V1";
    private const int DisbandBudget = 24;
    private const string RefugeKey = "Cultiway.Displaced.V1";
    private const string OriginKey = "Cultiway.Residents.Origin";
    private const string BirthKey = "Cultiway.Residents.Year";
    private const string TermKey = "Cultiway.Residents.Term";
    private const string LifeKey = "Cultiway.Residents.Lifespan";
    private static List<Census> displaced;
    private static long reliefMonth = -1;
    private static ConditionalWeakTable<CityData, Census> towns = new();

    /// <summary>一批同年生、同种的居民。寿限沿用出生时的居民资料。</summary>
    private sealed partial class Cohort
    {
        public string Species;
        public long Subspecies;
        public int Year, Adult, Lifespan, People;
        /// <summary>保留原版永生和无寿限状态。空值表示尚未检查旧档的个人快照。</summary>
        public bool? Immortal;
        public int Shortfall;
        /// <summary>人均营养和用餐余量。旧档第一次结算时从原有个人资料读取。</summary>
        public double? Nutrition;
        public double BirthCost;
        internal int Level => (int)Math.Max(0, Math.Floor(Nutrition ?? 100 - Shortfall));
        /// <summary>随身口粮和不足一个代谢周期的欠量。</summary>
        public double Rations, Hunger;
    }

    /// <summary>随城市原版存读。个人口粮、田庄余粮和已入库物资分别记账。</summary>
    private sealed partial class Census
    {
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Include)]
        public long Month;
        public int LastTile = -1;
        public long Country;
        public List<Cohort> Residents = new();
        [JsonIgnore] public int Count;
        [JsonIgnore] public long Revision;
        [JsonIgnore] public bool Dirty;
    }

    private static Census Read(CityData data)
    {
        data.get(Key, out string json, "");
        if (string.IsNullOrEmpty(json)) return new Census();
        var census = Decode(json);
        Recount(census, data.id);
        return census;
    }

    private static Census Local(City city)
    {
        if (towns.TryGetValue(city.data, out var book)) return book;
        book = towns.GetValue(city.data, Read);
        PrepareForms(book, city);
        return book;
    }
    internal static int Count(City city) => Local(city).Count;
    internal static void Clear()
    {
        SettlementWatch.Clear();
        ResetExecution();
        ResetDistricts();
        arrivals.Clear();
        ClearCounts();
        ResetDirectory();
        lifetime.Cancel();
        lifetime.Dispose();
        lifetime = new();
        words = null;
        pages?.Dispose();
        pages = null;
        occasions = null;
        equipmentOwners.Clear();
        sectMembers.Clear();
        spouses.Clear();
        ClearDeadlines();
        towns = new();
        displaced = null;
        displacedDirty = false;
        reliefMonth = -1;
    }

    private static List<Census> Refugees()
    {
        if (displaced != null) return displaced;
        string json = null;
        World.world.map_stats.custom_data?.get(RefugeKey, out json, "");
        displaced = string.IsNullOrEmpty(json) ? new List<Census>() : JsonConvert.DeserializeObject<List<Census>>(json, LedgerSettings);
        foreach (var group in displaced) Recount(group, group.Country);
        return displaced;
    }

    internal static long DisplacedCount() => Refugees().Sum(c => c.Residents.Sum(r => (long)r.People));

    private static void StoreRefugees()
    {
        ResetDirectory();
        displaced.RemoveAll(c => c.Residents.Count == 0);
        displacedDirty = true;
    }

    /// <summary>只发布数量和版本。所有城市、难民和洞天在正式快照边界发布数据。</summary>
    private static void Store(City city, Census census)
    {
        census.Residents.RemoveAll(row => row.People <= 0);
        Recount(census, city.id);
        PrepareForms(census, city);
        census.Revision++;
        ResetDirectory();
        countsDirty = true;
        if (census.Count > 0 && city.isAlive() && city.getTile() is { } tile) census.LastTile = tile.data.tile_id;
        census.Dirty = true;
        Testing.SimulationLab.Active?.Session.Add("roll.changed");
        city.setStatusDirty();
    }

    /// <summary>保护氏族、修行者及任务人物，避免有继承关系的新生儿失去个人身份。</summary>
    private static bool Ordinary(Actor actor) => actor != null && actor.data != null && actor.isAlive() &&
        !actor.hasClan() && !actor.isImportantPerson() && !actor.isWarrior() &&
        actor.TryGetExtend(out var owner) && owner.sect == null && !owner.HasCultisys<Xian>() &&
        !owner.HasCultisys<Knight>() && !owner.HasCultisys<Magic>() && !owner.HasCultisys<Yao>();

    /// <summary>原版已决定生育后才申请名额。仅同城同亚种、仍有住房时可用。</summary>
    internal static bool TryBirth(Actor parent, Actor partner, bool immediate = false)
    {
        if (ExternalPotions.PotionAffinity.FullBirth(parent) || ExternalPotions.PotionAffinity.FullBirth(partner)) return false;
        var city = parent?.city;
        if (!WorldLawLibrary.world_law_civ_babies.isEnabled() || city == null || !city.isAlive() || city.isInDanger() ||
            !Ordinary(parent) || !Ordinary(partner) || partner.city != city ||
            parent.subspecies == null || parent.subspecies != partner.subspecies || partner.asset != parent.asset ||
            WorldLawLibrary.world_law_civ_limit_population_100.isEnabled()) return false;
        var census = Local(city);

        double now = World.world.getCurWorldTime();
        long month = WorldCalendar.MonthIndex(now);
        if (census.Count > 0 && census.Month != month) return false;
        if (census.Count == 0) census.Month = month;
        int year = WorldCalendar.Year(now);
        long species = parent.subspecies.id;
        // 天赋先于显示决定。原版接手的孩子继续走完整的父母遗传和人物初始化。
        long home = parent.family?.id ?? -Math.Min(parent.id, partner.id);
        int sequence = ++census.Births;
        uint roll = Mix(home, year, sequence);
        if (Favoured(parent, roll))
        {
            // 即便城市已满员，罕见命格也从出生起拥有父母、遗传和正式单位编号。
            Store(city, census);
            var child = BabyMaker.makeBaby(parent, partner, pAddToFamily: true);
            if (immediate) child.justBorn();
            GrantGift(child, roll);
            return true;
        }
        if (!SpaceFor(city, census).OnLedger(ActiveQuota(city), roll))
        {
            Store(city, census);
            return false;
        }
        bool individual = roll % 16 == 2;
        var row = individual ? null : census.Residents.Find(r => r.Person == 0 && r.Sections == null && r.Year == year &&
            r.Shortfall == 0 && r.Nutrition == SimGlobals.m.nutrition_start_level_baby && r.Rations == 0 &&
            r.Subspecies == species && r.Species == parent.asset.id && r.Home == home && r.Parent == parent.id && r.Other == partner.id);
        if (row == null)
        {
            row = new Cohort { Species = parent.asset.id, Subspecies = species, Year = year,
                Nutrition = SimGlobals.m.nutrition_start_level_baby,
                Adult = Math.Max(1, (int)Math.Ceiling(parent.subspecies.age_adult)),
                Lifespan = Math.Max(1, (int)parent.stats[strings.S.lifespan]), Home = home, Domicile = Administration.DistrictSettlement.Address(parent), Parent = parent.id, Other = partner.id };
            if (individual) Name(census, city, row);
            census.Residents.Add(row);
        }
        row.Grow(1);
        long born = row.IdAt(row.People - 1);
        // 登神后后代仍可直接入册，不需要为传递血脉生成在场单位。
        if (Cultiway.Const.GeneralSettings.EnableSkillSystems && !ModClass.I.WorldSaves.Restoring)
            ExternalPotions.PotionWorld.Book.RecordBirth(born, parent.id, partner.id, year);
        if (OpportunityWorld.Current.Newborn(city.getTile(), born, species, month, row.Adult))
        {
            var individualRow = row.People == 1 ? row : row.TakePerson(born);
            if (individualRow != row) census.Residents.Add(individualRow);
            Name(census, city, individualRow);
        }
        directBorn++;
        city.status.housing_free = Math.Max(0, city.status.housing_free - 1);
        Store(city, census);
        BabyHelper.countMakeChild(parent, partner);
        RecordBirths(1);
        city.increaseBirths();
        city.kingdom?.increaseBirths();
        parent.subspecies.increaseBirths();
        parent.family?.increaseBirths();
        Testing.SimulationLab.Active?.Session.Add("population.virtual.birth");
        return true;
    }

    /// <summary>每个本地月代谢四次，使用同一份小麦营养单位。</summary>
    private static double Demand(Cohort row, Subspecies species)
    {
        if (species?.needs_food != true) return 0;
        int rate = species.getMetabolicRate();
        return row.People * (double)Math.Max(0, rate) * 4 / Math.Max(1, ResourceLibrary.wheat.restore_nutrition);
    }

    /// <summary>供原有农业调度预测下个收获季的供需。</summary>
    internal static double MonthlyFood(City city)
    {
        double units = 0;
        foreach (var row in Local(city).Residents) units += Demand(row, World.world.subspecies.get(row.Subspecies));
        return units;
    }

    /// <summary>供餐、路粮和洞天共用一个扣减入口。按人均数值结转，批量计算不创建人物。</summary>
    private static void Feed(City city, Census census)
    {
        if (!WorldLawLibrary.world_law_hunger.isEnabled()) return;
        foreach (var row in census.Residents)
        {
            if (row.People <= 0) continue;
            var species = World.world.subspecies.get(row.Subspecies);
            if (species?.needs_food != true) continue;
            int rate = Math.Max(0, species.getMetabolicRate());
            double full = Math.Max(1, (int)((AssetManager.actor_library.get(row.Species)?.nutrition_max ?? 100) +
                species.base_stats_meta["max_nutrition"]));
            if (!row.Nutrition.HasValue && row.Identity != null)
                row.Nutrition = Newtonsoft.Json.Linq.JObject.Parse(row.Identity).Value<int?>("nutrition");
            double start = Math.Clamp(row.Nutrition ?? full - row.Shortfall * 4d * rate, 0, full);
            double spent = row.BirthCost;
            row.BirthCost = 0;
            double cost = rate * 4d + spent;
            // 先补当月消耗。饥饿或生育后的家庭每月可额外补回一份口粮。
            double refill = Math.Min(full - start, WheatValue);
            double demand = row.People * (cost + refill) / WheatValue;
            double issued = Serve(city, census, species, demand - row.Rations / 4);
            census.Eaten += issued;
            row.Rations += issued * 4;
            double eaten = Math.Min(demand, row.Rations / 4);
            row.Rations = Math.Max(0, row.Rations - eaten * 4);
            double balance = start + eaten * WheatValue / row.People - spent;
            row.Nutrition = Math.Clamp(balance - 4 * rate, 0, full);
            double missing = cost * row.People / WheatValue - eaten;
            if (missing <= 1e-7)
            {
                row.Hunger = 0;
                row.Shortfall = 0;
            }
            else
            {
                census.Deficit += missing;
                row.Hunger += missing * WheatValue / row.People;
                row.Shortfall++;
            }
            if (row.Nutrition > 0 || rate == 0) continue;
            // 同原版每次营养扣至零时受到一次最大生命比例的饥饿伤害。
            int hits = Math.Clamp(5 - (int)Math.Ceiling(balance / rate), 1, 4);
            row.Wounds += hits * Math.Max(1, (int)Math.Round(100 * SimGlobals.m.starvation_damage_multiplier));
            if (row.Wounds >= 100) row.Lose(row.People, AttackType.Starvation);
        }
    }

    /// <summary>等本期所有城完成供养再择地，避免总由列表最后的城市迁出。</summary>
    private static readonly Queue<City> arrivals = new();

    /// <summary>优先迁入邻城。规模悬殊时也考虑同国陆路可达的远城。</summary>
    private static void Migrate(City city, Census census)
    {
        if (!WorldLawLibrary.world_law_civ_migrants.isEnabled() || city.kingdom == null || city.getTile() == null) return;
        int present = Residents(city);
        int overflow = present - Beds(city);
        bool shortage = census.Flour < census.Need && census.Residents.Any(row => row.Shortfall > 0);
        if (census.Month < census.SettlingUntil && !shortage && overflow <= 0) return;
        bool expanding = census.Adults > 30 && census.Flour > census.Need * 6 && !city.isInDanger();
        bool crowded = HousingPressure(city, census) >= 0 || present >= Beds(city) * .95;
        if (!crowded && !shortage && !expanding) return;
        City destination = null, sponsor = null;
        double best = double.MinValue;
        foreach (var other in city.kingdom.getCities())
        {
            if (other == city || !other.isAlive() || other.isInDanger() || other.getTile() == null) continue;
            var target = Local(other);
            if (target.Count > 0 && target.Month != census.Month) continue;
            int settled = Residents(other);
            int free = Beds(other) - settled;
            bool pioneer = expanding && settled * 4L < present;
            if (!crowded && !shortage && !pioneer) continue;
            if (target.LastShortage + 3 <= target.Month && free < 4 && settled * 4L < present && (sponsor == null || settled < Residents(sponsor)) &&
                Connection(city, other, out _) != Passage.None) sponsor = other;
            free = ReceivingRoom(other, target, free);
            if (free <= 0 || overflow <= 0 && free <= Math.Max(1, target.Adults / 16)) continue;
            double supply = other.getTotalFood() + target.Flour;
            if (!pioneer && WorldLawLibrary.world_law_hunger.isEnabled() && supply < Math.Max(1, target.Need)) continue;
            // 拥挤程度接近时优先填补有田地、缺劳力和短途可达的村庄。
            double vacancy = (double)free / Math.Max(1, Beds(other));
            double jobs = Math.Min(1d, (double)target.Fields / Math.Max(1, target.Adults));
            double score = vacancy + jobs + 2 * Math.Min(1, supply / Math.Max(1, 6 * LocalNeed(other, target)));
            if (city.neighbours_cities_kingdom.Contains(other)) score += .5;
            if (score <= best || Connection(city, other, out _) == Passage.None) continue;
            best = score;
            destination = other;
        }
        if (destination == null && sponsor != null && Sponsor(city, census, sponsor, Local(sponsor))) destination = sponsor;
        if (destination == null) return;
        int limit = Math.Max(overflow, Math.Max(4, present / 50));
        // 普通迁移不能把原城最后一批成年劳力送空。
        limit = Math.Min(limit, Math.Max(0, census.Adults - 4));
        limit = ReceivingRoom(destination, Local(destination), limit);
        if (limit > 0 && Depart(city, census, destination, limit)) Store(city, census);
    }

    /// <summary>沿用国王原有的选址与移民任务，在有拥挤聚落时提高尝试机会。</summary>
    internal static bool Crowded(Kingdom kingdom)
    {
        if (kingdom == null || !WorldLawLibrary.world_law_civ_migrants.isEnabled() ||
            !WorldLawLibrary.world_law_kingdom_expansion.isEnabled()) return false;
        foreach (var city in kingdom.getCities())
            if (city.isAlive() && !city.isInDanger() && Count(city) > 0 && city.status.population_adults >= 30 &&
                (Residents(city) >= Beds(city) * .95 || HousingPressure(city, Local(city)) >= 0)) return true;
        return false;
    }

    /// <summary>批量搬迁。原批的余粮按实际迁出比例跟随，目标城市只写一次档。</summary>
    private static bool Transfer(Census census, City other, int limit)
    {
        var target = Local(other);
        if (target == census || !other.isAlive() || other.isInDanger() ||
            !WorldLawLibrary.world_law_civ_migrants.isEnabled()) return false;
        int room = Math.Min(limit, Beds(other) - OnRoll(other) - target.Count);
        if (room <= 0 || target.Count > 0 && target.Month != census.Month) return false;
        int moved = TakeTravellers(census, target, room);
        if (moved == 0) return false;
        target.Month = census.Month;
        census.Moved += moved;
        target.Arrived += moved;
        Store(other, target);
        return true;
    }

    /// <summary>撤城时仅恢复少数居民，剩余人口保留在原地图，避免瞬间创建大量实体。</summary>
    internal static void Disband(City city)
    {
        var census = Local(city);
        if (census.Count == 0) return;
        var tiles = World.world.tiles_list;
        var tile = city.getTile() ?? ((uint)census.LastTile < (uint)tiles.Length ? tiles[census.LastTile] : null);
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        int budget = tile != null && tile.Type.ground && !tile.Type.block ? DisbandBudget : 0;
        foreach (var row in census.Residents)
        {
            while (budget > 0 && row.People > 0)
            {
                var member = CreateResident(row, tile, year, city.kingdom, city);
                if (member == null) break;
                var person = row.Take(1);
                Pages.Detach(member.id);
                handoffs.Add((member, member.data, true));
                Name(census, city, person);
                bool restored = person.Identity != null;
                person.Identity = person.Sections = null;
                member.data.set(RecordKey, JsonConvert.SerializeObject(person, Compact));
                RestorePerson(member, person, restored);
                budget--;
            }
        }
        census.Residents.RemoveAll(r => r.People == 0);
        if (census.Residents.Count > 0)
        {
            Refugees().Add(new Census { Residents = census.Residents, Month = census.Month,
                LastTile = tile?.data.tile_id ?? census.LastTile, Country = city.kingdom?.id ?? 0 });
            census.Residents = new();
            StoreRefugees();
        }
        Store(city, census);
    }

    /// <summary>流民只能迁入同岛的安全空屋。沿用城市的口粮与寿限算法，离城后只吃随身余粮。</summary>
    internal static void Settle(double now)
    {
        var groups = Refugees();
        if (groups.Count == 0) return;
        long month = WorldCalendar.MonthIndex(now);
        if (month == reliefMonth) return;
        reliefMonth = month;
        // 安置过程中登记回写可能清除空组或追加新流民。本月只处理开始时已有的组。
        foreach (var group in groups.ToArray())
        {
            for (int n = 0; n < 3 && group.Month < month; n++)
            {
                group.Month++;
                AgeAndFeed(null, group);
            }
            group.Residents.RemoveAll(r => r.People == 0);
            if (group.Residents.Count == 0 || Land(group, month)) continue;
            if (!WorldLawLibrary.world_law_civ_migrants.isEnabled() || group.Month != month || (uint)group.LastTile >= (uint)World.world.tiles_list.Length) continue;
            var home = World.world.tiles_list[group.LastTile];
            var country = World.world.kingdoms.get(group.Country);
            foreach (var town in World.world.cities.list)
            {
                if (!town.isAlive() || town.isInDanger() || country != null && town.kingdom != country ||
                    town.getTile() is not { } site || !site.isSameIsland(home)) continue;
                if (Transfer(group, town, int.MaxValue)) break;
            }
            group.Residents.RemoveAll(r => r.People == 0);
        }
        StoreRefugees();
    }

    private static void AgeAndFeed(City city, Census census)
    {
        int year = (int)(census.Month / 12) + 1;
        int aged = 0;
        OrderMembers(census);
        Epidemic(city, census);
        if (WorldLawLibrary.world_law_old_age.isEnabled())
        {
            foreach (var row in census.Residents)
            {
                aged += OldAgeLoss(row, year, census.Month);
            }
            if (aged > 0) census.Residents.RemoveAll(row => row.People == 0);
        }
        if (city != null)
        {
            AdvanceTown(city, census, year);
            AdmitPupils(city, census);
        }
        int before = census.Residents.Sum(row => row.People);
        census.Deficit = 0;
        Feed(city, census);
        if (census.Deficit > 1e-7) census.LastShortage = census.Month;
        census.Residents.RemoveAll(row => row.People <= 0);
        int naturalLoss = aged + before - census.Residents.Sum(row => row.People);
        if (naturalLoss > 0)
        {
            census.Lost += naturalLoss;
            World.world.map_stats.deaths_age += aged;
            World.world.map_stats.deaths_hunger += naturalLoss - aged;
            census.Aged += aged;
            census.Starved += naturalLoss - aged;
            RecordDeaths(naturalLoss);
            HistoryFacts.CityLoss(city, naturalLoss);
        }
    }

    /// <summary>成员首次取得个人身份。创建成功后才扣减原组。</summary>
    internal static bool Materialize(City city)
    {
        var census = Local(city);
        if (census.Count == 0 || !city.isAlive()) return false;
        var tile = city.getTile();
        if (tile == null || !tile.Type.ground || tile.isOnFire() || tile.Type.block) return false;
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        var row = census.Residents.Find(r => r.People > 0 && r.Wounds == 0 && r.Wakan == 0 && r.Study == 0 && year - r.Year >= r.Adult && year - r.Year < r.Lifespan);
        if (row == null || AssetManager.actor_library.get(row.Species) == null) return false;
        return Admit(city, census, row, tile, Activation.Employment) != null;
    }

    /// <summary>仅在所有资料均有归属且无需在场执行时，允许从原版单位交回名册。</summary>
    private static bool Retain(Actor actor) => KeepsRole(actor) || WorldObjectSaveService.BlockedBy(actor.GetExtend()) != null;

    /// <summary>原版仍持有的关键席位必须在场。</summary>
    private static bool KeepsRole(Actor actor)
    {
        return actor.isFavorite() || actor.isImportantPerson() || actor.isWarrior() || actor.hasArmy() ||
            actor.hasFamily() && actor.family.units.Count <= 1 || actor.hasClan() && (actor.clan.units.Count <= 1 || actor.clan.getChief() == actor) ||
            ExternalPotions.PotionWorld.HoldsBody(actor) || actor.GetExtend().HasCultisys<Yao>();
    }

    /// <summary>临时补员可以归组，独立居民只在没有外部关系和工作时保存原身份。</summary>
    internal static bool TryReturn(Actor actor, double now)
    {
        var outcome = Handoff(actor, now);
        DeferReview(actor, outcome, now);
        checks++;
        returns[(int)outcome]++;
        return outcome == Hold.Returned;
    }

    /// <summary>主线程一次交还一个名额。先收好独立人物快照，再撤出城内实体。</summary>
    private static bool ReturnResident(Actor actor, City city, Census census, Cohort row, long month)
    {
        if (actor?.data == null || !changing.Add(actor.id)) return false;
        long id = actor.id;
        try { return ReturnReserved(actor, city, census, row, month); }
        finally { changing.Remove(id); }
    }

    private static bool ReturnReserved(Actor actor, City city, Census census, Cohort row, long month)
    {
        if (!actor.isAlive() || actor.city != city || !city.isAlive() || actor.hasPlot() ||
            ExternalPotions.PotionWorld.HoldsBody(actor) ||
            Local(city) != census || census.Find(actor.id) != null || !WorldObjectSaveService.Holder(actor.id).IsNull ||
            !TimersOnly(actor) || !actor.inventory.isEmpty() || actor.isFighting() || actor.under_forces) return false;
        // 保留完整的个人快照。过去的交接记录不能递归嵌入新快照。
        if (!actor.TryGetExtend(out var extension) || WorldObjectSaveService.BlockedBy(extension) != null) return false;
        row.Nutrition = actor.getNutrition();
        row.Shortfall = actor.isStarving() ? Math.Max(1, row.Shortfall) : 0;
        row.Domicile = Administration.DistrictSettlement.Address(actor);
        CaptureLinks(actor, row);
        SaveTimers(actor, row);
        row.Immortal = actor.hasTrait("immortal") || actor.stats[strings.S.lifespan] <= 0;
        row.Lifespan = Math.Max(1, (int)actor.stats[strings.S.lifespan]);
        row.Bind(actor.id);
        row.Forms = new[] { Form.From(actor) };
        actor.getName();
        actor.prepareForSave();
        actor.data.get(RecordKey, out string ticket, "");
        actor.data.set(RecordKey, "");
        // 原版自定义字典转换器会把显式 null 恢复成缺少存储的容器，沿用原版省略空字段的规则。
        try { row.Identity = JsonConvert.SerializeObject(actor.data, Compact); }
        finally { actor.data.set(RecordKey, ticket); }
        row.Sections = null;
        row.Wakan = 0;
        if (row.Discipline != null && row.Study >= 6)
        {
            row.Study = 0;
            row.Discipline = null;
            row.SchoolOwner = 0;
        }
        row.ArchivedAt = World.world.getCurWorldTime();
        ScheduleReturn(actor, row);
        try { WorldObjectSaveService.Suspend(extension); }
        catch
        {
            CancelDeadlines(actor.id);
            throw;
        }
        UnbindLinks(actor, row);
        if (actor.hasEquipment())
            foreach (ActorEquipmentSlot slot in actor.equipment) slot.takeAwayItem();
        Name(census, city, row);
        census.Residents.Add(row);
        actor.data.set(OriginKey, 0L);
        actor.cancelAllBeh();
        actor.clearHomeBuilding();
        Core.ActorAI.MainWorldActorTasks.Instance.Depart(actor);
        actor.joinCity(null);
        census.Leaving.Add(actor);
        handoffs.Add((actor, actor.data, false));
        actor.setAlive(false);
        World.world.units.scheduleDestroyOnPlay(actor);
        census.Month = month;
        Store(city, census);
        Testing.SimulationLab.Active?.Session.Add("population.virtual.returned");
        Testing.SimulationLab.Active?.Flow("vital.returned");
        return true;
    }

    /// <summary>月份来自统一日历。高倍速下每次最多追算三个月，未结清时不提前动员。</summary>
    internal static void Tick(City city, double now)
    {
        var census = Local(city);
        long month = WorldCalendar.MonthIndex(now);
        if (census.Count == 0)
        {
            if (census.Month == month) return;
            census.Month = month;
            census.Jobs = census.Workers = 0;
            census.Need = census.Deficit = 0;
            FarmEstate(city, census, 0);
            if (WorldLawLibrary.world_law_hunger.isEnabled()) SupplyNeighbours(city, census);
            census.Dirty = true;
            return;
        }
        if (month <= census.Month) return;
        for (int n = 0; n < 3 && census.Month < month; n++)
        {
            census.Month++;
            AgeAndFeed(city, census);
        }
        Store(city, census);
        // 安家中的居民先完成第一季生产。补员不能抽空低频家庭的全部劳动力。
        if (census.Month != month || census.Month < census.SettlingUntil || census.Adults <= 4 || city.isInDanger()) return;
        // 正在依靠手磨和抢收周转的城镇应先保有足够劳力，再抽人去长期岗位。
        var reserve = FamilyFarming.FamilyFarmService.Reserve(city);
        if (census.Workers <= census.Jobs + (reserve.Urgent ? 4 : 2) &&
            (reserve.Urgent || census.Flour < LocalNeed(city, census) * 3)) return;
        if (ReviewCandidate(city, census)) return;
        if (OnRoll(city) < Math.Min(24, ActiveQuota(city))) Materialize(city);
    }
}
