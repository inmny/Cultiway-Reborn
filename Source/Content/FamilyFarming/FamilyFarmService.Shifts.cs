using System;
using System.Linq;
using Cultiway.Content.Crafting;
using Cultiway.Content.VillageDuties;
using Cultiway.Core;

namespace Cultiway.Content.FamilyFarming;

public static partial class FamilyFarmService
{
    /// <summary>现场工人与委托工共用本月的农务名额。搬运已在手中的物资仍可收尾。</summary>
    internal static bool Delegated(Actor actor)
    {
        var ledger = State(actor.city).Data;
        return ledger.ServiceMonth == WorldCalendar.MonthIndex(World.world.getCurWorldTime()) &&
               ledger.Crew.Contains(actor.id);
    }

    /// <summary>一次现场交付只记实际工次。当前月的交付者不会再被征作整月短工。</summary>
    internal static void Charge(Actor actor)
    {
        var data = State(actor.city).Data;
        long month = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        if (data.ServiceMonth != month) Reset(data, month);
        data.Shifts.TryGetValue(actor.id, out int used);
        data.Shifts[actor.id] = Math.Min(Workload.MonthlyShifts, used + 1);
        if (used + 1 >= Workload.MonthlyShifts) data.Crew.Add(actor.id);
    }

    private static void Reset(FamilyFarmData data, long month)
    {
        data.ServiceMonth = month;
        data.Settled = false;
        data.Shifts.Clear();
        data.Crew.Clear();
    }

    /// <summary>按实际吞吐量写入本市当月出勤，未分配的工次仍可现场领取。</summary>
    internal static void SettleCrew(FarmState state, long spent)
    {
        var data = state.Data;
        foreach (long person in data.Crew.OrderBy(x => x).ToArray())
        {
            if (data.Shifts.ContainsKey(person)) continue;
            int paid = (int)Math.Min(Workload.MonthlyShifts, spent);
            spent -= paid;
            if (paid < Workload.MonthlyShifts) data.Crew.Remove(person);
            if (paid <= 0) continue;
            data.Shifts[person] = paid;
            Core.Testing.ExperimentSession.Current?.Add("farm.delegated", 1);
            Core.Testing.ExperimentSession.Current?.Add("farm.shifts", paid);
        }
    }

    /// <summary>缺粮时先用现有农户，再从空闲本村劳动者中征集短工。已派工、离境和交战者不能出第二份工。</summary>
    /// <param name="state">本村现有的土地和人员。</param>
    /// <param name="month">实际交割月，不能用今天的居民补过去的劳动。</param>
    /// <param name="requested">按现粮与缺口核定的工月上限。</param>
    internal static int Delegate(FarmState state, long month, int requested)
    {
        var city = state.City;
        var ledger = state.Data;
        if (month != WorldCalendar.MonthIndex(World.world.getCurWorldTime()) || ledger.ServiceMonth == month && ledger.Settled)
            return 0;
        if (ledger.ServiceMonth != month) Reset(ledger, month);
        ledger.Settled = true;
        if (requested <= 0 || !VillageDutyService.IsWorkMonth(city) || city.isInDanger()) return 0;
        int limit = Math.Min(requested, WorkCapacity(city, city.units.Count));
        int allocated = 0, prior = ledger.Crew.Count;
        bool owned = IsPrivate(city);
        void Offer(Actor worker)
        {
            if (ledger.Crew.Count - prior >= limit || !VillageDutyService.IsResident(worker) || !worker.isAdult() ||
                worker.city != city || worker.current_tile?.zone?.city != city || worker.isWarrior() ||
                worker.isCityLeader() || worker.isKing() || !worker.canWork() || worker.is_unconscious || Core.ActorAI.MainWorldActorTasks.Instance.Owns(worker) ||
                ledger.Shifts.ContainsKey(worker.id) || works.ContainsKey(worker.id) || ModClass.I.SubWorldManager.IsAway(worker) ||
                !VillageDutyService.CanChangeAssignment(worker) || !VillageDutyService.SafeWorkSite(city, worker.current_tile) ||
                worker.inventory.getResource(RawGrainId) > 0 || worker.inventory.getResource("wheat") > 0) return;
            if (worker.citizen_job != CitizenJobLibrary.farmer &&
                (worker.citizen_job != null || VillageDutyService.Classify(worker) != VillageResidentKind.Worker)) return;
            if (!ledger.Crew.Add(worker.id)) return;
            if (owned && allocated++ < 2 && state.Land.Count < 4 * limit)
                EnsureLand(state, OwnerOf(worker), 1, worker.current_tile, worker);
        }
        foreach (var farmers in state.Farmers.Values)
        {
            foreach (var worker in farmers) Offer(worker);
            if (ledger.Crew.Count - prior >= limit) break;
        }
        foreach (var worker in city.units)
        {
            if (ledger.Crew.Count - prior >= limit) break;
            Offer(worker);
        }
        return ledger.Crew.Count - prior;
    }
}
