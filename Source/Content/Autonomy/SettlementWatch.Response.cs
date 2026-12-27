using System;
using System.Collections.Generic;
using Cultiway.Content.VillageDuties;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Pathfinding;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

internal static partial class SettlementWatch
{
    /// <summary>保留原住宅归属，只在实际床位范围内接收临时来客。</summary>
    private sealed class Shelter(Actor person, Building home)
    {
        internal readonly Actor Person = person;
        internal readonly ActorData Identity = person.data;
        internal readonly Building Home = home;
        internal readonly long Door = home.id, Resident = person.id;
        internal bool Inside;
        /// <summary>失去视野后允许抵达已预订的安全住所，警报解除不在路上突然抛弃居民。</summary>
        internal readonly double Deadline = WorldCalendar.Today + 30 + PopulationRegister.TravelDays(person, home.current_tile, 0);

        /// <summary>容量在到达前再次检查，失效时释放原预订。</summary>
        internal bool Usable => Person.data == Identity && Person.isAlive() && Home.data != null && Home.id == Door &&
            Person.city != null && Person.city == Home.city && Home.isUsable() && !Home.current_tile.isOnFire() &&
            !ControllableUnit.isControllingUnit(Person) && !Person.isStarving() &&
            (Person.getHomeBuilding() == Home || VillageHomeService.IsEmptyShelter(Person, Home)) &&
            (Read(Person.city).Mobilize || !Inside && WorldCalendar.Today <= Deadline) &&
            (Inside || Risk(Person.city, Home.current_tile) < Math.Max(.8f, Risk(Person.city, Person.current_tile)));

        /// <summary>寻路真正抵达后才进入原版建筑，不隐藏任何在途居民。</summary>
        internal void Arrive(ActorTaskResult result)
        {
            if (!admissions.TryGetValue(Resident, out var current) || current != this) return;
            if (result != ActorTaskResult.Completed || !Usable || Person.isInsideSomething() ||
                !PathGoal.Reached(Person, Home.current_tile.tile_id) || Person.under_forces || Person.isInAir())
            {
                admissions.Remove(Resident);
                return;
            }
            // 已到门口才结束追逐，飞行物、伤害和控制继续由原战斗框架处理。
            if (CombatWorldService.IsEngaged(Person)) CombatWorldService.ReleaseActorTakeover(Person);
            if (Person.has_attack_target) Person.clearAttackTarget();
            Person.stayInBuilding(Home);
            Inside = true;
            Hold();
            Testing.SimulationLab.Active?.Session.Add("watch.sheltered");
        }

        /// <summary>只把下一次普通择业推迟到安全复查之后，不缩短已有效的受击或控制等待。</summary>
        internal void Hold() => Person.timer_action = Math.Max(Person.timer_action,
            (float)(.25 + 2 * Core.Performance.SimulationTime.LogicSeconds));

        internal void Leave()
        {
            if (Inside && Person.data == Identity && Person.inside_building == Home && Person.isAlive())
                Person.exitBuilding();
        }
    }

    private static readonly Dictionary<long, Shelter> admissions = new();
    private static readonly List<long> expired = new();

    /// <summary>临时住所仍占用该人物的日常行动，真实伤害和建筑被毁不受该状态阻挡。</summary>
    internal static bool Sheltered(Actor actor) => actor.is_inside_building && actor.data != null &&
        admissions.TryGetValue(actor.id, out var seat) && seat.Inside && seat.Identity == actor.data &&
        actor.inside_building == seat.Home;

    /// <summary>活动边界归还避难动作，不把建筑内的临时等待固化为身份。</summary>
    internal static void ReleaseShelters()
    {
        foreach (var seat in admissions.Values) seat.Leave();
        admissions.Clear();
    }

    /// <summary>复用原有低频轮询，每次仅处理有警报的城市和已经预订的床位。</summary>
    internal static void Tick()
    {
        expired.Clear();
        foreach (var pair in admissions)
        {
            var seat = pair.Value;
            if (!seat.Usable || !seat.Inside && !MainWorldActorTasks.Instance.Owns(seat.Person) || seat.Inside && seat.Person.inside_building != seat.Home)
            {
                seat.Leave();
                expired.Add(pair.Key);
            }
            else if (seat.Inside) seat.Hold();
        }
        foreach (long id in expired) admissions.Remove(id);
        foreach (var city in World.world.cities.list)
        {
            if (city?.data == null || !boards.TryGetValue(city.data, out var board)) continue;
            var view = board.Read(city, WorldCalendar.Today);
            if (!view.Mobilize) { board.Defenders.Clear(); board.Limit = 0; continue; }
            Respond(city, board, view);
        }
    }

    /// <summary>临时自卫只占用健康成人，不授予军籍、装备或战力。</summary>
    private static void Respond(City city, Board board, View view)
    {
        int count = city.units.Count;
        if (count == 0) return;
        // 按实际威胁增援，避免仅剩少数成人时仍将守卫全部撤走。
        int need = Math.Min(24, (int)Math.Ceiling(view.Power * 2));
        int limit = Math.Max(0, Math.Min(need, (count * 2 + 2) / 3) - city.status.warriors_current);
        if (WorldCalendar.Today >= board.Review || board.Limit != limit)
        {
            board.Review = WorldCalendar.Today + WorldCalendar.ShiftDays;
            board.Limit = limit;
            board.Defenders.Clear();
            // 按真实体力排序。现场额度以外的居民不展开。
            board.Candidates.Clear();
            for (int i = 0; i < Math.Min(count, 256); i++)
            {
                var actor = city.units[i];
                if (actor.current_tile != null && actor.current_tile.zone?.city == city &&
                    actor.city == city && !actor.isInAir() && Fit(actor) && !actor.isWarrior() && !actor.isInsideSomething() &&
                    !MainWorldActorTasks.Instance.Owns(actor) && !ControllableUnit.isControllingUnit(actor))
                    board.Candidates.Add(actor);
            }
            var aim = Vector2Int.RoundToInt(view.Center);
            double Intercept(Actor actor) =>
                (new PopulationRegister.TripEstimate(actor).Days(aim, (int)actor.getAttackRange()) + 1) /
                Math.Sqrt(Math.Max(1, actor.getHealth()));
            board.Candidates.Sort((a,b) =>
            {
                int order = Intercept(a).CompareTo(Intercept(b));
                return order != 0 ? order : a.id.CompareTo(b.id);
            });
            for (int i = 0; i < Math.Min(limit, board.Candidates.Count); i++)
                board.Defenders.Add(board.Candidates[i].id);
            board.Candidates.Clear();
        }
        // 每轮先数实际拦截者，避免多名协防者全部追同一个目标。
        Array.Clear(board.Cover, 0, board.Count);
        for (int i = 0; i < Math.Min(count, 256); i++)
        {
            var unit = city.units[i];
            if (!unit.has_attack_target || unit.attack_target is not Actor target || target.data == null) continue;
            for (int j = 0; j < board.Count; j++)
                if (board.Seen[j].Id == target.id) { board.Cover[j]++; break; }
        }
        // 同一批候选中先处理幼弱居民和伤员，限制每轮进入寻路的数量。
        int take = Math.Min(48, count), seats = 8;
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < take; i++)
        {
            var actor = city.units[(board.Start + i) % count];
            if (actor.city != city || !actor.isAlive() || actor.current_tile == null || actor.isWarrior() ||
                actor.isInsideSomething() || actor.under_forces || actor.isInAir() || actor.isInMagnet() ||
                ControllableUnit.isControllingUnit(actor) || !VillageDutyService.CanChangeAssignment(actor) ||
                (pass == 0) == Fit(actor)) continue;
            if (board.Defenders.Contains(actor.id) && Fit(actor))
            {
                Guard(actor, board);
                continue;
            }
            // 未征用的健康成人仍可抵抗近身攻击，轻度警报不把后方工作者拉离岗位。
            if (Fit(actor) && (view.Phase != State.Overrun || Risk(city, actor.current_tile) < .8f)) continue;
            if (seats <= 0 || actor.isStarving() || actor.current_tile.zone?.city != city) continue;
            if (Risk(city, actor.current_tile) < .2f && (Fit(actor) || !view.Mobilize)) continue;
            if (admissions.ContainsKey(actor.id)) continue;
            var destination = Refuge(actor, view, out var home);
            if (destination == null || destination == actor.current_tile && home == null) continue;
            var seat = home == null ? null : new Shelter(actor, home);
            if (seat != null) admissions.Add(seat.Resident, seat);
            if (MainWorldActorTasks.Instance.Travel(actor, destination, ActorTaskPlan.Evacuate,
                result =>
                {
                    if (Testing.SimulationLab.Active is { } test) test.Session.Add("evacuation." + result);
                    seat?.Arrive(result);
                }, valid: () => actor.city == city &&
                    (seat == null ? Risk(city, destination) < .65f : admissions.TryGetValue(seat.Resident, out var held) && held == seat && seat.Usable)))
            {
                seats--;
                Testing.SimulationLab.Active?.Session.Add("watch.evacuate");
            }
            else if (seat != null) admissions.Remove(seat.Resident);
        }
        board.Start = (board.Start + take) % count;
    }

    private static bool Fit(Actor actor) => actor.isAlive() && actor.isAdult() &&
        !actor.isStarving() && actor.getHealth() >= actor.getMaxHealth() * .65f;

    /// <summary>只有原战术层能交战的真实敌人才能成为目标，失去接触后不沿警报继续追杀。</summary>
    private static void Guard(Actor person, Board board)
    {
        if (person.has_attack_target || !CombatWorldService.ShouldTakeOver(person)) return;
        Actor target = null;
        double best = double.PositiveInfinity;
        int assignment = -1;
        var trip = new PopulationRegister.TripEstimate(person);
        for (int i = 0; i < board.Count; i++)
        {
            ref var signal = ref board.Seen[i];
            if (WorldCalendar.Today - signal.Day > WorldCalendar.ShiftDays) continue;
            var other = World.world.units.get(signal.Id);
            if (other?.current_tile?.zone == null || !other.isAlive() || other.isInsideSomething()) continue;
            // 边境警报只唤醒战术感知，避免出城逐敌，把来敌带入住区。
            if (other.current_tile.zone.city != person.city)
            {
                if ((other.current_position - person.current_position).sqrMagnitude < 144)
                    CombatWorldService.WakeForNearbyThreat(person);
                continue;
            }
            float d = (other.current_position - person.current_position).sqrMagnitude;
            if (d >= 144 || !CombatWorldService.CanEngageTarget(person, other)) continue;
            double arrive = trip.Days(other.current_tile.pos, (int)person.getAttackRange()) * WorldCalendar.DaySeconds;
            double score = (arrive + .25) * (1 + board.Cover[i]) / signal.Weight;
            if (score >= best) continue;
            assignment = i;
            target = other;
            best = score;
        }
        if (target == null) return;
        person.setAttackTarget(target);
        if (person.attack_target != target) return;
        board.Cover[assignment]++;
        CombatWorldService.WakeForNearbyThreat(person);
        Testing.SimulationLab.Active?.Session.Add("watch.guard");
    }

    /// <summary>个人已交战时由战术层控制移动，平民建议撤离，临时协防者与正规战士正常战斗。</summary>
    internal static bool Withdraw(Actor person) => MainWorldActorTasks.Instance.Destination(person, TaskNeed.Safety) != null ||
        person.city?.data != null && !person.isWarrior() &&
        person.current_tile?.zone?.city == person.city && boards.TryGetValue(person.city.data, out var board) &&
        board.Read(person.city, WorldCalendar.Today).Danger && !Fit(person) &&
        (person.isBaby() || person.getHealth() < person.getMaxHealth() * .65f);

    /// <summary>登记住户已有自己的床位，临时客人只使用空屋的实际容量。</summary>
    private static bool Vacancy(Building house, bool resident)
    {
        int slots = resident ? Math.Max(1, house.asset.housing_slots) : house.asset.housing_slots;
        foreach (var seat in admissions.Values)
            if (seat.Home == house) slots--;
        return slots > 0;
    }

    /// <summary>先使用本人的安全住宅和未占用民居，找不到房屋时寻找同岛的低风险落点。</summary>
    internal static WorldTile Refuge(Actor actor, View view, out Building home)
    {
        var origin = actor.current_tile;
        var city = actor.city;
        var resident = actor.getHomeBuilding();
        var risk = Exposure(city);
        var trip = new PopulationRegister.TripEstimate(actor);
        Building chosen = null;
        double best = double.PositiveInfinity;
        void Consider(Building building, bool own)
        {
            if (building == null || building.city != city || !building.isUsable() ||
                !building.current_tile.isSameIsland(origin) || !Vacancy(building, own) ||
                !own && !VillageHomeService.IsEmptyShelter(actor, building)) return;
            var tile = building.current_tile;
            if (Risk(city, tile) >= .55f) return;
            double seconds = trip.Days(tile.pos) * WorldCalendar.DaySeconds;
            if (seconds >= best) return;
            float exposure = risk?.Approach(origin.pos, tile.pos, seconds) ?? 0;
            double cost = seconds * (1 + 3 * exposure) + (own ? 0 : .1);
            if (cost >= best) return;
            chosen = building;
            best = cost;
        }
        Consider(resident, true);
        int seen = 0;
        foreach (var building in city.buildings)
        {
            if (++seen > 96) break;
            if (building != resident && building.asset.hasHousingSlots()) Consider(building, false);
        }
        home = chosen;
        return home == null ? SafeGround(actor, view) : home.current_tile;
    }

    /// <summary>本轮已有撤离目的地就沿用，战术层独立脱战时才搜索安全方向。</summary>
    internal static WorldTile Retreat(Actor actor) =>
        MainWorldActorTasks.Instance.Destination(actor, TaskNeed.Safety) ?? SafeGround(actor, Read(actor.city));

    internal static WorldTile SafeGround(Actor actor, View view)
    {
        var origin = actor.current_tile;
        var city = actor.city;
        WorldTile best = null;
        float bestValue = float.MinValue;
        var exposure = Exposure(city);
        var trip = new PopulationRegister.TripEstimate(actor);
        for (int i = 0; i < 24; i++)
        {
            var step = CultivationField.Ring(4 + i / 8 * 4)[(int)((i + actor.id) & 7)];
            var tile = World.world.GetTile(origin.x + step.x, origin.y + step.y);
            if (tile == null || !tile.Type.ground || tile.Type.block || tile.hasBuilding() ||
                !tile.isSameIsland(origin) || tile.zone?.city?.kingdom?.isEnemy(actor.kingdom) == true) continue;
            float risk = Risk(city, tile);
            if (risk >= .65f) continue;
            float value = ((Vector2)tile.pos - view.Center).sqrMagnitude / 100 - risk * 10 -
                (tile.zone.city == city ? 0 : 1);
            value -= 6 * (exposure?.Approach(origin.pos, tile.pos,
                trip.Days(tile.pos) * WorldCalendar.DaySeconds) ?? 0);
            if (value <= bestValue) continue;
            bestValue = value;
            best = tile;
        }
        return best;
    }
}
