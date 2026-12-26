using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Runtime;
using Newtonsoft.Json;

namespace Cultiway.Content.Autonomy;

/// <summary>洞天内的住户随洞天一起保存，进出以整个月为边界。迁入时先从人间划出随身粮。</summary>
internal static partial class PopulationRegister
{
    /// <summary>同一洞天在渲染和结算中共用住户名册，换档随运行对象释放。</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SubWorldSettlement,Census> domains = new();
    private static Census DomainBook(SubWorldSettlement state) => domains.GetValue(state, original =>
    {
        var book = string.IsNullOrEmpty(original.Register) ? new Census { Month = original.ResidentMonth } : Decode(original.Register);
        Recount(book, original.Founder);
        if (book.Dirty) original.Register = Encode(book);
        original.Households = book.Count;
        return book;
    });

    // 地图或入口变化才重建会堂到住处的可达路径。
    private sealed class VillageRoutes
    {
        internal long Revision = -1;
        internal int Hall = -1;
        internal Dictionary<int, int> Previous;
        /// <summary>按住处复用通往会堂的整条可达路线。</summary>
        internal readonly Dictionary<int, List<int>> Paths = new();

        internal List<int> Journey(int start)
        {
            if (Paths.TryGetValue(start, out var cached)) return cached;
            var steps = new List<int> { start };
            while (Previous.TryGetValue(steps[steps.Count - 1], out int next) && next >= 0) steps.Add(next);
            Paths.Add(start, steps);
            return steps;
        }
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SubWorldRuntime, VillageRoutes> villageRoutes = new();

    /// <summary>只取真实迁入的人。按原型与当地作息在已交付住房及其道路之间往返。</summary>
    internal static IEnumerable<(UnityEngine.Vector3 Point, UnityEngine.Sprite Frame, bool Right, ActorAsset Asset, bool Young)> Settlers(SubWorldRuntime runtime)
    {
        var state = runtime.Settlement;
        if (state == null || state.Households == 0 || state.Homes.Count == 0) yield break;
        var book = DomainBook(state);
        int drawn = 0;
        VillageRoutes routes = null;
        if (runtime.TryGetUseTile(state.Hall, out int hall))
        {
            var cached = villageRoutes.GetValue(runtime, _ => new VillageRoutes());
            if (cached.Revision != runtime.MapRevision || cached.Hall != hall)
            {
                cached.Paths.Clear();
                cached.Previous = runtime.GroundRoutes(hall).Previous;
                cached.Revision = runtime.MapRevision;
                cached.Hall = hall;
            }
            routes = cached;
        }
        foreach (var row in book.Residents)
        {
            if (row.People == 0) continue;
            var model = World.world.units.get(state.Founder);
            if (model?.isAlive() != true || model.asset.id != row.Species)
                model = World.world.units.getSimpleList().FirstOrDefault(a => a.asset.id == row.Species && a.isAlive() && a.kingdom != null);
            if (model == null) continue;
            for (int i = 0; i < row.People; i++)
            {
                if (drawn >= 64) yield break;
                int home = state.Homes[drawn++ % state.Homes.Count];
                if (home == state.Worksite || !runtime.TryGetUseTile(home, out int tile)) continue;
                var path = routes?.Journey(tile);
                if (path == null || path.Count < 2) continue;
                int distance = path.Count - 1;
                double clock = runtime.Clock.LocalTime * 1.4 + (row.Seed % 97) * .1 + i * 2.75;
                double phase = clock % (distance * 2 + 6);
                if (phase >= distance * 2 + 3) continue;
                bool returning = phase >= distance + 3;
                double travel = returning ? distance * 2 + 3 - phase : Math.Min(distance, phase);
                int at = Math.Min(distance - 1, (int)travel);
                var start = runtime.GetTileCenter(path[at]);
                var end = runtime.GetTileCenter(path[at + 1]);
                var point = UnityEngine.Vector3.Lerp(start, end, (float)(travel - at));
                long id = row.IdAt(i);
                bool young = book.Month / 12 + 1 - row.Year < row.Adult;
                var look = Look(model, row.PersonalSeed(id), young, row.AppearanceFor(id), id);
                if (look == null) continue;
                var frames = phase >= distance && !returning ? look.Idle : look.Moving;
                yield return (point, frames[(int)(clock * 5 % frames.Length)], end.x > start.x ^ returning, model.asset, young);
            }
        }
    }

    /// <summary>原版访客仍在人物目录，只有脱离地面城册的家户才计入此处。</summary>
    internal static long DomainCount()
    {
        long total = 0;
        if (ModClass.I?.SubWorldManager is not { } manager) return total;
        foreach (var runtime in manager.Worlds) if (runtime.Settlement is { } state) total += DomainBook(state).Count;
        return total;
    }

    /// <summary>本地年月只取自身时钟。到达日期先结旧户，再用闲置住处接纳愿意迁居的成年户。</summary>
    internal static void Domain(SubWorldRuntime runtime, City home, int reserved)
    {
        var state = runtime.Settlement;
        if (runtime.Clock.IsPaused) return;
        double now = runtime.Clock.LocalTime;
        if (state.ResidentClock < 0)
            state.ResidentMonths = state.ResidentMonth < 0 ? now / (WorldCalendar.DaySeconds * 30d) : state.ResidentMonth;
        else
            state.ResidentMonths += Math.Max(0, now - state.ResidentClock) / (WorldCalendar.DaySeconds * 30d);
        state.ResidentClock = now;
        long month = (long)state.ResidentMonths;
        if (state.ResidentMonth >= month) return;
        var book = DomainBook(state);
        if (book.Month < 0) book.Month = month;
        for (int step = 0; step < 3 && book.Month < month; step++)
        {
            book.Month++;
            // 已置办的洞天住处和库房供家庭自耕，灵泉不足时必须靠原有口粮。
            book.Jobs = 0;
            book.Need = 0;
            book.Workers = 0;
            book.HouseholdVisits = 0;
            VisitHouseholds(book, (int)(book.Month / 12 + 1));
            foreach (var row in book.Residents)
            {
                if (row.People > 1 && !row.HasDeadline && !row.Invalid && row.Shortfall == 0 &&
                    row.Wounds == 0 && row.PoisonTicks == 0 && row.Adult <= book.Month / 12 + 1 - row.Year)
                    book.HouseholdVisits += Conversations(row.Units, row.Home, book.Month);
                book.Need += Demand(row, World.world.subspecies.get(row.Subspecies));
                if (!row.HasDeadline && !row.Invalid && row.Wounds < 50 && row.PoisonTicks == 0 &&
                    row.Adult <= book.Month / 12 + 1 - row.Year) book.Workers += row.People;
            }
            if (state.Storehouse > 0 && book.Workers > 0 && state.SpringWakan > 0)
            {
                double requested = Math.Min(Math.Max(0, 3 * book.Need - book.Flour), state.SpringWakan * 2d);
                double amount = Math.Min(requested, Math.Min(Crafting.Workload.Throughput(int.MaxValue, book.Workers, 1), state.Homes.Count * 3d));
                state.SpringWakan -= (float)(amount * .5);
                book.Flour += amount;
                book.Reaped += amount;
                book.Jobs = (int)Math.Ceiling(amount / ShiftsPerMonth);
            }
            AgeAndFeed(null, book);
        }
        Recount(book, runtime.InstanceId);
        int free = (state.Homes.Count - (state.Homes.Contains(state.Worksite) ? 1 : 0)) * 3 - reserved - book.Count;
        long current = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        if (free > 0 && book.Month == month && home?.isAlive() == true && Count(home) > 0 && Local(home).Month == current &&
            WorldLawLibrary.world_law_civ_migrants.isEnabled() && state.Hall > 0 && state.Storehouse > 0)
        {
            var origin = Local(home);
            var row = origin.Residents.Find(r => r.People > 0 && !r.HasDeadline && r.RecoveryDay <= WorldCalendar.Today && r.PoisonTicks == 0 && r.Shortfall == 0 && r.Wounds == 0 && current / 12 + 1 - r.Year >= r.Adult);
            if (row != null)
            {
                int n = Math.Min(3, Math.Min(free, row.People));
                var species = World.world.subspecies.get(row.Subspecies);
                var food = species == null ? null : home.getRandomSuitableFood(species);
                if (food != null && (n = SettlementStock.Withdraw(home, food.id, n)) > 0)
                {
                    var moved = row.Take(n);
                    moved.MoveClock(runtime.Clock);
                    moved.Year += (int)(month / 12 - current / 12);
                    moved.Rations += n * 4d * food.restore_nutrition / WheatValue;
                    book.Residents.Add(moved);
                    book.Count += n;
                    origin.Moved += n;
                    Store(home, origin);
                }
            }
        }
        book.InvalidateMembers();
        ResetDirectory();
        state.Households = book.Count;
        state.Register = Encode(book);
        state.ResidentMonth = book.Month;
    }

    /// <summary>洞天撤销时以原门为落点，交还给流民登记。换档直接丢弃旧运行数据。</summary>
    internal static void DepartDomain(SubWorldRuntime runtime)
    {
        var state = runtime.Settlement;
        if (state == null || state.Households == 0) return;
        var book = DomainBook(state);
        domains.Remove(state);
        long month = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        foreach (var row in book.Residents)
        {
            row.Clock = runtime.Clock;
            row.MoveClock(null);
            row.Year += (int)(month / 12 - book.Month / 12);
        }
        book.Month = month;
        book.LastTile = World.world.GetTile(runtime.Anchor.X, runtime.Anchor.Y)?.tile_id ?? -1;
        Refugees().Add(book);
        StoreRefugees();
        state.Register = null;
        state.Households = 0;
    }
}
