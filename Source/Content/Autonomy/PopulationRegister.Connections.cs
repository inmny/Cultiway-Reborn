using System;
using Cultiway.Core.ActorAI;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

/// <summary>离场档案只保存原有关系的稳定编号，现场交互仍需能实际到达对方。</summary>
internal static partial class PopulationRegister
{
    private sealed partial class Cohort
    {
        [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Include)]
        public long SectId = -1;
        public long Spouse, Partner;
        public int Children;
        public double WakeAt;
        /// <summary>休眠期间仍有疗程引用的丹方。</summary>
        public string MedicineFormula;
        /// <summary>第二丸起的额外引用，单丸沿用原字段。</summary>
        public string[] OtherFormulas;
        /// <summary>慢速工序以日历日计期，药效仍按模拟秒到期。</summary>
        public double WorkDay;
        [Newtonsoft.Json.JsonIgnore] internal bool HasDeadline => WakeAt > 0 || WorkDay > 0;
    }

    /// <summary>处理主图和洞天的联系人。只展开确实需要访问的一个身份。</summary>
    internal static long Contract(long id) => id > 0 ? FindPerson(id).Row?.Partner ?? 0 : 0;

    internal static void ReleaseContract(long id, long other)
    {
        var (entry, row) = FindPerson(id);
        if (row?.Partner != other) return;
        row.Partner = 0;
        CommitResident(entry);
    }

    /// <summary>只有具名人物占有职务。按成员身份计数，不要求演员在场。</summary>
    internal static int RestingMembers(long sect, bool? adults = null)
    {
        if (!sectMembers.TryGetValue(sect, out var members)) return 0;
        if (!adults.HasValue) return members.Count;
        int count = 0;
        foreach (long id in members)
        {
            var (entry, row) = FindPerson(id);
            if (row != null && (entry.Year - row.Year >= row.Adult) == adults.Value) count++;
        }
        return count;
    }

    private static readonly Dictionary<long, HashSet<long>> sectMembers = new();
    private static void KeepSeat(long id, Cohort row)
    {
        if (row.SectId < 0) return;
        if (!sectMembers.TryGetValue(row.SectId, out var members)) sectMembers.Add(row.SectId, members = new());
        members.Add(id);
    }

    private static void LeaveSeat(long id, Cohort row)
    {
        if (row.SectId >= 0 && sectMembers.TryGetValue(row.SectId, out var members)) members.Remove(id);
    }

    internal static void DisbandSect(long sect)
    {
        if (!sectMembers.TryGetValue(sect, out var members)) return;
        foreach (long id in members)
        {
            var (entry, row) = FindPerson(id);
            if (row?.SectId != sect) continue;
            row.SectId = -1;
            CommitResident(entry);
        }
        sectMembers.Remove(sect);
    }

    private static void CommitResident(Register entry)
    {
        // 解除配偶或契约可能来自同册中的死亡。这里只发布关系变化，
        // 让外层月结统一除名，异城由正常保存边界写回。
        if (entry.Town != null)
        {
            entry.Book.Dirty = true;
            entry.Book.Revision++;
            countsDirty = true;
        }
        else if (entry.Space == 0) StoreRefugees();
        else entry.Book.Dirty = true;
    }

    internal static bool MemberAway(long id, long sect) => id > 0 && FindPerson(id).Row?.SectId == sect;

    /// <summary>保存原版交给家属和组织的事实。演员进入回收池前断开对旧实例的反向指针。</summary>
    private static void CaptureLinks(Actor actor, Cohort row)
    {
        row.Parent = actor.data.parent_id_1;
        row.Other = actor.data.parent_id_2;
        row.Children = actor.current_children_count;
        row.Home = actor.family?.id ?? 0;
        row.Clan = actor.clan?.id ?? 0;
        row.Spouse = actor.hasLover() ? actor.lover.id : SpouseOf(actor.id);
        row.SectId = actor.GetExtend().sect?.id ?? -1;
        actor.data.get("Cultiway.Bond.Partner", out row.Partner, 0L);
    }

    // 原版会自动回收既不在城市也不在装备槽的物件。名册接手时按原编号保管。
    private static readonly Dictionary<long,long> equipmentOwners = new();
    internal static bool HeldEquipment(long item) => equipmentOwners.ContainsKey(item);

    private static void KeepEquipment(long id, ActorData data)
    {
        if (data.saved_items == null) return;
        foreach (long item in data.saved_items) equipmentOwners[item] = id;
    }

    private static void ReleaseEquipment(long id, Cohort row)
    {
        if (row.Original()?.saved_items is not { Count: > 0 } items) return;
        foreach (long item in items)
            if (equipmentOwners.TryGetValue(item, out var owner) && owner == id) equipmentOwners.Remove(item);
        World.world.items.setDirty();
    }

    private static readonly Dictionary<long,long> spouses = new();
    internal static long SpouseOf(long id) => spouses.GetValueOrDefault(id);

    private static void UnbindLinks(Actor actor, Cohort row)
    {
        if (row.Spouse > 0)
        {
            spouses[actor.id] = row.Spouse;
            spouses[row.Spouse] = actor.id;
            if (actor.hasLover())
            {
                actor.lover.setLover(null);
                actor.setLover(null);
            }
        }
        // 先让原版在本帧的名册重建时撤下关联。对象回收后才标脏会让年表读到空壳。
        if (actor.language != null) actor.setLanguage(null);
        if (actor.religion != null) actor.setReligion(null);
        if (actor.culture != null) actor.setCulture(null);
        if (actor.subspecies != null) World.world.subspecies.setDirtyUnits(actor.subspecies);
        if (actor.family != null) actor.setFamily(null);
        if (actor.clan != null) actor.setClan(null);
        KeepEquipment(actor.id, actor.data);
        KeepSeat(actor.id, row);
        if (row.SectId >= 0) actor.GetExtend().SetSect(null);
    }

    private static void BindLinks(Actor member, Cohort row)
    {
        if (member.hasEquipment())
            foreach (ActorEquipmentSlot slot in member.equipment)
                if (slot.getItem() is { } item) equipmentOwners.Remove(item.id);
        if (member.GetExtend().E.HasComponent<Crafting.ElixirCourse>()) Crafting.ElixirCourseSystem.Rebind(member.GetExtend());
        LeaveSeat(member.id, row);
        if (row.SectId >= 0 && WorldboxGame.I.Sects.get(row.SectId) is { } sect && sect.isAlive())
            member.GetExtend().SetSect(sect);
        for (int i = member.current_children_count; i < row.Children; i++) member.increaseChildren();
        if (row.Spouse > 0 && World.world.units.get(row.Spouse) is { } partner && partner.isAlive() &&
            !partner.hasLover() && SpouseOf(member.id) == partner.id)
        {
            partner.setLover(member);
            member.setLover(partner);
            spouses.Remove(member.id);
            spouses.Remove(partner.id);
        }
    }

    /// <summary>恢复等待中的双向关系以及需由实际玩法处理的到期任务。</summary>
    internal static void RebuildLinks()
    {
        equipmentOwners.Clear();
        sectMembers.Clear();
        spouses.Clear();
        ClearDeadlines();
        foreach (var entry in Books())
            foreach (var row in entry.Book.Residents)
            {
                if (entry.Space != 0) row.Clock = ModClass.I.SubWorldManager.Get(entry.Space).Clock;
                if (row.Identity == null || row.People != 1) continue;
                long id = row.IdAt(0);
                KeepEquipment(id, row.Original());
                KeepSeat(id, row);
                if (row.Spouse > 0)
                {
                    spouses[id] = row.Spouse;
                    spouses[row.Spouse] = id;
                }
                if (entry.Town != null) QueueDeadlines(id, row);
            }
    }

    internal static void ForgetPartner(long id)
    {
        if (!spouses.TryGetValue(id, out long other)) return;
        spouses.Remove(id);
        spouses.Remove(other);
        var (entry,row) = FindPerson(other);
        if (row?.Spouse != id) return;
        row.Spouse = 0;
        CommitResident(entry);
    }

    /// <summary>两种计时都按编号排期。较早的一项唤醒本人，另一项随原会话恢复。</summary>
    private static readonly DecisionSpace deadlines = new(), workDays = new();

    /// <summary>只保留正在用药的登记人口，不扫描整个人口册。</summary>
    private static readonly Dictionary<long, string[]> prescriptions = new();

    /// <summary>人物收起期间，最后一丸已消耗也不能释放其仍在使用的操作。</summary>
    internal static void KeepPrescriptions(HashSet<string> unused)
    {
        foreach (var formulas in prescriptions.Values) unused.ExceptWith(formulas);
    }

    private static void ClearDeadlines()
    {
        prescriptions.Clear();
        deadlines.Clear();
        workDays.Clear();
    }

    private static void CancelDeadlines(long id)
    {
        prescriptions.Remove(id);
        deadlines.Remove(id);
        workDays.Remove(id);
    }

    private static void QueueDeadlines(long id, Cohort row)
    {
        if (row.WakeAt > 0)
        {
            deadlines.Schedule(id, row.WakeAt);
            if (row.MedicineFormula != null) prescriptions[id] = [row.MedicineFormula, .. row.OtherFormulas ?? []];
        }
        if (row.WorkDay > 0) workDays.Schedule(id, row.WorkDay);
    }

    /// <summary>原版当前等待只在确定已开工时交出。切换任务后沿用制作会话保存的截止日。</summary>
    private static void ScheduleReturn(Actor actor, Cohort row)
    {
        row.WakeAt = 0;
        row.MedicineFormula = null;
        row.OtherFormulas = null;
        row.CalendarShift = 0;
        var owner = actor.GetExtend();
        row.CanReform = owner.TryGetComponent(out Components.PracticeReserve balance) &&
            balance.Raw + balance.Essence >= 12 && PracticeShares.Claimant(owner) != null && Remains.HasBody(owner);
        row.Progress = WorkClock.Capture(actor);
        row.WorkDay = row.Progress == null ? 0 : row.Progress.Since + row.Progress.Days;
        if (actor.GetExtend().E.TryGetComponent(out Crafting.ElixirCourse course))
        {
            row.WakeAt = course.NextAt;
            row.MedicineFormula = course.Tracks[0].Formula;
            if (course.Tracks.Count > 1) row.OtherFormulas = course.Tracks.Skip(1).Select(t => t.Formula).ToArray();
        }
        if (Crafting.CraftSessionService.HasActiveCraft(actor))
        {
            row.Progress = null;
            double today = WorldCalendar.Today;
            row.WorkDay = Math.Max(today + .15 / WorldCalendar.DaySeconds, Crafting.Workload.Due(actor));
        }
        QueueDeadlines(actor.id, row);
    }

    /// <summary>每轮限定现场接管量，暂停和读档时不重复领取。</summary>
    private static void WakeDue(double now)
    {
        double today = WorldCalendar.Today;
        for (int i = 0; i < 16; i++)
        {
            if (!deadlines.Take(now, out long id) && !workDays.Take(today, out id)) break;
            var (entry, row) = FindPerson(id);
            if (row == null || !row.HasDeadline || entry.Space != 0) continue;
            if (entry.Town == null || OpenMember(entry.Town, id) == null) deadlines.Schedule(id, now + 1);
        }
    }
}
