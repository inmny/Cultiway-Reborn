using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>一处背景人口。每行预留的行人不在这些份额内。</summary>
    private sealed class Block(WorldTile site, bool sheltered)
    {
        internal readonly WorldTile Tile = site;
        internal readonly bool Inside = sheltered;
        internal readonly List<(Cohort Row, Members Range)> Families = new();
        internal int People;
    }

    /// <summary>只在名册或布局改变时重分。保住仍在本城的行程，将剩余名额按街区切成连续段。</summary>
    private static void Assign(City city, Census book, District district)
    {
        district.Population = book.Count;
        district.Revision = book.Revision;
        var free = district.Free;
        // Layout 已按身份和保护次序扣过已有名额，此处只分配新增行程。
        var models = city.units.Where(a => a.isAlive() && a.isAdult() && !a.isKing() && !a.asset.has_override_sprite)
            .OrderBy(a => a.id).Take(64).ToArray();
        var occupied = new HashSet<long>();
        foreach (var walk in district.Routes)
            if (walk.Id != 0) occupied.Add(walk.Id);
        int cursor = 0;
        foreach (var walk in district.Routes)
        {
            if (walk.Row == null)
            {
                int index = book.Ends.BinarySearch(1 + (int)(walk.Seed % book.Count));
                if (index < 0) index = ~index;
                if (free[book.Residents[index]] == 0)
                {
                    while (free[book.Residents[cursor]] == 0) cursor++;
                    index = cursor;
                }
                walk.Row = book.Residents[index];
                free[walk.Row]--;
                int start = (int)(walk.Seed % walk.Row.People);
                do
                {
                    walk.Id = walk.Row.IdAt(start);
                    start = (start + 1) % walk.Row.People;
                } while (!occupied.Add(walk.Id));
                walk.Seed = walk.Row.PersonalSeed(walk.Id);
                walk.Model = null;
            }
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
        int remaining = book.Count - district.Routes.Count;
        district.Background.Clear();
        if (remaining <= 0 || district.Sites.Count == 0) { free.Clear(); return; }
        int slots = Math.Min(remaining, district.Sites.Count);
        int homes = district.Sites.Take(slots).Count(t => t.building?.asset.housing_slots > 0);
        // 增加采样格不能增加暴露总人数。已有床位先容纳居家者，拥挤时剩余人口在室外。
        int sheltered = homes == slots ? remaining : Math.Min(Math.Max(0, Beds(city) - OnRoll(city)),
            (int)(remaining * 3L / 4));
        if (homes == 0) sheltered = 0;
        int slot = 0;
        Block block = null;
        int need = 0;
        // 每户按原编号分配。先从连续区间剔除真实行人，背景格保留可反查的范围。
        var reserved = district.Routes.GroupBy(w => w.Row).ToDictionary(g => g.Key, g => g.Select(w => w.Id).OrderBy(id => id).ToArray());
        foreach (var row in book.Residents)
        {
            reserved.TryGetValue(row, out var walking);
            int cursorId = 0;
            foreach (var run in row.Units)
            {
                long start = run.First;
                while (start < run.End)
                {
                    long stop = walking != null && cursorId < walking.Length ? Math.Min(run.End, walking[cursorId]) : run.End;
                    if (stop == start)
                    {
                        cursorId++;
                        start++;
                        continue;
                    }
                    if (need == 0)
                    {
                        var site = district.Sites[slot];
                        bool inside = site.building?.asset.housing_slots > 0;
                        if (inside)
                        {
                            need = sheltered / homes;
                            sheltered -= need;
                            homes--;
                        }
                        else need = (remaining - sheltered) / (slots - slot - homes);
                        slot++;
                        remaining -= need;
                        if (need == 0) continue;
                        block = new Block(site, inside) { People = need };
                        district.Background.Add(site.tile_id, block);
                    }
                    int size = (int)Math.Min(stop - start, need);
                    block.Families.Add((row, new Members(start, size)));
                    start += size;
                    need -= size;
                }
            }
        }
        free.Clear();
    }
}
