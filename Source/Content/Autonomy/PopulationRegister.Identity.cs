using System;
using Cultiway.Content.Extensions;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Autonomy;

/// <summary>身份、家庭和当前执行者随原户籍移交。城市人口只合计已交接的一侧。</summary>
internal static partial class PopulationRegister
{
    /// <summary>交接原因决定人物由谁继续推进。观察只在安全入户后提前退还。</summary>
    private enum Activation { Observation, Interaction, Combat, Employment, Permanent }

    /// <summary>临时居民携带的来源记录，与原版人物一起存读。</summary>
    private const string RecordKey = "Cultiway.Residents.Record";
    /// <summary>省略批次未用到的个人字段。</summary>
    private static readonly JsonSerializerSettings Compact = new() { DefaultValueHandling = DefaultValueHandling.Ignore };

    /// <summary>同一家庭、出生年和经历的成员共享记录。具名成员单占一行。</summary>
    private sealed partial class Cohort
    {
        /// <summary>原家庭、父母和传承氏族的稳定编号。</summary>
        public long Home, Parent, Other, Clan;
        /// <summary>托管前的住宅区块编号加一。零表示旧档或还未分配住宅。</summary>
        public int Domicile;
        /// <summary>具名居民的原籍和个人序号。</summary>
        public long Origin, Person;
        /// <summary>已取得原版姓名、外貌的独立居民，按原版存档结构挂起。附属物和师承另由世界物件段接管。</summary>
        public string Identity;
        /// <summary>不随迁居和人口排序改变的外貌与潜力来源。</summary>
        public uint Seed;
        /// <summary>已投入的教育月数、修行实收与伤势。</summary>
        public int Study, Wounds;
        /// <summary>只在实际上过组织课程的独立编号上保存其资助者。</summary>
        [JsonProperty(DefaultValueHandling=DefaultValueHandling.Ignore)] public long SchoolOwner;
        /// <summary>只给候选人记所学。旧档的净灵课程没有职业标记。</summary>
        public string Discipline;
        /// <summary>仅在分出永久学员编号后写入导师实际掌握的版本。</summary>
        public string LessonBook;
        /// <summary>本人实际学到的深度，保留已经完成的课程，不借用末次代课人的掌握。</summary>
        public float LessonDepth;
        /// <summary>地面控制结束时刻、下一笔毒伤和剩余次数。真实时间跨帧、跨存档保留。</summary>
        public double SlowedUntil, PoisonDue;
        public int PoisonTicks, PoisonDamage;
        /// <summary>个人累计吸收的净灵。</summary>
        public float Wakan;

    }

    /// <summary>城市人口结算进度和已确认事件。</summary>
    private sealed partial class Census
    {
        /// <summary>已使用的个人序号和原版分娩序号。</summary>
        public long Serial;
        public int Births;
        /// <summary>各次人口变化和生产交割总量。</summary>
        public long Born, Lost, Fallen, Harvested, Processed, Conscripted, Graduated;
        /// <summary>按当前城市月份计算的成年人数和低频独立人数。</summary>
        [JsonIgnore] public int Adults, Named;
        /// <summary>当前月份的常驻预算和实际占用的学习计划数。身份快照不占计划。</summary>
        [JsonIgnore] public int? ActiveShare;
        [JsonIgnore] public int Studying;
        /// <summary>每户占用名额的右边界，按人口编号二分定位。</summary>
        [JsonIgnore] public readonly System.Collections.Generic.List<int> Ends = new();
        /// <summary>尚未被原版批次接收的居民。跟随当前逻辑步，不能作为新的空床。</summary>
        [JsonIgnore] public readonly System.Collections.Generic.List<Actor> Pending = new();
        /// <summary>已回册但原版城镇列表仍未移除的人，防止进门当帧重复计数。</summary>
        [JsonIgnore] public readonly System.Collections.Generic.List<Actor> Leaving = new();
        /// <summary>本月真正完成的工位与现有街坊扩建等级。</summary>
        public int Jobs, Blocks;
        /// <summary>准备离开本城的人，携带随身口粮。</summary>
        public long Moved;
        /// <summary>本月按家庭工时提供的工坊和采集产出。</summary>
        public long Goods;
    }

    /// <summary>固定散列，不读取原版随机序列，不随线程和镜头改变。</summary>
    private static uint Mix(long owner, long time, long index) => FortuneSample.Mix(owner, time, index);

    /// <summary>补齐旧档缺少的外貌种子并重建计数。</summary>
    private static void Recount(Census book, long city)
    {
        book.Ends.Clear();
        book.InvalidateMembers();
        book.Adults = book.Named = book.Studying = book.Count = 0;
        int year = (int)(book.Month / 12) + 1;
        foreach (var row in book.Residents)
        {
            if (row.IndexMembers()) book.Dirty = true;
            if (row.Seed == 0) row.Seed = Mix(city ^ row.Home, row.Year, ++book.Serial) | 1u;
            book.Count = checked(book.Count + row.People);
            book.Ends.Add(book.Count);
            if (year - row.Year >= row.Adult) book.Adults += row.People;
            if (row.Person != 0) book.Named++;
            if (row.Study > 0 || row.Wakan > 0) book.Studying++;
        }
    }

    /// <summary>获得个人编号的居民即便离开原城也沿用同一身份。</summary>
    private static void Name(Census book, City city, Cohort row)
    {
        if (row.Person != 0) return;
        if (row.Units != null && row.People == 1) row.Seed = row.PersonalSeed(row.IdAt(0));
        row.Origin = city.id;
        row.Person = ++book.Serial;
    }

    /// <summary>主世界各城按人口分摊常驻活动和独立成长名额。原有绑定与战时需求优先。</summary>
    internal static (int Active, int Personal) Budget(long people) => people switch
    {
        <= 10000 => (200, 300), <= 100000 => (300, 1200), <= 1000000 => (400, 4600),
        <= 10000000 => (500, 14500), _ => (600, 49400)
    };

    /// <summary>在调度边界统一分配，避免每次出生遍历所有城市。</summary>
    private static long registered;
    /// <summary>主图调度边界的最近一次实际居民数，含分段人口。</summary>
    internal static long CensusTotal => registered;
    private static int townCount;
    private static int OnRoll(City city)
    {
        var book = Local(city);
        for (int i = book.Pending.Count - 1; i >= 0; i--)
        {
            Actor member = book.Pending[i];
            if (member == null || member.data == null || member.city != city || !member.isAlive() || city.units.Contains(member))
                book.Pending.RemoveAt(i);
        }
        for (int i = book.Leaving.Count - 1; i >= 0; i--)
        {
            var actor = book.Leaving[i];
            if (actor.data == null || actor.isAlive() || !city.units.Contains(actor)) book.Leaving.RemoveAt(i);
        }
        return city.getPopulationPeople() + book.Pending.Count - book.Leaving.Count;
    }
    internal static int Residents(City city) => OnRoll(city) + Count(city);
    internal static int Jobs(City city) => Math.Min(Local(city).Jobs, Adults(city));
    internal static int Adults(City city) => Local(city).Adults;
    internal static int Independent(City city) => Local(city).Named;
    private static int Quota(City city, int total) => (int)(total * (.4 / Math.Max(1, townCount) +
        .6 * Math.Min(1d, Residents(city) / (double)Math.Max(1, registered))));
    private static int ActiveQuota(City city) => Local(city).ActiveShare ?? Quota(city, Budget(registered).Active);

    /// <summary>以累计人口划分整数席位，所有城的常驻份额之和恰等于世界预算。</summary>
    private static void DistributeSeats()
    {
        int assigned = 0, index = 0;
        long people = 0;
        var budget = Budget(registered);
        foreach (var city in World.world.cities.list)
        {
            if (city == null || !city.isAlive()) continue;
            people += Residents(city);
            index++;
            double share = (double)index / townCount;
            if (registered > 0) share = .4 * share + .6 * people / registered;
            int end = index == townCount ? budget.Active : (int)(budget.Active * share);
            Local(city).ActiveShare = end - assigned;
            assigned = end;
        }
    }
    /// <summary>超额时多抽查几位，每步至多安全交还一人，仍保留任务与玩家关注保护。</summary>
    internal static int ReturnChecks(City city)
    {
        int budget = ActiveQuota(city);
        int excess = OnRoll(city) - budget;
        if (excess <= 0) return 0;
        return Math.Min(12, 1 + (excess - 1) / Math.Max(4, budget / 8));
    }
    private static int PersonalQuota(City city) => Math.Max(2, Quota(city, Budget(registered).Personal));

    /// <summary>在实际落点恢复一人。父母已有出生统计，恢复亲缘时不再累加。</summary>
    private static Actor Admit(City city, Census census, Cohort row, WorldTile tile, Activation reason, bool defer = false, Walk walk = null, long requested = 0)
    {
        if (row.People <= 0 || tile == null || !tile.Type.ground || tile.Type.block || !city.isAlive() ||
            !census.Residents.Contains(row) || World.world.subspecies.get(row.Subspecies) == null) return null;
        bool permanent = reason is Activation.Permanent or Activation.Interaction;
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        long id = walk?.Id ?? (requested > 0 ? requested : row.IdAt(row.People - 1));
        if (!row.Contains(id) || !changing.Add(id)) return null;
        try { return AdmitReserved(city, census, row, tile, defer, walk, permanent, year, id); }
        finally { changing.Remove(id); }
    }

    private static readonly System.Collections.Generic.HashSet<long> changing = new();

    /// <summary>先保留来源编号。原版校验失败时原户和个人列均未动。</summary>
    private static Actor AdmitReserved(City city, Census census, Cohort row, WorldTile tile, bool defer, Walk walk,
        bool permanent, int year, long id)
    {
        var member = CreateResident(row, tile, year, city.kingdom, city, id, walk?.Model);
        if (member == null) return null;
        member.joinCity(city);
        var person = row.TakePerson(id);
        Administration.DistrictSettlement.RestoreHome(city, id, person.Domicile);
        Pages.Detach(id);
        // 随行口粮在入城时只交还一次，避免连同旧票据再次归档。
        census.Flour += person.Rations / 4;
        person.Rations = 0;
        bool restored = person.Identity != null;
        person.Identity = person.Sections = null;
        Name(census, city, person);
        member.data.set(OriginKey, permanent ? 0L : city.id);
        member.data.set(BirthKey, person.Year);
        member.data.set(LifeKey, person.Lifespan);
        member.data.set(TermKey, census.Month + 1);
        member.data.set(RecordKey, JsonConvert.SerializeObject(person, Compact));
        census.Pending.Add(member);
        handoffs.Add((member, member.data, true));
        if (!defer) Store(city, census);
        admitted++;
        RestorePerson(member, person, restored);
        Testing.SimulationLab.Active?.Session.Add("population.virtual.arrived");
        Testing.SimulationLab.Active?.Flow("vital.entered");
        return member;
    }

    /// <summary>撤城或入册使用同一份家庭和修行资料，防止转为流民时丢失关系。</summary>
    private static void RestorePerson(Actor member, Cohort person, bool restored)
    {
        if (restored)
        {
            ResumeTimers(member, person);
            BindLinks(member, person);
            CancelDeadlines(member.id);
            if (Crafting.CraftSessionService.HasActiveCraft(member))
                member.setTask(member.GetExtend().HasItem<CraftingElixir>() ? ActorTasks.CraftElixir.id : ActorTasks.CraftArtifact.id, true, false, false);
            else if (person.Progress != null && person.WorkDay > WorldCalendar.Today)
                member.setTask(person.Progress.Task, true, false, false);
        }
        if (person.Parent > 0 && World.world.units.get(person.Parent) is { } father) member.setParent1(father, false);
        if (person.Other > 0 && World.world.units.get(person.Other) is { } mother) member.setParent2(mother, false);
        if (person.Home > 0 && World.world.families.get(person.Home) is { } family && !family.isRekt()) member.setFamily(family);
        if (person.Clan > 0 && World.world.clans.get(person.Clan) is { } clan) member.setClan(clan);
        if (person.Discipline != null && person.Study >= 6)
        {
            var owner = member.GetExtend();
            if (person.Discipline == nameof(Magic))
            {
                if (!owner.HasElementRoot()) owner.AddComponent(new ElementRoot(Affinity(person.Seed)));
                Cultisyses.TryAcquireMagic(owner);
            }
            if (person.Discipline == nameof(Knight)) Cultisyses.AwakenKnight(owner);
            if (Knowledge.Scholarship.RankIn(owner, person.Discipline) == 0)
                Knowledge.Scholarship.Credit(owner, person.Discipline, person.Study);
            owner.MarkCultiwayStatsDirty();
        }
        else if (person.Wakan > 0) Initiate(member, person.Seed, person.Wakan, person.Study >= 6);
        else if (!restored && person.Seed % 2048 == 0) GrantGift(member, person.Seed);
        if (!restored && person.LessonBook != null && member.GetExtend() is { } pupil &&
            pupil.HasCultisys<Xian>() && pupil.GetMainCultibook() == null &&
            Libraries.Manager.CultibookLibrary.get(person.LessonBook) is { Pattern: { } pattern } book)
        {
            float reading = person.LessonDepth > 0 ? person.LessonDepth : Math.Min(person.Study, 12);
            if (Knowledge.Scholarship.ReceiveMethod(pupil, book, reading, null,
                    book.GetCultivateMethod()?.CanCultivate?.Invoke(pupil) != false))
                pupil.GetComponent<ActorCultibookState>().Notes.Find(book.id).Months = reading;
        }
        // 先按名册年龄刷新。原版新建成人还会在下一帧补办成年和孵化，重复登记并补满生命。
        // 只移除此人显化当拍的补办事件，以后真正长大仍走原版。
        member.setStatsDirty();
        member.updateStats();
        if (member.isAdult())
        {
            member.batch.c_events_become_adult.Remove(member);
            member.batch.c_events_hatched.Remove(member);
        }
        if (person.Wounds > 0)
        {
            int health = Math.Max(1, (int)((long)member.getMaxHealth() * (100 - person.Wounds) / 100));
            member.setHealth(Math.Min(member.getHealth(), health));
        }
    }

    /// <summary>在原版完成出生之后兑现特殊命格。按真实双亲、出生顺序和父母所在的灵气环境判断。</summary>
    internal static void BirthGift(Actor child, Actor parent, Actor partner)
    {
        if (child?.data == null || parent?.data == null || child.city == null || !child.asset.civ) return;
        nativeBorn++;
        OpportunityWorld.Current.Newborn(child.city.getTile(), child.id,
            child.subspecies?.id ?? 0, FortuneWorld.Current.Month, (int)Math.Ceiling((double)(child.subspecies?.age_adult ?? 1)));
        if (Core.Chronicles.WorldChronicle.CanWrite(child))
        {
            var family = Core.Chronicles.WorldChronicle.Context(child);
            family.Add(Core.Chronicles.WorldChronicle.ActorRef(parent,"parent"));
            if (partner?.data != null) family.Add(Core.Chronicles.WorldChronicle.ActorRef(partner,"parent"));
            Core.Chronicles.WorldChronicle.Book.Append(new Core.Chronicles.Fact(Core.Chronicles.WorldChronicle.Stamp(child),"Born",family.ToArray()));
        }
        ReadyToLeave(child);
        uint seed = Mix(parent.id, partner?.id ?? 0, child.id);
        if (Favoured(parent, seed)) GrantGift(child, seed);
    }

    private static bool Favoured(Actor parent, uint seed)
    {
        var site = parent.current_tile;
        int odds = 1 + (parent.hasClan() ? 1 : 0) + (site != null && WorldWakanService.GetClean(site.tile_id) > 100 ? 1 : 0);
        double p = odds / 2048d;
        var opportunity = new Fortune(parent.GetExtend(), FortuneUse.Blood);
        return (seed % 2048 + .5) / 2048d < opportunity.Probability(p);
    }

    private static void GrantGift(Actor child, uint seed)
    {
        child.data.get("Cultiway.Residents.Gift", out bool granted, false);
        if (granted) return;
        Initiate(child, seed, 0);
        child.data.set("Cultiway.Residents.Gift", true);
        // 命格随人终身保存。保证出生首月在场，此后按实际任务和保护关系调度。
        long month = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        child.data.get(TermKey, out long through, 0L);
        child.data.set(TermKey, Math.Max(through, month + 1));
    }

    /// <summary>托管求学和正式生成灵根使用相同的出生资料。</summary>
    private static int InnateElement(uint seed) => (int)(seed % 5);

    /// <summary>灵根沿用生来确定的元素，已吸收的灵力只转交一次。</summary>
    private static float[] Affinity(uint seed)
    {
        var affinity = new float[8];
        affinity[InnateElement(seed)] = 1f + (seed >> 8) % 100 * .01f;
        return affinity;
    }

    /// <summary>只在有执行者接手后正式入道，已付净灵只转交一次。</summary>
    private static void Initiate(Actor person, uint seed, float stored, bool taught = false)
    {
        var owner = person.GetExtend();
        if (!owner.HasElementRoot()) owner.AddComponent(new ElementRoot(Affinity(seed)));
        if (taught) Cultisyses.AdmitXian(owner, true);
        else Cultisyses.RecheckAvailableCultisyses(owner);
        owner.MarkCultiwayStatsDirty();
        if (stored <= 0) return;
        if (owner.HasCultisys<Xian>()) CultivationSettlementService.GainWakan(owner, stored);
        else if (person.current_tile != null) WorldWakanService.AddClean(person.current_tile.tile_id, stored);
    }
}
