using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Core;
using Cultiway.Core.ActorFiltering;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

/// <summary>活动地点属于城市。大地图、人物帧、受灾和点选共享同一条路和同一份人数。</summary>
internal static partial class PopulationRegister
{
    private enum Errand { Walk, Carry, Tend, Build, Mine, Read }

    /// <summary>一条人流保留脚点、朝向与步程。登记变动只重算代表的区间。</summary>
    private sealed class Walk
    {
        internal uint Seed;
        internal int People, First, Steps;
        internal bool Inside, Walking;
        internal Vector2 Position, Offset;
        internal WorldTile Tile, From, To, Previous;
        internal float Facing, Progress;
        internal double RestUntil, HitAt = -100, BurnUntil, SlowUntil, PoisonUntil, HealUntil;
        internal Errand Task;
        internal Cohort Row;
        internal Actor Model;
    }

    private sealed class District
    {
        internal readonly List<Walk> Routes = new();
        internal readonly Dictionary<int, List<Walk>> At = new();
        internal readonly Stack<List<Walk>> Spare = new();
        internal double NextCall, Until, Updated = -1;
        internal int Population = -1;
        internal long Revision;
        internal bool Danger;
    }

    private static ConditionalWeakTable<CityData, District> streets = new();
    private static readonly Dictionary<long, double> alarm = new();
    private static void ResetDistricts()
    {
        streets = new();
        appearances.Clear();
        fallen.Clear();
        alarm.Clear();
        fires.Clear();
        afflicted.Clear();
        dueTowns.Clear();
        pendingAdmissions.Clear();
        nextSurvey = registered = townCount = 0;
        lastSurvey = -1;
    }

    private static int RouteCount(int people) => Math.Min(people, Math.Min(768, 16 + (int)(Math.Sqrt(people) * 4)));

    private static bool Open(City city, WorldTile tile) => tile?.zone?.city == city && tile.Type.ground &&
        !tile.Type.block && !tile.Type.liquid && !tile.isOnFire() && (!tile.hasBuilding() || tile.building.asset.wheat);

    /// <summary>布置新住户时取用街道与真正的工作地点。重查时保留已有路线，遇险也沿当前脚点离开。</summary>
    private static void Layout(City city, Census book, District district, double now)
    {
        var roads = new List<WorldTile>();
        var yards = new List<WorldTile>();
        var farms = new List<WorldTile>();
        var homes = new List<WorldTile>();
        foreach (var zone in city.zones)
        foreach (var tile in zone.tiles)
        {
            if (tile?.zone?.city != city) continue;
            if (tile.building?.asset.housing_slots > 0 && tile.building.isUsable()) homes.Add(tile);
            if (!Open(city, tile)) continue;
            if (tile.Type.road) roads.Add(tile);
            else if (tile.Type.farm_field) farms.Add(tile);
            else yards.Add(tile);
        }
        var access = roads.Count > 0 ? roads : yards.Count > 0 ? yards : farms;
        district.Until = now + 10;
        int slots = RouteCount(book.Count);
        if (access.Count == 0 && homes.Count == 0) slots = 0;
        if (slots < district.Routes.Count) district.Routes.RemoveRange(slots, district.Routes.Count - slots);
        for (int i = 0; i < slots; i++)
        {
            if (i < district.Routes.Count)
            {
                var old = district.Routes[i];
                // 建房和道路变化会封住脚下的格。让人从原位置走出，不能重抽全城起点。
                if (old.Tile.zone?.city == city && (!old.Inside || old.Tile.building?.asset.housing_slots > 0)) continue;
            }
            uint seed = Mix(city.id, 73, i);
            bool inside = access.Count == 0 || homes.Count > 0 && seed % 10 < 3;
            var sites = inside ? homes : seed % 4 == 1 && farms.Count > 0 ? farms :
                seed % 5 == 2 && yards.Count > 0 ? yards : access;
            var tile = sites[(int)((seed >> 4) % sites.Count)];
            var offset = new Vector2(.18f + seed % 7 * .1f, .12f + (seed >> 8) % 7 * .1f);
            var walk = new Walk { Seed = seed, Inside = inside, From = tile, Tile = tile,
                Position = (Vector2)tile.pos + offset, Offset = offset, Facing = seed % 2 == 0 ? 1 : -1,
                RestUntil = now + (seed % 23) * .041 };
            if (i == district.Routes.Count) district.Routes.Add(walk);
            else district.Routes[i] = walk;
        }
    }

    private static void Assign(City city, Census book, District district)
    {
        district.Population = book.Count;
        district.Revision = book.Revision;
        int remaining = book.Count, at = 0;
        var models = city.units.Where(a => a.isAlive() && a.isAdult() && !a.isKing() && !a.asset.has_override_sprite)
            .OrderBy(a => a.id).Take(64).ToArray();
        for (int i = 0; i < district.Routes.Count; i++)
        {
            var walk = district.Routes[i];
            walk.People = remaining / (district.Routes.Count - i);
            walk.First = book.Count - remaining;
            while (at < book.Ends.Count - 1 && walk.First >= book.Ends[at]) at++;
            walk.Row = book.Residents[at];
            remaining -= walk.People;
            if (walk.Model?.data != null && walk.Model.isAlive() && walk.Model.city == city &&
                walk.Model.asset.id == walk.Row.Species) continue;
            walk.Model = null;
            for (int j = 0; j < models.Length; j++)
            {
                var candidate = models[(int)((walk.Seed + j) % models.Length)];
                if (candidate.asset.id != walk.Row.Species) continue;
                walk.Model = candidate;
                if (candidate.subspecies?.id == walk.Row.Subspecies) break;
            }
        }
    }

    /// <summary>在田边停下翻土，在工地和矿旁使用工具，其余时候提篮、读书或继续走。</summary>
    private static Errand AtWork(Walk walk)
    {
        if (walk.Row.Study > 0) return Errand.Read;
        if (walk.From.Type.farm_field || walk.From.building?.asset.wheat == true) return Errand.Tend;
        foreach (var tile in walk.From.neighboursAll)
        {
            if (tile.zone?.city != walk.From.zone?.city) continue;
            var building = tile.building;
            if (building == null && !tile.Type.farm_field) continue;
            Errand job = tile.Type.farm_field ? Errand.Tend : building.asset.building_type == BuildingType.Building_Mineral ?
                Errand.Mine : building.isUnderConstruction() ? Errand.Build : Errand.Walk;
            if (job == Errand.Walk) continue;
            if (tile.x != walk.From.x) walk.Facing = Math.Sign(tile.x - walk.From.x);
            return job;
        }
        return walk.Seed % 5 == 0 ? Errand.Carry : Errand.Walk;
    }

    private static void Step(City city, Walk walk, double now, double elapsed, bool danger, int year)
    {
        if (walk.Inside) return;
        bool flee = danger || walk.From.isOnFire() || walk.BurnUntil > now;
        float speed = flee ? 3.3f : 1.15f + walk.Seed % 13 * .055f;
        if (now < Math.Max(walk.SlowUntil, walk.Row.SlowedUntil)) speed *= .45f;
        if (now < walk.HitAt + .16) speed = 0;
        double travel = Math.Min(8, Math.Max(0, flee ? elapsed : Math.Min(elapsed, now - walk.RestUntil))) * speed;
        walk.Walking = false;
        if (flee) walk.Task = Errand.Walk;
        while (travel > 0)
        {
            if (walk.To != null && !Open(city, walk.To))
            {
                // 前方刚起火或被封路时沿同一条边退回，脚点仍在原处。
                (walk.From, walk.To) = (walk.To, walk.From);
                walk.Progress = 1 - walk.Progress;
            }
            if (walk.To == null)
            {
                uint highest = 0;
                foreach (var next in walk.From.neighboursAll)
                {
                    if (next.x != walk.From.x && next.y != walk.From.y || !Open(city, next)) continue;
                    uint score = (Mix(walk.Seed, walk.Steps, next.tile_id) >> 2) | 1;
                    if (next != walk.Previous) score |= 1u << 31;
                    if (next.Type.road || !flee && walk.Task == Errand.Tend && next.Type.farm_field) score |= 1u << 30;
                    if (score <= highest) continue;
                    highest = score;
                    walk.To = next;
                }
                if (walk.To == null) break;
                walk.Task = !flee && walk.Seed % 5 == 0 ? Errand.Carry : Errand.Walk;
            }
            float advance = Mathf.Min((float)travel, 1 - walk.Progress);
            walk.Progress += advance;
            travel -= advance;
            walk.Walking = true;
            if (walk.From.x != walk.To.x) walk.Facing = Math.Sign(walk.To.x - walk.From.x);
            walk.Position = Vector2.Lerp(walk.From.pos, walk.To.pos, walk.Progress) + walk.Offset;
            walk.Tile = walk.Progress >= .5f ? walk.To : walk.From;
            if (walk.Progress < 1) break;
            walk.Previous = walk.From;
            walk.From = walk.To;
            walk.To = null;
            walk.Progress = 0;
            walk.Steps++;
            if (flee || year - walk.Row.Year < walk.Row.Adult) continue;
            var job = AtWork(walk);
            uint pause = Mix(walk.Seed, walk.Steps, 19);
            if (job is Errand.Tend or Errand.Mine or Errand.Build or Errand.Read || pause % 7 == 0)
            {
                walk.Task = job;
                walk.Walking = false;
                walk.RestUntil = now + .65 + pause % 19 * .08;
                break;
            }
        }
    }

    private static District Locate(City city, double now)
    {
        var book = Local(city);
        var district = streets.GetOrCreateValue(city.data);
        bool layout = now >= district.Until || district.Population < 0 ||
            book.Count != district.Population && RouteCount(book.Count) != district.Routes.Count;
        if (!layout && district.Revision == book.Revision && now == district.Updated) return district;
        district.Danger = city.isInDanger() || alarm.TryGetValue(city.id, out double until) && until > now;
        if (layout) Layout(city, book, district, now);
        if (layout || district.Revision != book.Revision) Assign(city, book, district);
        foreach (var value in district.At.Values) { value.Clear(); district.Spare.Push(value); }
        district.At.Clear();
        double elapsed = district.Updated < 0 ? 0 : now - district.Updated;
        district.Updated = now;
        int year = WorldCalendar.Year(now);
        foreach (var walk in district.Routes)
        {
            Step(city, walk, now, elapsed, district.Danger, year);
            int tile = walk.Tile.tile_id;
            if (!district.At.TryGetValue(tile, out var list))
                district.At[tile] = list = district.Spare.Count > 0 ? district.Spare.Pop() : new List<Walk>();
            list.Add(walk);
        }
        return district;
    }

    /// <summary>地区按活动点汇总，跨界人员在本地离开后由新空间持有。</summary>
    internal static int Within(GeoRegion region, bool? adult)
    {
        int count = 0;
        if (World.world?.cities == null) return count;
        foreach (var city in World.world.cities.list)
        {
            if (!city.isAlive() || Count(city) == 0) continue;
            long inRegion = 0;
            foreach (var route in Locate(city, World.world.getCurWorldTime()).Routes)
                if (WorldboxGame.I.GeoRegions.TileHasRegion(route.Tile.tile_id, region)) inRegion += route.People;
            int adults = (int)(inRegion * Adults(city) / Count(city));
            count += adult == null ? (int)inRegion : adult.Value ? adults : (int)inRegion - adults;
        }
        return count;
    }

    /// <summary>补入原版上一轮像素的清除列表，保留已有实体和文化、联盟的颜色。</summary>
    internal static void Map(Color32[] pixels, List<WorldTile> previous)
    {
        if (MapBox.isRenderGameplay() || pixels == null || World.world?.cities == null) return;
        double now = World.world.getCurWorldTime();
        foreach (var city in World.world.cities.list)
        {
            if (!city.isAlive() || city.kingdom == null || Count(city) <= 0) continue;
            var paint = city.kingdom.getColor().getColorUnit32();
            if (Zones.showCultureZones() && city.culture != null) paint = city.culture.getColor().getColorUnit32();
            if (Zones.showAllianceZones() && World.world.alliances.get(city.kingdom.data.allianceID) is { } alliance)
                paint = alliance.getColor().getColorUnit32();
            foreach (var route in Locate(city, now).Routes)
            {
                if (route.Inside || pixels[route.Tile.tile_id].a != 0) continue;
                var color = paint;
                if (Zones.showClanZones())
                {
                    if (route.Row.Clan == 0 || World.world.clans.get(route.Row.Clan) is not { } clan) continue;
                    color = clan.getColor().getColorUnit32();
                }
                pixels[route.Tile.tile_id] = color;
                previous.Add(route.Tile);
            }
        }
    }

    /// <summary>点选后沿用人物当时的脚点、朝向和原版表型，姓名交给当前世界的命名规则。</summary>
    private static Actor Reveal(City city, Walk person, Cohort row)
    {
        if (!city.isAlive() || person.Tile.zone?.city != city || !Local(city).Residents.Contains(row)) return null;
        var tile = person.Inside ? person.Tile.neighboursAll.FirstOrDefault(t => Open(city, t)) ?? city.getTile() : person.Tile;
        var actor = Admit(city, Local(city), row, tile, true);
        if (actor == null) return null;
        if (row.Identity == null && person.Model is { } model && model.isAlive() && actor.subspecies == model.subspecies)
        {
            actor.data.sex = model.data.sex;
            actor.data.head = model.data.head;
            actor.data.phenotype_index = model.data.phenotype_index;
            actor.data.phenotype_shade = model.data.phenotype_shade;
            if (Look(model, person.Seed, !actor.isAdult()) is { Clothing: >= 0 } outfit)
                actor.data.set(ClothingKey, outfit.Clothing);
            actor.clearLastColorCache();
            actor.dirty_sprite_head = actor.dirty_sprite_main = true;
        }
        if (!person.Inside) actor.current_position = person.Position;
        actor.flip = person.Facing > 0;
        actor.updatePos();
        return actor;
    }

    /// <summary>从名册取实际亲属与居住关系。各项查询只读，不会产生人物或分配个人名额。</summary>
    private static bool Matches(City city, Cohort row, WorldTile tile, ActorFilterToken[] filter)
    {
        if (filter == null || filter.Length == 0) return true;
        return ActorFilterExpression.Evaluate(filter, null, null, (descriptor, value) =>
        {
            if (!long.TryParse(value, out long id)) return false;
            if (descriptor.Id == WorldboxGame.MetaTypes.GeoRegion.id)
                return WorldboxGame.I.GeoRegions.EnumerateRegionsForTile(tile.tile_id).Any(r => r.getID() == id);
            return descriptor.MetaType switch
            {
                MetaType.City => city.id == id,
                MetaType.Subspecies => row.Subspecies == id,
                MetaType.Family => row.Home > 0 && row.Home == id,
                MetaType.Clan => row.Clan > 0 && row.Clan == id,
                MetaType.Culture => city.culture?.id == id,
                MetaType.Religion => city.religion?.id == id,
                MetaType.Language => city.language?.id == id,
                MetaType.Kingdom => city.kingdom?.id == id,
                MetaType.Alliance => city.kingdom?.getAlliance()?.id == id,
                _ => false
            };
        });
    }

    /// <summary>地图与明细的只读投影，调用时才取得个人身份。</summary>
    internal static IEnumerable<(Vector2 Point, Sprite Sprite, int Count, int Age, int Study, int Wounds, Func<Actor> Open)> Visitors(City city, bool indoors = false, ActorFilterToken[] filter = null)
    {
        if (city == null || !city.isAlive() || Count(city) == 0) yield break;
        double now = World.world.getCurWorldTime();
        int year = WorldCalendar.Year(now);
        foreach (var route in Locate(city, now).Routes)
        {
            if (!indoors && route.Inside) continue;
            var book = Local(city);
            int at = book.Ends.BinarySearch(route.First + 1);
            if (at < 0) at = ~at;
            int end = route.First + route.People;
            for (; at < book.Ends.Count; at++)
            {
                var row = book.Residents[at];
                int start = book.Ends[at] - row.People;
                if (start >= end) break;
                if (!Matches(city, row, route.Tile, filter)) continue;
                int count = Math.Min(end, book.Ends[at]) - Math.Max(start, route.First);
                if (count <= 0) continue;
                Sprite sprite = Look(route.Model, route.Seed, year - row.Year < row.Adult)?.Idle[0];
                yield return (route.Position, sprite, count, year - row.Year,
                    row.Study, row.Wounds, () => Reveal(city, route, row));
            }
        }
    }

    /// <summary>仅在确认查看或选择时交接，悬停不创建人物。</summary>
    internal static Actor Select(Vector2 point, Actor original)
    {
        var tile = World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        var city = tile?.zone?.city;
        if (city == null || !city.isAlive() || Count(city) == 0) return original;
        float best = original == null ? 1f : Math.Min(1f, (original.current_position - point).sqrMagnitude);
        Walk selected = null;
        foreach (var walk in Locate(city, World.world.getCurWorldTime()).Routes)
        {
            float d = (walk.Position - point).sqrMagnitude;
            if (walk.Inside || d >= best || walk.Row.People == 0) continue;
            selected = walk;
            best = d;
        }
        return selected == null ? original : Reveal(city, selected, selected.Row) ?? original;
    }
}
