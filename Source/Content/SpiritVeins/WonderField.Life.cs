using System;
using System.Collections.Generic;
using Cultiway.Content.Crafting;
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
            var center = World.world.tiles_list[site.Tile];
            float upkeep = .012f * plan.Parts.Length;
            float contamination = WorldWakanService.GetDirty(site.Tile);
            float limit = 6 * upkeep;
            int intact = 0;
            foreach (var part in plan.Parts)
            {
                var cell = World.world.GetTile(center.x + Mathf.RoundToInt(part.X * plan.Radius),
                    center.y + Mathf.RoundToInt(part.Y * plan.Radius));
                if (cell == null || !cell.Type.ground || cell.Type.damage_units || cell.isOnFire()) continue;
                intact++;
            }
            float capacity = intact / (float)plan.Parts.Length;
            float wanted = Mathf.Min(limit - site.Reserve, upkeep * 2.5f * capacity);
            if (space.Outpost is { Claimed: true, Worksite: 0 } && wanted > 0)
                GatherAtOutpost(site, center, wanted);
            float received = WorldWakanService.WithdrawClean(site.Tile, wanted);
            site.Received += received;
            site.Reserve += received;
            float paid = Spend(site, upkeep);
            float quality = paid / upkeep * capacity / (1 + contamination * .05f);
            if (plan.Evolving)
                site.Health = Mathf.MoveTowards(site.Health, quality, quality < site.Health ? .045f : .029f);
            site.Months++;
            // 区域轮流优先。实际收到的份额只记在一个资源节点上。
            for (int i = 0; i < plan.Parts.Length; i++)
            {
                int region = 1 + (i + site.Months) % plan.Parts.Length;
                if (!space.Resources.TryGetValue(region, out var resource) || !resource.Depleted) continue;
                var form = new NaturalForm(resource.Form);
                if (!form.Valid || site.Health < .28f) continue;
                var plant = form.Ore ? null : PlantHarvest.Describe(form);
                float cost = plant?.Cost ?? 5f;
                float months = plant == null ? 120 : plant.Years * 12;
                float share = Mathf.Min(1 - resource.Progress, site.Health / months);
                resource.Progress += Spend(site, cost * share) / cost;
                if (resource.Progress < .999999f) continue;
                resource.Progress = 1;
                resource.Depleted = false;
            }
            int stage = site.Health < .25f ? 2 : site.Health < .65f ? 1 : 0;
            if (stage == site.Stage) continue;
            ChangeCover(site, space, stage);
            site.Stage = space.HabitatStage = stage;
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
            var cell = World.world.GetTile(center.x + x, center.y + y);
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
            float scale = changed == site.Inside ? 2f / grid.Width : 1f / radius;
            int cx = changed == site.Inside ? width / 2 : center.x;
            int cy = changed == site.Inside ? width / 2 : center.y;
            float u = (tile % width - cx) * scale;
            float v = (tile / width - cy) * scale;
            float noise = Mathf.PerlinNoise((site.Seed & 63) + u * 5, 31 + v * 5);
            bool dark = stage > 0 && noise + (u * u + v * v) * .26f > .88f - .18f * stage;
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
