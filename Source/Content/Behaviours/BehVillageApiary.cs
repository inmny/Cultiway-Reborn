using ai.behaviours;
using Cultiway.Content.VillageDuties;

namespace Cultiway.Content.Behaviours;

/// <summary>选择本村蜂巢或新址，下一步沿用原版步行。</summary>
internal sealed class BehChooseHive : BehCityActor
{
    /// <inheritdoc/>
    public override BehResult execute(Actor actor)
    {
        actor.beh_tile_target = VillageApiary.Choose(actor);
        return actor.beh_tile_target == null ? BehResult.Stop : BehResult.Continue;
    }
}

/// <summary>完成养护后结束本次任务，采蜜则继续交给原版。</summary>
internal sealed class BehTendHive : BehCityActor
{
    /// <inheritdoc/>
    public override BehResult execute(Actor actor) =>
        VillageApiary.Tend(actor) ? BehResult.Continue : BehResult.Stop;
}

/// <summary>动画期间若蜂蜜已被另一人取走，停止本次采收。</summary>
internal sealed class BehCheckHiveHarvest : BehCityActor
{
    /// <inheritdoc/>
    public override BehResult execute(Actor actor) =>
        VillageApiary.Ready(actor) ? BehResult.Continue : BehResult.Stop;
}
