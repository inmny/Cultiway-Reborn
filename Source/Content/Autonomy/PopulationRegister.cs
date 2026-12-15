using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Autonomy;

/// <summary>无特殊身份的城镇新生人口按出生年和亚种合计。已经有身份的居民始终保留个人记录。</summary>
internal static class PopulationRegister
{
    private const string Key = "Cultiway.Residents.V1";
    private const int PersonalLimit = 160;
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
    private sealed class Cohort
    {
        public string Species;
        public long Subspecies;
        public int Year, Adult, Lifespan, People;
        public int Rations, Shortfall;
    }

    /// <summary>随城市原版存读。物资全部留在真实仓库，群体只记进食进度。</summary>
    private sealed class Census
    {
        public long Month;
        public int LastTile = -1;
        public long Country;
        public List<Cohort> Residents = new();
        [JsonIgnore] public int Count;
    }

    private static Census Read(CityData data)
    {
        data.get(Key, out string json, "");
        if (string.IsNullOrEmpty(json)) return new Census();
        var census = JsonConvert.DeserializeObject<Census>(json);
        foreach (var row in census.Residents) census.Count += row.People;
        return census;
    }

    private static Census Local(City city) => towns.GetValue(city.data, Read);
    internal static int Count(City city) => Local(city).Count;
    internal static void Clear()
    {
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
        return displaced;
    }

    internal static long DisplacedCount() => Refugees().Sum(c => c.Residents.Sum(r => (long)r.People));

    private static void StoreRefugees()
    {
        displaced.RemoveAll(c => c.Residents.Count == 0);
        World.world.map_stats.custom_data ??= new SaveCustomData();
        World.world.map_stats.custom_data.set(RefugeKey, displaced.Count == 0 ? "" : JsonConvert.SerializeObject(displaced));
    }

    /// <summary>变更时立即提交原版城市数据，避免普通保存和快速保存出现不同人口。</summary>
    private static void Store(City city, Census census)
    {
        census.Residents.RemoveAll(row => row.People <= 0);
        census.Count = 0;
        foreach (var row in census.Residents) census.Count += row.People;
        if (census.Count > 0 && city.isAlive() && city.getTile() is { } tile) census.LastTile = tile.data.tile_id;
        city.data.set(Key, census.Count == 0 ? "" : JsonConvert.SerializeObject(census));
        city.setStatusDirty();
    }

    /// <summary>保护氏族、修行者及任务人物，避免有继承关系的新生儿失去个人身份。</summary>
    private static bool Ordinary(Actor actor) => actor != null && actor.data != null && actor.isAlive() &&
        !actor.hasClan() && !actor.isImportantPerson() && !actor.isWarrior() && ResidentActivity.OutOfView(actor) &&
        actor.TryGetExtend(out var owner) && owner.sect == null && !owner.HasCultisys<Xian>() &&
        !owner.HasCultisys<Knight>() && !owner.HasCultisys<Magic>() && !owner.HasCultisys<Yao>();

    /// <summary>原版已决定生育后才申请名额。仅同城同亚种、离屏且仍有住房时可用。</summary>
    internal static bool TryBirth(Actor parent, Actor partner)
    {
        var city = parent?.city;
        if (city == null || !city.isAlive() || city.units.Count < PersonalLimit || city.isInDanger() ||
            city.status.housing_free <= 0 || !Ordinary(parent) || !Ordinary(partner) || partner.city != city ||
            parent.subspecies == null || parent.subspecies != partner.subspecies || partner.asset != parent.asset ||
            WorldLawLibrary.world_law_civ_limit_population_100.isEnabled()) return false;
        var census = Local(city);
        if (city.units.Count + census.Count >= city.status.housing_total) return false;
        double now = World.world.getCurWorldTime();
        long month = WorldCalendar.MonthIndex(now);
        if (census.Count > 0 && census.Month != month) return false;
        if (census.Count == 0) census.Month = month;
        int year = WorldCalendar.Year(now);
        long species = parent.subspecies.id;
        var row = census.Residents.Find(r => r.Year == year && r.Subspecies == species && r.Species == parent.asset.id);
        if (row == null)
        {
            row = new Cohort { Species = parent.asset.id, Subspecies = species, Year = year,
                Adult = Math.Max(1, (int)Math.Ceiling(parent.subspecies.age_adult)),
                Lifespan = Math.Max(1, (int)parent.stats[strings.S.lifespan]) };
            census.Residents.Add(row);
        }
        row.People++;
        city.status.housing_free--;
        Store(city, census);
        BabyHelper.countMakeChild(parent, partner);
        World.world.game_stats.data.creaturesBorn++;
        World.world.map_stats.creaturesBorn++;
        city.increaseBirths();
        city.kingdom?.increaseBirths();
        parent.subspecies.increaseBirths();
        parent.family?.increaseBirths();
        Testing.SimulationLab.Active?.Session.Add("population.virtual.birth");
        return true;
    }

    /// <summary>按城市真实可取食物扣账。连续三个月供应不足时只有缺粮人口面临损失。</summary>
    private static void Feed(City city, Census census)
    {
        foreach (var row in census.Residents)
        {
            var species = World.world.subspecies.get(row.Subspecies);
            // 一份食物够四个人吃一个月，余量留在本批次，避免零散住户反复整份扣粮。
            int need = Math.Max(0, (row.People - row.Rations + 3) / 4);
            while (city != null && species != null && need > 0)
            {
                ResourceAsset food = city.getRandomSuitableFood(species);
                if (food == null) break;
                int before = city.getResourcesAmount(food.id);
                if (before <= 0) break;
                city.takeResource(food.id, Math.Min(before, need));
                int taken = before - city.getResourcesAmount(food.id);
                if (taken <= 0) break;
                row.Rations += 4 * taken;
                need -= taken;
            }
            int missing = Math.Max(0, row.People - row.Rations);
            row.Rations = Math.Max(0, row.Rations - row.People);
            row.Shortfall = missing == 0 ? 0 : row.Shortfall + 1;
            if (row.Shortfall >= 3) row.People -= (missing + 9) / 10;
        }
    }

    /// <summary>只移动同国相邻、有空屋的真实份额，保留出生年和亚种。</summary>
    private static void Migrate(City city, Census census)
    {
        int overflow = city.units.Count - city.status.housing_total;
        foreach (var row in census.Residents) overflow += row.People;
        if (overflow <= 0) return;
        foreach (var other in city.neighbours_cities_kingdom)
        {
            if (other == city || !other.isAlive() || other.kingdom != city.kingdom || other.isInDanger()) continue;
            if (Transfer(census, other, overflow)) return;
        }
    }

    /// <summary>批量搬迁。原批的余粮按实际迁出比例跟随，目标城市只写一次档。</summary>
    private static bool Transfer(Census census, City other, int limit)
    {
        var target = Local(other);
        int room = Math.Min(limit, other.status.housing_total - other.units.Count - target.Count);
        if (room <= 0 || target.Count > 0 && target.Month != census.Month) return false;
        bool changed = false;
        foreach (var row in census.Residents)
        {
            int moved = Math.Min(room, row.People);
            if (moved <= 0) continue;
            target.Month = census.Month;
            var batch = target.Residents.Find(r => r.Year == row.Year && r.Subspecies == row.Subspecies &&
                r.Species == row.Species && r.Shortfall == row.Shortfall && r.Lifespan == row.Lifespan && r.Adult == row.Adult);
            if (batch == null)
            {
                batch = new Cohort { Species = row.Species, Year = row.Year, Adult = row.Adult,
                    Lifespan = row.Lifespan, Subspecies = row.Subspecies, Shortfall = row.Shortfall };
                target.Residents.Add(batch);
            }
            int carried = (int)((long)row.Rations * moved / row.People);
            row.Rations -= carried;
            batch.Rations += carried;
            batch.People += moved;
            row.People -= moved;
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
            while (budget > 0 && row.People > 0 && CreateResident(row, tile, year, city.kingdom) != null)
            {
                row.People--;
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
            if (group.Month != month || (uint)group.LastTile >= (uint)World.world.tiles_list.Length) continue;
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
        census.Residents.RemoveAll(row => year - row.Year >= row.Lifespan);
        Feed(city, census);
        census.Residents.RemoveAll(row => row.People <= 0);
    }

    private static Actor CreateResident(Cohort row, WorldTile tile, int year, Kingdom kingdom)
    {
        int age = Math.Max(0, year - row.Year);
        var species = World.world.subspecies.get(row.Subspecies);
        Actor member = World.world.units.createNewUnit(row.Species, tile, pSubspecies: species,
            pSpawnWithItems: false, pAdultAge: age >= row.Adult);
        if (member == null) return null;
        member.data.age_overgrowth = age;
        if (kingdom != null && kingdom.isAlive()) member.setKingdom(kingdom);
        return member;
    }

    /// <summary>成员首次取得个人身份。创建成功后才扣减原组。</summary>
    internal static bool Materialize(City city)
    {
        var census = Local(city);
        if (census.Count == 0 || !city.isAlive()) return false;
        var tile = city.getTile();
        if (tile == null || !tile.Type.ground || tile.isOnFire() || tile.Type.block) return false;
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        var row = census.Residents.Find(r => r.People > 0 && year - r.Year >= r.Adult && year - r.Year < r.Lifespan);
        if (row == null || AssetManager.actor_library.get(row.Species) == null) return false;
        var member = CreateResident(row, tile, year, city.kingdom);
        if (member == null) return false;
        member.joinCity(city);
        member.data.set(OriginKey, city.id);
        member.data.set(BirthKey, row.Year);
        member.data.set(LifeKey, row.Lifespan);
        member.data.set(TermKey, census.Month + 1);
        row.People--;
        Store(city, census);
        Testing.SimulationLab.Active?.Session.Add("population.virtual.arrived");
        return true;
    }

    /// <summary>只归还从本城临时补出的空闲居民。出现私人关系或专属物品后永久保留原人。</summary>
    internal static bool TryReturn(Actor actor, double now)
    {
        if (actor?.data == null || !actor.isAlive() || actor.city == null || actor.city.units.Count <= PersonalLimit) return false;
        actor.data.get(OriginKey, out long original, 0);
        if (original == 0) return false;
        var city = actor.city;
        var owner = actor.GetExtend();
        if (city.id != original || actor.hasFamily() || actor.hasLover() || actor.hasClan() || actor.isFavorite() || actor.data.custom_name ||
            actor.isImportantPerson() || actor.isWarrior() || actor.hasArmy() || actor.hasEquipment() && actor.equipment.hasItems() ||
            owner.sect != null || owner.HasMaster() || owner.E.GetIncomingLinks<Cultiway.Core.Components.MasterApprenticeRelation>().Count != 0 || owner.GetItems().Any() ||
            owner.GetLearnedSkillsInOrder().Count != 0 || owner.HasCultisys<Xian>() || owner.HasCultisys<Magic>() ||
            owner.HasCultisys<Knight>() || owner.HasCultisys<Yao>() || YaoBeasts.SpiritBond.Other(actor) != null)
        {
            actor.data.set(OriginKey, 0L);
            return false;
        }
        long month = WorldCalendar.MonthIndex(now);
        actor.data.get(TermKey, out long term, long.MaxValue);
        if (month < term || !Ordinary(actor) || !ResidentActivity.TryRest(actor, now)) return false;
        ResidentActivity.Wake(actor);
        var census = Local(city);
        if (census.Count > 0 && census.Month != month) return false;
        actor.data.get(BirthKey, out int year, 0);
        actor.data.get(LifeKey, out int life, 0);
        if (life <= 0 || actor.subspecies == null) return false;
        var row = census.Residents.Find(r => r.Year == year && r.Subspecies == actor.subspecies.id &&
            r.Species == actor.asset.id && r.Lifespan == life && r.Shortfall == 0);
        if (row == null)
        {
            row = new Cohort { Species = actor.asset.id, Subspecies = actor.subspecies.id, Year = year,
                Lifespan = life, Adult = Math.Max(1, (int)Math.Ceiling(actor.subspecies.age_adult)) };
            census.Residents.Add(row);
        }
        actor.data.set(OriginKey, 0L);
        actor.cancelAllBeh();
        actor.clearHomeBuilding();
        Core.ActorAI.MainWorldActorTasks.Instance.Depart(actor);
        actor.joinCity(null);
        actor.setAlive(false);
        World.world.units.scheduleDestroyOnPlay(actor);
        census.Month = month;
        row.People++;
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
            Migrate(city, census);
        }
        Store(city, census);
        if (census.Month == month && (city.units.Count < PersonalLimit || city.isInDanger())) Materialize(city);
    }
}
