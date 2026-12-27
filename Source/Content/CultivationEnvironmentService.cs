using System;
using System.Collections.Generic;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Pathfinding;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>为环境修炼寻找并评分附近可达的修炼地点。</summary>
public static class CultivationEnvironmentService
{
    /// <summary>环境修炼不会驱使角色进行远距离朝圣的最大搜索半径。</summary>
    public const int SearchRadius = 20;

    /// <summary>只在日常任务开始时比较周边有限地点，住宅有小幅优先权。</summary>
    internal static WorldTile ResolveMeditationSite(ActorExtend actor, WorldTile home)
    {
        if (!actor.HasCultisys<Components.Xian>()) return home;
        return Choose(actor,home,null,false,out _);
    }

    /// <summary>正式择地的单次调查。创法和比较多本书也可以对同一份调查提问。</summary>
    private static WorldTile Choose(ActorExtend actor, WorldTile home, CultivationEnvironmentRule rule,
        bool survey, out float quality, CultibookAsset candidate = null)
    {
        using var batch = Survey.Open(actor, home);
        return batch.Choose(rule, survey, out quality, candidate);
    }

    /// <summary>只服务于当前世界线程的一次只读决策。归还时清掉人物、地块和通行资料。</summary>
    internal sealed class Survey : IDisposable
    {
        /// <summary>只留一份空缓冲，嵌套调用各自借用。</summary>
        [ThreadStatic] private static Survey spare;
        private readonly HashSet<int> seen = new();
        private readonly PortalAwarePathGenerator.EntryTest[] access = new PortalAwarePathGenerator.EntryTest[8];
        private Point[] points = new Point[96];
        private int count, ordinary, residence, excluded;
        private readonly List<(CultivationResourceAsset Source, WorldTile Tile)> peaks = new();
        private readonly Dictionary<CultivationResourceAsset, (int Start, int End)> extra = new();
        private int common;
        private bool extended;
        /// <summary>本次已评价的版本。修改人物或库存后必须关闭此次调查。</summary>
        private readonly Dictionary<CultibookAsset, float> fits = new();
        /// <summary>本次决策中原地基础吐纳的对照值。</summary>
        private PracticeQuote? original;
        /// <summary>同一次决策内共用停留时长和修行条件，跨事务重新建立。</summary>
        private float duration;
        private PathSupport? support;
        internal PathSupport SupportOfOwner => support ??= new PathSupport(Owner);

        /// <summary>非本地角色不借用主图地块。</summary>
        internal static Survey For(ActorExtend actor) =>
            actor?.Base?.current_tile != null && actor.HasCultisys<Components.Xian>() &&
            ModClass.I.SubWorldManager?.IsAway(actor.Base) != true ? Open(actor, actor.Base.current_tile) : null;

        /// <summary>只比较本书本身与原地基础吐纳。重复查阅不会重新遍历地块。</summary>
        internal float Fit(CultibookAsset book)
        {
            if (book == null) return 0;
            if (fits.TryGetValue(book, out float cached)) return cached;
            var method = book.GetCultivateMethod();
            if (method?.CanCultivate?.Invoke(Owner) == false) return -.5f;
            float basic = (original ??= PracticeQuote.At(Owner, home, null, Radius, false)).Score;
            Choose(method?.EnvironmentRule, false, out float projected, book);
            float value = Math.Clamp((projected - basic) / Math.Max(1, basic) +
                PracticeQuote.Opportunity(Owner, method), -.5f, 1);
            fits.Add(book, value);
            return value;
        }

        private WorldTile home;
        private PopulationRegister.TripEstimate trip;
        internal ActorExtend Owner { get; private set; }
        internal GrowthOutlook Outlook { get; private set; }
        internal int Radius { get; private set; }

        /// <summary>通行结果按三项移动许可位分开。地形和敌我仍按当次用途检查。</summary>
        private struct Point
        {
            internal WorldTile Tile;
            internal float Days;
            internal int Checked, Allowed;
            /// <summary>移动、危险及露天许可形成五位索引，不同规则只复用同类通行检查。</summary>
            internal uint Examined, Usable;
            internal byte Outside;
            internal PracticeQuote.Supply Supply;
        }

        /// <summary>不提前探察周边。没有候选书或无须出行时不会访问地区目录。</summary>
        internal static Survey Open(ActorExtend owner, WorldTile center)
        {
            var batch = spare ?? new Survey();
            spare = null;
            batch.Owner = owner;
            batch.home = center;
            batch.trip = new PopulationRegister.TripEstimate(owner.Base);
            batch.residence = owner.sect?.data.ResidenceTileID ?? -1;
            batch.Radius = CultivationField.Radius(owner);
            batch.Outlook = GrowthOutlook.Read(owner);
            batch.duration = owner.HasCultisys<Components.Xian>() ? PracticeQuote.Duration(owner, batch.Outlook) : 30;
            batch.excluded = WorkClock.Blocked(owner.Base, typeof(TrainingPlan), out int failed) == WorkClock.Hold.Route ? failed : -1;
            return batch;
        }

        /// <summary>相同地块只入列一次，保留原先的先后顺序。</summary>
        private void Add(WorldTile tile)
        {
            if (tile == null || tile.tile_id == excluded ||
                (tile.pos - home.pos).sqrMagnitude > SearchRadius * SearchRadius || !seen.Add(tile.tile_id)) return;
            if (count == points.Length) Array.Resize(ref points, count * 2);
            points[count++] = new Point { Tile = tile, Days = (float)trip.Days(tile.pos) };
        }

        /// <summary>普通候选与地貌补充共享前缀，不让前一份问题改变后一份的搜索范围。</summary>
        private int Collect(bool landscape, bool acting, CultivationResourceAsset source, out int from)
        {
            if (ordinary == 0)
            {
                if (acting)
                {
                    int saved = WorkClock.Recall(Owner.Base, Owner.GetMainCultibook()?.GetCultivateMethod());
                    if ((uint)saved < (uint)WorldWakanService.TileCount) Add(World.world.tiles_list[saved]);
                }
                Add(home);
                Add(Owner.Base.current_tile);
                if ((uint)residence < (uint)WorldWakanService.TileCount) Add(World.world.tiles_list[residence]);
                for (int r = 1; r <= 16; r *= 2)
                foreach (var offset in CultivationField.Ring(r))
                {
                    int id = WorldWakanService.GetTileId(home.x + offset.x, home.y + offset.y);
                    if (id >= 0) Add(World.world.tiles_list[id]);
                }
                ordinary = count;
            }
            if (landscape && !extended)
            {
                CultivationField.Explore(home.zone, Add, Outlook.Mismatch, (resource,tile) => peaks.Add((resource,tile)));
                extended = true;
                common = count;
            }
            from = 0;
            if (!landscape || source?.Local == null) return landscape ? common : ordinary;
            if (!extra.TryGetValue(source, out var range))
            {
                int start = count;
                foreach (var hint in peaks)
                {
                    if (hint.Source != source) continue;
                    var tile = hint.Tile;
                    Add(tile);
                    if (!CultivationField.Useful(source, tile)) continue;
                    // 源头即使燃烧或被建筑遮住，邻近的安全位置仍能接触同一资源。
                    foreach (var neighbor in tile.neighboursAll)
                        if (neighbor?.Type != null && neighbor.Type.ground && !neighbor.Type.damage_units &&
                            !neighbor.Type.block && !neighbor.hasBuilding() && !neighbor.isOnFire()) Add(neighbor);
                }
                range = (start, count);
                extra.Add(source, range);
                // 不同来源的补充候选允许落在同一个位置，不能相互遮蔽。
                for (int i = start; i < count; i++) seen.Remove(points[i].Tile.tile_id);
            }
            from = range.Start;
            return range.End;
        }

        /// <summary>按同一角色能力复用通行预估，最终仍由真实移动决定能否抵达。</summary>
        private bool CanVisit(ref Point point, CultivationEnvironmentRule rule, uint accessKey)
        {
            if (rule != null)
            {
                if ((point.Examined & accessKey) == 0)
                {
                    point.Examined |= accessKey;
                    if (CanUse(Owner, rule, point.Tile)) point.Usable |= accessKey;
                }
                return (point.Usable & accessKey) != 0;
            }
            var tile = point.Tile;
            if (point.Outside == 0)
                point.Outside = (byte)(CanMeditateOutside(Owner.Base, tile) ||
                    tile == home && Owner.Base.getHomeBuilding()?.current_tile == tile && !tile.isOnFire() ? 1 : 2);
            return point.Outside == 1;
        }

        /// <summary>仅可能成为最佳位置时才核对精确通行代价。</summary>
        private bool CanReach(ref Point point, CultivationEnvironmentRule rule, int mask)
        {
            var tile = point.Tile;
            if (rule == null || tile == Owner.Base.current_tile) return true;
            int bit = 1 << mask;
            if ((point.Checked & bit) == 0)
            {
                point.Checked |= bit;
                var test = access[mask] ??= new PortalAwarePathGenerator.EntryTest(PathRequest.CreateMainWorld(
                    Owner.Base, home, rule.WalkOnWater, rule.WalkOnBlocks, rule.WalkOnLava, 0));
                if (test.Allows(PathTileSnapshot.Capture(tile))) point.Allowed |= bit;
            }
            return (point.Allowed & bit) != 0;
        }

        /// <summary>按实际入场、候选书或资源调查计算。只读，不在此扣费。</summary>
        internal WorldTile Choose(CultivationEnvironmentRule rule, bool survey, out float quality, CultibookAsset candidate = null)
        {
            var book = candidate ?? Owner.GetMainCultibook();
            int size = Collect(rule != null || book?.GetCultivateMethod()?.EnvironmentRule != null,
                !survey && candidate == null, rule?.Resource, out int from);
            var comparison = survey ? default : new PracticeQuote.Comparison(Owner, book, Radius, candidate == null, Outlook, duration);
            float stay = duration;
            int mask = rule == null ? 0 : (rule.WalkOnWater ? 1 : 0) | (rule.WalkOnBlocks ? 2 : 0) | (rule.WalkOnLava ? 4 : 0);
            uint accessKey = 1u << (mask | (rule?.PreferOutdoors == true ? 8 : 0) | (rule?.AllowDamagingTerrain == true ? 16 : 0));
            WorldTile best = null;
            float bestScore = -1;
            quality = 0;
            int inspected = 0, priced = 0;
            for (int i = 0; i < size; i++)
            {
                if (i >= common && i < from) { i = from - 1; continue; }
                ref var point = ref points[i];
                if (!CanVisit(ref point, rule, accessKey)) continue;
                inspected++;
                var tile = point.Tile;
                float preference = (tile == home ? 1.1f : 1f) * (tile.tile_id == residence ? 1.05f : 1f);
                float score;
                if (survey)
                {
                    if (rule?.Resource == null) continue;
                    float stock = point.Supply.Read(Owner, tile, Radius, rule.Resource);
                    score = Support(Owner, rule, tile, Radius, stay, point.Days, stock);
                    if (score <= 0) continue;
                }
                else
                {
                    if (!comparison.CanImprove(tile, ref point.Supply, point.Days,
                            Math.Min(quality, bestScore / preference), out float multiplier)) continue;
                    priced++;
                    var quote = comparison.Evaluate(tile, ref point.Supply, -1, point.Days, multiplier);
                    if (quote.Method == null || candidate != null && quote.Book != candidate) continue;
                    if (quote.Score <= quality && quote.Score * preference <= bestScore) continue;
                    score = quote.Score / (1 + CultivationField.Pressure(tile,
                        quote.Method.EnvironmentRule?.Resource ?? CultivationResources.WorldWakan, quote.Stock));
                }
                if (score <= quality && score * preference <= bestScore || !CanReach(ref point, rule, mask)) continue;
                quality = Math.Max(quality, score);
                score *= preference;
                if (score <= bestScore) continue;
                bestScore = score;
                best = tile;
            }
            if (Testing.SimulationLab.Active is { } lab)
            {
                lab.Session.Add("survey.points", inspected);
                lab.Session.Add("survey.priced", priced);
                lab.Session.Add(candidate != null ? "survey.book" : survey ? "survey.source" : "survey.site");
            }
            return best;
        }

        /// <summary>销毁本次调查，不保留地图或人物引用。</summary>
        public void Dispose()
        {
            Array.Clear(points, 0, count);
            Array.Clear(access, 0, access.Length);
            seen.Clear();
            fits.Clear();
            extra.Clear();
            peaks.Clear();
            common = 0;
            original = null;
            support = null;
            home = null;
            Owner = null;
            ordinary = count = 0;
            extended = false;
            spare = this;
        }
    }


    /// <summary>勘察、授业及驻地比较只读已知地块。基础法没有地形门槛，不给额外的地利分。</summary>
    internal static float Support(ActorExtend actor, CultivationEnvironmentRule rule, WorldTile tile, int radius,
        float stay, float travel = 0, float? stock = null)
    {
        if (rule?.Resource == null || !IsCandidateUsable(actor, rule, tile)) return 0;
        var resource = new CultivationResourceContext(actor, tile.x, tile.y, radius);
        float available = stock ?? rule.Resource.GetAvailable(in resource);
        available = CultivationField.Expected(rule.Resource, available, travel);
        if (available <= 0) return 0;
        float match = rule.AtStock(actor, tile, available, true);
        if (match <= 0) return 0;
        float price = rule.Price(match, 0, rule.Load?.Invoke(actor) ?? 0);
        float rate = rule.MultiplierAt(actor, tile, match);
        float capacity = PracticeQuote.Value(available, price,
            PracticeQuote.Flow(available, price, rate, 1, rule.Concentration > 0), stay, travel,
            tile.isOnFire() || tile.Type.damage_units ? .5f : 0);
        return match * Mathf.Clamp01(capacity / 6) /
            (1 + CultivationField.Pressure(tile, rule.Resource, available));
    }

    /// <summary>当前位置也需通过地形和归属检查。合法露天地点可以回退为基础吐纳。</summary>
    internal static bool CanUse(ActorExtend actor, CultivationEnvironmentRule rule, WorldTile tile)
    {
        if (tile?.Type == null || tile.zone?.city?.kingdom?.isEnemy(actor.Base.kingdom) == true) return false;
        return rule != null && IsCandidateUsable(actor, rule, tile) || CanMeditateOutside(actor.Base, tile);
    }

    internal static bool CanMeditateOutside(Actor actor, WorldTile tile)
    {
        if (tile?.Type == null || tile.Type.block || tile.Type.lava || tile.Type.damage_units ||
            tile.hasBuilding() || tile.IsWater() || tile.isOnFire() || tile.region == null ||
            actor.current_tile?.region == null || !actor.current_tile.isSameIsland(tile)) return false;
        Kingdom owner = tile.zone?.city?.kingdom;
        return owner == null || actor.kingdom?.isEnemy(owner) != true;
    }

    /// <summary>取得可开工的地点；无合格落点时返回空。</summary>
    public static WorldTile ResolveSite(ActorExtend actor, CultivateMethodAsset method)
    {
        if (actor?.Base?.current_tile == null || method?.EnvironmentRule == null ||
            ModClass.I.SubWorldManager?.IsAway(actor.Base) == true)
            return actor?.Base?.current_tile;

        return Choose(actor, actor.Base.current_tile, method.EnvironmentRule,false,out _);
    }

    /// <summary>按同一批候选比较可达到的修行价值。仅在选书时使用，不参与实际付款。</summary>
    internal static float Prospect(ActorExtend owner, CultibookAsset book)
    {
        Choose(owner, owner.Base.current_tile, book?.GetCultivateMethod()?.EnvironmentRule, false, out float result, book);
        return result;
    }

    /// <summary>为功法生成计算附近最佳环境质量，不改变角色当前寻路目标。</summary>
    public static float ResolveBestNearbyQuality(ActorExtend actor, CultivationEnvironmentRule rule)
    {
        if (actor?.Base?.current_tile == null || rule == null) return 0f;
        if (!actor.HasCultisys<Components.Xian>() || ModClass.I.SubWorldManager?.IsAway(actor.Base) == true) return 0;
        Choose(actor,actor.Base.current_tile,rule,true,out float quality);
        return quality;
    }

    /// <summary>检查地块是否满足露天要求及该方式声明的移动和危险约束。</summary>
    internal static bool IsCandidateUsable(
        ActorExtend actor,
        CultivationEnvironmentRule rule,
        WorldTile tile)
    {
        if (tile?.Type == null) return false;
        if (rule.PreferOutdoors && tile.hasBuilding()) return false;
        if (tile.IsWater() && !rule.WalkOnWater) return false;
        if (tile.Type.block && !rule.WalkOnBlocks) return false;
        if (tile.Type.lava && (!rule.WalkOnLava || actor.Base.asset.die_in_lava && !actor.Base.isImmuneToFire())) return false;
        if (tile.Type.damage_units && !rule.AllowDamagingTerrain) return false;
        if (tile.isOnFire() && !actor.Base.isImmuneToFire() && !rule.AllowDamagingTerrain) return false;
        return true;
    }
}
