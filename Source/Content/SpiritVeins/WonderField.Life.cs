using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Content.Crafting;
using Cultiway.Content.SubWorlds;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content.SpiritVeins;

internal sealed partial class WonderField
{
    /// <summary>只在本图按门号匹配已建立的空间，排除普通遗迹和未绑定的实例。</summary>
    private static SubWorldRuntime Interior(NaturalSite site)
    {
        if (site.Entrance <= 0 || ModClass.I.SubWorldManager == null) return null;
        foreach (var space in ModClass.I.SubWorldManager.Worlds)
            if (space.EntranceId == site.Entrance && space.Seed == site.Seed) return space;
        return null;
    }

    /// <summary>先核对地貌和实际供给，再维持核心、分给各处生境，最后更新变动的表土。</summary>
    internal void UpdateMonth()
    {
        foreach (var site in sites)
        {
            if (site.Layout == null || !site.Valid) continue;
            var space = Interior(site);
            if (space == null || space.Clock.IsPaused) continue;
            var plan = site.Layout;
            var manager = ModClass.I.SubWorldManager;
            if (space.Layer != null) space.Layer.Layout = plan;
            var center = World.world.tiles_list[site.Tile];
            float upkeep = .012f * plan.Parts.Length;
            float contamination = WorldWakanService.GetDirty(site.Tile);
            float limit = 6 * upkeep;
            if (plan.Composition != null)
                limit += plan.Composition.Nodes.Sum(n => n.Kind == RegionSource.Crystal ? n.Integrity * upkeep * 3 : 0);
            float intact = 0;
            for (int i = 0; i < plan.Parts.Length; i++)
            {
                var part = plan.Parts[i];
                var cell = World.world.GetTile(center.x + Mathf.RoundToInt(part.X * plan.Radius),
                    center.y + Mathf.RoundToInt(part.Y * plan.Radius));
                if (cell == null || cell.isOnFire()) continue;
                var climate = plan.Composition == null ? default : new WonderEnvironment(plan.Composition, i);
                intact += climate.Support(cell.Type, Profiles[part.Surface]);
            }
            float capacity = intact / (float)plan.Parts.Length;
            float wanted = Mathf.Clamp(limit - site.Reserve, 0, upkeep * 2.5f * capacity);
            if (space.Outpost is { Claimed: true, Worksite: 0 } && wanted > 0)
                GatherAtOutpost(site, center, wanted);
            float received = Combat.SkillV4.SpiritFlow.Take(site.Tile, wanted, surplus: false);
            site.Received += received;
            site.Reserve += received;
            float paid = Spend(site, upkeep);
            float quality = paid / upkeep * capacity / (1 + contamination * .05f);
            if (plan.Evolving)
                site.Health = Mathf.MoveTowards(site.Health, quality, quality < site.Health ? .045f : .029f);
            bool regionalChange = plan.Composition != null && Sustain(plan, center, paid / upkeep, contamination);
            site.Months++;
            if (space.Layer != null)
            {
                // 同一空间只认一个供养来源。每月轮换次序，独立时钟以当地月推进。
                var layers = manager.Worlds.Where(w => w.Layer != null && !w.Clock.IsPaused &&
                    (w == space || w.Layer.Parent > 0 && w.Anchor.X == space.Anchor.X && w.Anchor.Y == space.Anchor.Y))
                    .OrderBy(w => w.InstanceId).ToArray();
                for (int i = 0; i < layers.Length; i++)
                {
                    var current = layers[(i + site.Months) % layers.Length];
                    var layer = current.Layer;
                    layer.Fraction += current.Clock.LocalSpeed;
                    while (layer.Fraction >= 1)
                    {
                        layer.Months++;
                        if (current.Outpost is { Claimed:true, Worksite:0 } && layer.Fortification < 1)
                        {
                            float repair = Spend(site, .004f);
                            layer.Fortification = Mathf.Min(1, layer.Fortification + repair * 10);
                            if (repair > 0) layer.Repaired++;
                        }
                        if (current.Combat != null) layer.Available += Spend(site, Mathf.Max(0f, .15f - layer.Available));
                        layer.Fraction--;
                        if (current != space)
                        {
                            float need = layer.Layout.Parts.Length * .006f;
                            Sustain(layer.Layout, center, Spend(site, need) / need, contamination);
                        }
                        SubWorldSimulation.SustainAnimals(manager, current, Spend(site, .002f * current.Animals.Count));
                        Regenerate(site, current, layer.Layout, contamination);
                        if (layer.Doors.Any(d => !d.Ascending && d.Destination == 0) &&
                            (layer.Neighbour <= 0 || layer.Neighbour > current.InstanceId))
                        {
                            layer.DormantMonths++;
                            layer.DormantReserve = Mathf.Min(24, layer.DormantReserve + Spend(site, .001f) * 40);
                        }
                    }
                }
            }
            else Regenerate(site, space, plan, contamination);
            int stage = site.Health < .25f ? 2 : site.Health < .65f ? 1 : 0;
            bool moved = Drift(site);
            if (stage == site.Stage && !regionalChange && !moved) continue;
            ChangeCover(site, space, stage);
            if (site.Stage != stage && Core.Chronicles.WorldChronicle.Active)
            {
                var point = World.world.tiles_list[site.Tile];
                double now = World.world.getCurWorldTime();
                var at = new Core.Chronicles.HistoryStamp(now, Core.WorldCalendar.Year(now), 0, now, point.x, point.y);
                string kind = stage < site.Stage ? "Recover" : stage == 2 ? "Dry" : "Decline";
                Core.Chronicles.WorldChronicle.Book.Append(new Core.Chronicles.Fact(at, kind,
                    new[] { Core.Chronicles.WorldChronicle.Place(space.InstanceId) }, value: stage,
                    process: "habitat/" + space.InstanceId));
            }
            site.Stage = space.HabitatStage = stage;
        }
    }

    /// <summary>各地库存独立，消耗同一来源，按月轮换优先权。</summary>
    private static void Regenerate(NaturalSite site, SubWorldRuntime space, RegionLayout plan, float contamination)
    {
        var sources = space.Resources.Values.ToArray();
        for (int i = 0; i < sources.Length; i++)
        {
            var resource = sources[(i + site.Months) % sources.Length];
            if (!resource.Depleted || resource.RelicNode > 0) continue;
            var form = new NaturalForm(resource.Form);
            if (!form.Valid || site.Health < .28f) continue;
            var plant = form.Ore ? null : PlantHarvest.Describe(form);
            float cost = plant?.Cost ?? 5f;
            float months = plant == null ? 120 : plant.Years * 12;
            float rate = site.Health;
            if (plan.Composition != null)
            {
                int region = resource.Region - 1;
                var conditions = new WonderEnvironment(plan.Composition, region, contamination);
                rate = plan.Composition.Features[region].Life * (.75f + .5f * (form.Ore ? conditions.Mineral : conditions.Growth));
            }
            float share = Mathf.Min(1 - resource.Progress, rate / months);
            resource.Progress += Spend(site, cost * share) / cost;
            if (resource.Progress < .999999f) continue;
            resource.Progress = 1;
            resource.Depleted = false;
        }
    }

    /// <summary>驻点建成后沿各支脉的内缘立阵，墙、断地与原有阵网共用通断判定。</summary>
    private static void GatherAtOutpost(NaturalSite site, WorldTile center, float limit)
    {
        var parts = site.Layout.Parts;
        var nodes = new InscribedNode[Math.Min(parts.Length + 1, InscribedDevices.MaxNodes)];
        nodes[0] = new InscribedNode(center.x, center.y);
        for (int i = 1; i < nodes.Length; i++)
        {
            var part = parts[i - 1];
            nodes[i] = new InscribedNode(center.x + Mathf.RoundToInt(part.X * 10),
                center.y + Mathf.RoundToInt(part.Y * 10));
        }
        var parents = new int[nodes.Length];
        int connected = InscribedDevices.Connected(nodes, parents);
        for (int i = 1; i < nodes.Length && limit > 0; i++)
        {
            if ((connected & (1 << i)) == 0) continue;
            int source = WorldWakanService.GetTileId(nodes[i].x, nodes[i].y);
            float sent = InscribedDevices.Relay(source, site.Tile, limit, parents, i, out float loss);
            site.Relayed += sent;
            site.Lost += loss;
            limit -= sent + loss;
        }
    }

    /// <summary>仅本层可以花自己的清灵。根层可动用本座奇观预留下月养护后的结余，未落地不提款。</summary>
    internal float Offer(SubWorldRuntime room, float limit, Func<float, float> use)
    {
        if (room.Layer == null || room.Evacuating || limit <= 0) return 0;
        float free = Mathf.Max(0, room.Layer.Available);
        NaturalSite source = null;
        if (free < limit && room.Layer.Parent == 0 && room.EntranceId > 0)
            source = sites.FirstOrDefault(s => s.Entrance == room.EntranceId && s.Seed == room.Seed &&
                s.Valid && s.Layout != null);
        float extra = source == null ? 0 : Mathf.Max(0, source.Reserve - .012f * source.Layout.Parts.Length);
        float cost = use(Mathf.Min(limit, free + extra));
        float paid = room.WithdrawClean(cost);
        return source != null && paid < cost ? paid + Spend(source, cost - paid) : paid;
    }

    /// <summary>同一地点的维持、成长和施工只能分配已到账的灵气。</summary>
    private static float Spend(NaturalSite site, float amount)
    {
        float used = Mathf.Clamp(amount, 0, site.Reserve);
        site.Reserve -= used;
        site.Spent += used;
        return used;
    }

    /// <summary>只改变自己的可走表土。保留玩家铺路、已建区域、原水陆以及局部世界的返回点。</summary>
    private void ChangeCover(NaturalSite site, SubWorldRuntime space, int stage)
    {
        site.Outside ??= new Dictionary<int, string>();
        site.Inside ??= new Dictionary<int, string>();
        var center = World.world.tiles_list[site.Tile];
        int radius = site.Layout.Radius;
        var grid = space.Grid;
        for (int y = -radius; y <= radius; y++)
        for (int x = -radius; x <= radius; x++)
        {
            var cell = World.world.GetTile(center.x + x + site.OffsetX, center.y + y + site.OffsetY);
            if (cell == null || !Soil(cell) || cell.zone?.city != null || cell.isOnFire() ||
                !footprint.TryGetValue(cell.tile_id, out var entry) || entry.Site != site) continue;
            var replacement = Shift(cell.tile_id, cell.top_type, entry.Cover, site.Outside);
            if (replacement != null) cell.setTileTypes(cell.main_type, replacement);
        }
        for (int i = 0; i < grid.TileCount; i++)
        {
            if (space.IsProtectedLocalTile(i) || grid.GetTile(i).MainAssetId != "soil_high") continue;
            var top = grid.GetTopType(i);
            if (top == null || !TopTileTypes.TryGetVariants(top, out _) || top.block) continue;
            var replacement = Shift(i, top, top, site.Inside);
            if (replacement != null) grid.SetTile(i, new SubWorldTile("soil_high", replacement.id));
        }
        space.MarkStructuralChange();

        TopTileType Shift(int tile, TopTileType current, TopTileType expected, Dictionary<int, string> changed)
        {
            // 风化沿同一片叶脉或岩层推进，保留完整色块和少数亮芯。
            int width = changed == site.Inside ? grid.Width : MapBox.width;
            float scale = changed == site.Inside ? 1f / (grid.Width / 2 - 4) : 1f / radius;
            int cx = changed == site.Inside ? width / 2 : center.x + site.OffsetX;
            int cy = changed == site.Inside ? width / 2 : center.y + site.OffsetY;
            float u = (tile % width - cx) * scale;
            float v = (tile / width - cy) * scale;
            float noise = Mathf.PerlinNoise((site.Seed & 63) + u * 5, 31 + v * 5);
            int local = site.Layout.Composition?.Features[Nearest(site.Layout, u, v)].Stage ?? stage;
            bool dark = local > 0 && noise + (u * u + v * v) * .26f > .88f - .18f * local;
            if (changed.TryGetValue(tile, out string previous))
            {
                if (current == TopTileTypes.Cinder && dark) return null;
                changed.Remove(tile);
                return current == TopTileTypes.Cinder ? AssetManager.top_tiles.get(previous) : null;
            }
            if (!dark || current == null || current != expected || current == TopTileTypes.Cinder) return null;
            changed.Add(tile, current.id);
            return TopTileTypes.Cinder;
        }
    }
}
