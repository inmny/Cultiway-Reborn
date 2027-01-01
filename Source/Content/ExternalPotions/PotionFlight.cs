using Cultiway.Const;

namespace Cultiway.Content.ExternalPotions;

/// <summary>只提供飞行资格与落脚条件。起落、返航和跨界交还由远行系统处理。</summary>
internal static class PotionFlight
{
    /// <summary>不要求修仙境界、武器或飞行法器。</summary>
    internal static bool Eligible(Actor actor) => GeneralSettings.EnableSkillSystems &&
        PotionWorld.Get(actor)?.CanFly == true && !actor.asset.is_boat;

    /// <summary>同岛沿用原有规则，跨岛只允许飞往可以降落的地块。</summary>
    internal static bool CanReach(Actor actor, WorldTile goal) => actor.current_tile.isSameIsland(goal) ||
        Eligible(actor) && CanLand(actor, goal);

    /// <summary>水生物回落到水中，其他单位不能把海面当作终点。</summary>
    internal static bool CanLand(Actor actor, WorldTile tile) =>
        actor.isWaterCreature() && !actor.asset.force_land_creature
            ? tile?.Type?.liquid == true && !tile.Type.lava && !tile.Type.damage_units
            : PotionSearch.Safe(tile);
}
