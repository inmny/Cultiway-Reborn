using System;
using System.Collections.Generic;
using Cultiway.Content.VillageDuties;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Combat.Tactical;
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

        /// <summary>容量在到达前再次检查，失效时释放原预订。</summary>
        internal bool Usable => Person.data == Identity && Person.isAlive() && Home.id == Door &&
            Person.city != null && Person.city == Home.city && Home.isUsable() && !Home.current_tile.isOnFire() &&
            !ControllableUnit.isControllingUnit(Person) && !Person.isStarving() &&
            (Person.getHomeBuilding() == Home || VillageHomeService.IsEmptyShelter(Person, Home)) &&
            Read(Person.city).Mobilize && Risk(Person.city, Home.current_tile) < .65f;

        /// <summary>寻路真正抵达后才进入原版建筑，不隐藏任何在途居民。</summary>
        internal void Arrive(ActorTaskResult result)
        {
            if (!admissions.TryGetValue(Resident, out var current) || current != this) return;
            if (result != ActorTaskResult.Completed || !Usable || Person.current_tile != Home.current_tile ||
                Person.isFighting() || Person.isInsideSomething())
            {
                admissions.Remove(Resident);
                return;
            }
            Person.stayInBuilding(Home);
            Inside = true;
            Person.timer_action = .5f;
            Testing.SimulationLab.Active?.Session.Add("watch.sheltered");
        }

        internal void Leave()
        {
            if (Inside && Person.data == Identity && Person.inside_building == Home && Person.isAlive())
                Person.exitBuilding();
        }
    }

    private static readonly Dictionary<long, Shelter> admissions = new();
    private static readonly List<long> expired = new();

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
            else if (seat.Inside) seat.Person.timer_action = .5f;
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
                if (actor.city == city && !actor.isInAir() && Fit(actor) && !actor.isWarrior() && !actor.isInsideSomething() &&
                    !MainWorldActorTasks.Instance.Owns(actor) && !ControllableUnit.isControllingUnit(actor))
                    board.Candidates.Add(actor);
            }
            board.Candidates.Sort(static (a,b) => b.getHealth() != a.getHealth() ?
                b.getHealth().CompareTo(a.getHealth()) : a.id.CompareTo(b.id));
            for (int i = 0; i < Math.Min(limit, board.Candidates.Count); i++)
                board.Defenders.Add(board.Candidates[i].id);
            board.Candidates.Clear();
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
            if (seats <= 0 || actor.isStarving() || actor.current_tile.zone?.city != city ||
                Risk(city, actor.current_tile) < .2f) continue;
            if (admissions.ContainsKey(actor.id)) continue;
            var destination = Refuge(actor, view, out var home);
            if (destination == null || destination == actor.current_tile && home == null) continue;
            var seat = home == null ? null : new Shelter(actor, home);
            if (seat != null) admissions.Add(seat.Resident, seat);
            if (MainWorldActorTasks.Instance.Travel(actor, destination, ActorTaskPlan.Evacuate,
                result => seat?.Arrive(result), valid: () => actor.city == city && Read(city).Mobilize &&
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
        float best = 144;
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
            if (d >= best || !CombatWorldService.CanEngageTarget(person, other)) continue;
            target = other;
            best = d;
        }
        if (target == null) return;
        person.setAttackTarget(target);
        CombatWorldService.WakeForNearbyThreat(person);
        Testing.SimulationLab.Active?.Session.Add("watch.guard");
    }

    /// <summary>个人已交战时由战术层控制移动，平民建议撤离，临时协防者与正规战士正常战斗。</summary>
    internal static bool Withdraw(Actor person) => person.city?.data != null && !person.isWarrior() &&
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
        home = actor.getHomeBuilding();
        if (home != null && home.isUsable() && home.city == city && Vacancy(home, true) &&
            home.current_tile.isSameIsland(origin) && Risk(city, home.current_tile) < .4f) return home.current_tile;
        home = null;
        int seen = 0;
        foreach (var building in city.buildings)
        {
            if (++seen > 96) break;
            if (VillageHomeService.IsEmptyShelter(actor, building) && Vacancy(building, false) &&
                Risk(city, building.current_tile) < .4f)
            {
                home = building;
                return building.current_tile;
            }
        }
        return SafeGround(actor, view);
    }

    internal static WorldTile SafeGround(Actor actor, View view)
    {
        var origin = actor.current_tile;
        var city = actor.city;
        WorldTile best = null;
        float bestValue = float.MinValue;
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
            if (value <= bestValue) continue;
            bestValue = value;
            best = tile;
        }
        return best;
    }
}
