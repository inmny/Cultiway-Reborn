using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Core.Components;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.Semantics;
using Cultiway.Utils;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>选取实际修法后只记配方键。所有渡口共用选岸、铺设、运送和撤离。</summary>
    private sealed class CrossingPlan
    {
        internal string Key, Part, CargoName;
        internal Func<bool> Enabled;
        internal Func<ActorExtend, bool> Qualifies;
        internal Func<BuildingAsset> Support;
        internal Func<TopTileType> Deck;
        internal Func<ActorAsset> Carrier;

        private static readonly CrossingPlan[] plans =
        [
            new()
            {
                Key = "lotus", Part = "lotus.bloom", CargoName = "Cultiway.Crossing.Seed",
                Qualifies = PracticeShares.CanReform,
                Enabled = () => WorldInfluence.Allows(WorldImpact.Energy | WorldImpact.Surface | WorldImpact.Wet),
                Support = () => Buildings.LotusAltar, Deck = () => TopTileTypes.LotusLeaf, Carrier = () => Actors.SeedFly
            }
        ];

        internal static string Select(ActorExtend owner, BaseCultisysAsset path)
        {
            if (path != Cultisyses.Xian) return null;
            foreach (var plan in plans)
                if (plan.Qualifies(owner)) return plan.Key;
            return null;
        }

        internal static CrossingPlan Find(string key)
        {
            foreach (var plan in plans) if (plan.Key == key) return plan;
            return null;
        }
    }

    /// <summary>一粒种子在台上、在途或已交付。只持有世界编号，不能再生成第二粒。</summary>
    internal sealed class Crossing
    {
        public string Recipe;
        public long Event, Founder, Anchor, Messenger, Recipient;
        public int Site, From, To, Placed, Last;
        public int[] Water;
        public double Born, Until, Next, End;
        public float Paid;
        public long Seedling;
        public bool Closed, Departed, Delivered, Planted;
        [JsonIgnore] internal string Batch => $"{MapBox.current_world_seed_id}/rise/{Event}";
    }

    /// <summary>本图仍有职责的渡口，包括等候最后一人离桥的桥面。</summary>
    public List<Crossing> Crossings = new();
    private const int MaxSites = 4, MaxLength = 5;

    /// <summary>主图只占空岸和普通浅水，不征用城田、道路、门户和已承重水面。</summary>
    private static bool Free(WorldTile t) => t?.data != null && t.zone?.city == null && !t.hasBuilding() &&
        !WorldInfluence.Protected(t) && !t.Type.block && !t.Type.damage_units && !t.isOnFire() && !t.isTemporaryFrozen();

    private static bool Bank(WorldTile t) => Free(t) && t.main_type.ground && t.Type.ground && !t.Type.road &&
        (t.main_type == TileLibrary.soil_low || t.main_type == TileLibrary.soil_high);

    private static bool Shallow(WorldTile t) => Free(t) && t.main_type == TileLibrary.shallow_waters &&
        t.top_type == null && t.Type == t.main_type;

    private static WorldTile Cell(int id) => World.world.tiles_list[id];

    /// <summary>只在取灵时找一次。先看离突破者最近的岸，再按四个方向找完整浅滩。</summary>
    private float Establish(Sign sign, float left)
    {
        var plan = CrossingPlan.Find(sign.Settlement);
        if (plan == null || !plan.Enabled() || sign.Source.Space != 0 || Crossings.Count >= MaxSites || left < 1) return 0;
        var map = World.world;
        int cx = (int)sign.Source.X, cy = (int)sign.Source.Y;
        int radius = Math.Min(8, (int)sign.Field.Radius);
        for (int r = 0; r <= radius; r++)
        for (int y = cy - r; y <= cy + r; y++)
        for (int x = cx - r; x <= cx + r; x++)
        {
            if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != r) continue;
            var start = map.GetTile(x,y);
            if (!Bank(start)) continue;
            foreach (var near in start.neighbours)
            {
                if (!Shallow(near)) continue;
                int dx = near.x - x, dy = near.y - y;
                var water = new List<int>(MaxLength);
                var end = near;
                while (water.Count < MaxLength && Shallow(end))
                {
                    water.Add(end.tile_id);
                    end = map.GetTile(end.x + dx, end.y + dy);
                }
                float price = .75f + .25f * water.Count;
                if (!Bank(end) || price > left || Math.Max(Math.Abs(end.x - cx), Math.Abs(end.y - cy)) > radius) continue;
                if (Crossings.Exists(c => water.Any(tile => Array.IndexOf(c.Water, tile) >= 0))) continue;
                var site = map.GetTile(x - dy, y + dx);
                if (!Bank(site) || Occupied(site)) site = map.GetTile(x + dy, y - dx);
                if (!Bank(site) || Occupied(site)) continue;
                var anchor = map.buildings.addBuilding(plan.Support().id, site, pCheckForBuild: false);
                if (anchor == null) continue;
                double now = map.getCurWorldTime();
                Crossings.Add(new Crossing
                {
                    Recipe = plan.Key, Event = sign.Id, Founder = sign.Source.Owner, Anchor = anchor.id,
                    Site = site.tile_id, From = start.tile_id, To = end.tile_id, Water = water.ToArray(),
                    Born = now, Until = now + 12, Last = start.tile_id, Paid = price
                });
                sign.Grounded = true;
                return price;
            }
        }
        return 0;
    }

    /// <summary>成对变更底层与覆盖物，让引擎正常保存、标记地貌并刷新陆路连接。</summary>
    private static void Cover(WorldTile tile, TopTileType deck)
    {
        tile.setTileTypes(deck == null ? TileLibrary.shallow_waters : WorldboxGame.TileTypes.CrossingBase, deck);
        var chunks = World.world.map_chunk_manager;
        chunks.setDirty(tile.chunk);
        foreach (var adjacent in tile.chunk.neighbours_all) chunks.setDirty(adjacent, pRegions: false);
        PathNavigationGridService.MarkDirty(tile);
    }

    /// <summary>只撤下仍与本次写入完全一致且没有新建筑的格子。</summary>
    private static bool Owns(WorldTile t, CrossingPlan plan) =>
        t.main_type == WorldboxGame.TileTypes.CrossingBase && t.top_type == plan.Deck() && !t.hasBuilding();

    internal bool HasDeck(Crossing crossing, WorldTile tile) => Owns(tile, CrossingPlan.Find(crossing.Recipe));

    // 站定时导航格可能停在前一格。占桥和取物都按实际脚点，不能隔岸领取。
    private static WorldTile Foot(Actor actor) =>
        Toolbox.getTileAt(actor.current_position.x, actor.current_position.y);

    /// <summary>有人仍在桥上时保留承托。</summary>
    private static bool Occupied(WorldTile tile)
    {
        foreach (var actor in Finder.getUnitsFromChunk(tile, 0, 2))
            if (Foot(actor) == tile && !actor.isInsideSomething() && !ModClass.I.SubWorldManager.IsAway(actor))
                return true;
        return false;
    }

    /// <summary>建筑和生灵先从当前世界按编号回查。原位新房、重新填土和无关生灵不归本次回收。</summary>
    private void AdvanceCrossings(double now)
    {
        for (int i = Crossings.Count - 1; i >= 0; i--)
        {
            var c = Crossings[i];
            if (now < c.Next) continue;
            c.Next = now + .10;
            var plan = CrossingPlan.Find(c.Recipe);
            var anchor = Cell(c.Site).building;
            bool stands = anchor != null && anchor.id == c.Anchor && anchor.asset == plan.Support() && anchor.isAlive();
            if (!stands || now >= c.Until || !plan.Enabled() || !Cell(c.From).Type.ground || !Cell(c.To).Type.ground) c.Closed = true;
            for (int j = 0; j < c.Placed; j++) if (!Owns(Cell(c.Water[j]), plan)) c.Closed = true;
            // 一格一格长。没有真实支撑的中段不能越过去。
            while (!c.Closed && c.Placed < c.Water.Length && now >= c.Born + (c.Placed + 1) * .58)
            {
                var water = Cell(c.Water[c.Placed]);
                if (!Shallow(water))
                {
                    c.Closed = true;
                    break;
                }
                Cover(water, plan.Deck());
                c.Placed++;
            }
            if (!c.Closed && !c.Departed && c.Placed == c.Water.Length && now >= c.Born + c.Placed * .58 + 1)
            {
                c.Departed = true;
                var fly = World.world.units.createNewUnit(plan.Carrier().id, Cell(c.From), pSpawnWithItems:false, pAdultAge:true);
                if (fly != null)
                {
                    c.Messenger = fly.id;
                    fly.setName(plan.Carrier().name_locale.Localize());
                }
            }
            if (c.Departed && !c.Delivered) Deliver(c, plan, now);
            if (!c.Closed) continue;
            if (stands) anchor.removeBuildingFinal();
            // 退潮时先预留最后的落脚面。没有人占用后才从远岸逐格回收。
            if (c.End == 0) c.End = now;
            if (now - c.End < .38) continue;
            bool occupied = false;
            for (int j = 0; j < c.Placed; j++) occupied |= Occupied(Cell(c.Water[j]));
            if (occupied) continue;
            if (c.Placed > 0)
            {
                var tile = Cell(c.Water[--c.Placed]);
                // 表层被冲掉也要收走自己的底座。新铺的路或建筑保留，另填的地完全不动。
                if (tile.main_type == WorldboxGame.TileTypes.CrossingBase)
                {
                    if (!tile.hasBuilding() && (tile.top_type == null || tile.top_type == plan.Deck()))
                        Cover(tile, null);
                    else
                    {
                        tile.setTileTypes(TileLibrary.soil_low, tile.top_type == plan.Deck() ? null : tile.top_type);
                        PathNavigationGridService.MarkDirty(tile);
                    }
                }
            }
            if (c.Placed == 0 && (!c.Departed || c.Delivered)) Crossings.RemoveAt(i);
        }
    }

    /// <summary>只在同格交割。易手、死亡和栽种互斥，到期只撤还原来的使者。</summary>
    private void Deliver(Crossing c, CrossingPlan plan, double now)
    {
        var fly = World.world.units.get(c.Messenger);
        if (fly?.data?.id != c.Messenger || fly?.asset != plan.Carrier() || !fly.isAlive())
        {
            Drop(c);
            return;
        }
        var tile = fly.current_tile;
        if (tile == null || ModClass.I.SubWorldManager.IsAway(fly))
        {
            if (now >= c.Until) Drop(c);
            return;
        }
        tile = Foot(fly);
        c.Last = tile.tile_id;
        Actor claimant = null;
        // 新入场的静止单位可能还没有进入格子列表，使用本区真实单位和脚点复核。
        foreach (var a in Finder.getUnitsFromChunk(tile, 0, 2))
        {
            if (Foot(a) == tile && a != fly && a.id != c.Founder && a.asset != Actors.Plant && a.isAlive() &&
                !a.isInsideSomething() && !ModClass.I.SubWorldManager.IsAway(a) && a.TryReadExtend(out var e) &&
                e.HasCultisys<Xian>() && (claimant == null || a.id < claimant.id)) claimant = a;
        }
        if (claimant != null)
        {
            GiveSeed(claimant, plan, c.Batch);
            c.Recipient = claimant.id;
            c.Delivered = true;
        }
        else if (tile.tile_id == c.To && (fly.current_position - new Vector2(tile.x + .5f, tile.y + .5f)).sqrMagnitude < .17f && Bank(tile) && WorldWakanService.GetClean(tile) > 0 &&
                 PlantHarvest.TrySeed(tile, plan.Part, c.Batch, default, out c.Seedling))
        {
            c.Delivered = c.Planted = true;
        }
        else if (now >= c.Until || !plan.Enabled()) Drop(c);
        else if (tile.tile_id != c.To && !fly.is_moving && !fly.isInMagnet() && !fly.under_forces)
            fly.goTo(Cell(c.To));
        if (c.Delivered) fly.removeByMetamorphosis();
    }

    /// <summary>直接截取和掉在岸边后拾取使用同一批种实。</summary>
    private static void GiveSeed(Actor claimant, CrossingPlan plan, string origin)
    {
        var kind = PlantHarvest.Find(plan.Part);
        var lot = MaterialFacts.Harvest(kind.Shape, origin, plan.Part);
        lot.Structure |= MaterialStructure.Living | kind.Structure;
        var seed = SpecialItemUtils.StartBuild(kind.Shape, SimulationTime.Now, claimant.getName(), 100)
            .AddTag<TagIngredient>().AddComponent(lot).AddComponent(ItemLevel.FromValue(18))
            .AddComponent(new EntityName(plan.CargoName.Localize())).Build();
        IngredientColorService.Apply(seed);
        claimant.GetExtend().AddSpecialItem(seed);
    }

    /// <summary>失去运送者后，唯一一份种子就地交给已有采集系统。</summary>
    private void Drop(Crossing c)
    {
        c.Delivered = true;
        var at = Cell(c.Last);
        if (!Bank(at)) at = Cell(c.From);
        if (!Bank(at)) return;
        var lot = SeedTreasure(at, Prize.Fruit, 1, unchecked((int)c.Event));
        if (lot == null) return;
        lot.Left = 1;
        lot.Ripe = true;
        lot.SeedRecipe = c.Recipe;
        lot.SourceBatch = c.Batch;
        lot.Stored = 0;
    }

    private void ValidateCrossings()
    {
        if (Crossings == null || Crossings.Count > MaxSites) throw new InvalidDataException("渡口数量无效");
        int count = MapBox.width * MapBox.height;
        bool Invalid(int n) => n < 0 || n >= count;
        var seen = new HashSet<long>();
        var occupied = new HashSet<int>();
        foreach (var c in Crossings)
            if (c == null || c.Anchor <= 0 || c.Event <= 0 || !seen.Add(c.Event) || !double.IsFinite(c.End) || CrossingPlan.Find(c.Recipe) == null || !double.IsFinite(c.Until + c.Born + c.Next) ||
                Invalid(c.Site) || Invalid(c.From) || Invalid(c.To) || Invalid(c.Last) || c.Water == null ||
                c.Water.Length is < 1 or > MaxLength || c.Placed < 0 || c.Placed > c.Water.Length || c.Water.Any(n => Invalid(n) || !occupied.Add(n)))
                throw new InvalidDataException("渡口归属或位置无效");
    }

    /// <summary>恢复完成后只刷新已存在的桥面，绝不补建或重复出生。</summary>
    private void RestoreCrossings()
    {
        foreach (var c in Crossings)
        {
            c.Next = 0;
            for (int j = 0; j < c.Placed; j++)
                PathNavigationGridService.MarkDirty(Cell(c.Water[j]));
        }
    }
}
