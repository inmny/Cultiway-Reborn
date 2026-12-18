using Cultiway.Content.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.ActorAI;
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

    /// <summary>计算只读取本批冻结的编号和数值，成员区间在提交阶段才允许改变。</summary>
    private readonly struct Household(Cohort row, int year)
    {
        internal readonly int Age = year - row.Year, Adult = row.Adult, Life = row.Lifespan;
        internal readonly int People = row.People, Wounds = row.Wounds;
        internal readonly bool Fed = row.Shortfall == 0;
        internal readonly bool Occupied = row.HasDeadline;
        internal readonly long Species = row.Subspecies;
        internal readonly List<Members> Runs = row.Units;
    }

    /// <summary>每个编号在同一日历月的机会固定，区间拆分只改变计数过程。</summary>
    private readonly struct Work
    {
        internal readonly int Labour, Births, Students;
        internal readonly bool Fertile;

        internal Work(Household row, long month)
        {
            if (row.Occupied) return;
            Labour = row.Age >= row.Adult && row.Age < row.Life * .85 && row.Wounds < 50 ? row.People : 0;
            Fertile = row.Fed && row.Age >= row.Adult && row.Age <= Math.Min(row.Adult + 38, row.Life * .55) && row.Wounds == 0;
            int interval = row.Age * 5L <= row.Life * 2L ? 96 : 192;
            var births = new MemberSample(interval, Mix(row.Species, month, 1));
            var study = School(row.Species, month);
            bool eligible = row.Fed && row.Age >= Math.Max(5, row.Adult / 2) && row.Wounds == 0;
            foreach (var run in row.Runs)
            {
                if (Fertile) Births += births.Count(run.First, run.Length);
                if (eligible) Students += study.Count(run.First, run.Length);
            }
        }
    }

    /// <summary>教师筛选与实际领取名额共用同一个相位。</summary>
    private static MemberSample School(long species, long month) => new(128, Mix(species, month, 2));

    private static Work[] Plan(Census book, int year, bool parallel) =>
        PlanRanges(book, year, parallel ? Environment.ProcessorCount : 1);

    /// <summary>按原始顺序取回结果，资源申请留在主线程。</summary>
    private static Work[] PlanRanges(Census book, int year, int lanes)
    {
        var input = new Household[book.Residents.Count];
        var output = new Work[input.Length];
        long month = book.Month;
        for (int i = 0; i < input.Length; i++) input[i] = new Household(book.Residents[i], year);
        PersonBatch.Compute(input.Length, 128, lanes, (start, end) =>
        {
            for (int i = start; i < end; i++) output[i] = new Work(input[i], month);
        });
        return output;
    }

    /// <summary>已入学者优先。按编号归并候选，只保留每个成员段下一人，不为全城创建个人计划。</summary>
    private static void Teach(City city, Census book, Work[] tasks, Actor tutor, int students, ref int available, ref int places)
    {
        var candidates = new SortedSet<(bool Starting, long Id, int Row, long End)>();
        for (int i = 0; i < tasks.Length; i++)
        {
            var row = book.Residents[i];
            if (row.Wounds > 0 && row.Shortfall == 0) row.Wounds = Math.Max(0, row.Wounds - 15);
            if (students <= 0 || row.HasDeadline || row.Shortfall > 0 || row.Wounds > 0 || row.Identity != null) continue;
            if (row.Study > 0 || row.Wakan > 0)
            {
                candidates.Add((false, row.IdAt(0), i, 0));
                continue;
            }
            if (available <= 0 || tasks[i].Students == 0) continue;
            var sample = School(row.Subspecies, book.Month);
            foreach (var run in row.Units)
            {
                int offset = sample.Offset(run.First);
                if (offset < run.Length) candidates.Add((true, run.First + offset, i, run.End));
            }
        }
        while (students > 0 && candidates.Count > 0)
        {
            var candidate = candidates.Min;
            if (candidate.Starting && available <= 0) break;
            candidates.Remove(candidate);
            var row = book.Residents[candidate.Row];
            float paid = WorldWakanService.WithdrawClean(tutor.current_tile.tile_id, 1f);
            if (paid <= 0) break;
            if (row.People > 1)
            {
                row = row.TakePerson(candidate.Id);
                book.Residents.Add(row);
            }
            Name(book, city, row);
            if (candidate.Starting)
            {
                available--;
                if (candidate.End - candidate.Id > 128)
                    candidates.Add((true, candidate.Id + 128, candidate.Row, candidate.End));
            }
            students--;
            row.Study++;
            row.Wakan += paid;
            if (row.Study < 6 || row.Wakan < 4 || places <= 0) continue;
            pendingAdmissions.Add((row, tutor));
            places--;
        }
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
        int month = (int)(book.Month % 12) + 1;
        if (labour > 0 && VillageDutyService.AllowsWork(city, month))
        {
            // 优先收割田庄已播作物，剩余劳力进入原版麦田，避免重复分派。
            FarmEstate(city, book, labour);
            WorkFields(city, book, labour - book.Jobs);
            if (safe)
            {
                if (labour - book.Jobs >= 4) AssistOutpost(city, book);
                Produce(city, book, labour - book.Jobs);
            }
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
        Teach(city, book, tasks, tutor, safe ? students : 0, ref available, ref places);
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
            // 新生儿已有永久编号，显化沿用人物查询的先天资料。未轮到的天赋随编号保留。
            var ordinary = new MemberSample(16, Mix(child.Subspecies, book.Month, 7));
            var newborn = child.Units[0];
            for (long id = newborn.First; id < newborn.End && (rarePlaces > 0 || places > 0); id++)
            {
                bool gifted = child.PersonalSeed(id) % 2048 == 0;
                if (gifted ? rarePlaces == 0 : places == 0 || ordinary.Offset(id) != 0) continue;
                var infant = child.TakePerson(id);
                Name(book, city, infant);
                book.Residents.Add(infant);
                pendingAdmissions.Add((infant, null));
                if (gifted) rarePlaces--;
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
            if (!VillageDutyService.SafeWorkSite(city, stock.current_tile) || FamilyFarmService.OpenMillPlaces(stock) <= 0) continue;
            int amount = FamilyFarmService.MillGrain(stock, Math.Min(4, labour));
            if (amount <= 0) continue;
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
            if (!VillageDutyService.SafeWorkSite(city, crop.current_tile) || !crop.isUsable() || !crop.component_wheat.isMaxLevel() || crop.current_tile.isTargeted() ||
                !FamilyCropCalendar.Ready(crop)) continue;
            var store = city.storages.FirstOrDefault(b => b.isUsable() && !b.isUnderConstruction() &&
                VillageDutyService.SafeWorkSite(city, b.current_tile) && b.current_tile.isSameIsland(crop.current_tile) && b.hasSpaceForResource(resource) &&
                (grain == "wheat" || !b.asset.storage_only_food || b.asset.type == "type_windmill"));
            if (store == null) continue;
            int amount = FamilyFarmService.Yield(crop);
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
