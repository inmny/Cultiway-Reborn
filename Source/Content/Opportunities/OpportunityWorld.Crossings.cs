using Friflo.Engine.ECS;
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
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.Persistence;
using Newtonsoft.Json.Linq;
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
        internal Func<BuildingAsset> Support, Bloom;
        internal Func<TopTileType> Deck;
        internal Func<ActorAsset> Carrier;

        private static readonly CrossingPlan[] plans =
        [
            new()
            {
                Key = "lotus", Part = "lotus.bloom", CargoName = "Cultiway.Crossing.Seed",
                Qualifies = PracticeShares.CanReform,
                Enabled = () => WorldInfluence.Allows(WorldImpact.Energy | WorldImpact.Surface | WorldImpact.Wet),
                Support = () => Buildings.LotusAltar, Bloom = () => Buildings.SpiritBloom, Deck = () => TopTileTypes.LotusLeaf, Carrier = () => Actors.SeedFly
            }
        ];

        internal static string Select(ActorExtend owner, PracticeLine path)
        {
            if (path != PracticeLine.Blood) return null;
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
        public long Space, Event, Founder, Anchor, Messenger, Recipient;
        public int Site, From, To, Placed, Last;
        public int[] Water;
        public double Born, Until, Next, End;
        public float Paid;
        public long Seedling;
        /// <summary>两掌稳住的堤基、连续工时、出资城市和已经转交的石面。</summary>
        public int Banks, Paved;
        public long Hand, Town, Cause;
        public double Working;
        public bool Closed, Departed, Delivered, Planted;
        [JsonIgnore] internal string Batch => Space == 0 ? $"{MapBox.current_world_seed_id}/rise/{Event}" : $"{MapBox.current_world_seed_id}/{Space}/rise/{Event}";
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

    /// <summary>领取已移交的灵物。只有实际加入行囊，本地任务才会消耗采集点。</summary>
    internal static bool ReceiveOffering(Actor claimant, string recipe, string origin)
    {
        var plan = CrossingPlan.Find(recipe);
        if (plan == null || string.IsNullOrEmpty(origin)) return false;
        GiveSeed(claimant, plan, origin);
        return true;
    }

    /// <summary>包含等待最后一人离桥的渡口。场地之间不争同一片水，但共用全档限额。</summary>
    public List<Crossing> Crossings = new();
    private const int MaxSites = 4, MaxTotal = 32, MaxLength = 5;
    private const byte WaterCell = 1, BankCell = 2;
    private static readonly (int X, int Y)[] directions = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    internal static bool HasDeck(OmenSpace ground, Crossing c, int tile) =>
        ground.Deck(tile, CrossingPlan.Find(c.Recipe).Deck());

    internal static bool HasAnchor(OmenSpace ground, Crossing c) =>
        ground.Standing(c.Site, c.Anchor, CrossingPlan.Find(c.Recipe).Support().id);

    /// <summary>纯数值逐行寻岸。每个方向独占一个结果，工作线程不接触地图、人物或资产。</summary>
    private static byte[] MeasureBanks(byte[] cells, int size, int workers)
    {
        var lengths = new byte[cells.Length * 4];
        void Measure(int lane)
        {
            for (int y = lane; y < size; y += workers)
            for (int x = 0; x < size; x++)
            {
                int start = y * size + x;
                if (cells[start] != BankCell) continue;
                for (int k = 0; k < directions.Length; k++)
                {
                    var (dx, dy) = directions[k];
                    for (int n = 1; n <= MaxLength + 1; n++)
                    {
                        int u = x + dx * n, v = y + dy * n;
                        if ((uint)u >= size || (uint)v >= size) break;
                        byte cell = cells[v * size + u];
                        if (cell == WaterCell) continue;
                        if (cell == BankCell && n > 1) lengths[start * 4 + k] = (byte)(n - 1);
                        break;
                    }
                }
            }
        }
        if (workers > 1) SimulationWorkerPool.Instance.RunIndexed(0, workers, Measure);
        else Measure(0);
        return lengths;
    }

    /// <summary>按原址取有限地貌，排除已经许出的岸和水。结果按近远复核，只为成功建立的支点付费。</summary>
    private float Establish(Sign sign, float left, SubWorldRuntime room = null, float rate = 1)
    {
        var plan = CrossingPlan.Find(sign.Settlement);
        var land = new OmenSpace(room);
        if (plan == null || !plan.Enabled() || land.Id != sign.Source.Space || land.Closing || left < rate) return 0;
        int cx = (int)sign.Source.X, cy = (int)sign.Source.Y;
        int radius = Math.Min(8, (int)sign.Field.Radius);
        int size = radius * 2 + 1;
        var cells = new byte[size * size];
        var held = new HashSet<int>();
        foreach (var c in Crossings)
        {
            if (c.Space != land.Id) continue;
            if (c.Event == sign.Id) return 0;
            held.Add(c.Site);
            held.Add(c.From);
            held.Add(c.To);
            held.UnionWith(c.Water);
        }
        foreach (var d in Domains)
        {
            if (d.Space != land.Id) continue;
            held.Add(d.From);
            held.Add(d.To);
            foreach (var p in d.Parts) if (!p.Gone) held.Add(p.Cell);
        }
        foreach (var signAt in Signs)
            if (signAt.Source.Space == land.Id && signAt.Body != null)
                foreach (var p in signAt.Body.Pins) if (!p.Gone) held.Add(p.Cell);
        for (int i = 0; i < cells.Length; i++)
        {
            int index = land.At(cx - radius + i % size, cy - radius + i / size);
            if (!held.Contains(index)) cells[i] = land.Ground(index);
        }
        var lengths = MeasureBanks(cells, size, size >= 13 && !SimulationWorkerPool.Instance.Busy ? 4 : 1);
        for (int r = 0; r <= radius; r++)
        for (int y = cy - r; y <= cy + r; y++)
        for (int x = cx - r; x <= cx + r; x++)
        {
            if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != r) continue;
            int offset = (y - cy + radius) * size + x - cx + radius;
            for (int k = 0; k < directions.Length; k++)
            {
                int length = lengths[offset * 4 + k];
                float price = (.75f + .25f * length) * rate;
                if (length == 0 || price > left || sign.Source.Level == 1 && length > 1) continue;
                var (dx, dy) = directions[k];
                int start = land.At(x, y), end = land.At(x + dx * (length + 1), y + dy * (length + 1));
                if (land.Ground(start) != BankCell || land.Ground(end) != BankCell) continue;
                var water = new int[length];
                for (int n = 1; n <= length; n++) water[n - 1] = land.At(x + dx * n, y + dy * n);
                if (water.Any(index => land.Ground(index) != WaterCell)) continue;
                for (int side = 1; side >= -1; side -= 2)
                {
                    int site = land.At(x - side * dy, y + side * dx);
                    if (held.Contains(site) || land.Ground(site) != BankCell || land.Occupied(site)) continue;
                    long anchor = land.Raise(site, plan.Support().id);
                    if (anchor <= 0) continue;
                    double now = land.Time;
                    Crossings.Add(new Crossing
                    {
                        Space = land.Id, Recipe = plan.Key, Event = sign.Id, Founder = sign.Source.Owner, Anchor = anchor,
                        Site = site, From = start, To = end, Water = water,
                        Born = now, Until = now + 12, Last = start, Paid = price, Cause = sign.FactId
                    });
                    sign.Grounded = true;
                    return price;
                }
            }
        }
        return 0;
    }

    /// <summary>按所属时钟检查支点、长叶、出发、交割和安全退场。镜头和原主的去向不参与计时。</summary>
    private void AdvanceCrossings(OmenSpace land, double now)
    {
        bool changed = false;
        for (int i = Crossings.Count - 1; i >= 0; i--)
        {
            var c = Crossings[i];
            if (c.Space != land.Id || now < c.Next) continue;
            c.Next = now + .10;
            var plan = CrossingPlan.Find(c.Recipe);
            var deck = plan.Deck();
            bool stands = HasAnchor(land, c);
            if (!stands || now >= c.Until || land.Closing || !plan.Enabled() ||
                !land.Landing(c.From) || !land.Landing(c.To)) c.Closed = true;
            for (int j = 0; j < c.Placed; j++)
                if (j < c.Paved ? !land.Paved(c.Water[j]) : !land.Deck(c.Water[j], deck)) c.Closed = true;
            while (!c.Closed && c.Placed < c.Water.Length && now >= c.Born + (c.Placed + 1) * .58)
            {
                int water = c.Water[c.Placed];
                if (land.Ground(water) != WaterCell)
                {
                    c.Closed = true;
                    break;
                }
                land.Write(water, WorldboxGame.TileTypes.CrossingBase, deck);
                changed = true;
                c.Placed++;
            }
            if (!c.Closed && !c.Departed && c.Placed == c.Water.Length && now >= c.Born + c.Placed * .58 + 1)
            {
                if (changed) land.Publish();
                changed = false;
                c.Departed = true;
                c.Messenger = land.Spawn(c, plan.Carrier());
            }
            if (c.Departed && !c.Delivered) Deliver(land, c, plan, now);
            if (!c.Closed && c.Placed == c.Water.Length && c.Paved < c.Placed)
                changed |= Improve(c, land, now);
            if (!c.Closed) continue;
            if (stands && c.Paved < c.Water.Length) land.Lower(c.Site);
            if (c.End == 0) c.End = now;
            if (now - c.End < .38) continue;
            bool occupied = false;
            for (int j = c.Paved; j < c.Placed && !occupied; j++)
                occupied = land.Occupied(c.Water[j]);
            if (occupied) continue;
            if (c.Placed > c.Paved)
            {
                land.Release(c.Water[--c.Placed], deck);
                changed = true;
            }
            if (c.Placed == c.Paved && (!c.Departed || c.Delivered)) Crossings.RemoveAt(i);
        }
        if (changed) land.Publish();
    }

    /// <summary>实物只有一次交付。先按真实脚点查人，再尝试播种，任务失败则交给当地采集系统。</summary>
    private void Deliver(OmenSpace land, Crossing c, CrossingPlan plan, double now)
    {
        bool alive = land.Locate(c, out var foot);
        if (alive) c.Last = land.At(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y));
        if (!alive || now >= c.Until || !plan.Enabled() || land.Closing)
        {
            c.Delivered = true;
            if (!land.Leave(this, c, c.Last, false)) land.Leave(this, c, c.From, false);
        }
        else if (land.Claimant(c) is { } claimant)
        {
            GiveSeed(claimant, plan, c.Batch);
            c.Recipient = claimant.id;
            c.Delivered = true;
        }
        else if (c.Last == c.To && (foot - land.Center(c.To)).sqrMagnitude < .17f && land.Leave(this, c, c.To, true))
            c.Delivered = c.Planted = true;
        else if (c.Last != c.To) land.Travel(c);
        if (alive && c.Delivered) land.Retire(c);
    }

    /// <summary>旧版渡口只可能位于主图，历史在途异象没有配方时绝不追补。</summary>
    private sealed class LocalOwnership : ISaveMigration
    {
        public int FromVersion => 1;
        public JObject Apply(JObject data)
        {
            if (data["Crossings"] is JArray sites)
                foreach (var site in sites) site["Space"] = 0;
            return data;
        }
    }

    private void ValidateCrossings()
    {
        if (Crossings == null || Crossings.Count > MaxTotal) throw new InvalidDataException("渡口数量无效");
        var seen = new HashSet<long>();
        var occupied = new HashSet<(long, int)>();
        foreach (var c in Crossings)
        {
            if (c == null || c.Space < 0 || c.Anchor <= 0 || c.Event <= 0 || !seen.Add(c.Event) ||
                !double.IsFinite(c.End + c.Until + c.Born + c.Next) || c.Until < c.Born || !float.IsFinite(c.Paid) ||
                c.Paid < 0 || c.Planted && (!c.Delivered || c.Recipient != 0) || c.Recipient != 0 && !c.Delivered ||
                c.Paved < 0 || c.Paved > c.Placed || !double.IsFinite(c.Working) || c.Banks is < 0 or > 3 ||
                c.Water == null || c.Water.Length is < 1 or > MaxLength || c.Placed < 0 || c.Placed > c.Water.Length ||
                c.Water.Any(n => n < 0 || !occupied.Add((c.Space, n))))
                throw new InvalidDataException("渡口归属或位置无效");
        }
    }

    /// <summary>世界、地面与居民全部还原后只重连现有编号，失去支点后不补建。</summary>
    private void RestoreCrossings()
    {
        var manager = ModClass.I.SubWorldManager;
        for (int i = Crossings.Count - 1; i >= 0; i--)
        {
            var c = Crossings[i];
            SubWorldRuntime room = null;
            bool found = c.Space == 0 || manager.TryGet(c.Space, out room);
            var land = new OmenSpace(room);
            bool Invalid(int index) => (uint)index >= land.Width * land.Height;
            if (!found || CrossingPlan.Find(c.Recipe) == null || Invalid(c.Site) || Invalid(c.From) ||
                Invalid(c.To) || Invalid(c.Last) || c.Water.Any(Invalid))
            {
                ModClass.I.WorldSaves.LastReport.Skip("天地机缘", c.Recipe, "渡口场地或配方已失效");
                Crossings.RemoveAt(i);
                continue;
            }
            if (!HasAnchor(land, c)) c.Closed = true;
            else room?.Temporary.Add((int)c.Anchor);
            if (room == null)
                for (int j = 0; j < c.Placed; j++)
                    PathNavigationGridService.MarkDirty(World.world.tiles_list[c.Water[j]]);
        }
    }
}
