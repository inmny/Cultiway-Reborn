using Cultiway.Debug;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Sects;

public static class SectScriptureStudyService
{
    [Hotfixable]
    public static bool TryStudy(Actor actor)
    {
        SectScriptureStudyPlan plan;
        if (Core.ControlledTasks.ControlledTaskOrderService.TryTakeExecutionContext(actor.id, out StudySelection.Choice selection))
        {
            var book = World.world.books.get(selection.Id);
            if (!StudySelection.CanStudy(actor, book) ||
                StudySelection.Local(actor, book) && actor.current_tile?.zone?.city != actor.city) return false;
            plan = new SectScriptureStudyPlan(book, StudySelection.Cost(actor, book), 1, 1);
        }
        else if (!SectScriptureStudyPlanner.TryCreatePlan(actor, out plan))
        {
            SectVerifyLog.Log("StudyScriptureTask", $"actor={SectVerifyLog.Actor(actor)} result=false reason=no_plan");
            return false;
        }

        if (plan.Cost > 0 && !actor.TrySpendSectContribution(plan.Cost))
        {
            SectVerifyLog.Log("StudyScriptureTask", $"actor={SectVerifyLog.Actor(actor)} book={SectVerifyLog.Book(plan.Book)} cost={plan.Cost} available={actor.GetAvailableSectContribution()} result=false reason=not_enough_contribution");
            return false;
        }

        plan.OnPaid?.Invoke();
        plan.Book.readIt();
        actor.beh_book_target = plan.Book;
        Sect sect = actor.GetExtend().sect;
        SectVerifyLog.Log("StudyScriptureTask", $"sect={SectVerifyLog.Sect(sect)} actor={SectVerifyLog.Actor(actor)} book={SectVerifyLog.Book(plan.Book)} candidates={plan.CandidateCount} score={plan.Score:F1} cost={plan.Cost} available={actor.GetAvailableSectContribution()} result=true");
        Testing.SimulationLab.Active?.Session.Record("sect.studied", actor.id);
        return true;
    }
}
