using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Semantics;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Components.MaterialStructure;

namespace Cultiway.Content.Crafting;

/// <summary>按矿带记剩余开采次数。矿体由原版生成和移除，每次实际开采最多交付一件伴生料。</summary>
internal static class MineralDeposits
{
    /// <summary>矿物的初始物性，容许不同来源使用同一道工序。</summary>
    internal readonly struct Ore(string id, float conduct, float activity, MaterialStructure traits)
    {
        internal readonly string Id = id;
        internal readonly float Conduct = conduct, Activity = activity;
        internal readonly MaterialStructure Traits = traits;
    }

    internal static readonly Ore[] Types =
    [
        new("iron", .35f, .08f, Metal), new("copper", .72f, .1f, Metal),
        new("jade", .62f, .2f, Grain), new("agate", .68f, .26f, CrystalLattice),
        new("frost", .73f, .65f, CrystalLattice | Cold), new("ember", .77f, .7f, MaterialStructure.Heat),
        new("magnet", .95f, .6f, Metal | Charged), new("silt", .56f, .52f, Absorbent),
        new("solar", .86f, .56f, Metal | MaterialStructure.Heat), new("star", .8f, .48f, Metal | Grain),
        new("void", .94f, .72f, CrystalLattice), new("chaos", 1, .85f, CrystalLattice)
    ];

    /// <summary>每块矿带单独计数，地图切换时释放。</summary>
    internal static readonly Dictionary<int,int> Mined = new();

    internal static void Restore(Dictionary<int,int> saved)
    {
        Mined.Clear();
        foreach (var row in saved) Mined.Add(row.Key, row.Value);
    }

    internal static bool CanMine(Building rock) => rock?.asset?.building_type == BuildingType.Building_Mineral &&
        rock.isUsable() && !rock.isOnRemove() && rock.current_tile?.building == rock;

    /// <summary>采前冻结原地块，采后由移除状态确认。邻近四格共同提供地质信息。</summary>
    internal static void Extract(Actor miner, WorldTile tile, long id, bool meteor, bool charged)
    {
        if (miner == null || miner.isRekt() || !miner.isAlive() || tile.getBiome()?.grow_minerals_auto == false) return;
        int belt = tile.x / 16 + tile.y / 16 * ((MapBox.width + 15) / 16);
        Mined.TryGetValue(belt, out int used);
        int seed = unchecked((MapBox.current_world_seed_id.GetHashCode() ^ belt * 7919) * 48611) & int.MaxValue;
        if (used >= 24 + seed % 24 && !meteor) return;
        int roll = (int)((seed + id * 31 + used * 17) & 255);
        int index = seed % 4;
        if (roll < 60) index = roll % 4;
        foreach (var adjacent in tile.neighbours)
        {
            if (adjacent.Type.lava) { index = 5; break; }
            if (adjacent.Type.ocean) index = 2;
            if (adjacent.Type.summit && roll < 64) index = 8;
        }
        if (tile.isFrozen()) index = 4;
        float dirty = WorldWakanService.GetDirty(tile);
        if (dirty > 1 && dirty > WorldWakanService.GetClean(tile)) index = 7;
        if (roll < 3 && dirty > 1 && WorldWakanService.GetClean(tile) > 1) index = 11;
        if (charged) index = 6;
        if (meteor) index = 9;
        Give(miner, Types[index], $"{MapBox.current_world_seed_id}/{belt}/{id}/{used}");
        if (!meteor) Mined[belt] = used + 1;
    }

    /// <summary>遗迹与主世界共用批号、导灵和结构结算。</summary>
    internal static void Give(Actor actor, Ore ore, string source)
    {
        var shape = (ore.Traits & CrystalLattice) != 0 ? ItemShapes.Crystal : ItemShapes.Stone;
        var lot = MaterialFacts.Harvest(shape, source, "ore." + ore.Id);
        lot.Structure = Mineral | ore.Traits;
        lot.Activity = ore.Activity;
        lot.Conduction = ore.Conduct;
        lot.Impurity = .14f;
        var piece = SpecialItemUtils.StartBuild(shape, SimulationTime.Now, actor.getName(), 1e6f)
            .AddTag<TagIngredient>().AddComponent(lot).AddComponent(ItemLevel.FromValue(1 + Mathf.FloorToInt(ore.Activity * 15)))
            .AddComponent(new EntityName(("Cultiway.Resource." + lot.Part).Localize())).Build();
        IngredientColorService.Apply(piece);
        actor.GetExtend().AddSpecialItem(piece);
    }

    /// <summary>雷击只改变当时存在的矿体和植株。</summary>
    internal static void Charge(Vector2Int center, int radius)
    {
        for (int y = -radius; y <= radius; y++)
        for (int x = -radius; x <= radius; x++)
        {
            if (x * x + y * y > radius * radius) continue;
            var tile = World.world.GetTile(center.x + x, center.y + y);
            if (tile != null && CanMine(tile.building)) tile.building.data.set("cultiway.charged", true);
        }
        var origin = World.world.GetTile(center.x, center.y);
        if (origin == null) return;
        foreach (var plant in Finder.getUnitsFromChunk(origin, 1, radius + 1))
            if (plant.asset == Actors.Plant && plant.isAlive() && (plant.current_tile.pos - center).sqrMagnitude <= radius * radius)
                plant.data.set("cultiway.charged", true);
    }
}
