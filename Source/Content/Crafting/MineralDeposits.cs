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
    // 零表示旧档待生成。手撒原矿使用单独的无效构造码，读档时也不补生成。
    private const int NativeOnly = -1;
    private const string Placed = "cultiway.placed_deposit";

    /// <summary>只标记本次落地新增的矿体，落在已有矿石上不能改变其来源。</summary>
    internal static void MarkPlacement(WorldTile tile, Building previous, bool spirit)
    {
        var rock = tile?.building;
        if (rock == null || rock == previous || rock.asset.building_type != BuildingType.Building_Mineral) return;
        if (spirit) rock.data.set(Placed, true);
        else rock.data.set(NaturalForm.Key, NativeOnly);
    }

    /// <summary>手撒灵矿和陨石各自携带一份伴生料，不消耗天然矿带储量。</summary>
    internal static bool Independent(Building rock)
    {
        rock.data.get(Placed, out bool placed, false);
        if (placed) return true;
        rock.data.get("cultiway.meteor", out bool meteor, false);
        return meteor;
    }

    /// <summary>每块矿带单独计数，地图切换时释放。</summary>
    internal static readonly Dictionary<int, int> Mined = new();

    internal static void Restore(Dictionary<int, int> saved)
    {
        Mined.Clear();
        foreach (var row in saved) Mined.Add(row.Key, row.Value);
    }

    internal static bool CanMine(Building rock) => rock?.asset?.building_type == BuildingType.Building_Mineral &&
        rock.isUsable() && !rock.isOnRemove() && rock.current_tile?.building == rock;

    /// <summary>区块只负责储量。相邻区块的露头沿同一条斜向矿脉共享母岩、伴生与主色。</summary>
    private static int Belt(WorldTile tile) => tile.x / 16 + tile.y / 16 * ((MapBox.width + 15) / 16);

    internal static bool Available(WorldTile tile)
    {
        if (tile.getBiome()?.grow_minerals_auto == false) return false;
        int belt = Belt(tile);
        int seed = unchecked((MapBox.current_world_seed_id.GetHashCode() ^ belt * 7919) * 48611) & int.MaxValue;
        return !Mined.TryGetValue(belt, out int used) || used < 24 + seed % 24;
    }

    /// <summary>露头生成时决定主成分、晶形与局部矿相。读档时只补缺失的旧矿体。</summary>
    internal static void FormDeposit(Building rock)
    {
        if (rock?.asset?.building_type != BuildingType.Building_Mineral || rock.current_tile == null) return;
        var saved = Read(rock);
        if (saved.Valid || saved.Code == NativeOnly) return;
        var tile = rock.current_tile;
        var belt = new System.Random(NaturalForm.Seed((tile.x + tile.y / 2) / 18, 179));
        var local = new System.Random(NaturalForm.Seed(rock.id, tile.tile_id));
        int body = local.Next(5), facet = local.Next(5), gem = belt.Next(6);
        int matrix = belt.Next(5), vein = belt.Next(5);
        if (local.Next(5) == 0) gem = local.Next(6);
        bool lava = false;
        foreach (var adjacent in tile.neighbours)
        {
            if (adjacent.Type.ocean) facet = 2;
            if (adjacent.Type.lava) lava = true;
        }
        if (WorldWakanService.IsInitialized && WorldWakanService.GetDirty(tile) > 1) matrix = 3;
        var form = NaturalForm.Create(true, body, facet, gem, matrix, vein, local.Next(16));
        if (tile.isFrozen()) form = form.Evolve(1);
        if (lava || SpiritVeins.WonderField.Strength(tile, SpiritVeins.SiteBenefit.Heat) > 0) form = form.Evolve(3);
        rock.data.get("cultiway.charged", out bool charged, false);
        if (charged) form = form.Evolve(2);
        rock.data.set(NaturalForm.Key, form.Code);
    }

    internal static NaturalForm Read(Building rock)
    {
        rock.data.get(NaturalForm.Key, out int code, 0);
        return new NaturalForm(code);
    }

    /// <summary>原版确认移除后只交付采前已存在的露头。储量不参与构造抽取。</summary>
    internal static void Extract(Actor miner, WorldTile tile, long id, bool independent, NaturalForm form)
    {
        if (!form.Valid || miner == null || miner.isRekt() || !miner.isAlive() || !independent && !Available(tile)) return;
        int belt = Belt(tile);
        Mined.TryGetValue(belt, out int used);
        Give(miner, form, $"{MapBox.current_world_seed_id}/{belt}/{id}/{used}");
        if (!independent) Mined[belt] = used + 1;
    }

    /// <summary>遗迹保留空间晶格，外部晶面和包裹物由实际来源决定。</summary>
    internal static void Relic(Actor actor, string source)
    {
        int seed = 17;
        foreach (char c in source) seed = unchecked(seed * 31 + c);
        var random = new System.Random(seed);
        Give(actor, NaturalForm.Create(true, random.Next(5), 0, 5, random.Next(5), random.Next(5), random.Next(16)), source);
    }

    /// <summary>原矿的晶格、伴生金属、孔隙和夹杂决定工序资格与入炉性质。</summary>
    internal static void Give(Actor actor, NaturalForm form, string source)
    {
        bool intact = form.Body != 3 || form.Crown != 2;
        var shape = intact ? ItemShapes.Crystal : ItemShapes.Stone;
        var lot = MaterialFacts.Harvest(shape, source, intact ? "ore.crystal" : "ore.layer");
        lot.Structure = Mineral | (intact ? CrystalLattice : Grain);
        if (form.Base <= 1 || form.Color == 2) lot.Structure |= Metal;
        if (form.Color == 3) lot.Structure |= Absorbent;
        lot.Activity = .24f + form.Blade * .072f + (form.Body == 2 ? .12f : 0);
        lot.Conduction = .32f + .055f * form.Crown + (form.Base <= 1 ? .28f : .1f);
        lot.Impurity = .06f + form.Color * .025f + (form.Color == 3 ? .12f : 0);
        form.Apply(ref lot);
        var piece = SpecialItemUtils.StartBuild(shape, SimulationTime.Now, actor.getName(), 1e6f)
            .AddTag<TagIngredient>().AddComponent(lot).AddComponent(ItemLevel.FromValue(1 + Mathf.FloorToInt(lot.Activity * 15)))
            .AddComponent(new EntityName(form.Name + " · " + form.PartName(true))).Build();
        IngredientColorService.Apply(piece);
        actor.GetExtend().AddSpecialItem(piece);
        HistoryFacts.Item(actor, piece, "Gather");
        Autonomy.SupplyOrders.Offer(actor, piece);
    }

    /// <summary>雷击只改变当时存在的矿体和植株。</summary>
    internal static void Charge(Vector2Int center, int radius)
    {
        for (int y = -radius; y <= radius; y++)
        for (int x = -radius; x <= radius; x++)
        {
            if (x * x + y * y > radius * radius) continue;
            var tile = World.world.GetTile(center.x + x, center.y + y);
            if (tile != null) ChargeCell(tile);
        }
    }

    /// <summary>已有有效落区时逐格访问，不再为每个格子扫描周围区块。</summary>
    internal static void ChargeCell(WorldTile tile)
    {
        if (CanMine(tile.building))
        {
            var form = Read(tile.building);
            if (form.Valid && form.Latest != 2) tile.building.data.set(NaturalForm.Key, form.Evolve(2).Code);
        }
        tile.doUnits(static plant =>
        {
            if (plant.asset == Actors.Plant && plant.isAlive()) plant.data.set("cultiway.charged", true);
        });
    }
}
