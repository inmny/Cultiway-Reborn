using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.ActorFiltering;
using System.Threading;
using System.Threading.Tasks;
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

        internal Cohort Find(long id) => Locate(id, out _);

        /// <summary>查户时同时返回连续范围的末端，批量校验无需逐次重新扫描本户的碎片。</summary>
        internal Cohort Locate(long id, out long end)
        {
            end = 0;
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
                else { end = entry.Run.End; return entry.Row; }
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
        var page = People.Town(city, "age").Query("age", limit);
        foreach (var hit in page.Rows)
        {
            var data = ReadPerson(hit.Id);
            if (data != null) yield return data;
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

    internal static Match? InspectEntry(City town, long id)
    {
        var row = Local(town).Find(id);
        if (row == null) return null;
        var model = ModelFor(town, row);
        return Present(town, row, id, NameFor(row, id, model), model);
    }

    /// <summary>每个窗口只保留当前页和翻页边界，旧世界或新条件会撤销后台工作。</summary>
    internal sealed class Search : IDisposable
    {
        private readonly City town;
        private readonly Census book;
        private readonly long revision;
        private readonly string text;
        private readonly int filter, order, pageSize;
        private readonly int units;
        private readonly float created;
        private readonly PersonSnapshot snapshot;
        private readonly PersonCondition condition;
        private readonly CancellationTokenSource stop = new();
        private readonly List<PersonHit?> cursors = new() { null };
        private Task<PersonPage> pending;
        internal PersonPage Result { get; private set; }
        internal bool Ready => pending?.IsCompleted == true;
        internal int Page { get; private set; } = -1;

        internal Search(City city, string query, int kind, int sorting, int size)
        {
            town = city;
            book = Local(city);
            revision = book.Revision;
            units = city.units.Count;
            created = Time.unscaledTime;
            text = query;
            filter = kind;
            order = sorting;
            pageSize = size;
            var columns = new List<string> { "duty", order == 0 ? "merit" : "name" };
            condition = new PersonCondition("duty", kind == 0 ? PersonTest.AtLeast : PersonTest.Equal, Math.Max(1,kind));
            string term = query.Trim();
            if (long.TryParse(term, out long id)) condition = condition.And(new PersonCondition("id", PersonTest.Equal, id));
            else if (term.Length > 0)
            {
                columns.Add("name");
                condition = condition.And(term.StartsWith("=", StringComparison.Ordinal)
                    ? new PersonCondition("name", PersonTest.Equal, term.Substring(1))
                    : new PersonCondition("name", PersonTest.Contains, term));
            }
            snapshot = People.Town(city, columns.ToArray());
            Move(0);
        }

        internal bool Applies(City city, string query, int kind, int sorting) => !snapshot.Expired && town == city &&
            text == query && filter == kind && order == sorting && Local(city) == book && book.Revision == revision &&
            units == city.units.Count && (Page > 0 || pending != null || Time.unscaledTime - created < 10f);

        internal void Move(int page)
        {
            if (Ready)
            {
                if (pending.Status == TaskStatus.RanToCompletion && !snapshot.Expired)
                {
                    Result = pending.Result;
                    if (Result.Rows.Length > 0 && cursors.Count == Page + 1) cursors.Add(Result.Rows.Last());
                }
                else if (pending.IsFaulted) ModClass.LogError(pending.Exception.ToString());
                pending = null;
            }
            if (pending != null || page == Page) return;
            Page = page >= 0 && page < cursors.Count ? page : 0;
            Result = null;
            pending = snapshot.QueryAsync(order == 0 ? "merit" : "name", pageSize, condition, order == 0,
                after: cursors[Page], cancel: stop.Token);
        }

        public void Dispose()
        {
            stop.Cancel();
            stop.Dispose();
        }
    }
}
