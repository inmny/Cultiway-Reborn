using System;
using System.Collections.Generic;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

internal static partial class PotionSearch
{
    /// <summary>海面和山脉上的活化分轮搜索安全落脚点，只记下次从哪一圈继续。</summary>
    private static readonly Dictionary<int, int> landings = new();

    private static bool Within(WorldTile a, WorldTile b, int range) =>
        Math.Abs(a.x - b.x) <= range && Math.Abs(a.y - b.y) <= range;

    /// <summary>按方格计算牵引距离，普通非凡者只能从相邻格拾取。</summary>
    private static int Reach(Drinker p) => p.Divine ? 48 : p.Rank <= 2 ? 16 : p.Rank <= 4 ? 8 : 1;

    /// <summary>锁定原件所在格，寻路只走到可取物的安全位置。飞行者不受陆地连通限制。</summary>
    private static WorldTile Approach(Actor actor, WorldTile target, Drinker p)
    {
        if (!Permitted(actor, target, p)) return null;
        var origin = actor.current_tile;
        int range = Reach(p);
        if (Within(origin, target, range)) return origin;
        bool canFly = PotionFlight.Eligible(actor);
        bool flying = actor.isFlying() && (!canFly || actor.asset.flying);
        bool water = actor.isWaterCreature() && !actor.asset.force_land_creature;
        bool Accessible(WorldTile t)
        {
            if (t?.Type == null || t.Type.wall || t.Type.lava || t.isOnFire() || !Permitted(actor, t, p)) return false;
            if (flying) return true;
            if (canFly) return PotionFlight.CanLand(actor, t);
            return t.region?.island != null && origin.region?.island != null && t.isSameIsland(origin) &&
                (water ? t.Type.liquid && !t.Type.damage_units : Safe(t));
        }

        // 从靠近自身的一侧开始，避免跨山时仍要求站上危险格。远距离只检查八个方向。
        for (int r = range; r > 0; r--)
        {
            int x = target.x + Math.Max(-r, Math.Min(r, origin.x - target.x));
            int y = target.y + Math.Max(-r, Math.Min(r, origin.y - target.y));
            var near = World.world.GetTile(x, y);
            if (Accessible(near)) return near;
            if (r == range && Accessible(target)) return target;
            foreach (var n in target.neighboursAll)
            {
                if (n == null) continue;
                var t = World.world.GetTile(target.x + r * (n.x - target.x), target.y + r * (n.y - target.y));
                if (Accessible(t)) return t;
            }
        }
        return null;
    }

    /// <summary>每处优先活化到期原件，其余未被预约的物品才会移动。</summary>
    private static void AgePile(WorldTile tile, List<PotionItem> pile, double day, ref int budget)
    {
        int id = tile.tile_id;
        int mature = 0, drifting = 0;
        foreach (var item in pile)
        {
            int bit = 1 << (item.Key / 10);
            if (item.Mature(day)) mature |= bit;
            else if (item.CanDrift(day)) drifting |= bit;
        }
        if (mature != 0)
        {
            if (budget <= 0) return;
            budget--;
            var site = Landing(tile);
            if (site == null) return;
            for (int i = 0; mature != 0; i++, mature >>= 1)
            {
                if ((mature & 1) == 0) continue;
                int best = 10;
                foreach (var item in pile)
                    if (item.Key / 10 == i && item.Key % 10 != 0 && item.Mature(day))
                        best = Math.Min(best, item.Key % 10);
                PotionEffects.Awaken(site, id, (Pathway)i, best == 10 ? 0 : best, day);
            }
        }
        if (claims.ContainsKey(id)) return;
        for (int i = 0; drifting != 0; i++, drifting >>= 1)
            if ((drifting & 1) != 0) DrawCloser(tile, pile, (Pathway)i, day);
    }

    /// <summary>只检查已登记的非凡者，无人响应时也等到下一季度再查。</summary>
    private static void DrawCloser(WorldTile from, List<PotionItem> pile, Pathway path, double day)
    {
        var book = PotionWorld.Book;
        WorldTile next = null;
        long closest = long.MaxValue;
        foreach (var pair in book.People)
        {
            var p = pair.Value;
            if (!p.Draws((int)path * 10 + 9)) continue;
            var actor = World.world.units.get(pair.Key);
            if (!PotionWorld.Present(actor) || !Permitted(actor, from, p)) continue;
            var target = actor.current_tile;
            int dx = target.x - from.x, dy = target.y - from.y;
            long distance = (long)dx * dx + (long)dy * dy;
            if (distance >= closest) continue;
            var step = World.world.GetTile(from.x + Math.Sign(dx), from.y + Math.Sign(dy));
            if (step?.Type == null || step.Type.wall || step.Type.lava || step.isOnFire() ||
                claims.ContainsKey(step.tile_id) || !Permitted(actor, step, p)) continue;
            closest = distance;
            next = step;
        }
        if (next != null && book.Drift(from.tile_id, next.tile_id, path, day))
        {
            Mark(next.tile_id);
            return;
        }
        foreach (var item in pile)
            if (item.Key / 10 == (int)path && item.CanDrift(day)) item.DriftDay = day;
    }

    /// <summary>每轮查约两千格。整张地图无安全陆地时保留原件，下一轮重新寻找。</summary>
    private static WorldTile Landing(WorldTile origin)
    {
        int id = origin.tile_id;
        bool Free(WorldTile t) => Safe(t) && t.region?.island != null && t.building == null;
        landings.TryGetValue(id, out int start);
        landings.Remove(id);
        if (Free(origin)) return origin;
        int left = 2048;
        for (int r = Math.Max(1, start); r < Math.Max(MapBox.width, MapBox.height); r++)
        {
            if (left <= 0)
            {
                landings[id] = r;
                break;
            }
            left -= 8 * r;
            for (int offset = -r; offset < r; offset++)
            {
                var t = World.world.GetTile(origin.x + offset, origin.y - r);
                if (Free(t)) return t;
                t = World.world.GetTile(origin.x + r, origin.y + offset);
                if (Free(t)) return t;
                t = World.world.GetTile(origin.x - offset, origin.y + r);
                if (Free(t)) return t;
                t = World.world.GetTile(origin.x - r, origin.y - offset);
                if (Free(t)) return t;
            }
        }
        return null;
    }
}

internal static partial class PotionEffects
{
    /// <summary>活化单位使用地上原件，不再随机分配修行体系或新主材。</summary>
    internal static bool Awakening { get; private set; }

    /// <summary>先生成能存活的宿主，再交接原件。唯一性单独活化时使用本途径代表生物。</summary>
    internal static void Awaken(WorldTile site, int tile, Pathway path, int rank, double day)
    {
        string species = path switch
        {
            Pathway.Life => rank >= 5 ? "fairy" : "druid",
            Pathway.Beast => rank switch
            {
                9 => "rat", 8 => "snake", 7 => "cat", 6 => "monkey", 5 => "wolf",
                4 => "crocodile", 3 => "bear", 2 => "rhino", _ => "dragon"
            },
            Pathway.Calamity => rank == 7 ? "cold_one" : "fire_elemental",
            Pathway.Demon => "demon",
            Pathway.Chaos => rank switch { 7 => "mush_unit", 3 or 2 => "tumor_monster_unit", _ => "skeleton" },
            Pathway.Miracle => "ghost",
            _ => null
        };
        if (species == null || Summoning) return;
        Actor a;
        Awakening = Summoning = true;
        try { a = World.world.units.createNewUnit(species, site, pSpawnWithItems: false, pAdultAge: true); }
        finally { Awakening = Summoning = false; }
        if (a == null || !a.isAlive()) return;
        if (!PotionWorld.Book.Awaken(a.id, tile, path, day, PotionWorld.Now))
        {
            a.die(pDestroy: true, pCountDeath: false, pLogFavorite: false);
            return;
        }
        PotionWorld.Track(a.id);
        a.setStatsDirty();
        PotionTitle.Announce(a);
    }
}
