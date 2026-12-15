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
    /// <summary>一小段道路或工作地点，往返时沿相邻可走格移动。</summary>
    private sealed class Walk
    {
        internal readonly List<WorldTile> Path = new();
        internal uint Seed;
        internal int People;
        internal bool Inside;
        internal Vector2 Position;
        internal WorldTile Tile;
        internal float Facing;
        internal bool Walking;
        internal Cohort Row;
        internal Actor Model;
        /// <summary>在居册连续区间中的起点。大批次与小家户交错时仍可准确分账。</summary>
        internal int First;
    }

    /// <summary>区域分布只在换月、人数变化与重新勘路时分配，移动由世界时间插值得到。</summary>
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
    private static readonly Dictionary<long, Sprite[]> appearances = new();
    private static readonly Dictionary<long, double> alarm = new();
    private static void ResetDistricts()
    {
        streets = new();
        appearances.Clear();
        alarm.Clear();
        fires.Clear();
        afflicted.Clear();
        dueTowns.Clear();
        pendingAdmissions.Clear();
        nextSurvey = registered = townCount = 0;
        lastSurvey = -1;
    }

    /// <summary>只在地面通行。火场与不可通过的建筑不提供新落点。</summary>
    private static bool Open(City city, WorldTile tile) => tile?.zone?.city == city && tile.Type.ground &&
        !tile.Type.block && !tile.Type.liquid && (!tile.isOnFire() || fires.Contains(tile)) && (!tile.hasBuilding() || tile.building.asset.wheat);

    /// <summary>按稳定顺序取样街道、工位和住区。无论镜头在哪里，同一时刻户外人数相同。</summary>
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
            if (tile.building?.asset.housing_slots > 0) homes.Add(tile);
            if (!Open(city, tile)) continue;
            if (tile.Type.road) roads.Add(tile);
            else if (tile.Type.farm_field) farms.Add(tile);
            else yards.Add(tile);
        }
        var access = roads.Count > 0 ? roads : yards.Count > 0 ? yards : farms;
        district.Routes.Clear();
        district.Until = now + 10;
        district.Population = book.Count;
        district.Revision = book.Revision;
        if (access.Count == 0 && homes.Count == 0 || book.Count == 0) return;
        int slots = Math.Min(book.Count, Math.Min(768, 16 + (int)(Math.Sqrt(book.Count) * 4)));
        int remaining = book.Count;
        var models = city.units.Where(a => a.isAlive() && a.isAdult() && !a.isKing() && !a.asset.has_override_sprite)
            .OrderBy(a => a.id).Take(48).ToArray();
        int rowIndex = 0;
        int rowEnd = book.Residents[0].People;
        for (int i = 0; i < slots; i++)
        {
            uint seed = Mix(city.id, 73, i);
            int count = remaining / (slots - i);
            int index = book.Count - remaining;
            while (index >= rowEnd && rowIndex + 1 < book.Residents.Count) rowEnd += book.Residents[++rowIndex].People;
            var row = book.Residents[rowIndex];
            bool inside = access.Count == 0 || homes.Count > 0 && seed % 10 < (district.Danger ? 6 : 3);
            var sites = inside ? homes : seed % 5 == 1 && farms.Count > 0 ? farms :
                seed % 5 == 2 && yards.Count > 0 ? yards : access;
            var walk = new Walk { First = index, Seed = seed, People = count, Inside = inside, Row = row };
            if (models.Length > 0)
            {
                walk.Model = models[(int)(seed % models.Length)];
                if (walk.Model.asset.id != row.Species)
                    walk.Model = models.FirstOrDefault(a => a.asset.id == row.Species);
            }
            var tile = sites[(int)((seed >> 4) % sites.Count)];
            walk.Path.Add(tile);
            if (!inside)
            {
                for (int step = 1; step <= 8; step++)
                {
                    WorldTile best = null;
                    uint highest = 0;
                    foreach (var next in tile.neighboursAll)
                    {
                        if (!Open(city, next) || walk.Path.Contains(next) || (tile.x != next.x && tile.y != next.y)) continue;
                        uint score = Mix(seed, step, next.tile_id) >> 2;
                        if (next.Type.road) score += 1u << 30;
                        if (next.Type.farm_field && sites == farms) score += 1u << 30;
                        if (score <= highest) continue;
                        best = next;
                        highest = score;
                    }
                    if (best == null) break;
                    walk.Path.Add(best);
                    tile = best;
                }
            }
            district.Routes.Add(walk);
            remaining -= count;
        }
    }

    /// <summary>经过的格子不可通行时重新勘路。用绝对世界时刻计算，暂停和反复查图都不会多走。</summary>
    private static District Locate(City city, double now)
    {
        var book = Local(city);
        var district = streets.GetOrCreateValue(city.data);
        bool danger = city.isInDanger() || alarm.TryGetValue(city.id, out double until) && until > now;
        bool rebuild = book.Count != district.Population || district.Revision != book.Revision || now >= district.Until || district.Danger != danger;
        if (!rebuild && now == district.Updated) return district;
        district.Danger = danger;
        if (rebuild) Layout(city, book, district, now);
        foreach (var value in district.At.Values) { value.Clear(); district.Spare.Push(value); }
        district.At.Clear();
        district.Updated = now;
        foreach (var walk in district.Routes)
        {
            int length = walk.Path.Count - 1;
            double period = Math.Max(1, length * 2 + 2);
            double travel = now + Math.Max(0, walk.Row.SlowedUntil - now) * .55;
            double phase = (travel * (danger ? 3.3 : 1.15 + walk.Seed % 13 * .055) + walk.Seed % 101) % period;
            float progress = Mathf.Clamp((float)Math.Min(phase, period - phase) - .5f, 0f, length);
            int from = (int)progress;
            var start = walk.Path[from];
            var end = walk.Path[Math.Min(from + 1, length)];
            walk.Tile = walk.Path[Mathf.RoundToInt(progress)];
            if (!walk.Inside && !Open(city, walk.Tile)) { district.Until = now; continue; }
            walk.Position = Vector2.Lerp(start.pos, end.pos, progress - from) + new Vector2(.18f + walk.Seed % 7 * .1f, .12f + (walk.Seed >> 8) % 7 * .1f);
            walk.Facing = (start.x > end.x ^ phase > period * .5) ? -1f : 1f;
            walk.Walking = progress > 0 && progress < length;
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

    /// <summary>使用本地同种居民的动态着色动作帧。所有取样均为只读。</summary>
    private static Sprite[] Frames(Actor actor)
    {
        if (appearances.TryGetValue(actor.id, out var cached)) return cached;
        if (actor.kingdom == null || actor.asset.has_override_sprite || actor.asset.is_boat) return null;
        var data = new ActorAvatarData();
        data.setData(actor);
        data.is_adult = true;
        data.is_king = data.is_warrior = data.is_egg = false;
        data.head_id = -1;
        var animation = DynamicActorSpriteCreatorUI.getContainerForUI(data.asset, data.is_adult,
            data.getTextureAsset(), data.mutation_skin_asset, data.is_egg, data.egg_asset);
        if (animation?.walking?.frames is not { Length: > 0 } frames) return null;
        var sprites = new Sprite[frames.Length];
        for (int i = 0; i < frames.Length; i++) sprites[i] = data.getColoredSprite(frames[i], animation);
        if (appearances.Count >= 2048) appearances.Clear();
        return appearances[actor.id] = sprites;
    }

    /// <summary>借用原版人物的整身图片和地图遮挡顺序。每一帧只向池中交可见项目。</summary>
    internal static void Draw(QuantumSpriteAsset asset)
    {
        if (World.world?.cities == null || !MapBox.isRenderGameplay()) return;
        double now = World.world.getCurWorldTime();
        int drawn = 0;
        foreach (City city in World.world.cities.list)
        {
            if (!city.isAlive() || Count(city) == 0 || city.units.Count == 0 || !city.zones.Any(z => z.visible)) continue;
            var district = Locate(city, now);
            foreach (var route in district.Routes)
            {
                if (route.Inside || !route.Tile.zone.visible || route.Row.People <= 0) continue;
                var model = route.Model;
                if (model == null || !model.isAlive() || Frames(model) is not { Length: > 0 } frames) continue;
                int frame = route.Walking ? (int)(now * (district.Danger ? 12 : 7) + route.Seed % 31) % frames.Length : 0;
                var pos = new Vector3(route.Position.x, route.Position.y, -route.Position.y * .001f);
                var shadow = model.asset.texture_asset.shadow_sprite;
                if (shadow != null)
                {
                    var plane = QuantumSpriteLibrary.drawQuantumSprite(asset, pos + Vector3.down * .04f);
                    plane.setSprite(shadow);
                    plane.transform.localScale = new Vector3(.1f, .1f, 1f);
                    var shade = new Color(0f, 0f, 0f, .34f);
                    plane.setColor(ref shade);
                }
                var body = QuantumSpriteLibrary.drawQuantumSprite(asset, pos);
                body.setSprite(frames[frame]);
                float size = WorldCalendar.Year(now) - route.Row.Year < route.Row.Adult ? .068f : .1f;
                body.transform.localScale = new Vector3(-route.Facing * size, size, 1f);
                var tint = route.Row.PoisonTicks > 0 ? new Color(.64f, 1f, .53f) : route.Row.Wounds > 0 ? new Color(1f, .65f, .58f) : Color.white;
                body.setColor(ref tint);
                if (++drawn >= 800) return;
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
                Sprite sprite = route.Model?.isAlive() == true ? Frames(route.Model)?[0] : null;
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
