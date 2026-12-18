using Cultiway.Content.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cultiway.Content.Components;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.VillageDuties;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

/// <summary>城市月结。线程只读数字，工位、出生、师承和库存始终由游戏线程提交。</summary>
internal static partial class PopulationRegister
{
    /// <summary>每月先确定岗位和师资，再在同一个时点结算所有到期城市。</summary>
    private static long lastSurvey = -1;
    private static double nextSurvey;
    private static readonly Queue<City> dueTowns = new();

    /// <summary>月初冻结各城的预算。轮到空城时也能接收在途人口。</summary>
    internal static void Schedule(double now)
    {
        if (now < nextSurvey) return;
        nextSurvey = now + 0.25;
        if (handoffs.Count > 0) PendingChange(true);
        WakeDue(now);
        SettleFires();
        SettlePoison(now);
        long month = WorldCalendar.MonthIndex(now);
        if (lastSurvey != month && dueTowns.Count == 0 && arrivals.Count == 0)
        {
            lastSurvey = month;
            registered = 0;
            townCount = 0;
            foreach (City town in World.world.cities.list)
            {
                if (town == null || !town.isAlive()) continue;
                registered += Residents(town);
                townCount++;
                if (Count(town) != 0) dueTowns.Enqueue(town);
                if (Local(town).Residents.Exists(r => r.PoisonTicks > 0)) afflicted.Add(town);
            }
            DistributeSeats();
        }
        int work = Math.Min(8, dueTowns.Count);
        for (int i = 0; i < work; i++)
        {
            var city = dueTowns.Dequeue();
            if (city == null || !city.isAlive()) continue;
            Tick(city, now);
            if (Count(city) == 0) continue;
            if (Local(city).Month < month) dueTowns.Enqueue(city);
            else arrivals.Enqueue(city);
        }
        if (dueTowns.Count != 0) return;
        Settle(now);
        int transfers = Math.Min(8, arrivals.Count);
        for (int i = 0; i < transfers; i++)
        {
            var city = arrivals.Dequeue();
            if (city != null && city.isAlive() && Count(city) > 0) Migrate(city, Local(city));
        }
    }

    /// <summary>一行独立数值输入。按年月和来源分散生育与培养机会。</summary>
    private readonly struct Household(int age, int adult, int life, int people, int wounds, bool fed, uint seed)
    {
        internal readonly int Age = age, Adult = adult, Life = life, People = people, Wounds = wounds;
        internal readonly bool Fed = fed;
        internal readonly uint Seed = seed;
    }

    /// <summary>月结申请按原始行序兑现。每一行只写自己的结果，随机余数由家庭固定散列决定。</summary>
    private readonly struct Work(Household row, long month)
    {
        internal readonly int Labour = row.Age >= row.Adult && row.Age < row.Life * .85 && row.Wounds < 50 ? row.People : 0;
        internal readonly bool Fertile = CanConceive(row);
        /// <summary>平均每对适龄居民四年一胎，接近育龄末尾时逐步减半。</summary>
        internal readonly int Births = Children(row, month);

        private static int Children(Household row, long month)
        {
            if (!CanConceive(row)) return 0;
            int interval = row.Age * 5L <= row.Life * 2L ? 96 : 192;
            return (int)(((long)row.People + Mix(row.Seed, month, 1) % interval) / interval);
        }
        private static bool CanConceive(Household row) => row.Fed && row.Age >= row.Adult && row.Age <= Math.Min(row.Adult + 38, row.Life * .55) && row.Wounds == 0;
        internal readonly bool Study = row.Fed && row.Age >= Math.Max(5, row.Adult / 2) && row.Wounds == 0 &&
            Mix(row.Seed, month, 2) % 128 < Math.Min(row.People, 128);
    }

    private static Work[] Plan(Census book, int year, bool parallel)
    {
        var input = new Household[book.Residents.Count];
        var output = new Work[input.Length];
        long month = book.Month;
        for (int i = 0; i < input.Length; i++)
        {
            var row = book.Residents[i];
            input[i] = new Household(year - row.Year, row.Adult, row.Lifespan, row.People, row.Wounds, row.Shortfall == 0, row.Seed);
        }
        if (parallel && input.Length >= 256)
            Parallel.For(0, (input.Length + 127) / 128, block =>
            {
                int end = Math.Min(input.Length, (block + 1) * 128);
                for (int i = block * 128; i < end; i++) output[i] = new Work(input[i], month);
            });
        else for (int i = 0; i < input.Length; i++) output[i] = new Work(input[i], month);
        return output;
    }

    /// <summary>劳力先服役、疗伤，再投入已有农田和磨坊。无实物就没有产量。</summary>
    private static void AdvanceTown(City city, Census book, int year)
    {
        Recount(book, city.id);
        var tasks = Plan(book, year, true);
        pendingAdmissions.Clear();
        int labour = 0;
        foreach (var task in tasks) labour += task.Labour;
        bool safe = !city.isInDanger();
        book.Jobs = 0;
        book.Need = MonthlyFood(city);
        if (labour > 0 && safe && VillageDutyService.IsWorkMonth(city))
        {
            // 优先收割田庄已播作物，剩余劳力进入原版麦田，避免重复分派。
            FarmEstate(city, book, labour);
            WorkFields(city, book, labour - book.Jobs);
            if (labour - book.Jobs >= 4) AssistOutpost(city, book);
            Produce(city, book, labour - book.Jobs);
        }
        if (WorldLawLibrary.world_law_hunger.isEnabled()) SupplyNeighbours(city, book);
        int beds = Beds(city);
        int room = safe && WorldLawLibrary.world_law_civ_babies.isEnabled() && labour >= 2 ?
            Math.Min(beds - OnRoll(city) - book.Count, labour / 2) : 0;
        int students = 0;
        Actor tutor = null;
        foreach (var actor in city.units)
            if (actor.isAlive() && !actor.isBaby() && !ModClass.I.SubWorldManager.IsAway(actor) &&
                actor.TryGetExtend(out var owner) && owner.HasCultisys<Xian>())
            {
                tutor ??= actor;
                students += 4;
            }
        int available = Math.Max(0, PersonalQuota(city) - book.Studying);
        int places = Math.Min(2, Math.Max(0, ActiveQuota(city) - OnRoll(city)));
        var babies = Families(book, tasks, room, year);
        for (int i = 0; i < tasks.Length; i++)
        {
            var row = book.Residents[i];
            if (row.Wounds > 0 && row.Shortfall == 0) row.Wounds = Math.Max(0, row.Wounds - 15);
            if (!safe || students <= 0 || !(tasks[i].Study || row.Wakan > 0) || row.Shortfall > 0 || row.Wounds > 0) continue;
            bool beginning = row.Study == 0 && row.Wakan == 0;
            if (beginning && available <= 0) continue;
            float paid = WorldWakanService.WithdrawClean(tutor.current_tile.tile_id, 1f);
            if (paid <= 0) continue;
            if (row.Person == 0)
            {
                if (row.People > 1)
                {
                    row = row.Take(1);
                    book.Residents.Add(row);
                }
                Name(book, city, row);
            }
            if (beginning) available--;
            students--;
            row.Study++;
            row.Wakan += paid;
            if (row.Study < 6 || row.Wakan < 4 || places <= 0) continue;
            pendingAdmissions.Add((row, tutor));
            places--;
        }
        if (babies.Count == 0) return;
        // 同年同源合并生活条件。父母编号按出生段保留，已分出的个人不再并回。
        var newborns = new Dictionary<(long Species, long Home, long Clan, int Life, ActorSex Sex), Cohort>();
        foreach (var resident in book.Residents)
            if (resident.Year == year && resident.Ancestry != null && resident.Sections == null && resident.Person == 0 &&
                resident.Shortfall == 0 && resident.Wounds == 0 && resident.PoisonTicks == 0 && resident.Forms?.Length == 1)
                newborns[(resident.Subspecies, resident.Home, resident.Clan, resident.Lifespan, resident.Forms[0].Sex)] = resident;
        var additions = new Dictionary<Cohort, List<Descent>>();
        // 同月高资质出生可短时借用席位。若前一批仍在执行，后续孩子保留资质进入独立档案。
        int rarePlaces = Math.Min(2, Math.Max(0, ActiveQuota(city) + 2 - OnRoll(city) - pendingAdmissions.Count));
        foreach (var child in babies)
        {
            // 每次分娩先判命格，独立成长的名额不挤掉罕见新生儿。
            int chosen = (int)(((long)child.People + Mix(child.Seed, book.Month, 7) % 2048) / 2048);
            int ordinary = Math.Min(places, (child.People - chosen + (int)(child.Seed % 16)) / 16);
            if (chosen > rarePlaces && available > 0)
            {
                var gifted = child.Take(1);
                Name(book, city, gifted);
                gifted.Seed = (gifted.Seed & ~2047u) | 2048u;
                book.Residents.Add(gifted);
                available--;
            }
            chosen = Math.Min(chosen, rarePlaces);
            rarePlaces -= chosen;
            int admitted = chosen + ordinary;
            for (int n = 0; n < admitted; n++)
            {
                var infant = child.Take(1);
                Name(book, city, infant);
                if (n < chosen) infant.Seed = (infant.Seed & ~2047u) | 2048u;
                book.Residents.Add(infant);
                pendingAdmissions.Add((infant, null));
                places = Math.Max(0, places - 1);
            }
            if (child.People <= 0) continue;
            if (child.Ancestry == null || child.Forms == null)
            {
                book.Residents.Add(child);
                continue;
            }
            var key = (child.Subspecies, child.Home, child.Clan, child.Lifespan, child.Forms[0].Sex);
            if (!newborns.TryGetValue(key, out var earlier))
            {
                book.Residents.Add(child);
                newborns[key] = child;
                continue;
            }
            if (!additions.TryGetValue(earlier, out var spans))
                additions.Add(earlier, spans = new List<Descent>(earlier.Ancestry));
            spans.AddRange(child.Ancestry);
            earlier.Units.AddRange(child.Units);
            earlier.People += child.People;
        }
        foreach (var pair in additions) pair.Key.Ancestry = pair.Value.ToArray();
    }

    /// <summary>当月行遍历完成后才将人交还原版，避免删行使后续家庭错位。</summary>
    private static readonly List<(Cohort Person, Actor Tutor)> pendingAdmissions = new();
    private static void AdmitPupils(City city, Census book)
    {
        foreach (var admission in pendingAdmissions)
        {
            Actor pupil = Admit(city, book, admission.Person, admission.Tutor?.current_tile ?? city.getTile(), Activation.Permanent, defer: true);
            if (pupil == null || admission.Tutor == null) continue;
            admission.Tutor.GetExtend().TryRecruit(pupil.GetExtend());
            book.Graduated++;
        }
        pendingAdmissions.Clear();
    }

    /// <summary>只领取无人认领的成熟麦田，按真实仓位收粮。风车磨粮前再次检查输入和输出。</summary>
    private static void WorkFields(City city, Census book, int labour)
    {
        foreach (var stock in city.storages)
        {
            if (labour <= 0) break;
            if (stock == null || !stock.isUsable() || stock.isUnderConstruction() || stock.asset.type != "type_windmill") continue;
            int amount = Math.Min(Math.Min(4, labour), Math.Min(stock.getResourcesAmount(FamilyFarmService.RawGrainId),
                ResourceLibrary.wheat.storage_max - stock.getResourcesAmount("wheat")));
            if (amount <= 0) continue;
            stock.takeResource(FamilyFarmService.RawGrainId, amount);
            stock.addResources("wheat", amount);
            city._storage_version++;
            book.Processed += amount;
            book.Jobs += amount;
            labour -= amount;
        }
        if (labour <= 0) return;
        string grain = FamilyFarmService.HarvestResource(city);
        var resource = AssetManager.resources.get(grain);
        int capacity = Math.Min(32, labour);
        foreach (var crop in city.zones.SelectMany(z => z.buildings_all).Where(b => b.asset.wheat && b.current_tile.zone?.city == city).Distinct().ToArray())
        {
            if (capacity == 0) break;
            if (!crop.isUsable() || !crop.component_wheat.isMaxLevel() || crop.current_tile.isTargeted() ||
                !FamilyCropCalendar.Ready(crop)) continue;
            var store = city.storages.FirstOrDefault(b => b.isUsable() && !b.isUnderConstruction() &&
                b.current_tile.isSameIsland(crop.current_tile) && b.hasSpaceForResource(resource) &&
                (grain == "wheat" || !b.asset.storage_only_food || b.asset.type == "type_windmill"));
            if (store == null) continue;
            int amount = crop.asset.resources_given.Where(r => r.id == "wheat" || r.id == FamilyFarmService.RawGrainId).Sum(r => r.amount);
            if (amount <= 0 || resource.storage_max - store.getResourcesAmount(grain) < amount) continue;
            crop.extractResources(null);
            store.addResources(grain, amount);
            city._storage_version++;
            book.Harvested += amount;
            book.Jobs++;
            capacity--;
        }
    }
}
