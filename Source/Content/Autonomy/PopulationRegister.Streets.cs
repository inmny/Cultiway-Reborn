using Cultiway.Const;
using Cultiway.Utils.Extension;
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
    /// <summary>出门、到岗、送货和避险只持有一条通勤记录。</summary>
    private enum Journey { Rest, Out, Travel, Work, Deliver, Return, Enter, Flee }
    private enum Errand { Walk, Carry, Tend, Build, Mine, Read }

    /// <summary>每一名短程活动者只占来源行的一人，保留自己的位置和步程。</summary>
    private sealed class Walk
    {
        /// <summary>当前路程与本次出发、受关注的时刻。</summary>
        internal Journey Phase;
        internal Destination Goal;
        internal int Trips;
        /// <summary>沿田埂分开到岗，避免所有农人都挤在田边的第一个格子。</summary>
        internal int FieldSteps;
        /// <summary>最近一次实际离开的门和沿途经过的地块。返家时原路返回，封路才就近安置。</summary>
        internal readonly List<WorldTile> WayBack = new();
        internal double DoorTime = -100, ProtectedUntil;
        /// <summary>最近一次实际出现在近景的帧，用于排除看不见的人。</summary>
        internal int LastDraw = -100;
        internal float Size;
        internal bool Retired;
        internal string Name;
        internal long Id;
        internal uint Seed;
        internal int Steps;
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
        /// <summary>未展开的登记居民及分配时复用的计数。</summary>
        internal readonly Dictionary<int, Block> Background = new();
        internal readonly Dictionary<Cohort, int> Free = new();
        internal readonly List<WorldTile> Sites = new();
        internal readonly Dictionary<int, List<Walk>> At = new();
        internal readonly Stack<List<Walk>> Spare = new();
        /// <summary>每座城独立的通路、放行时钟和活动目标。</summary>
        internal StreetNetwork Network;
        internal readonly Dictionary<int, double> Departures = new();
        internal int Target, Outside, Desired;
        internal long Serial;
        internal bool WorkMonth;
        internal double NextCall, Until, Updated = -1;
        internal int Population = -1;
        internal long Revision;
        internal bool Danger;
    }

    private static ConditionalWeakTable<CityData, District> streets = new();
    private static readonly Dictionary<long, double> alarm = new();
    private static void ResetDistricts()
    {
        watched = null;
        visits.Clear();
        dueVisits.Clear();
        lastVisitFrame = -1;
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

    /// <summary>首次进入重建在途居民。此后新增行程一律从入口出发，暂时少人也不剪掉街上的行人。</summary>
    private static void Layout(City city, Census book, District district, double now)
    {
        var network = district.Network;
        if (network == null || now >= district.Until)
        {
            network = district.Network = new StreetNetwork(city);
            district.Until = now + 10 + city.id % 5;
            district.Sites.Clear();
            district.Sites.AddRange(network.Doors.Values.Distinct());
            // 高密度城按真实道路扩展采样，不能把整座城的露天人口挤到十几个格子上。
            int streets = Math.Min(network.Tiles.Count, Math.Max(16, Math.Max(district.Sites.Count / 3,
                (int)Math.Sqrt(book.Count))));
            var used = new HashSet<WorldTile>(district.Sites);
            for (int i = 0; i < streets; i++)
            {
                var tile = network.Tiles[(int)((long)i * network.Tiles.Count / streets)];
                if (used.Add(tile)) district.Sites.Add(tile);
            }
            if (district.Sites.Count == 0 && city.getTile() is { } fallback) district.Sites.Add(fallback);
            foreach (int gate in district.Departures.Where(entry => entry.Value <= now).Select(entry => entry.Key).ToArray())
                district.Departures.Remove(gate);
        }
        var available = district.Free;
        available.Clear();
        foreach (var row in book.Residents) available.Add(row, row.People);
        // 人口减少时先保留被观察和在外活动的人，失去来源者离场，不在原位置套新身份。
        foreach (var walk in district.Routes.OrderByDescending(w => w.ProtectedUntil > now).ThenBy(w => w.Inside))
        {
            // 领粮、受伤和拜师都能拆户。成员仍在本城时保留脚下的行程。
            if (!walk.Row.Contains(walk.Id)) walk.Row = book.Find(walk.Id);
            if (walk.Row == null || walk.Tile.zone?.city != city || !available.TryGetValue(walk.Row, out int left) || left <= 0)
                walk.Retired = true;
            else available[walk.Row] = left - 1;
        }
        district.Routes.RemoveAll(w => w.Retired);
        int slots = RouteCount(book.Count);
        district.Target = slots;
        for (int i = district.Routes.Count - 1; i >= 0 && district.Routes.Count > slots; i--)
            if (district.Routes[i].Inside && district.Routes[i].ProtectedUntil <= now) district.Routes.RemoveAt(i);
        if (network.Homes.Count == 0) return;
        bool first = district.Population < 0;
        while (district.Routes.Count < slots)
        {
            uint seed = Mix(city.id, 73, ++district.Serial);
            bool inside = !first || seed % 10 < 5;
            var pool = inside ? network.Homes : network.Tiles;
            var tile = pool[(int)((seed >> 4) % pool.Count)];
            var offset = new Vector2(.18f + seed % 7 * .1f, .12f + (seed >> 8) % 7 * .1f);
            var walk = new Walk { Seed = seed, Inside = inside, From = tile, Tile = tile,
                Position = (Vector2)tile.pos + offset, Offset = offset, Facing = seed % 2 == 0 ? 1 : -1,
                RestUntil = now + (seed % 83) * .041, Phase = inside ? Journey.Rest : Journey.Out };
            district.Routes.Add(walk);
        }
    }

    /// <summary>在当地有对应工位时接入通勤，交货与生产仍由城册结算。</summary>
    private static Destination ChooseWork(Walk walk, District district, int year)
    {
        if (walk.Row.Study > 0 || !district.WorkMonth || year - walk.Row.Year < walk.Row.Adult || walk.Row.Wounds >= 50)
            return Destination.Square;
        uint job = Mix(walk.Seed, walk.Trips, 7) % 10;
        var choice = job switch
        {
            < 4 => Destination.Field,
            < 6 => Destination.Mine,
            < 8 => Destination.Site,
            8 => Destination.Store,
            _ => Destination.Square
        };
        if (district.Network.Next(walk.From, choice) != null) return choice;
        if (district.Network.Next(walk.From, Destination.Site) != null) return Destination.Site;
        return job < 7 ? Destination.Field : Destination.Square;
    }

    /// <summary>室内出发与返程错峰，同门每次只放行一人。危房优先疏散。</summary>
    private static bool LeaveHouse(Walk walk, District district, double now)
    {
        int gate = walk.Tile.tile_id;
        var network = district.Network;
        bool homeless = !network.Doors.TryGetValue(gate, out var home);
        bool unsafeHome = homeless || home.isOnFire() || walk.Tile.isOnFire() ||
            home != walk.Tile && home.building?.asset.housing_slots is not > 0;
        if (!unsafeHome && (now < walk.RestUntil || district.Danger || district.Outside >= district.Desired)) return false;
        if (district.Departures.TryGetValue(gate, out double next) && now < next) return false;
        district.Departures[gate] = now + (unsafeHome ? .14 : .55 + walk.Seed % 7 * .08);
        district.Outside++;
        walk.Inside = false;
        walk.DoorTime = now;
        walk.Phase = Journey.Out;
        walk.WayBack.Clear();
        walk.Trips++;
        walk.RestUntil = now + .12;
        return true;
    }

    /// <summary>躲开火源，绕开刚被施工截断的路。未连通地块优先回到街网。</summary>
    private static WorldTile Detour(City city, Walk walk, District district, bool flee)
    {
        WorldTile best = null;
        uint highest = 0;
        float danger = float.PositiveInfinity;
        foreach (var next in walk.From.neighboursAll)
        {
            if (next.x != walk.From.x && next.y != walk.From.y || !Open(city, next)) continue;
            uint score = (Mix(walk.Seed, walk.Steps, next.tile_id) >> 4) | 1;
            if (next != walk.Previous) score |= 1u << 30;
            if (next.Type.road) score |= 1u << 29;
            if (flee && !next.neighboursAll.Any(t => t.isOnFire())) score |= 1u << 31;
            if (!flee && district.Network.Next(next, Destination.Home) != null) score |= 1u << 31;
            float risk = flee ? SettlementWatch.Risk(city, next) : 0;
            if (risk > danger || risk == danger && score <= highest) continue;
            danger = risk;
            highest = score;
            best = next;
        }
        return best;
    }

    /// <summary>在路口作决定。到达真实工位才能开始对应动作，回到门口才能退入室内。</summary>
    private static WorldTile NextStep(City city, Walk walk, District district, int year, double now, bool flee)
    {
        var network = district.Network;
        if (flee)
        {
            walk.WayBack.Clear();
            walk.Phase = Journey.Flee;
            walk.Task = Errand.Walk;
            var refuge = network.Next(walk.From, Destination.Home);
            if (walk.BurnUntil > now || refuge == null || refuge.isOnFire() ||
                SettlementWatch.Risk(city, refuge) > Math.Max(.65f, SettlementWatch.Risk(city, walk.From)))
                return Detour(city, walk, district, true);
            if (refuge != walk.From) return refuge;
            if (network.Doors[refuge.tile_id].isOnFire()) return Detour(city, walk, district, true);
            walk.Phase = Journey.Return;
        }
        else if (walk.Phase == Journey.Flee) walk.Phase = Journey.Out;
        if (walk.Phase == Journey.Out)
        {
            walk.Goal = ChooseWork(walk, district, year);
            walk.FieldSteps = (int)(walk.Seed % 5);
            walk.Phase = Journey.Travel;
        }
        if (walk.Phase == Journey.Work)
        {
            bool deliver = walk.Task is Errand.Tend or Errand.Mine && network.Next(walk.From, Destination.Store) != null;
            walk.Phase = deliver ? Journey.Deliver : Journey.Return;
            walk.Goal = deliver ? Destination.Store : Destination.Home;
        }
        if (walk.Phase == Journey.Return) walk.Goal = Destination.Home;
        walk.Task = walk.Phase == Journey.Deliver ? Errand.Carry : Errand.Walk;
        if (walk.Phase == Journey.Return && walk.WayBack.Count > 0)
        {
            var back = walk.WayBack[walk.WayBack.Count - 1];
            if (Open(city, back) && Math.Abs(walk.From.x - back.x) + Math.Abs(walk.From.y - back.y) == 1)
                return back;
            walk.WayBack.Clear();
        }
        var target = network.Next(walk.From, walk.Goal);
        if (target == null && walk.Phase != Journey.Return)
        {
            walk.Phase = Journey.Return;
            walk.Goal = Destination.Home;
            target = network.Next(walk.From, walk.Goal);
        }
        if (target == null || !Open(city, target)) return Detour(city, walk, district, flee);
        if (target != walk.From) return target;
        if (walk.Goal == Destination.Field && walk.FieldSteps > 0)
        {
            walk.FieldSteps--;
            WorldTile field = null;
            uint priority = 0;
            foreach (var next in walk.From.neighbours)
            {
                if (next == walk.Previous || !Open(city, next) || !next.Type.farm_field) continue;
                uint score = Mix(walk.Seed, walk.Steps, next.tile_id);
                if (score <= priority) continue;
                field = next;
                priority = score;
            }
            if (field != null) return field;
        }
        walk.Walking = false;
        if (walk.Phase == Journey.Return)
        {
            walk.Phase = Journey.Enter;
            walk.DoorTime = now;
            walk.RestUntil = now + .32;
            return null;
        }
        walk.Task = walk.Goal switch
        {
            Destination.Field => Errand.Tend,
            Destination.Mine => Errand.Mine,
            Destination.Site => Errand.Build,
            Destination.Store => Errand.Carry,
            _ => walk.Row.Study > 0 ? Errand.Read : Errand.Walk
        };
        walk.Phase = walk.Phase == Journey.Deliver ? Journey.Return : Journey.Work;
        walk.RestUntil = now + (walk.Phase == Journey.Work ? 1.6 + walk.Seed % 17 * .12 : .65);
        return null;
    }

    /// <summary>按世界时间推进相邻两格之间的真实步程，远处街段限制补算量。</summary>
    private static void Step(City city, Walk walk, District district, double now, double elapsed, int year)
    {
        if (elapsed <= 0) return;
        if (walk.Inside)
        {
            LeaveHouse(walk, district, now);
            return;
        }
        bool flee = district.Danger || walk.From.isOnFire() || walk.BurnUntil > now ||
            SettlementWatch.Risk(city, walk.From) >= .65f;
        if (walk.Phase == Journey.Enter)
        {
            if (walk.From.isOnFire() || !district.Network.Doors.TryGetValue(walk.From.tile_id, out var house) || house.isOnFire())
                walk.Phase = Journey.Out;
            else
            {
                if (now < walk.RestUntil) return;
                walk.Inside = true;
                district.Outside--;
                walk.Phase = Journey.Rest;
                walk.RestUntil = now + 1.4 + Mix(walk.Seed, walk.Trips, 49) % 47 * .1;
                return;
            }
        }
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
                (walk.From, walk.To) = (walk.To, walk.From);
                walk.Progress = 1 - walk.Progress;
            }
            walk.To ??= NextStep(city, walk, district, year, now, flee);
            if (walk.To == null) break;
            float advance = Mathf.Min((float)travel, 1 - walk.Progress);
            walk.Progress += advance;
            travel -= advance;
            walk.Walking = true;
            if (walk.From.x != walk.To.x) walk.Facing = Math.Sign(walk.To.x - walk.From.x);
            walk.Position = Vector2.Lerp(walk.From.pos, walk.To.pos, walk.Progress) + walk.Offset;
            walk.Tile = walk.Progress >= .5f ? walk.To : walk.From;
            if (walk.Progress < 1) break;
            if (walk.Trips > 0 && walk.Phase is Journey.Travel or Journey.Deliver or Journey.Return)
            {
                int count = walk.WayBack.Count;
                if (count > 0 && walk.WayBack[count - 1] == walk.To) walk.WayBack.RemoveAt(count - 1);
                else if (walk.Phase != Journey.Return && count < 128) walk.WayBack.Add(walk.From);
            }
            walk.Previous = walk.From;
            walk.From = walk.To;
            walk.To = null;
            walk.Progress = 0;
            walk.Steps++;
        }
    }

    private static District Locate(City city, double now)
    {
        var book = Local(city);
        var district = streets.GetOrCreateValue(city.data);
        bool layout = now >= district.Until || district.Population < 0 || district.Revision != book.Revision;
        if (!layout && now == district.Updated) return district;
        district.Danger = SettlementWatch.Read(city).Phase == SettlementWatch.State.Overrun ||
            city.isInDanger() && city.danger_zones.Count >= city.zones.Count || alarm.TryGetValue(city.id, out double until) && until > now;
        if (layout)
        {
            Layout(city, book, district, now);
            Assign(city, book, district);
            district.Outside = district.Routes.Count(w => !w.Inside);
        }
        district.WorkMonth = VillageDuties.VillageDutyService.IsWorkMonth(city);
        int demand = district.WorkMonth ? 65 : 45;
        district.Desired = Math.Min(district.Target, (district.Target * demand + 99) / 100 + Math.Min(64, Jobs(city)));
        foreach (var value in district.At.Values) { value.Clear(); district.Spare.Push(value); }
        district.At.Clear();
        double elapsed = district.Updated < 0 ? 0 : now - district.Updated;
        district.Updated = now;
        int year = WorldCalendar.Year(now);
        foreach (var walk in district.Routes)
        {
            Step(city, walk, district, now, elapsed, year);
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
            var district = Locate(city, World.world.getCurWorldTime());
            int year = (int)(Local(city).Month / 12) + 1;
            bool Include(Cohort row) => !adult.HasValue || adult.Value == (year - row.Year >= row.Adult);
            foreach (var route in district.Routes)
                if (Include(route.Row) && WorldboxGame.I.GeoRegions.TileHasRegion(route.Tile.tile_id, region)) count++;
            foreach (var block in district.Background.Values)
            {
                if (!WorldboxGame.I.GeoRegions.TileHasRegion(block.Tile.tile_id, region)) continue;
                foreach (var family in block.Families)
                    if (Include(family.Row)) count += family.Range.Length;
            }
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
            // 远景只按地块变化的尺度重采样，同一批人物回到近景时仍从上一脚点接着走。
            var district = streets.GetOrCreateValue(city.data);
            if (district.Population < 0 || district.Revision != Local(city).Revision || now - district.Updated >= .24)
                district = Locate(city, now);
            foreach (var route in district.Routes)
            {
                if (route.Inside || pixels[route.Tile.tile_id].a != 0 ||
                    MapModeVisuals.WarFogRenderer.HiddenAt(city.kingdom, route.Tile)) continue;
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
    private static Actor Reveal(City city, Walk person, Cohort row, Activation reason = Activation.Interaction)
    {
        if (person.Retired || !city.isAlive() || person.Tile.zone?.city != city || !streets.TryGetValue(city.data, out var district) ||
            person.Row != row || !district.Routes.Contains(person) || !Local(city).Residents.Contains(row)) return null;
        var tile = person.Inside ? person.Tile.neighboursAll.FirstOrDefault(t => Open(city, t)) ?? city.getTile() : person.Tile;
        var actor = Admit(city, Local(city), row, tile, reason, walk: person);
        if (actor == null) return null;
        person.Retired = true;
        if (watched == person) watched = null;
        district.Routes.Remove(person);
        if (!person.Inside) actor.current_position = person.Position;
        actor.flip = person.Facing > 0;
        actor.updatePos();
        actor.finishScale();
        ContinueJourney(actor, person, reason == Activation.Observation);
        if (reason == Activation.Observation) BeginVisit(actor, person);
        return actor;
    }

    /// <summary>从名册取实际亲属与居住关系。各项查询只读，不会产生人物或分配个人名额。</summary>
    private static bool Matches(City city, Cohort row, WorldTile tile, ActorFilterToken[] filter)
    {
        if (filter == null || filter.Length == 0) return true;
        return ActorFilterExpression.EvaluateKnown(filter, (descriptor, value) =>
        {
            if (descriptor.IsCultisys)
            {
                var system = Core.Progression.ProgressionService.GetRegistered(value);
                return system == null ? null : OwnsSystem(row, system.GetType().GenericTypeArguments.FirstOrDefault());
            }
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
                MetaType.Army => row.Original()?.army == id,
                _ => descriptor.MetaType == MetaTypeExtend.Sect.Back() ? row.SectId == id : null
            };
        });
    }

    /// <summary>地图与明细的只读投影，调用时才取得个人身份。</summary>
    internal static IEnumerable<(Vector2 Point, Sprite Sprite, int Count, int Age, int Study, int Wounds, Func<Actor> Open)> Visitors(City city, bool indoors = false, ActorFilterToken[] filter = null)
    {
        if (city == null || !city.isAlive() || Count(city) == 0) yield break;
        double now = World.world.getCurWorldTime();
        int year = WorldCalendar.Year(now);
        var district = Locate(city, now);
        foreach (var route in district.Routes)
        {
            var row = route.Row;
            if (!indoors && route.Inside || !Matches(city, row, route.Tile, filter)) continue;
            Sprite sprite = Look(route.Model, route.Seed, year - row.Year < row.Adult, row.AppearanceFor(route.Id), route.Id)?.Idle[0];
            yield return (route.Position, sprite, 1, year - row.Year, row.Study, row.Wounds, () => Reveal(city, route, row));
        }
        var models = new Dictionary<string, Actor>();
        foreach (var walk in district.Routes)
            if (walk.Model != null) models[walk.Row.Species] = walk.Model;
        foreach (var block in district.Background.Values)
        {
            if (block.Inside && !indoors) continue;
            foreach (var (row, range) in block.Families)
            {
                if (!Matches(city, row, block.Tile, filter)) continue;
                models.TryGetValue(row.Species, out var model);
                Sprite sprite = Look(model, row.PersonalSeed(range.First), year - row.Year < row.Adult, row.AppearanceFor(range.First), range.First)?.Idle[0];
                long revision = district.Revision;
                yield return ((Vector2)block.Tile.pos + Vector2.one * .5f, sprite, range.Length, year - row.Year,
                    row.Study, row.Wounds, () =>
                    {
                        if (!city.isAlive() || !streets.TryGetValue(city.data, out var current) || current != district ||
                            Local(city).Revision != revision || !district.Background.TryGetValue(block.Tile.tile_id, out var owner) ||
                            owner != block) return null;
                        var spot = block.Inside ? block.Tile.neighboursAll.FirstOrDefault(t => Open(city, t)) : block.Tile;
                        return Admit(city, Local(city), row, spot, Activation.Permanent, requested: range.First);
                    });
            }
        }
    }

}
