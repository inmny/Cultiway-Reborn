using System;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Extensions;
using Cultiway.Content.Const;
using Cultiway.Content.Crafting;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    /// <summary>只持有候选位置和分数，不在评价时认领材料。一次只决定下一段。</summary>
    private readonly struct Destination(int resource, SubWorldPassage via, int value)
    {
        internal readonly int Resource = resource, Value = value;
        internal readonly SubWorldPassage Via = via;
    }

    /// <summary>门两端的真实收获、通路时限和个人需求共用一轮比较。未知远处只估算探索收益。</summary>
    private static Destination Choose(SubWorldManager worlds, SubWorldRuntime space, Actor actor, bool mayCross, int approach = 0)
    {
        var result = new Destination(0, null, int.MinValue);
        bool ore = actor.city != null && SupplyOrders.WantsMaterial(actor.city.id, true);
        bool plant = actor.city != null && SupplyOrders.WantsMaterial(actor.city.id, false);
        long month = FortuneWorld.Current.Month;
        bool informed = space.Connections != null && space.Connections.Reports.TryGetValue(actor.id, out long expiration) && expiration > month;
        double pace = Math.Max(.5, actor.stats["speed"] * PathfindingConfig.Default.WalkSpeedScale);
        void Inspect(SubWorldRuntime target, SubWorldPassage via)
        {
            int risk = (target.Combat == null ? 0 : 35) + (target.Layer?.Hungry > 0 ? 4 : 0);
            bool remote = via != null;
            int distance = 0;
            long available = long.MaxValue;
            if (remote)
            {
                int width = space.Grid.Width;
                distance = Math.Abs(via.Tile % width - width / 2) + Math.Abs(via.Tile / width - width / 2);
                double seconds = (via.Until - month) * 30d * WorldCalendar.DaySeconds;
                // 扣掉赶路与过门时间。只在目标确有独立返程时使用这段剩余预算。
                available = (long)Math.Min(int.MaxValue, Math.Max(0, seconds - approach / pace) *
                    Math.Min(space.Clock.LocalSpeed, target.Clock.LocalSpeed));
            }
            foreach (var pair in target.Resources)
            {
                var item = pair.Value;
                if (!item.AvailableAt(target.Clock.LocalTime) || target.Tasks.GetClaimOwner(pair.Key) != 0) continue;
                var form = new NaturalForm(item.Form);
                int demand = form.Valid && (form.Ore ? ore : plant) ? 100 : 0;
                int worth = 60 + demand + (item.RelicNode > 0 ? 32 : 0) + (form.Valid ? form.Count * 8 : 0);
                int effort = 1 + (int)Math.Ceiling((item.EntrySteps + distance) / pace);
                if (remote)
                {
                    // 通道尚无回报时只按传闻中的类别估价，未知品阶不能精确比较。
                    if (!informed) worth = 60 + demand / 2;
                    if (informed && !via.Surveyed && item.Harvests == 0) worth += 28;
                    effort += 6;
                }
                int value = WorkChoice.NetValue(worth, effort, risk, available);
                if (value == int.MinValue || value < result.Value ||
                    value == result.Value && (remote || pair.Key >= result.Resource)) continue;
                result = new Destination(pair.Key, via, value);
            }
        }
        Inspect(space, null);
        if (mayCross && space.Connections != null)
            foreach (var door in space.Connections.Doors)
                if (door.Horizontal && worlds.CanTraverse(space, door, out var next) && next.AllowsMember(actor) &&
                    (next.Layer?.Parent > 0 ? worlds.RouteHome(next) != null : worlds.Available(next)))
                    Inspect(next, door);
        return result;
    }

    /// <summary>访客到达、任务失效或采收结束后重估下一步。每次远行最多一次横穿。</summary>
    internal static bool ContinueVisit(SubWorldManager worlds, SubWorldRuntime space, Actor actor, long local, bool afterHarvest = false)
    {
        bool crossed = space.Connections?.Travellers.Contains(actor.id) == true;
        var goal = Choose(worlds, space, actor, !crossed);
        if (goal.Via != null && goal.Value > 0 && space.Tasks.TryStart(ActorTaskPlan.Roam, local, goal.Via.Tile))
            return true;
        if (afterHarvest) return false;
        if (goal.Via != null) goal = Choose(worlds, space, actor, false);
        if (goal.Resource != 0 && goal.Value > 0 && space.TryGather(local, goal.Resource)) return true;
        return !crossed && Descend(space, local);
    }

    /// <summary>现场目击，随后由同门、师徒和当地活动者相传。每个空间的短时见闻有固定上限。</summary>
    internal static void Spread(SubWorldRuntime space, Actor messenger = null)
    {
        const int limit = 32;
        if (space.Connections == null) return;
        long now = FortuneWorld.Current.Month;
        long end = 0;
        foreach (var gate in space.Connections.Doors)
            if (gate.Horizontal && !gate.Sealed) end = Math.Max(end, gate.Until);
        if (end <= now) return;
        var news = space.Connections.Reports;
        void Tell(Actor actor)
        {
            if (news.Count >= limit || actor?.data == null || !actor.isAlive() || !actor.asset.civ || !actor.isAdult()) return;
            if (!news.ContainsKey(actor.id)) OpportunityWorld.Current.Evolution.Informed++;
            news[actor.id] = end;
        }
        void Share(Actor witness)
        {
            Tell(witness);
            if (witness == null || !witness.TryReadExtend(out var person)) return;
            Tell(person.GetMaster());
            foreach (var pupil in person.GetApprentices().Take(3)) Tell(pupil.Base);
            if (person.sect != null) foreach (var member in person.sect.getUnits().Take(6)) Tell(member);
            if (witness.city != null) foreach (var local in witness.city.units.Take(8)) Tell(local);
        }
        if (messenger != null) Share(messenger);
        else
        {
            var tile = World.world.GetTile(space.Anchor.X, space.Anchor.Y);
            if (tile != null)
            {
                foreach (var actor in Finder.getUnitsFromChunk(tile, 3, 30).Where(a => a?.asset.civ == true).Take(6))
                    Share(actor);
                // 远处可见的天裂也能被同岛最近聚落的少数居民察觉。只取当地代表，不展开人口段。
                var town = World.world.cities.list.Where(c => c.isAlive() && c.getTile() is { } center &&
                        center.isSameIsland(tile) && Distance(center, tile) <= PathfindingConfig.Default.LongRangeTiles)
                    .OrderBy(c => Distance(c.getTile(), tile)).FirstOrDefault();
                if (town != null)
                    foreach (var scout in town.units.Where(a => a.isAlive() && a.isAdult()).Take(12)) Tell(scout);
            }
        }
    }
}
