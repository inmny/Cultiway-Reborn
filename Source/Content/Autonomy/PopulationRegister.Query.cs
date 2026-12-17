using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>只读结果按编号重新解析。即使人口块已拆分，也不把点击交给同户的其他人。</summary>
    internal readonly struct Match(City city, long id, string name, int age, int study, int wounds, Vector2 point, Sprite portrait)
    {
        internal readonly long Id = id;
        internal readonly string Name = name;
        internal readonly int Age = age, Study = study, Wounds = wounds;
        internal readonly Vector2 Point = point;
        internal readonly Sprite Portrait = portrait;
        internal Actor Open() => OpenMember(city, Id);
    }

    /// <summary>只在需要定位时创建索引。每次变更按本城版本作废。</summary>
    private sealed partial class Census
    {
        [JsonIgnore] private long indexed = -1;
        [JsonIgnore] private readonly List<(Members Run, Cohort Row)> byId = new();

        internal void InvalidateMembers() => indexed = -1;

        internal Cohort Find(long id)
        {
            if (indexed != Revision)
            {
                byId.Clear();
                foreach (var row in Residents)
                    foreach (var run in row.Units) byId.Add((run, row));
                byId.Sort((a, b) => a.Run.First.CompareTo(b.Run.First));
                for (int i = 1; i < byId.Count; i++)
                    if (byId[i - 1].Run.End > byId[i].Run.First) throw new InvalidOperationException("居民编号重复");
                indexed = Revision;
            }
            int lo = 0, hi = byId.Count - 1;
            while (lo <= hi)
            {
                int mid = lo + (hi - lo) / 2;
                var entry = byId[mid];
                if (id < entry.Run.First) hi = mid - 1;
                else if (id >= entry.Run.End) lo = mid + 1;
                else return entry.Row;
            }
            return null;
        }
    }

    /// <summary>读取独立副本不会挂载演员或触发出生。</summary>
    internal static ActorData ReadMember(City city, long id)
    {
        if (city?.isAlive() != true || World.world.cities.get(city.id) != city) return null;
        var row = Local(city).Find(id);
        if (row == null) return null;
        return Describe(row, id, ModelFor(city, row), WorldCalendar.Year(World.world.getCurWorldTime()), city, city.getTile());
    }

    /// <summary>在活动路线或实际背景地块交接，关闭窗口后重新查当前世界。</summary>
    internal static Actor OpenMember(City city, long id)
    {
        if (city?.isAlive() != true || World.world.cities.get(city.id) != city) return null;
        var active = World.world.units.get(id);
        if (active != null && active.city == city && active.isAlive()) return active;
        var book = Local(city);
        var row = book.Find(id);
        if (row == null) return null;
        var district = Locate(city, World.world.getCurWorldTime());
        var walk = district.Routes.Find(person => person.Id == id);
        if (walk != null) return Reveal(city, walk, row);
        var tile = SiteOf(district, row, id) ?? city.getTile();
        if (!Open(city, tile)) tile = tile?.neighboursAll.FirstOrDefault(t => Open(city, t)) ?? city.getTile();
        return Admit(city, book, row, tile, Activation.Interaction, requested: id);
    }

    /// <summary>查询与地面伤害共用成员分区。</summary>
    private static WorldTile SiteOf(District district, Cohort row, long id)
    {
        foreach (var block in district.Background.Values)
            foreach (var (family, range) in block.Families)
                if (family == row && id >= range.First && id < range.End) return block.Tile;
        return null;
    }

    /// <summary>按出生年和编号选取本城最长寿的前若干人。只展开入榜者。</summary>
    internal static IEnumerable<ActorData> Elders(City city, int limit)
    {
        if (limit <= 0 || city?.isAlive() != true) yield break;
        var book = Local(city);
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        var candidates = book.Residents.SelectMany(row => row.Units.Select(range => (Age: year - row.Year, Range: range)))
            .Concat(city.units.Concat(book.Pending).Where(actor => actor.isAlive() && actor.city == city).Distinct().Select(actor => (Age: actor.getAge(), Range: new Members(actor.id, 1))))
            .OrderByDescending(item => item.Age).ThenBy(item => item.Range.First);
        foreach (var item in candidates)
            for (long id = item.Range.First; id < item.Range.End; id++)
            {
                var data = ReadMember(city, id) ?? World.world.units.get(id)?.data;
                if (data == null) continue;
                yield return data;
                if (--limit == 0) yield break;
            }
    }

    /// <summary>列表、姓名检索和编号直查共用本人的体貌、脚点及头像。</summary>
    private static Match Present(City city, Cohort row, long id, string name, Actor model)
    {
        var district = Locate(city, World.world.getCurWorldTime());
        var walk = district.Routes.Find(w => w.Id == id);
        Vector2 point = walk?.Position ?? (Vector2)(SiteOf(district, row, id) ?? city.getTile()).pos;
        int age = WorldCalendar.Year(World.world.getCurWorldTime()) - row.Year;
        var look = Look(walk?.Model ?? model, row.PersonalSeed(id), age < row.Adult, row.AppearanceFor(id), id);
        return new Match(city, id, name, age, row.Study, row.Wounds, point, look?.Idle[0]);
    }

    /// <summary>按户内偏移越过前面的整段，只为当前页读取人物资料。</summary>
    internal static int MemberPage(City city, int kind, int offset, int limit, List<Match> results)
    {
        var book = Local(city);
        int total = 0;
        foreach (var row in book.Residents)
        {
            if (kind == 2 && row.Study > 0 || kind == 4 && row.Study == 0) continue;
            int begin = Math.Max(0, offset - total);
            total += row.People;
            if (results.Count >= limit || begin >= row.People) continue;
            var model = ModelFor(city, row);
            for (int i = begin; i < row.People && results.Count < limit; i++)
            {
                long id = row.IdAt(i);
                results.Add(Present(city, row, id, NameFor(row, id, model), model));
            }
        }
        return total;
    }

    /// <summary>仅取姓名时不恢复整套人物组件。</summary>
    private static string NameFor(Cohort row, long id, Actor model)
    {
        if (row.Identity != null) return JsonConvert.DeserializeObject<ActorData>(row.Identity, JsonHelper.read_settings).name;
        var form = row.AppearanceFor(id);
        return ProfileName(form, row.PersonalSeed(id), form?.Sex ?? model?.data.sex ?? ActorSex.None, model, id);
    }

    /// <summary>村务姓名查询。先查已知人和当前行人，再分帧扫描未展开的成员。编号查询直接二分。</summary>
    internal sealed class Search
    {
        private readonly City town;
        private readonly Census book;
        private readonly string text;
        private readonly int filter;
        private readonly IEnumerator<long> ids;
        private readonly HashSet<long> found = new();
        private readonly Dictionary<long, Actor> models = new();
        private readonly bool byNumber;
        private readonly long number;
        internal readonly List<Match> Results = new();
        internal bool Finished { get; private set; }

        internal Search(City city, string query, int kind)
        {
            town = city;
            book = Local(city);
            text = query;
            filter = kind;
            byNumber = long.TryParse(query, out number);
            ids = Candidates().GetEnumerator();
        }

        internal bool Applies(City city, string query, int kind) => town == city && text == query && filter == kind && Local(city) == book;

        private IEnumerable<long> Candidates()
        {
            if (byNumber) { yield return number; yield break; }
            var routes = Locate(town, World.world.getCurWorldTime()).Routes.Select(walk => walk.Id).ToArray();
            foreach (long unit in routes) yield return unit;
            var rows = book.Residents.ToArray();
            foreach (var row in rows)
                if (row.Identity != null && row.People == 1) yield return row.IdAt(0);
            foreach (var row in rows)
            {
                if (row.Identity != null) continue;
                foreach (var run in row.Units.ToArray())
                    for (long i = run.First; i < run.End; i++) yield return i;
            }
        }

        /// <summary>只多找下一页，保存游标。字串或城市变化时由窗口抛弃本次查找。</summary>
        internal bool Advance(int wanted)
        {
            if (Finished || Results.Count >= wanted || town?.isAlive() != true || Local(town) != book) return false;
            int previous = Results.Count;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (Results.Count < wanted && clock.Elapsed.TotalMilliseconds < 1.5)
            {
                if (!ids.MoveNext()) { Finished = true; break; }
                long id = ids.Current;
                var row = book.Find(id);
                if (row == null || found.Contains(id) || filter == 2 && row.Study > 0 || filter == 4 && row.Study == 0) continue;
                if (!models.TryGetValue(row.Subspecies, out var model) || model?.isAlive() != true)
                    models[row.Subspecies] = model = ModelFor(town, row);
                string name = NameFor(row, id, model);
                if (!byNumber && name.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                found.Add(id);
                Results.Add(Present(town, row, id, name, model));
            }
            return Finished || previous != Results.Count;
        }
    }
}
