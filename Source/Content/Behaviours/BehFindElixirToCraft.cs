using ai.behaviours;
using Cultiway.Content.Crafting;
using Cultiway.Core.ControlledTasks;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Behaviours;

public class BehFindElixirToCraft : BehCityActor
{
    public override BehResult execute(Actor actor)
    {
        // 读档后的半成品保留材料与进度，直接继续原有炼制。
        if (actor.GetExtend().HasItem<Components.CraftingElixir>()) return BehResult.Continue;
        if (ControlledTaskOrderService.TryGetActiveOrderId(actor.getID(), out long orderId))
        {
            if (!ControlledTaskOrderService.TryTakeExecutionContext(actor.getID(),
                    out ControlledElixirCraftContext context))
            {
                ControlledTaskOrderService.ReportExecutionFailure(actor,
                    "Cultiway.ControlledTask.Reason.ExecutionContextMissing");
                return BehResult.Continue;
            }

            if (CraftSessionService.TryBeginElixir(actor, context.RecipeId, orderId,
                    out _, out string reasonLocaleKey))
                ControlledTaskOrderService.MarkExecutionCommitted(actor, true);
            else
                ControlledTaskOrderService.ReportExecutionFailure(actor, reasonLocaleKey);
            return BehResult.Continue;
        }

        var recipe = Autonomy.FinishedGoods.Order(actor.GetExtend());
        if (recipe == null) return BehResult.Stop;
        if (!CraftSessionService.TryBeginElixir(actor, recipe.id, 0, out var product, out _)) return BehResult.Stop;
        Autonomy.FinishedGoods.In(actor.city).Started(product, 0);
        return BehResult.Continue;
    }
}
