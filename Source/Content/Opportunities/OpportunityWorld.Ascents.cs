using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Crafting;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>主件、排列和落地职责分别组合。等级只在受理时查一次表。</summary>
    internal enum Emblem { Plinth, Core, Infant, Spirit, Shard, Eye, Orb, Star, Crown, Buckler, Helm, Flag, Keep, Wing, Warrior, Paw, Fang, Moon, Mask }
    internal enum FormationShape { Spiral, Polygon, Rank, Pulse }
    internal enum Service { Quarry, Passage, Fortify, Hatch, Array }

    /// <summary>顺序即目标境界。辉光的轮廓、层数、实物跨度与可用次数可以独立搭配。</summary>
    internal sealed class Ascent(Emblem crest, int rays, int layers, int reach, int uses)
    {
        internal readonly Emblem Crest = crest;
        internal readonly int Rays = rays, Layers = layers, Reach = reach, Uses = uses;
        internal FormationShape Pattern;
        internal Service Duty;
        internal Func<BuildingAsset> Root;
        internal WorldImpact Permission;
        /// <summary>附着在仙道境界上的阵势，普通四系无需额外场地数据。</summary>
        internal Rite Array;
        internal float Cost => .52f + .08f * Reach + .06f * Uses;
        internal double Life => 8 + Layers + Reach * .6;
        internal bool Allowed => WorldInfluence.Allows(Permission | WorldImpact.Surface | WorldImpact.Energy);

        private static Ascent[] Line(FormationShape shape, Service job, Func<BuildingAsset> support, WorldImpact need,
            params Ascent[] levels)
        {
            foreach (var item in levels)
            {
                item.Pattern = shape; item.Duty = job; item.Root = support; item.Permission = need;
            }
            return levels;
        }

        private static readonly Ascent[] immortal = Line(FormationShape.Spiral, Service.Quarry, () => Buildings.SkyStele, WorldImpact.Minerals,
            new(Emblem.Plinth, 3, 1, 1, 1), new(Emblem.Core, 5, 2, 2, 2),
            new(Emblem.Infant, 7, 2, 3, 3), new(Emblem.Spirit, 9, 3, 4, 4));
        private static readonly Ascent[] arcane = Line(FormationShape.Polygon, Service.Passage, () => Buildings.SkyPylon, 0,
            new(Emblem.Shard, 3, 1, 2, 1), new(Emblem.Shard, 4, 1, 3, 1), new(Emblem.Eye, 5, 1, 4, 1),
            new(Emblem.Eye, 6, 2, 4, 2), new(Emblem.Orb, 5, 2, 5, 2), new(Emblem.Star, 6, 2, 6, 3),
            new(Emblem.Star, 7, 3, 6, 4), new(Emblem.Crown, 8, 3, 7, 4), new(Emblem.Crown, 9, 4, 8, 5));
        private static readonly Ascent[] martial = Line(FormationShape.Rank, Service.Fortify, () => Buildings.WarStandard, 0,
            new(Emblem.Buckler, 2, 1, 1, 0), new(Emblem.Helm, 3, 1, 1, 1), new(Emblem.Flag, 3, 1, 2, 1),
            new(Emblem.Flag, 4, 2, 3, 1), new(Emblem.Keep, 5, 2, 3, 2), new(Emblem.Keep, 6, 3, 4, 2),
            new(Emblem.Wing, 7, 2, 5, 2), new(Emblem.Wing, 8, 3, 5, 3), new(Emblem.Warrior, 9, 4, 6, 3));
        private static readonly Ascent[] wild = Line(FormationShape.Pulse, Service.Hatch, () => Buildings.SpiritDen, 0,
            new(Emblem.Paw, 3, 1, 1, 1), new(Emblem.Fang, 5, 2, 2, 1),
            new(Emblem.Moon, 7, 2, 2, 2), new(Emblem.Mask, 9, 3, 3, 2));

        internal static Ascent Find(string path, int level, PracticeLine school = PracticeLine.None)
        {
            if (path == Cultisyses.Xian.id && level is >= 1 and <= 4 && Rite.Forms.TryGetValue(school, out var row))
                return row[level - 1].Array.Shape == Layout.Banks ? null : row[level - 1];
            var line = path == Cultisyses.Xian.id ? immortal : path == Cultisyses.Magic.id ? arcane :
                path == Cultisyses.Knight.id ? martial : path == Cultisyses.Yao.id ? wild : null;
            return line != null && level > 0 && level <= line.Length ? line[level - 1] : null;
        }
    }

    /// <summary>支点、组成它的单格建筑和受托地面。后写入的地表与重建的房屋不归原主。</summary>
    internal sealed class Footing
    {
        public int Cell;
        [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)] public int Slot;
        public long Building;
        public string Asset, Floor, Before, Overlay;
        public bool Gone;
        public long Worker;
        public double Since;
    }

    /// <summary>按世界与事件编号持有。存档只记录本次长出的实物和已经发生的交割。</summary>
    internal sealed class Domain
    {
        public long Space, Event, Founder;
        public int Level, From, To, Progress, Used;
        public string System;
        /// <summary>存下阵势和实物进度，旧档不改变原来的场地类型。</summary>
        [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
        public PracticeLine Path;
        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
        public ArrayState Array;
        public double Born, Next, Until, Action;
        public float Paid;
        public bool Closed;
        public List<Footing> Parts = new();
        public List<long> People = new();
        [Newtonsoft.Json.JsonIgnore] internal Ascent Plan => Ascent.Find(System, Level, Path);
    }

    public List<Domain> Domains = new();

    /// <summary>渡口和其他布置共用一份场地限额。仍在撤离的实物保留原位置。</summary>
    private bool Reserved(long id, int tile) =>
        Crossings.Exists(c => c.Space == id && (c.Site == tile || c.From == tile || c.To == tile || Array.IndexOf(c.Water, tile) >= 0)) ||
        Signs.Exists(s => s.Source.Space == id && s.Body != null && s.Body.Pins.Exists(p => !p.Gone && p.Cell == tile)) ||
        Domains.Exists(d => d.Space == id && (d.From == tile || d.To == tile || d.Parts.Exists(p => !p.Gone && p.Cell == tile)));

    private bool Full(long id) => Crossings.Count + Domains.Count >= MaxTotal ||
        Crossings.Count(c => c.Space == id) + Domains.Count(d => d.Space == id) >= MaxSites;

    /// <summary>确认完整落点后才建造。通道两端同时成立，失败不扣灵气。各场地只花自己的结余。</summary>
    private float Settle(Sign sign, float left, SubWorldRuntime room = null, float rate = 1)
    {
        if (Full(sign.Source.Space)) return 0;
        if (sign.Settlement != null) return Establish(sign, left, room, rate);
        var src = sign.Source;
        var plan = Ascent.Find(src.SystemId, src.Level, src.Path);
        var land = new OmenSpace(room);
        if (plan == null || !plan.Allowed || left < plan.Cost * rate || land.Closing || land.Id != src.Space ||
            sign.Grounded || Domains.Exists(d => d.Event == sign.Id)) return 0;
        int x = (int)src.X, y = (int)src.Y;
        bool Free(int tile) => land.Ground(tile) == BankCell && !Reserved(land.Id, tile) && !land.Occupied(tile);
        for (int r = 0; r <= 3; r++)
        for (int dy = -r; dy <= r; dy++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
            int a = x + dx, b = y + dy;
            int start = land.At(a + 1, b);
            int end = plan.Duty == Service.Passage ? land.At(a + 1 - plan.Reach, b) : start;
            int root = land.At(a + 1, b + 1);
            int other = land.At(a + 1 - plan.Reach, b + 1);
            if (!Free(root) || !Free(start) || !Free(end) || plan.Duty == Service.Passage && !Free(other)) continue;
            var d = new Domain
            {
                Space = land.Id, Event = sign.Id, System = src.SystemId, Path = src.Path, Founder = src.Owner, Level = src.Level,
                Born = land.Time, Until = land.Time + plan.Life, From = start, To = end,
                Paid = plan.Cost * rate, Action = land.Time + .65
            };
            if (!Build(land, d, root, plan.Root(), null)) continue;
            if (plan.Array != null) d.Array = new ArrayState();
            if (plan.Duty == Service.Passage && !Build(land, d, other, plan.Root(), null))
            {
                Remove(land, d.Parts[0]);
                continue;
            }
            sign.Grounded = true;
            Domains.Add(d);
            return d.Paid;
        }
        return 0;
    }

    private static bool Build(OmenSpace land, Domain d, int cell, BuildingAsset asset, TopTileType top) =>
        Install(land, d.Parts, cell, asset, top);

    /// <summary>阵位、法相共用建造、受损与原址复核。</summary>
    private static bool Install(OmenSpace land, List<Footing> parts, int cell, BuildingAsset asset, TopTileType top)
    {
        if (land.Ground(cell) != BankCell || land.Occupied(cell)) return false;
        var p = new Footing { Cell = cell, Asset = asset?.id, Floor = land.Base(cell).id, Before = land.Top(cell)?.id, Overlay = top?.id };
        if (asset != null)
        {
            p.Building = land.Raise(cell, asset.id);
            if (p.Building <= 0) return false;
        }
        if (top != null) land.Write(cell, land.Base(cell), top);
        parts.Add(p);
        return true;
    }

    /// <summary>只删除同一编号和资产，表层被改写后不恢复旧地貌。</summary>
    private static void Remove(OmenSpace land, Footing p)
    {
        if (p.Gone) return;
        p.Gone = true;
        if (p.Building > 0 && land.Standing(p.Cell, p.Building, p.Asset)) land.Lower(p.Cell);
        if (p.Overlay != null && land.Base(p.Cell).id == p.Floor && land.Top(p.Cell)?.id == p.Overlay)
            land.Write(p.Cell, land.Base(p.Cell), p.Before == null ? null : AssetManager.top_tiles.get(p.Before));
    }

    /// <summary>更新顺序为核对旧物、形成后继、真实接触、释放归属。取走和出生的对象永不随场地删除。</summary>
    private void AdvanceDomains(OmenSpace land, double now)
    {
        if (Domains.Count == 0) return;
        bool changed = false;
        for (int i = Domains.Count - 1; i >= 0; i--)
        {
            var d = Domains[i];
            if (d.Space != land.Id || now < d.Next) continue;
            d.Next = now + .10;
            var plan = d.Plan;
            foreach (var p in d.Parts)
            {
                if (p.Gone) continue;
                if (p.Building > 0 && !land.Standing(p.Cell, p.Building, p.Asset) ||
                    p.Overlay != null && (land.Top(p.Cell)?.id != p.Overlay || land.Base(p.Cell).id != p.Floor))
                {
                    Remove(land, p);
                    changed = true;
                }
            }
            if (now >= d.Until || land.Closing || !plan.Allowed || d.Parts[0].Gone ||
                plan.Duty == Service.Passage && d.Parts[1].Gone) d.Closed = true;
            if (!d.Closed)
            {
                if (now >= d.Action)
                {
                    d.Action = now + .55;
                    changed |= plan.Array == null ? Extend(land, d) : GrowArray(land, d, plan.Array);
                }
                if (plan.Array == null) Interact(land, d, now);
                else Pulse(land, d, plan.Array, now);
            }
            if (!d.Closed) continue;
            if (d.Array != null) Disperse(land, d);
            foreach (var p in d.Parts) Remove(land, p);
            Domains.RemoveAt(i);
            changed = true;
        }
        if (changed) land.Publish();
    }

    /// <summary>每拍只推进一个位置。墙、矿簇和石阶均以实际可用的地面为限。</summary>
    private bool Extend(OmenSpace land, Domain d)
    {
        var plan = d.Plan;
        if (plan.Duty == Service.Passage || d.Progress >= plan.Reach) return false;
        int n = d.Progress++;
        int x = d.From % land.Width, y = d.From / land.Width;
        int step = n % 2 == 0 ? n / 2 : -(n + 1) / 2;
        if (plan.Duty == Service.Hatch)
        {
            if (n >= plan.Uses) return false;
            int spot = land.At(x + plan.Reach - n, y);
            if (!Reserved(d.Space, spot) && land.Ground(spot) == BankCell && !land.Occupied(spot))
            {
                long child = land.Birth(spot);
                if (child > 0) { d.People.Add(child); d.Used++; }
            }
            return false;
        }
        if (plan.Duty == Service.Fortify)
        {
            int post = land.At(x + 1, y + step);
            return !Reserved(d.Space, post) && Build(land, d, post, Buildings.ShieldWall, TopTileTypes.OathStone);
        }
        int stair = land.At(x + 1 + n, y);
        if (!Reserved(d.Space, stair)) Build(land, d, stair, null, TopTileTypes.JadeStep);
        int gem = land.At(x + 1 + n, y + 1);
        if (n + 1 < plan.Uses && !Reserved(d.Space, gem)) Build(land, d, gem, Buildings.OreTooth, null);
        return true;
    }

    /// <summary>按同场实际脚点稳定选择使用者。采矿须连续停留，穿门一次只接一人，响应军旗不打断战斗。</summary>
    private void Interact(OmenSpace land, Domain d, double now)
    {
        var plan = d.Plan;
        if (plan.Duty == Service.Quarry)
        {
            foreach (var p in d.Parts)
            {
                if (p.Gone || p.Building == 0) continue;
                Actor miner = land.User(p.Cell, 1, d.Founder);
                if (miner == null || p.Worker != miner.id)
                {
                    p.Worker = miner?.id ?? 0;
                    p.Since = now;
                }
                else if (now - p.Since >= 1.1)
                {
                    var stone = NaturalForm.Create(true, d.Level % 5, 1, 1, 1, d.Level % 5, (int)(d.Event & 15));
                    MineralDeposits.Give(miner, stone, $"{MapBox.current_world_seed_id}/{d.Space}/rise/{d.Event}/{p.Cell}");
                    d.Used++;
                    Remove(land, p);
                    if (p == d.Parts[0]) { d.Closed = true; break; }
                }
            }
        }
        else if (plan.Duty == Service.Passage && d.Used < plan.Uses)
        {
            if (land.Ground(d.From) != BankCell || land.Ground(d.To) != BankCell) { d.Closed = true; return; }
            var traveller = land.User(d.From, 0, d.Founder);
            if (traveller != null && !land.Occupied(d.To) && !d.People.Contains(traveller.id) &&
                land.Transfer(traveller, d.From, d.To))
            {
                d.People.Add(traveller.id);
                d.Used++;
                if (d.Used == plan.Uses) d.Closed = true;
            }
        }
        else if (plan.Duty == Service.Fortify && d.Used < plan.Uses && now >= d.Born + 1)
        {
            var leader = World.world.units.get(d.Founder);
            if (leader?.data?.id != d.Founder || !leader.isAlive()) return;
            var ally = land.User(d.From, 5, d.Founder, d.People, leader);
            if (ally != null && land.CallTo(ally, d.From)) { d.People.Add(ally.id); d.Used++; }
        }
        else if (plan.Duty == Service.Hatch && d.Space == 0)
        {
            foreach (long id in d.People)
            {
                var young = World.world.units.get(id);
                if (young?.data?.id != id || !young.isAlive() || SpiritBond.Bound(young) ||
                    ModClass.I.SubWorldManager.IsAway(young) || young.current_tile == null) continue;
                var keeper = land.User(young.current_tile.tile_id, 2, d.Founder);
                if (keeper != null) SpiritBond.Foster(keeper, young);
            }
        }
    }

    private void ValidateDomains()
    {
        if (Domains == null || Domains.Count + Crossings.Count > MaxTotal) throw new InvalidDataException("实物场地超额");
        var seen = new HashSet<long>(Crossings.Select(c => c.Event));
        foreach (var d in Domains)
            if (d == null || d.Space < 0 || d.Event <= 0 || !seen.Add(d.Event) || d.Plan == null ||
                !double.IsFinite(d.Born + d.Next + d.Until + d.Action) || d.Until < d.Born ||
                (d.Plan.Array == null) != (d.Array == null) || d.Array != null && !d.Array.Valid(d.Plan) ||
                d.Parts == null || d.Parts.Count is < 1 or > 12 || d.People == null || d.People.Count > d.Plan.Uses ||
                d.Parts.Any(p => p == null || p.Cell < 0 || p.Building < 0 || !double.IsFinite(p.Since)) ||
                d.Plan.Duty == Service.Passage && d.Parts.Count != 2)
                throw new InvalidDataException("实物归属无效");
    }

    private void RestoreDomains()
    {
        for (int i = Domains.Count - 1; i >= 0; i--)
        {
            var d = Domains[i];
            SubWorldRuntime room = null;
            bool valid = d.Space == 0 || ModClass.I.SubWorldManager.TryGet(d.Space, out room);
            var land = new OmenSpace(room);
            bool Outside(int cell) => (uint)cell >= land.Width * land.Height;
            if (!valid || Outside(d.From) || Outside(d.To) || d.Parts.Any(p => Outside(p.Cell)))
            {
                Domains.RemoveAt(i);
                ModClass.I.WorldSaves.LastReport.Skip("天地机缘", d.System, "实物场地已失效");
                continue;
            }
            foreach (var p in d.Parts)
                if (!p.Gone && p.Building > 0 && land.Standing(p.Cell, p.Building, p.Asset))
                    room?.Temporary.Add((int)p.Building);
        }
    }
}
