using System;
using System.Linq;
using Cultiway.Core;

namespace Cultiway.Content;

/// <summary>只有达到显露条件时才展开空间。选址失败不清空已经交付的遗物。</summary>
internal sealed partial class OpportunityWorld
{
    internal void OpenReady(Core.SubWorlds.SubWorldManager manager, double now)
    {
        // 只有确认没有访客、派生空间和观看者的旧址才可以归档。
        foreach (var site in Sites.Values.ToArray())
        {
            if (!site.Published) continue;
            var space = manager.Worlds.FirstOrDefault(w => w.InstanceId == site.Space);
            var oldGate = World.world.buildings.get(site.Gate);
            bool lost = oldGate == null || !oldGate.isUsable() || space == null;
            bool old = site.Closed && !site.HasItem && FortuneWorld.Current.Month - site.EndMonth >= 240;
            if (!lost && !old) continue;
            if (space != null && (manager.FocusedInstanceId == site.Space ||
                manager.GetVisitors(space).Any(p => !space.Animals.ContainsKey(p.Local)) ||
                manager.Worlds.Any(w => w.Layer?.Parent == site.Space) || !manager.Destroy(site.Space))) continue;
            if (oldGate != null && oldGate.isUsable()) oldGate.startDestroyBuilding();
            if (site.Closed && !site.HasItem) { Finish(site); Sites.Remove(site.Id); }
            else if (site.Closed)
            {
                Finish(site);
                site.Closed = false;
                site.Finished = false;
                site.Published = false;
                site.Keeper = site.Target = site.Raider = site.Space = site.Gate = 0;
                site.Spell = site.Book = null;
                site.Charge = .5;
                site.DecideAt = site.LastWork = site.LastArrival = site.Progress = 0;
                site.DroppedAt = -1;
                site.Visits.Clear(); site.Effort.Clear(); site.Agreements.Clear(); site.Reports.Clear();
                site.Service.Clear(); site.Attending.Clear(); site.Announced.Clear();
                site.TakenBy = site.Heir = 0;
            }
            else
            {
                site.Agreements.Clear();
                site.Service.Clear();
                site.Space = site.Gate = 0;
                Publish(site);
                site.Published = false;
                site.Charge = .5;
                site.DecideAt = site.LastArrival = site.LastWork = site.Progress = 0;
                site.Attending.Clear();
                site.Reports.Clear();
                site.Effort.Clear();
                site.Visits.Clear();
            }
        }
        if (Sites.Count == 0) return;
        int active = 0;
        Site next = null;
        foreach (var s in Sites.Values)
        {
            if (s.Remnant || s.Closed || s.Prepared) continue;
            if (s.Published) { active++; continue; }
            if (s.Charge >= 1 && now >= s.Retry && (next == null || s.Retry < next.Retry)) next = s;
        }
        if (next == null || !CanExpand(manager, 96) || active >= 8 || Sites.Values.Count(s => s.Published) >= 16) return;
        next.Retry = now + 60;
        var from = next.Ground;
        int seed = (int)(FortuneSample.Mix(World.world.map_stats.life_dna, next.Id, next.Founder) & 0x7fffffff);
        var profiles = SpiritVeins.WonderField.Profiles;
        var info = WorldboxGame.I.SpiritVeins.GetLocalInfo(from.tile_id);
        float[] weights = profiles.Select(p => 1f + 3f * UnityEngine.Mathf.Clamp01(p.Affinity(info))).ToArray();
        weights[next.Element % profiles.Length] += 2;
        var profile = profiles[new Random(seed).Next(profiles.Length)];
        var layout = SpiritVeins.WonderField.Compose(seed, profile, weights, info, Math.Min(2, next.Rank / 2));
        var gate = profiles[layout.Composition.Foundation % profiles.Length].Gate();
        var random = new Random(seed ^ (int)(now / 60));
        for (int i = 0; i < 160; i++)
        {
            int radius = 1 + i / 10;
            var tile = i == 0 ? from : World.world.GetTile(from.x + random.Next(-radius, radius + 1), from.y + random.Next(-radius, radius + 1));
            if (tile == null || !tile.Type.ground) continue;
            long id = SubWorlds.SubWorldSimulation.OpenNaturalSite(manager, tile, seed, gate, profile.Interior().id, layout);
            if (id <= 0) continue;
            // 此处是主图步末。与入口实例一起发布刚创建的原版建筑，立即存档也能重接。
            World.world.buildings.checkContainer();
            var world = manager.Worlds.First(w => w.EntranceId == id);
            int core = world.MapData.EntryTileIndices[0];
            foreach (var node in world.Resources.OrderByDescending(p => p.Value.EntrySteps))
                if (world.TryGetUseTile(node.Key, out int use)) { core = use; break; }
            next.Tile = tile.tile_id;
            next.Gate = id;
            next.Space = world.InstanceId;
            next.Core = core;
            next.Opening = now;
            next.Published = true;
            next.Revealed = RecordSite(next, null, "Reveal");
            SubWorlds.SubWorldSimulation.ConnectRifts(manager);
            if (world.Layer?.Neighbour > 0) Notify(WorldLogs.LogPhenomenon, "Rift", tile, null, null);
            return;
        }
    }
}
