using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.Administration;

/// <summary>本次划界使用的区块资料，不依赖游戏画面或人员对象。</summary>
internal sealed class DistrictBlock
{
    /// <summary>八乘八区块中至少一半是有效陆地，才计入村庄面积。</summary>
    internal const int MinimumLand = 32;

    /// <summary>只有带海水且仍有陆地的小块海岸不消耗村庄的有效面积名额。</summary>
    /// <param name="land">有效陆地格数。</param>
    /// <param name="coast">区块内是否有海水。</param>
    internal static bool CoastalRemainder(int land, bool coast) => coast && land > 0 && land < MinimumLand;
    internal int Id, X, Y, Residents;
    /// <summary>已计入当地的托管人口及其成年人数，不展开成实体。</summary>
    internal int Delegated, Adults;
    internal bool Effective, Road, Built;
    internal bool Fire;
    internal int[] Neighbours;

    /// <summary>逐排找足够宽的空地，连续多排都能在同一位置放下才算可建房。</summary>
    /// <param name="rows">每一行用一位表示一格，空地记为一。</param>
    /// <param name="width">民房地基宽度。</param>
    /// <param name="height">民房地基高度。</param>
    internal static bool FitsHouse(int[] rows, int width, int height)
    {
        if (width <= 0 || height <= 0 || width > rows.Length || height > rows.Length) return false;
        for (int y = 0; y <= rows.Length - height; y++)
        {
            int columns = rows[y];
            for (int i = 1; i < height && columns != 0; i++) columns &= rows[y + i];
            for (int i = 1; i < width && columns != 0; i++) columns &= columns >> 1;
            if (columns != 0) return true;
        }
        return false;
    }

    /// <summary>按有效面积、驻地需求和离中心的圈数依次比较，值小者优先。</summary>
    /// <param name="dx">与管理驻地中心的横向区块差。</param>
    /// <param name="dy">与管理驻地中心的纵向区块差。</param>
    /// <param name="land">有效陆地格数。</param>
    /// <param name="house">能否放下本地民房。</param>
    /// <param name="edges">与同一驻地相接的边数。</param>
    /// <param name="local">是否由本人直接管理。</param>
    /// <param name="urgent">是否急需补地。</param>
    /// <param name="coast">区块内是否有海水。</param>
    /// <param name="cityEdges">含相邻村镇在内，接壤本城的边数。</param>
    internal static (bool, int, int, bool, bool, int, int) GrowthRank(int dx, int dy, int land,
        bool house, int edges, bool local, bool urgent, bool coast = false, int cityEdges = 0)
    {
        // 内部三面相接或沿海两面相接时，和有效地块一起逐圈比较，同圈先填缺口。
        bool gap = cityEdges >= 3 || coast && cityEdges >= 2;
        int ring = Math.Max(Math.Abs(dx), Math.Abs(dy));
        int priority = (urgent ? 0 : 2) + (local ? 0 : 1);
        return (land < MinimumLand && !gap, priority, ring + (house || gap ? 0 : 1), !gap, !house, -edges, dx * dx + dy * dy);
    }
}

/// <summary>保留已有村界，仅在定居点接壤时建立新的上级。</summary>
internal sealed class DistrictPlanner
{
    internal readonly Dictionary<int, DistrictBlock> Blocks;
    private readonly AdministrationRules rules;
    private readonly int capital;
    private readonly string name;
    private readonly DistrictMap previous;

    internal DistrictPlanner(Dictionary<int, DistrictBlock> blocks, int center, string cityName,
        AdministrationRules policy, DistrictMap before)
    {
        Blocks = blocks;
        capital = center;
        name = cityName;
        rules = policy;
        previous = before;
    }

    /// <summary>从驻地沿四邻陆路或桥面查找连片土地。</summary>
    private IEnumerable<int> Walk(HashSet<int> area, int start)
    {
        var pending = new Queue<int>();
        pending.Enqueue(start);
        var visited = new HashSet<int>(pending);
        while (pending.Count > 0)
        {
            int id = pending.Dequeue();
            yield return id;
            foreach (int n in Blocks[id].Neighbours)
                if (area.Contains(n) && visited.Add(n)) pending.Enqueue(n);
        }
    }

    /// <summary>边界扩大只登记新地。完全失地才撤村，制度切换保留村籍与锁定区块。</summary>
    internal void Retain()
    {
        var map = previous;
        var owner = new Dictionary<int, District>();
        foreach (var d in map.Areas.Where(a => a.Level == 0))
        {
            d.Parts.RemoveAll(i => !Blocks.ContainsKey(i));
            foreach (int id in d.Parts) owner[id] = d;
        }
        map.Locked.IntersectWith(Blocks.Keys);
        map.Areas.RemoveAll(a => a.Level == 0 && a.Parts.Count == 0);
        if (owner.Count == 0) owner[capital] = map.Found(capital, name);
        var queue = new Queue<int>(owner.Keys);
        while (queue.Count > 0)
        {
            int from = queue.Dequeue();
            foreach (int id in Blocks[from].Neighbours)
            {
                if (owner.ContainsKey(id)) continue;
                owner[id] = owner[from];
                owner[id].Parts.Add(id);
                queue.Enqueue(id);
            }
        }
        // 没有陆地通路的水面、孤岛只归属最近的村，不据此建镇。
        foreach (var b in Blocks.Values.Where(b => !owner.ContainsKey(b.Id)))
            owner[owner.Keys.OrderBy(i => Math.Abs(Blocks[i].X - b.X) + Math.Abs(Blocks[i].Y - b.Y)).First()].Parts.Add(b.Id);
        bool change = map.Applied != null && map.Applied.Direct != rules.Direct;
        foreach (var d in map.Areas.OrderBy(a => a.Level).ToList())
        {
            if (d.Level == 0)
            {
                if (!d.Parts.Contains(d.Center)) d.Center = d.Parts[0];
                if (!Blocks[d.Center].Fire)
                    d.Center = d.Parts.Where(i => Blocks[i].Fire).DefaultIfEmpty(d.Center).First();
                continue;
            }
            d.Parts.RemoveAll(i => map.Get(i) == null);
            if (change || d.Parts.Count < AdministrationRules.MinimumChildren)
            {
                foreach (int child in d.Parts) map.Get(child).Parent = 0;
                map.Areas.Remove(d);
            }
            else if (!Land(map, d).Contains(d.Center)) d.Center = map.Get(d.Parts[0]).Center;
        }
        map.Applied = rules.Copy();
    }

    /// <summary>只统计从本驻地能走到的有效区块。</summary>
    internal bool Mature(District village) =>
        Walk(new HashSet<int>(village.Parts), village.Center).Count(i => Blocks[i].Effective) >= rules.Village;

    /// <summary>镇区或县城只合计自己接管的村地，未撤销的下辖村独立计算。</summary>
    internal bool CanSend(District seat)
    {
        if (seat.Level == 0) return Mature(seat);
        var land = new HashSet<int>(previous.Areas.Where(v => v.Level == 0 && previous.Manager(v) == seat)
            .SelectMany(v => v.Parts));
        return land.Contains(seat.Center) && Walk(land, seat.Center).Count(i => Blocks[i].Effective) >= rules.Village;
    }

    /// <summary>先办村与镇，再办镇与县。两处独立聚落先配对，余下聚落才能加入已有辖区。</summary>
    internal void Organize(IEnumerable<(long id, int home, int skill)> residents)
    {
        var map = previous;
        var candidates = residents.OrderByDescending(p => p.skill).ThenBy(p => p.id).ToArray();
        var appointed = new HashSet<long>();
        if (!rules.Direct) Join(0, 1);
        Join(rules.Direct ? 0 : 1, 2);
        // 县治跟着最早的建城村，不能因县长住在邻村而迁走。飞地未接壤时不跨界设县治。
        var founding = map.FoundingVillage();
        var root = map.Top(founding);
        // 远处聚落可能先成县，原城名只留给建城村所属的县。
        if (founding != null)
            foreach (var other in map.Areas.Where(a => a.Level == 2 && a != root && a.Name == name))
                other.Name = null;
        if (root is { Level: 2 } county)
        {
            var old = map.At(county.Center);
            if (old != null && old != founding) county.Seat.Remove(old.Id);
            county.Center = founding.Center;
            county.Name = name;
            if (!county.Seat.Contains(founding.Id)) county.Seat.Add(founding.Id);
        }

        void Join(int lower, int upper)
        {
            var units = map.Areas.Where(a => a.Level == lower).OrderBy(a => a.Id).ToArray();
            if (units.Length < 2) return;
            var byBlock = new Dictionary<int, District>();
            var neighbours = units.ToDictionary(a => a, a => new HashSet<District>());
            foreach (var unit in units)
                foreach (int id in Land(map, unit)) byBlock[id] = unit;
            foreach (var pair in byBlock)
                foreach (int n in Blocks[pair.Key].Neighbours)
                    if (byBlock.TryGetValue(n, out var other) && other != pair.Value)
                        neighbours[pair.Value].Add(other);

            var offices = map.Areas.Where(a => a.Level == upper).OrderBy(a => a.Id).ToList();
            foreach (var office in offices) Elect(office, false);
            foreach (var first in units)
            {
                if (first.Parent != 0) continue;
                var second = neighbours[first].Where(a => a.Parent == 0).OrderBy(a => a.Id).FirstOrDefault();
                if (second == null) continue;
                var office = new District { Id = map.Next++, Level = upper, Center = first.Center,
                    Parts = new List<int> { first.Id, second.Id } };
                first.Parent = second.Parent = office.Id;
                map.Areas.Add(office);
                offices.Add(office);
                Elect(office, true);
            }
            foreach (var unit in units.Where(a => a.Parent == 0))
            {
                var office = offices.FirstOrDefault(a => a.Chief != 0 && a.Parts.Count < a.Capacity &&
                    neighbours[unit].Any(n => n.Parent == a.Id));
                if (office == null) continue;
                unit.Parent = office.Id;
                office.Parts.Add(unit.Id);
            }
        }

        void Elect(District office, bool founding)
        {
            var villages = office.Level == 1 || rules.Direct ? office.Parts :
                office.Parts.SelectMany(i => map.Get(i).Parts).ToList();
            var eligible = candidates.Where(p => villages.Contains(p.home) && !appointed.Contains(p.id));
            var choice = eligible.FirstOrDefault(p => p.id == office.Chief);
            if (choice.id == 0) choice = eligible.FirstOrDefault();
            office.Chief = choice.id;
            office.Leadership = choice.skill;
            if (choice.id != 0) appointed.Add(choice.id);
            if (!founding) return;
            var seat = office.Level == 2 ? map.At(office.Center) : map.Get(choice.home) ?? map.At(office.Center);
            office.Center = seat.Center;
            office.Seat.Add(seat.Id);
        }
    }

    /// <summary>只给仍独立管理的村选村长。先留任，再从本村未担任上级职务的成人中选任。</summary>
    internal void ElectVillages(IEnumerable<(long id, int home, int skill)> residents)
    {
        var appointed = new HashSet<long>(previous.Areas.Where(a => a.Level > 0).Select(a => a.Chief));
        var candidates = residents.Where(p => !appointed.Contains(p.id)).ToLookup(p => p.home);
        foreach (var village in previous.Areas.Where(a => a.Level == 0))
        {
            var choice = previous.Manager(village) != village ? default :
                candidates[village.Id].OrderByDescending(p => p.id == village.Chief)
                    .ThenByDescending(p => p.skill).ThenBy(p => p.id).FirstOrDefault();
            village.Chief = choice.id;
            village.Leadership = choice.skill;
        }
    }

    /// <summary>村长只沿本村扩地。镇长和县长可以从辖区边界扩地。</summary>
    /// <param name="office">负责举旗的驻地。</param>
    /// <param name="village">出发一侧的村域。</param>
    internal bool CanDirectGrowth(District office, District village)
    {
        if (village?.Level != 0 || office == null) return false;
        var manager = previous.Manager(village);
        return manager.Level <= office.Level && previous.AtLevel(village, office.Level) == office;
    }

    /// <summary>普通村满额后仅可补小块海岸。镇区和县城没有面积上限。</summary>
    /// <param name="office">负责举旗的驻地。</param>
    /// <param name="village">出发一侧的村域。</param>
    /// <param name="land">目标有效陆地格数，未指定时检查普通扩地。</param>
    /// <param name="coast">目标是否含海水。</param>
    /// <param name="effective">举旗结束时按现状复核，避免同一轮多个负责人把村庄扩到上限之外。</param>
    internal bool CanGrow(District office, District village, int land = DistrictBlock.MinimumLand, bool coast = false,
        Func<int, bool> effective = null)
    {
        if (land <= 0 || !CanDirectGrowth(office, village)) return false;
        if (DistrictBlock.CoastalRemainder(land, coast) || previous.Manager(village).Level > 0 ||
            village.Parts.Count < rules.VillageMaximum) return true;
        return village.Parts.Count(effective ?? (i => Blocks.TryGetValue(i, out var b) && b.Effective)) < rules.VillageMaximum;
    }

    /// <summary>取得某级辖区全部区块，父级不重复存地。</summary>
    internal static IEnumerable<int> Land(DistrictMap map, District area) => area.Level == 0 ? area.Parts :
        area.Parts.SelectMany(i => Land(map, map.Get(i)));

    /// <summary>手动调界不能将辖区切断。</summary>
    internal bool Connected(DistrictMap map, District area)
    {
        var land = new HashSet<int>(Land(map, area));
        return land.Contains(area.Center) && Walk(land, area.Center).Count() == land.Count;
    }


    /// <summary>从驻地沿连续聚落逐村扩张。县城与镇区同时申请同一村时县城优先，县城不撤镇。</summary>
    internal void Develop(DistrictMap map, int month, bool peace)
    {
        foreach (var a in map.Areas.OrderByDescending(a => a.Level))
        {
            var owner = new Dictionary<int, int>();
            var parts = a.Level == 2 ? map.Areas.Where(v => v.Level == 0 && map.Top(v) == a).Select(v => v.Id).ToList() : a.Parts;
            // 旧档的县治存的是镇号，迁移时只保留中心村，再按实际发展扩张。
            a.Seat.RemoveAll(i => !parts.Contains(i));
            foreach (int id in parts)
                if (a.Level == 0) owner[id] = id;
                else foreach (int block in Land(map, map.Get(id))) owner[block] = id;
            int center = owner[a.Center];
            if (a.Level == 1)
            {
                a.Seat.RemoveAll(i => map.InCountySeat(map.Get(i)));
                if (map.InCountySeat(map.Get(center)))
                {
                    a.Since.Clear();
                    if (a.Seat.Count == 0) continue;
                    center = a.Seat[0];
                    a.Center = map.Get(center).Center;
                }
            }
            if (!a.Seat.Contains(center)) a.Seat.Add(center);
            var reachable = new HashSet<int> { center };
            var frontier = new HashSet<int>();
            var queue = new Queue<int>();
            queue.Enqueue(a.Center);
            var visited = new HashSet<int> { a.Center };
            while (queue.Count > 0)
            {
                var from = Blocks[queue.Dequeue()];
                foreach (int next in from.Neighbours)
                {
                    if (!owner.TryGetValue(next, out int part) || visited.Contains(next)) continue;
                    var b = Blocks[next];
                    if (!b.Built || (!from.Road && !b.Road)) continue;
                    if (!a.Seat.Contains(part))
                    {
                        if (b.Residents > 0) frontier.Add(part);
                        continue;
                    }
                    reachable.Add(part); visited.Add(next); queue.Enqueue(next);
                }
            }
            bool added = false;
            foreach (int part in parts)
            {
                bool expanding = frontier.Contains(part) && (a.Level != 1 || !map.InCountySeat(map.Get(part))) &&
                    (a.Level == 0 || !map.Get(part).Parts.Any(map.Locked.Contains));
                // 城区已经接管整村后，断路不应使旧行政自动复活。
                bool shrinking = a.Level == 0 && peace && a.Seat.Contains(part) && !reachable.Contains(part);
                if (!expanding && !shrinking) { a.Since.Remove(part); continue; }
                if (!a.Since.TryGetValue(part, out int since)) { a.Since[part] = month; continue; }
                if (expanding && month - since >= 3 && !added) { a.Seat.Add(part); added = true; a.Since.Remove(part); }
                if (shrinking && month - since >= 12) { a.Seat.Remove(part); a.Since.Remove(part); }
            }
        }
    }

    /// <summary>按行政邻接关系分配守区，直辖时按军制上限独立分营。</summary>
    internal List<GuardGroup> Groups(DistrictMap map, int perCamp)
    {
        var planned = new List<GuardGroup>();
        var covered = new HashSet<int>();
        var owners = new Dictionary<int, int>();
        foreach (var v in map.Areas.Where(a => a.Level == 0))
            foreach (int id in v.Parts) owners[id] = v.Id;
        var settlements = map.Areas.Where(a => a.Level == 0).GroupBy(map.Manager)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.Parts.Contains(g.Key.Center)).ToList());
        foreach (var entry in settlements.OrderBy(p => p.Value[0].Id))
        {
            var office = entry.Key;
            if (!covered.Add(office.Id)) continue;
            // 县城直管户籍，守备仍挂靠驻地所在镇的营，不额外创建一个县营。
            int camp = office.Level == 1 ? office.Id : entry.Value[0].Parent;
            var g = new GuardGroup { Camp = rules.Flat ? 0 : rules.Direct ? planned.Count / perCamp : camp };
            g.Villages.AddRange(entry.Value.Select(v => v.Id));
            if (rules.Joint)
            {
                var partner = entry.Value.SelectMany(v => v.Parts).SelectMany(i => Blocks[i].Neighbours)
                    .Select(i => map.Manager(map.Get(owners[i])))
                    .Where(a => !covered.Contains(a.Id) && a.Level == 0 && a.Parent == camp)
                    .OrderBy(a => a.Id).FirstOrDefault();
                if (partner != null) { covered.Add(partner.Id); g.Villages.Add(partner.Id); }
            }
            planned.Add(g);
        }
        return planned;
    }
}
