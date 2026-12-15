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
        internal readonly List<(Cohort Row, int Count)> Families = new();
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
        if (remaining <= 0) { free.Clear(); return; }
        int slots = Math.Min(remaining, district.Sites.Count);
        int at = 0;
        for (int i = 0; i < slots; i++)
        {
            var site = district.Sites[i];
            var block = new Block(site, site.building?.asset.housing_slots > 0) { People = remaining / (slots - i) };
            district.Background.Add(site.tile_id, block);
            remaining -= block.People;
            int need = block.People;
            while (need > 0)
            {
                var row = book.Residents[at];
                int count = Math.Min(need, free[row]);
                if (count > 0) block.Families.Add((row, count));
                need -= count;
                free[row] -= count;
                if (free[row] == 0) at++;
            }
        }
        free.Clear();
    }
}
