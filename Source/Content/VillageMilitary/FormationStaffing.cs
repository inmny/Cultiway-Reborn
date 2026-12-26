using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.VillageMilitary;

/// <summary>国家应用阵图后，在原版征兵资格和军制上限内分配实际成员。</summary>
internal static class FormationStaffing
{
    /// <summary>按本队阵图领取兵种，避免整军时跨村重新分配驻军。</summary>
    internal static void AssignLocalRoles(VillageMilitaryData data)
    {
        var template = data.Policy.CustomFormation;
        if (template == null) return;
        foreach (var row in template.Bind(data.Squads))
        {
            var slots = row.team.Layers[0].Ordered().ToArray();
            foreach (var member in row.squad.Members)
                if (member.Value < slots.Length && data.Posts.TryGetValue(member.Key, out var post))
                    post.PlannedKind = slots[member.Value].Kind;
        }
    }
    /// <summary>补员只查看现有人数后的一队，避免为尚不存在的大军分配整份名册。</summary>
    internal static HashSet<int> Vacancies(VillageMilitaryData data, int active)
    {
        var policy = data.Policy;
        var template = policy.CustomFormation;
        if (template == null) return null;
        var needed = new int[FormationSlot.Group];
        long total = 0;
        foreach (var target in template.Targets(policy))
        {
            total += target.kinds.Length == 0 ? policy.SquadSize : target.kinds.Length;
            foreach (int kind in target.kinds) needed[kind]++;
            if (total > active) break;
        }
        if (total <= active) return new HashSet<int>();
        foreach (var post in data.Posts.Values) needed[FormationSlot.TypeOf(post)]--;
        var result = new HashSet<int>();
        for (int i = 1; i < needed.Length; i++) if (needed[i] > 0) result.Add(i);
        if (result.Count == 0) return null;
        return result;
    }

    /// <summary>只把现有文化外观允许的成员分到对应多格阵位。</summary>
    private static int MobileKind(Actor actor)
    {
        string key = MilitaryRoster.Style(actor);
        return key switch
        {
            "chunqiu" => FormationSlot.Cart,
            "yuan" or "ming" or "qing" => FormationSlot.Horse,
            _ => 0
        };
    }

    /// <summary>优先补特殊资格缺口，其次按已有职业和装备选择合适的新兵。</summary>
    internal static int Priority(Actor actor, HashSet<int> demand)
    {
        var role = MilitaryRoster.Specialty(actor);
        if (role != SoldierBranch.Militia) return demand.Contains((int)role) ? 4 : 0;
        if (demand.Contains(MobileKind(actor))) return 3;
        var equipped = MilitaryRoster.FromAsset(actor.equipment?.weapon?.getItem()?.getAsset());
        return demand.Contains((int)equipped) ? 2 : 1;
    }

    /// <summary>只在全员可调动时运行。先建实际需要的队，再匹配专长和常规岗位，最后保留余员。</summary>
    internal static void Arrange(VillageMilitaryData data)
    {
        int count = data.Memberships.Count;
        if (count == 0) return;
        var camps = data.Battalions.OrderBy(b => b.Id).ToList();
        var groups = data.Squads.GroupBy(s => s.BattalionId).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Id).ToList());
        var seats = new List<(VillageSquad squad, int kind)>();
        foreach (var target in data.Policy.CustomFormation.Targets(data.Policy))
        {
            if (seats.Count >= count) break;
            if (target.camp == camps.Count)
            {
                var added = new VillageBattalion { Id = data.NextId++ };
                data.Battalions.Add(added);
                camps.Add(added);
            }
            int camp = camps[target.camp].Id;
            if (!groups.TryGetValue(camp, out var squads)) groups[camp] = squads = new List<VillageSquad>();
            if (target.team == squads.Count)
            {
                var added = new VillageSquad { Id = data.NextId++, BattalionId = camp };
                data.Squads.Add(added);
                squads.Add(added);
            }
            var squad = squads[target.team];
            if (target.kinds.Length > 0)
            {
                int main = target.kinds.GroupBy(k => k).OrderByDescending(g => g.Count()).First().Key;
                squad.Duty = main switch
                {
                    FormationSlot.Horse or FormationSlot.Cart => SquadDuty.Mobile,
                    (int)SoldierBranch.Archer => SquadDuty.Ranged,
                    >= (int)SoldierBranch.Cultivator => SquadDuty.Special,
                    _ => SquadDuty.Line
                };
            }
            int size = target.kinds.Length == 0 ? data.Policy.SquadSize : target.kinds.Length;
            for (int i = 0; i < size && seats.Count < count; i++)
                seats.Add((squad, target.kinds.Length == 0 ? 0 : target.kinds[i]));
        }

        // 每人只领取一个位置。保留手动指定的兵种，不向普通成员授予特殊职业。
        var ids = data.Squads.OrderBy(s => s.Id).SelectMany(s => s.Members.OrderBy(p => p.Value).Select(p => p.Key)).ToArray();
        var candidates = new List<(long id, int role, int mobile, bool fixedRole)>();
        foreach (long id in ids)
        {
            var actor = World.world.units.get(id);
            if (!data.Posts.TryGetValue(id, out var post)) data.Posts[id] = post = new SoldierPost();
            var special = MilitaryRoster.Specialty(actor);
            int role = (int)(special != SoldierBranch.Militia ? special :
                post.Branch >= SoldierBranch.Cultivator ? SoldierBranch.Militia : post.Branch);
            candidates.Add((id, role, special == SoldierBranch.Militia ? MobileKind(actor) : 0,
                post.Assigned || special != SoldierBranch.Militia));
        }
        var assigned = Match(seats.Select(s => s.kind).ToArray(), candidates);
        var members = data.Squads.ToDictionary(s => s, _ => new List<long>());
        for (int i = 0; i < seats.Count; i++)
        {
            var seat = seats[i];
            members[seat.squad].Add(assigned[i].id);
            data.Posts[assigned[i].id].PlannedKind = assigned[i].kind;
        }
        var available = new Queue<VillageSquad>(data.Squads.Where(s => members[s].Count < data.Policy.SquadSize));
        for (int i = seats.Count; i < assigned.Length; i++)
        {
            var squad = available.Peek();
            members[squad].Add(assigned[i].id);
            if (members[squad].Count == data.Policy.SquadSize) available.Dequeue();
        }
        foreach (var pair in members)
        {
            var squad = pair.Key;
            if (squad.Members.OrderBy(m => m.Value).Select(m => m.Key).SequenceEqual(pair.Value)) continue;
            VillageMilitaryService.Cancel(squad);
            squad.Members.Clear();
            foreach (long id in pair.Value)
            {
                squad.Members[id] = squad.Members.Count;
                data.Memberships[id] = squad;
            }
            data.AppointmentsDirty = data.FormationDirty = true;
        }
    }

    /// <summary>按资格优先、原兵种次之的顺序分配。缺少合格人选时仍保留真实成员。</summary>
    internal static (long id, int kind)[] Match(int[] seats, List<(long id, int role, int mobile, bool fixedRole)> people)
    {
        var result = new (long id, int kind)[people.Count];
        var used = new HashSet<long>();
        var taken = new bool[people.Count];
        void Fill(IEnumerable<int> indexes, Func<int,int> key, Func<(long id, int role, int mobile, bool fixedRole),int> category)
        {
            var pools = people.Where(p => !used.Contains(p.id)).GroupBy(category)
                .ToDictionary(g => g.Key, g => new Queue<long>(g.Select(p => p.id)));
            foreach (int i in indexes)
            {
                if (taken[i] || !pools.TryGetValue(key(i), out var pool) || pool.Count == 0) continue;
                long id = pool.Dequeue();
                result[i] = (id, seats[i]);
                taken[i] = true;
                used.Add(id);
            }
        }
        var indexes = Enumerable.Range(0, seats.Length);
        Fill(indexes.Where(i => seats[i] is >= 1 and <= 5), i => seats[i], p => p.fixedRole ? p.role : 0);
        Fill(indexes.Where(i => seats[i] >= FormationSlot.Horse), i => seats[i], p => p.mobile);
        Fill(indexes.Where(i => seats[i] is > 0 and < FormationSlot.Horse), i => seats[i], p => p.role);
        Fill(indexes.Where(i => seats[i] is >= 1 and <= 5), _ => 1, p => p.fixedRole ? 0 : 1);
        var remaining = new Queue<long>(people.Where(p => !used.Contains(p.id)).Select(p => p.id));
        for (int i = 0; i < result.Length; i++) if (!taken[i]) result[i] = (remaining.Dequeue(), 0);
        return result;
    }
}
