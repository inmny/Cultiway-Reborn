using Cultiway.Content.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.ActorAI;
using Cultiway.Content.Components;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.VillageDuties;
using Cultiway.Core;
using Cultiway.Const;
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
                dueTowns.Enqueue(town);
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
    private readonly struct Household(Cohort row, int year, int workAge, double today)
    {
        internal readonly int Age = year - row.Year, Adult = row.Adult, Life = row.Lifespan;
        internal readonly int People = row.People, Wounds = row.Wounds;
        internal readonly bool Fed = row.Shortfall == 0;
        /// <summary>生育资格在主线程冻结，工作线程不读取世界日历。</summary>
        internal readonly bool Rested = row.RecoveryDay <= today;
        internal readonly bool CanProvide = !WorldLawLibrary.world_law_hunger.isEnabled() ||
            row.Level >= SimGlobals.m.nutrition_cost_new_baby || World.world.subspecies.get(row.Subspecies)?.needs_food != true;
        internal readonly bool Occupied = row.HasDeadline || row.Invalid || row.PoisonTicks > 0;
        internal readonly bool Eligible = year - row.Year >= Math.Min(row.Adult, workAge);
        internal readonly long Species = row.Subspecies, Home = row.Home;
        internal readonly List<Members> Runs = row.Units;

        /// <summary>血脉加成只延长生育期，沿用相同的健康、成年和营养条件。</summary>
        internal bool CanHaveChildren(bool blessed) => !Occupied && Rested && CanProvide && Fed && Wounds == 0 &&
            Age >= Adult && Age <= (blessed ? Math.Min(Adult + 68, Life * .85) : Math.Min(Adult + 38, Life * .55));
    }

    /// <summary>每个编号在同一日历月的机会固定，区间拆分只改变计数过程。</summary>
    private readonly struct Work
    {
        internal readonly int Labour, Births, Students, Contacts;
        internal readonly bool Fertile;
        /// <summary>超过通常年龄、仍可能受生命仪式庇护的人口。</summary>
        internal readonly bool Extended;

        internal readonly FortuneMembers School;
        internal Work(Household row, long month, long seed, double fortune)
        {
            if (row.Occupied) return;
            Labour = row.Eligible && row.Age < row.Life * .85 && row.Wounds < 50 ? row.People : 0;
            Fertile = row.CanHaveChildren(false);
            Extended = !Fertile && row.CanHaveChildren(true);
            if (row.Fed && row.Age >= row.Adult && row.Wounds == 0 && row.People > 1)
                Contacts = Conversations(row.Runs, row.Home, month);
            int interval = row.Age * 5L <= row.Life * 2L ? 96 : 192;
            var births = new FortuneMembers(interval, row.Species, month, 1, seed, fortune);
            School = new FortuneMembers(128, row.Species, month, 2, seed, fortune);
            bool eligible = row.Fed && row.Age >= Math.Max(5, row.Adult / 2) && row.Wounds == 0;
            foreach (var run in row.Runs)
            {
                if (Fertile) Births += births.Count(run.First, run.Length);
                if (eligible) Students += School.Count(run.First, run.Length);
            }
        }
    }

    private static Work[] Plan(Census book, int year, bool parallel) =>
        PlanRanges(book, year, parallel ? Environment.ProcessorCount : 1);

    /// <summary>按原始顺序取回结果，资源申请留在主线程。</summary>
    private static Work[] PlanRanges(Census book, int year, int lanes)
    {
        return Allocate(book, year, lanes, int.MaxValue);
    }

    private static Work[] Allocate(Census book, int year, int lanes, int workAge, double fortune = 0)
    {
        var input = new Household[book.Residents.Count];
        var output = new Work[input.Length];
        long month = book.Month;
        long seed = World.world.map_stats.life_dna;
        double today = Math.Min(WorldCalendar.Today, (month + 1d) * TimeScales.DaysPerMonth);
        for (int i = 0; i < input.Length; i++) input[i] = new Household(book.Residents[i], year, workAge, today);
        PersonBatch.Compute(input.Length, 128, lanes, (start, end) =>
        {
            for (int i = start; i < end; i++) output[i] = new Work(input[i], month, seed, fortune);
        });
        return output;
    }

    /// <summary>已入学者优先。按编号归并候选，只保留每个成员段下一人，不为全城创建个人计划。</summary>
    private static void Teach(City city, Census book, Work[] tasks, Actor[] teachers, int students, ref int available, ref int places, bool safe)
    {
        if (!safe || teachers == null) students = 0;
        // 修行课在分配时按所学功法选导师。其他课程预先确定导师和出资组织。
        var offerings = new List<(Society School, Actor Teacher, int Seats, long Sponsor)>(3);
        bool hasCultivation = students > 0;
        if (hasCultivation) offerings.Add((null, null, students, 0));
        void Offer(Society school)
        {
            if (school.Instructor(city) is { } lecturer)
            {
                offerings.Add((school, lecturer, 2, 0));
                students += 2;
            }
        }
        if (safe)
        {
            foreach (var school in Society.Schools) Offer(school);
            var assigned = new HashSet<long>(offerings.Where(x => x.Teacher != null).Select(x => x.Teacher.id));
            if (hasCultivation) assigned.UnionWith(teachers.Select(t => t.id));
            foreach (var course in Organizations.Registry.Current.Courses(city))
                if (assigned.Add(course.Tutor.id))
                {
                    offerings.Add(course);
                    students += course.Slots;
                }
        }
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        var candidates = new SortedSet<(bool Starting, long Id, int Row, long End)>();
        for (int i = 0; i < tasks.Length; i++)
        {
            var row = book.Residents[i];
            if (row.Wounds > 0 && row.Shortfall == 0 && row.Level > 0) row.Wounds = Math.Max(0, row.Wounds - 15);
            if (students <= 0 || row.HasDeadline || row.Shortfall > 0 || row.Wounds > 0 || row.Identity != null && row.Discipline == null) continue;
            if (row.Study > 0 || row.Wakan > 0)
            {
                candidates.Add((false, row.IdAt(0), i, 0));
                continue;
            }
            if (available <= 0) continue;
            // 被点名的新生儿只占一份有实名的个人记录。启蒙仍须有导师、食物与灵气。
            if (row.People == 1 && row.Person != 0 && WorldCalendar.Year(World.world.getCurWorldTime()) - row.Year >= Math.Max(5, row.Adult / 2) &&
                row.Nutrition > 0 && OpportunityWorld.Current.Chosen.ContainsKey(row.IdAt(0)))
            {
                candidates.Add((true, row.IdAt(0), i, 0));
                continue;
            }
            if (tasks[i].Students == 0) continue;
            var sample = tasks[i].School;
            foreach (var run in row.Units)
            {
                int offset = sample.Offset(run.First);
                if (offset < run.Length) candidates.Add((true, run.First + offset, i, run.End));
            }
        }
        if (students <= 0 || candidates.Count == 0) return;
        var cultivation = hasCultivation ? new School(teachers) : null;
        while (students > 0 && candidates.Count > 0)
        {
            var candidate = candidates.Min;
            if (candidate.Starting && available <= 0) break;
            candidates.Remove(candidate);
            var row = book.Residents[candidate.Row];
            if (row.Study >= 6 && places == 0 && (row.Discipline != null || row.Wakan >= 4)) continue;
            Actor teacher = null;
            School.Lesson lesson = null;
            float paid = 0;
            string study = row.Discipline;
            long sponsor = row.SchoolOwner;
            for (int j = 0; j < offerings.Count; j++)
            {
                int index = (int)(((ulong)candidate.Id + (uint)j) % (uint)offerings.Count);
                var (school, instructor, seats, branch) = offerings[index];
                if (!candidate.Starting && sponsor != branch) continue;
                if (seats == 0 || !candidate.Starting && school?.Discipline != row.Discipline) continue;
                if (school != null)
                {
                    var species = AssetManager.actor_library.get(row.Species);
                    if (species == null || !species.GetExtend<ActorAssetExtend>().available_cultisys_ids.Contains(school.Discipline) ||
                        school == Society.Order && year - row.Year < row.Adult) continue;
                    if (row.Study < 6 && !(branch==0 ? school.Spend(city) :
                        Organizations.Registry.Current.SchoolFee(branch,city,instructor))) continue;
                    sponsor=branch;
                    study = school.Discipline;
                }
                else
                {
                    if (!cultivation.Assign(row.PersonalSeed(candidate.Id), row.LessonBook, out lesson, out paid))
                    {
                        // 修士课位全部耗尽后仍允许其他学科接收新生。
                        offerings[index] = (null, null, 0, 0);
                        students -= seats;
                        continue;
                    }
                    instructor = lesson.Teacher;
                }
                offerings[index] = (school, instructor, seats - 1, branch);
                teacher = instructor;
                break;
            }
            if (teacher == null) continue;
            if (row.People > 1)
            {
                row = row.TakePerson(candidate.Id);
                book.Residents.Add(row);
            }
            Name(book, city, row);
            if (candidate.Starting)
            {
                available--;
                long next = candidate.Id + 1;
                next += tasks[candidate.Row].School.Offset(next);
                if (next < candidate.End) candidates.Add((true, next, candidate.Row, candidate.End));
            }
            students--;
            if (lesson != null)
            {
                // 可代课传授通用功底，只有真正懂得此卷的导师能推进其篇章。
                bool first = row.LessonBook == null;
                if (first && lesson.Depth > 0) row.LessonBook = lesson.Book?.id;
                if (row.LessonBook != null && lesson.Book?.id == row.LessonBook)
                    row.LessonDepth = Math.Max(row.LessonDepth, Math.Min(12, Math.Min(lesson.Depth, row.LessonDepth + 1)));
                Testing.SimulationLab.Active?.RecordLesson(city.id, lesson.Teacher.id, row.LessonBook,
                    first && row.LessonBook != null);
                if (row.LessonBook != lesson.Book?.id) teacher = null;
            }
            row.Discipline = study;
            row.SchoolOwner = sponsor;
            if (study == null || row.Study < 6) row.Study++;
            row.Wakan += paid;
            if (row.Study < 6 || study == null && row.Wakan < 4 || places <= 0) continue;
            pendingAdmissions.Add((row, teacher));
            places--;
        }
    }

    /// <summary>劳力先服役、疗伤，再投入已有农田和磨坊。无实物就没有产量。</summary>
    private static void AdvanceTown(City city, Census book, int year)
    {
        Recount(book, city.id);
        var field = FortuneWorld.Current;
        field.Cities.TryGetValue(city.id, out var town);
        double fortune = .08 * (town?.Full ?? 0) + .06 * (field.Land(city.getTile())?.Full ?? 0);
        var tasks = Allocate(book, year, Environment.ProcessorCount, KingdomPolicies.KingdomPolicyService.WorkAge(city), fortune);
        pendingAdmissions.Clear();
        int labour = 0;
        foreach (var task in tasks) labour += task.Labour;
        bool safe = !city.isInDanger() && !SettlementWatch.Read(city).Danger;
        book.HouseholdVisits = 0;
        if (safe)
        {
            foreach (var task in tasks) book.HouseholdVisits += task.Contacts;
            VisitHouseholds(book, year);
        }
        book.Jobs = 0;
        book.Need = MonthlyFood(city);
        int month = (int)(book.Month % 12) + 1;
        book.Workers = VillageDutyService.AllowsWork(city, month) ? SettlementWatch.Available(city, labour) : 0;
        if (book.Workers > 0 && safe && book.Fields < Math.Max(2, book.Need * 3) && FamilyFarmService.IsPrivate(city))
        {
            var state = FamilyFarmService.State(city);
            for (int n = 0; n < tasks.Length; n++)
            {
                int index = (int)((book.Month + n) % tasks.Length);
                if (tasks[index].Labour == 0) continue;
                var family = book.Residents[index];
                long owner = family.Home != 0 ? family.Home : -family.IdAt(0);
                FamilyFarmService.EnsureLand(state, owner, tasks[index].Labour, city.getTile(), domicile: family.Domicile);
                break;
            }
        }
        FarmEstate(city, book, book.Workers);
        if (safe && book.Workers > book.Jobs)
        {
            if (book.Workers - book.Jobs >= 4) AssistOutpost(city, book);
            Produce(city, book, book.Workers - book.Jobs);
        }
        if (WorldLawLibrary.world_law_hunger.isEnabled()) SupplyNeighbours(city, book);
        int room = WorldLawLibrary.world_law_civ_babies.isEnabled() ? SpaceFor(city, book).Room(labour) : 0;
        if (Testing.SimulationLab.Active is { } lab)
        {
            if (room == 0) lab.Session.Add(!safe ? "town.block.danger" : labour < 2 ? "town.block.labour" : "town.block.room");
            lab.Session.Add("town.birth.room", room);
            foreach (var task in tasks) lab.Session.Add("town.birth.request", task.Births);
        }
        List<Actor> teachers = null;
        foreach (var actor in city.units)
            if (actor.isAlive() && !actor.isBaby() && !ModClass.I.SubWorldManager.IsAway(actor) &&
                actor.TryGetExtend(out var owner) && owner.HasCultisys<Xian>())
            {
                (teachers ??= new List<Actor>()).Add(actor);
            }
        int available = Math.Max(0, PersonalQuota(city) - book.Studying);
        int places = Math.Min(2, Math.Max(0, ActiveQuota(city) - OnRoll(city)));
        var babies = Families(book, tasks, room, year);
        Teach(city, book, tasks, teachers?.ToArray(), teachers != null ? teachers.Count * School.Seats : 0,
            ref available, ref places, safe);
        if (babies.Count == 0) return;
        // 同年同源合并生活条件。父母编号按出生段保留，已分出的个人不再并回。
        var newborns = new Dictionary<(long Species, long Home, long Clan, int Life, ActorSex Sex), Cohort>();
        foreach (var resident in book.Residents)
            if (resident.Year == year && resident.Ancestry != null && resident.Sections == null && resident.Person == 0 &&
                resident.Nutrition == SimGlobals.m.nutrition_start_level_baby && resident.Rations == 0 &&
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
            foreach (long favoured in OpportunityWorld.Current.Births(city.getTile(), newborn.First, newborn.End,
                         child.Subspecies, book.Month, child.Adult))
            {
                var chosen = child.TakePerson(favoured);
                Name(book, city, chosen);
                book.Residents.Add(chosen);
                if (rarePlaces > 0)
                {
                    pendingAdmissions.Add((chosen, null));
                    rarePlaces--;
                    places = Math.Max(0, places - 1);
                }
                if (child.People <= 0) break;
            }
            if (child.People <= 0) continue;
            // 只抽取一段有界的显化候选，不能在没有空位或罕见资质时扫描亿人。
            long length = newborn.End - newborn.First;
            long budget = Math.Min(length, 4096L * rarePlaces + 32L * places);
            long first = budget < length ? Mix(newborn.First, book.Month, 31) % length : 0;
            for (long n = 0; n < budget && (rarePlaces > 0 || places > 0); n++)
            {
                long id = newborn.First + (first + n) % length;
                if (!child.Contains(id)) continue;
                bool gifted = child.PersonalSeed(id) % 2048 == 0 ||
                    Core.Components.Qiyun.Potential(World.world.map_stats.life_dna,id) >= 180;
                if (gifted ? rarePlaces == 0 : places == 0 || ordinary.Offset(id) != 0) continue;
                var infant = child.TakePerson(id);
                Name(book, city, infant);
                book.Residents.Add(infant);
                pendingAdmissions.Add((infant, null));
                if (gifted) rarePlaces--;
                places = Math.Max(0, places - 1);
            }
            if (child.People <= 0) continue;
            // 显化名额沿用全体新生儿的规则。带个人先天资料的孩子即便留在城册也要单独保存。
            if (child.BirthAffinity > 0) Name(book, city, child);
            if (child.Person != 0 || child.Ancestry == null || child.Forms == null)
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
            if (admission.Person.Discipline is { } path)
            {
                if (Knowledge.Scholarship.RankIn(pupil.GetExtend(), path) < 0) continue;
                if (admission.Person.SchoolOwner>0)
                    Organizations.Registry.Current.Graduate(admission.Person.SchoolOwner,city,admission.Tutor,pupil);
                else Society.For(path)?.Visit(pupil.GetExtend());
                MasterApprenticeTools.Recruit(admission.Tutor.GetExtend(), pupil.GetExtend(), null, path);
            }
            else admission.Tutor.GetExtend().TryRecruit(pupil.GetExtend());
            book.Graduated++;
        }
        pendingAdmissions.Clear();
    }
}
