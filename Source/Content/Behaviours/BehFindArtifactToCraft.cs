using System.Collections.Generic;
using System.Linq;
using ai.behaviours;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Crafting;
using Cultiway.Core.ControlledTasks;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Behaviours;

public class BehFindArtifactToCraft : BehCityActor
{
    public override BehResult execute(Actor actor)
    {
        // 读档后的半成品保留材料与进度，直接继续原有炼制。
        if (actor.GetExtend().HasItem<Components.CraftingArtifact>()) return BehResult.Continue;
        if (ControlledTaskOrderService.TryGetActiveOrderId(actor.getID(), out long orderId))
        {
            if (!ControlledTaskOrderService.TryTakeExecutionContext(actor.getID(),
                    out ControlledArtifactCraftContext context))
            {
                ControlledTaskOrderService.ReportExecutionFailure(actor,
                    "Cultiway.ControlledTask.Reason.ExecutionContextMissing");
                return BehResult.Continue;
            }

            if (CraftSessionService.TryForge(actor, context.Materials, orderId, context.Mold, context.Patterns,
                    out _, out string reasonLocaleKey))
                ControlledTaskOrderService.MarkExecutionCommitted(actor, true);
            else
                ControlledTaskOrderService.ReportExecutionFailure(actor, reasonLocaleKey);
            return BehResult.Continue;
        }

        List<Entity> available = actor.GetExtend().GetItems()
            .Where(ArtifactCraftCommandConfigurator.IsValidMaterial)
            .ToList();
        if (available.Count == 0)
        {
            Testing.SimulationLab.Active?.Session.Record("blocked.refine.material", actor.id);
            return BehResult.Stop;
        }
        var customer = actor.city == null ? actor : Autonomy.FinishedGoods.In(actor.city).Commission(actor);
        if (customer == null) return BehResult.Stop;
        Entity[] ingredients = ArtifactIngredientPlanner.Select(actor, available, customer);
        if (!CraftSessionService.TryBeginArtifact(actor, ingredients, 0, out var item, out _)) return BehResult.Stop;
        item.GetComponent<Components.CraftSession>().customer_id = customer.id;
        if (actor.city != null) Autonomy.FinishedGoods.In(actor.city).Started(item, customer.id);
        if (customer != actor) Testing.SimulationLab.Active?.Session.Record("goods.commission", actor.id, item.Pid);
        return BehResult.Continue;
    }
}
