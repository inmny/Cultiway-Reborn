using ai.behaviours;
using Cultiway.Const;
using Cultiway.Content.Sects;
using Cultiway.Core.ControlledTasks;

namespace Cultiway.Content.Behaviours;

public class BehWriteSkillbook : BehCityActor
{
    public override BehResult execute(Actor actor)
    {
        if (ControlledTaskOrderService.TryGetActiveOrderId(actor.getID(), out _))
        {
            if (!ControlledTaskOrderService.TryTakeExecutionContext(actor.getID(),
                    out ControlledScriptureWriteContext context))
            {
                ControlledTaskOrderService.ReportExecutionFailure(actor,
                    "Cultiway.ControlledTask.Reason.ExecutionContextMissing");
                return BehResult.Continue;
            }

            if (ScriptureWritingService.TryWrite(actor, context, out string reasonLocaleKey))
            {
                ControlledTaskOrderService.MarkExecutionCommitted(actor);
                Crafting.Workload.Complete(actor, "book");
            }
            else
                ControlledTaskOrderService.ReportExecutionFailure(actor, reasonLocaleKey);
            return BehResult.Continue;
        }

        bool wrote = false;
        if (SectScriptureContributionPlanner.TryPickSkillbookTarget(actor, out var target, out var skill))
            wrote = ScriptureWritingService.TryWriteSkill(actor, target, skill, out _);
        if (wrote)
            Crafting.Workload.Complete(actor, "book");
        return BehResult.Continue;
    }
}
