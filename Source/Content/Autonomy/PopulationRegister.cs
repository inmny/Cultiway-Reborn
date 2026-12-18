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
        /// <summary>随身口粮和不足一个代谢周期的欠量。</summary>
        public double Rations, Hunger;
        /// <summary>饥荒减员的小数部分以十分之一人为单位跨月累计。</summary>
        public int FamineRemainder;
    }

    /// <summary>随城市原版存读。物资全部留在真实仓库，群体只记进食进度。</summary>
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
        if (book.Dirty && book.Residents.Count < Dense)
        {
            city.data.set(Key, Encode(book));
            book.Dirty = false;
        }
        return book;
    }
    internal static int Count(City city) => Local(city).Count;
    internal static void Clear()
    {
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
        deadlines.Clear();
        towns = new();
        displaced = null;
        reliefMonth = -1;
    }

    private static List<Census> Refugees()
    {
        if (displaced != null) return displaced;
        string json = null;
        World.world.map_stats.custom_data?.get(RefugeKey, out json, "");
        displaced = string.IsNullOrEmpty(json) ? new List<Census>() : JsonConvert.DeserializeObject<List<Census>>(json);
        foreach (var group in displaced) Recount(group, group.Country);
        return displaced;
    }

    internal static long DisplacedCount() => Refugees().Sum(c => c.Residents.Sum(r => (long)r.People));

    private static void StoreRefugees()
    {
        ResetDirectory();
        displaced.RemoveAll(c => c.Residents.Count == 0);
        World.world.map_stats.custom_data ??= new SaveCustomData();
        World.world.map_stats.custom_data.set(RefugeKey, displaced.Count == 0 ? "" : JsonConvert.SerializeObject(displaced));
    }

    /// <summary>变动后立即发布数量，密集聚落的完整存档合并到最近一次保存。</summary>
    private static void Store(City city, Census census)
    {
        census.Residents.RemoveAll(row => row.People <= 0);
        Recount(census, city.id);
        PrepareForms(census, city);
        census.Revision++;
        ResetDirectory();
        countsDirty = true;
        if (census.Count > 0 && city.isAlive() && city.getTile() is { } tile) census.LastTile = tile.data.tile_id;
        census.Dirty = census.Residents.Count >= Dense;
        if (!census.Dirty) city.data.set(Key, Encode(census));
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
        var city = parent?.city;
        if (!WorldLawLibrary.world_law_civ_babies.isEnabled() || city == null || !city.isAlive() || OnRoll(city) < ActiveQuota(city) || city.isInDanger() ||
            city.status.housing_free <= 0 || !Ordinary(parent) || !Ordinary(partner) || partner.city != city ||
            parent.subspecies == null || parent.subspecies != partner.subspecies || partner.asset != parent.asset ||
            WorldLawLibrary.world_law_civ_limit_population_100.isEnabled()) return false;
        var census = Local(city);
        if (OnRoll(city) + census.Count >= city.status.housing_total) return false;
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
        if (roll % 16 == 1 && OnRoll(city) < ActiveQuota(city) + 4)
        {
            Store(city, census);
            return false;
        }
        bool individual = roll % 16 == 2 && census.Named < PersonalQuota(city);
        var row = individual ? null : census.Residents.Find(r => r.Person == 0 && r.Sections == null && r.Year == year &&
            r.Subspecies == species && r.Species == parent.asset.id && r.Home == home && r.Parent == parent.id && r.Other == partner.id);
        if (row == null)
        {
            row = new Cohort { Species = parent.asset.id, Subspecies = species, Year = year,
                Adult = Math.Max(1, (int)Math.Ceiling(parent.subspecies.age_adult)),
                Lifespan = Math.Max(1, (int)parent.stats[strings.S.lifespan]), Home = home, Parent = parent.id, Other = partner.id };
            if (individual) Name(census, city, row);
            census.Residents.Add(row);
        }
        row.Grow(1);
        city.status.housing_free--;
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

    /// <summary>按实际代谢次数换算成小麦等价份数，短日历遵守原版代谢下限。</summary>
    private static double Demand(Cohort row, Subspecies species)
    {
        int rate = species?.getMetabolicRate() ?? 1;
        return row.People * (double)Math.Max(0, rate) * Cultiway.Const.TimeScales.SecPerMonth /
            FamilyFarming.FamilyFarmService.NutritionInterval / Math.Max(1, ResourceLibrary.wheat.restore_nutrition);
    }

    /// <summary>供原有农业调度预测下个收获季的供需。</summary>
    internal static double MonthlyFood(City city)
    {
        double units = 0;
        foreach (var row in Local(city).Residents) units += Demand(row, World.world.subspecies.get(row.Subspecies));
        return units;
    }

    /// <summary>沿用旧档的四分之一份计量。小家庭保留小数，只有实际取出的食物才能抵扣。</summary>
    private static void Feed(City city, Census census)
    {
        if (!WorldLawLibrary.world_law_hunger.isEnabled()) return;
        double wheat = Math.Max(1, ResourceLibrary.wheat.restore_nutrition);
        int families = census.Residents.Count;
        for (int index = 0; index < families; index++)
        {
            var row = census.Residents[index];
            if (row.People <= 0) continue;
            var species = World.world.subspecies.get(row.Subspecies);
            double demand = 4 * Demand(row, species);
            if (city != null && species != null && census.Flour > 0 && row.Rations < demand)
            {
                double serving = Math.Min(census.Flour, (demand - row.Rations) / 4);
                census.Flour -= serving;
                census.Eaten += serving;
                row.Rations += serving * 4;
            }
            while (city != null && species != null && row.Rations + 1e-7 < demand)
            {
                ResourceAsset food = city.getRandomSuitableFood(species);
                if (food == null || food.restore_nutrition <= 0) break;
                double value = food.restore_nutrition * 4d / wheat;
                int before = city.getResourcesAmount(food.id);
                int quantity = (int)Math.Min(before, Math.Ceiling((demand - row.Rations) / value));
                if (quantity <= 0) break;
                city.takeResource(food.id, quantity);
                int taken = before - city.getResourcesAmount(food.id);
                if (taken <= 0) break;
                row.Rations += value * taken;
            }
            double missing = demand - row.Rations;
            if (missing > 1e-7 && row.Rations > 0 && row.People > 1)
            {
                // 确定哪些人真正分到整份。余下的零头由尚未吃足的成员分摊。
                double perHead = demand / row.People;
                int served = Math.Min(row.People - 1, (int)Math.Floor(row.Rations / perHead));
                if (served > 0)
                {
                    var fed = row.Take(served);
                    fed.Rations = fed.Hunger = 0;
                    fed.FamineRemainder = fed.Shortfall = 0;
                    census.Residents.Add(fed);
                    demand = perHead * row.People;
                }
            }
            row.Rations = Math.Max(0, -missing);
            if (missing <= 1e-7)
            {
                row.Shortfall = row.FamineRemainder = 0;
                row.Hunger = 0;
                continue;
            }
            // 按缺失的营养推进饥饿。拆为单人后也保留余数，不让每个小家庭每次都向上取整死亡。
            row.Hunger += Math.Min(1, missing / demand) * Math.Min(1, Cultiway.Const.TimeScales.SecPerMonth /
                FamilyFarming.FamilyFarmService.NutritionInterval / 4.0);
            if (row.Hunger + 1e-7 < 1) continue;
            row.Hunger = Math.Max(0, row.Hunger - 1);
            row.Shortfall++;
            if (row.Shortfall < 3) continue;
            int exposure = row.People + row.FamineRemainder;
            int deaths = (exposure + 5) / 10;
            row.FamineRemainder = exposure - deaths * 10;
            row.Lose(deaths);
        }
    }

    /// <summary>等本期所有城完成供养再择地，避免总由列表最后的城市迁出。</summary>
    private static readonly Queue<City> arrivals = new();

    /// <summary>优先迁入邻城。规模悬殊时也考虑同国陆路可达的远城。</summary>
    private static void Migrate(City city, Census census)
    {
        if (!WorldLawLibrary.world_law_civ_migrants.isEnabled() || city.kingdom == null || city.getTile() == null) return;
        int present = OnRoll(city) + census.Residents.Sum(row => row.People);
        int overflow = present - Beds(city);
        bool shortage = census.Need > 0 && census.Flour < census.Need && census.Residents.Any(row => row.Shortfall > 0);
        if (overflow <= 0 && !shortage && present < Beds(city) * .95) return;
        City destination = null;
        int best = 0;
        bool crowded = present >= 1000;
        IEnumerable<City> choices = crowded ? city.kingdom.getCities() : city.neighbours_cities_kingdom;
        foreach (var other in choices)
        {
            if (other == city || !other.isAlive() || other.kingdom != city.kingdom || other.isInDanger() ||
                other.getTile() is not { } tile || !city.getTile().isSameIsland(tile)) continue;
            var target = Local(other);
            if (target.Count > 0 && target.Month != census.Month) continue;
            int free = Beds(other) - Residents(other);
            if (crowded && best == 0 && Residents(other) * 4L < present && free < 4 &&
                city.getTile().reachableFrom(tile) && Sponsor(city, census, other, target))
            {
                destination = other;
                break;
            }
            if (free <= 0 || overflow <= 0 && free < Math.Max(4, Beds(other) / 5)) continue;
            if (WorldLawLibrary.world_law_hunger.isEnabled() && target.Flour <= target.Need && other.getTotalFood() == 0) continue;
            if (free <= best) continue;
            best = free;
            destination = other;
        }
        if (destination != null && Transfer(census, destination, Math.Max(overflow, Math.Max(1, present / 50))))
            Store(city, census);
    }

    /// <summary>沿用国王原有的选址与移民任务，在有拥挤聚落时提高尝试机会。</summary>
    internal static bool Crowded(Kingdom kingdom)
    {
        if (kingdom == null || !WorldLawLibrary.world_law_civ_migrants.isEnabled() ||
            !WorldLawLibrary.world_law_kingdom_expansion.isEnabled()) return false;
        foreach (var city in kingdom.getCities())
            if (city.isAlive() && !city.isInDanger() && Count(city) > 0 && city.status.population_adults >= 30 &&
                Residents(city) >= Beds(city) * .95) return true;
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
        bool changed = false;
        int year = (int)(census.Month / 12 + 1);
        // 新聚落先接收能耕作的成年人，余下名额再接收被赡养者。
        for (int pass = 0; pass < 2 && room > 0; pass++)
        foreach (var row in census.Residents)
        {
            if (row.People == 0 || row.WakeAt > 0 || row.Spouse > 0 || row.SectId > 0 || row.Partner > 0) continue;
            bool works = year - row.Year >= row.Adult && year - row.Year < row.Lifespan * .85 && row.Wounds < 50;
            if (works != (pass == 0)) continue;
            int moved = Math.Min(room, row.People);
            if (moved <= 0) continue;
            target.Month = census.Month;
            target.Residents.Add(row.Take(moved));
            census.Moved += moved;
            target.Arrived += moved;
            room -= moved;
            changed = true;
            if (room == 0) break;
        }
        if (changed) Store(other, target);
        return changed;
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
        foreach (var group in groups)
        {
            for (int n = 0; n < 3 && group.Month < month; n++)
            {
                group.Month++;
                AgeAndFeed(null, group);
            }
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
        Epidemic(city, census);
        if (WorldLawLibrary.world_law_old_age.isEnabled())
        {
            foreach (var row in census.Residents)
            {
                int losses = OldAgeLoss(row, year, census.Month);
                if (losses == 0) continue;
                row.Lose(losses);
                aged += losses;
            }
            if (aged > 0) census.Residents.RemoveAll(row => row.People == 0);
        }
        if (city != null)
        {
            AdvanceTown(city, census, year);
            AdmitPupils(city, census);
        }
        int before = census.Residents.Sum(row => row.People);
        Feed(city, census);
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
        var row = census.Residents.Find(r => r.People > 0 && r.Wounds == 0 && r.Wakan == 0 && year - r.Year >= r.Adult && year - r.Year < r.Lifespan);
        if (row == null || AssetManager.actor_library.get(row.Species) == null) return false;
        return Admit(city, census, row, tile, Activation.Employment) != null;
    }

    /// <summary>仅在所有资料均有归属且无需在场执行时，允许从原版单位交回名册。</summary>
    private static bool Retain(Actor actor)
    {
        var owner = actor.GetExtend();
        return actor.isFavorite() || actor.isImportantPerson() || actor.isWarrior() || actor.hasArmy() ||
            actor.hasFamily() && actor.family.units.Count <= 1 || actor.hasClan() && (actor.clan.units.Count <= 1 || actor.clan.getChief() == actor) ||
            WorldObjectSaveService.BlockedBy(owner) != null || owner.HasCultisys<Yao>();
    }

    /// <summary>临时补员可以归组，独立居民只在没有外部关系和工作时保存原身份。</summary>
    internal static bool TryReturn(Actor actor, double now)
    {
        if (actor?.data == null || !actor.isAlive() || Visiting(actor) || actor.city == null || actor.city.units.Count <= ActiveQuota(actor.city) ||
            actor.hasAnyStatusEffect() || !actor.inventory.isEmpty() ||
            actor.data.health < actor.getMaxHealth() && !actor.GetExtend().E.HasComponent<Crafting.ElixirCourse>()) return false;
        actor.data.get(OriginKey, out long original, 0);
        if (original == 0 && (Local(actor.city).Named >= PersonalQuota(actor.city) || actor.hasPlot() ||
            actor.citizen_job != null || actor.subspecies == null)) return false;
        var city = actor.city;
        if (original != 0 && city.id != original || Retain(actor))
        {
            if (original != 0) actor.data.set(OriginKey, 0L);
            return false;
        }
        long month = WorldCalendar.MonthIndex(now);
        actor.data.get(TermKey, out long term, original == 0 ? 0L : long.MaxValue);
        if (month < term || !ResidentActivity.TryArchive(actor, now)) return false;
        ResidentActivity.Wake(actor);
        var census = Local(city);
        if (census.Count > 0 && census.Month != month) return false;
        actor.data.get(BirthKey, out int year, 0);
        actor.data.get(LifeKey, out int life, 0);
        if (original == 0)
        {
            life = Math.Max(1, (int)actor.stats[strings.S.lifespan]);
            year = WorldCalendar.Year(now) - actor.getAge();
            if (actor.getAge() >= life && actor.stats[strings.S.lifespan] > 0 && !actor.hasTrait("immortal") &&
                WorldLawLibrary.world_law_old_age.isEnabled()) return false;
        }
        if (life <= 0 || actor.subspecies == null) return false;
        actor.data.get(RecordKey, out string ticket, "");
        var row = string.IsNullOrEmpty(ticket) ? new Cohort { Species = actor.asset.id, Subspecies = actor.subspecies.id,
            Year = year, Lifespan = life, Adult = Math.Max(1, (int)Math.Ceiling(actor.subspecies.age_adult)) } :
            JsonConvert.DeserializeObject<Cohort>(ticket);
        row.Rations = 0;
        return ReturnResident(actor, city, census, row, month);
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
            Local(city) != census || census.Find(actor.id) != null || !WorldObjectSaveService.Holder(actor.id).IsNull ||
            actor.hasAnyStatusEffect() || !actor.inventory.isEmpty() || actor.isFighting() || actor.under_forces) return false;
        // 保留完整的个人快照。过去的交接记录不能递归嵌入新快照。
        if (!actor.TryGetExtend(out var extension) || WorldObjectSaveService.BlockedBy(extension) != null) return false;
        CaptureLinks(actor, row);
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
        row.ArchivedAt = World.world.getCurWorldTime();
        ScheduleReturn(actor, row);
        try { WorldObjectSaveService.Suspend(extension); }
        catch
        {
            deadlines.Remove((row.WakeAt, actor.id));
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
        return true;
    }

    /// <summary>月份来自统一日历。高倍速下每次最多追算三个月，未结清时不提前动员。</summary>
    internal static void Tick(City city, double now)
    {
        var census = Local(city);
        if (census.Count == 0) return;
        long month = WorldCalendar.MonthIndex(now);
        if (month <= census.Month) return;
        for (int n = 0; n < 3 && census.Month < month; n++)
        {
            census.Month++;
            AgeAndFeed(city, census);
        }
        Store(city, census);
        if (census.Month == month && OnRoll(city) < Math.Min(24, ActiveQuota(city)) && !city.isInDanger()) Materialize(city);
    }
}
