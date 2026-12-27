using System.Linq;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Crafting;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.ControlledTasks;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

/// <summary>生产选择先核对工位与实物。丹方、炼器、研究共用正式工序的材料判定。</summary>
internal static partial class DailyWork
{
    /// <summary>已有丹方能开炉时优先投料，只有没有整炉可做时才考虑研究。</summary>
    private static void Production(ActorExtend owner, int level, PersonalPlan plan, ref WorkChoice choice, out bool research)
    {
        int value = plan.Priorities.Craft - plan.Period.Cost(8);
        research = false;
        if (level < XianLevels.Jindan) return;
        var actor = owner.Base;
        if (Workshop.Site(actor, out _) == null)
        {
            Testing.SimulationLab.Active?.Session.Record("ai.blocked.site", actor.id);
            return;
        }
        var market = FinishedGoods.In(actor.city);
        bool brew = GeneralSettings.EnableElixirSystems;
        bool refine = level >= XianLevels.Yuanying && GeneralSettings.EnableArtifactSystems &&
            (!owner.HasItem<Artifact>() || market.Shortage(Goods.Artifact) > 0);
        if (!brew && !refine) return;
        bool material = owner.GetItems().Any(MaterialWorkshop.Available);
        bool knows = brew && market.NeedsFormula(owner);
        if (knows && material && FinishedGoods.Order(owner) != null)
        {
            SupplyOrders.Satisfied(actor);
            choice.Offer(ActorJobs.ElixirCrafter.id, value + 22);
            if (refine && !owner.HasItem<Artifact>()) choice.Offer(ActorJobs.ArtifactCrafter.id, value + 20);
            return;
        }
        if (knows && material) Knowledge.Inquiry.Observe(owner, Knowledge.Motive.Shortage);
        if (knows || refine && !material) SupplyOrders.Request(owner, knows, refine);
        else SupplyOrders.Satisfied(actor);
        if (!material)
        {
            Testing.SimulationLab.Active?.Session.Record("ai.blocked.material", actor.id);
            return;
        }
        if (refine && market.Commission(actor) != null) choice.Offer(ActorJobs.ArtifactCrafter.id, value + 16);
        research = brew && ResearchStock(owner).Any();
        if (research)
            choice.Offer(ActorJobs.ElixirFinder.id, 50 + plan.StudyWait * 6,
                plan.StudyWait >= 4 ? WorkTier.Goal : WorkTier.Routine);
    }

    /// <summary>研究只使用和已知丹方无关的材料。若已有整炉可做，先进入开炉流程。</summary>
    internal static System.Collections.Generic.IEnumerable<Friflo.Engine.ECS.Entity> ResearchStock(ActorExtend owner)
    {
        var known = owner.GetAllMaster<ElixirAsset>().Select(entry => entry.Item1)
            .Where(recipe => recipe?.ingredients != null).SelectMany(recipe => recipe.ingredients).ToArray();
        foreach (var item in owner.GetItems())
        {
            if (!ElixirDiscoveryCommandConfigurator.IsValidMaterial(item)) continue;
            if (known.Length > 0)
            {
                var profile = Semantics.IngredientSemanticService.Build(item);
                if (known.Any(slot => slot.Match(item, profile) >= 0)) continue;
            }
            yield return item;
        }
    }

    /// <summary>使用实际丹方可行性，材料占用和替代规则由炼制服务决定。</summary>
    internal static ElixirAsset ReadyRecipe(ActorExtend owner)
    {
        foreach (var entry in owner.GetAllMaster<ElixirAsset>())
            if (entry.Item1 != null && entry.Item1.QueryInventoryForIngredients(owner, out _)) return entry.Item1;
        return null;
    }
}

/// <summary>先走住宅，缺少住宅时在本城安全空地支起临时工位。原有工序和支付由各行为继续处理。</summary>
internal sealed class Workshop : BehCityActor
{
    /// <summary>选点和执行核查使用同一地形条件。</summary>
    internal static WorldTile Site(Actor actor, out Building home)
    {
        home = actor.getHomeBuilding();
        if (actor.current_tile == null) return null;
        if (home != null && home.isUsable() && !home.current_tile.isOnFire() &&
            actor.current_tile.isSameIsland(home.current_tile)) return home.current_tile;
        home = null;
        if (actor.city == null) return null;
        if (Safe(actor, actor.current_tile)) return actor.current_tile;
        foreach (var tile in actor.current_tile.neighbours)
            if (Safe(actor, tile)) return tile;
        return null;
    }

    /// <summary>只在所属城市的安全可达地面操作。</summary>
    internal static bool Safe(Actor actor, WorldTile tile) => actor.city != null && tile?.zone?.city == actor.city &&
        CultivationEnvironmentService.CanMeditateOutside(actor, tile);

    /// <inheritdoc />
    public override BehResult execute(Actor actor)
    {
        actor.beh_tile_target = Site(actor, out var building);
        actor.beh_building_target = building;
        return actor.beh_tile_target == null ? BehResult.Stop : BehResult.Continue;
    }
}

/// <summary>到场时再查地形与产权，露天作业不要求进入建筑。</summary>
internal sealed class WorkshopArrival : BehCityActor
{
    /// <summary>原版进屋动作。</summary>
    private readonly BehStayInBuildingTarget enter = new();

    /// <inheritdoc />
    public override BehResult execute(Actor actor)
    {
        if (actor.beh_building_target is { } home)
            return home == actor.getHomeBuilding() && home.isUsable() && !home.current_tile.isOnFire()
                ? enter.execute(actor) : BehResult.Stop;
        if (!Workshop.Safe(actor, actor.current_tile)) return BehResult.Stop;
        Testing.SimulationLab.Active?.Session.Record("ai.site.outdoors", actor.id);
        return BehResult.Continue;
    }
}
