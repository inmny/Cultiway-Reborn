using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一口叶风送到点中的原版麦株，触穗时推进一个生长阶段。</summary>
internal static class GrainBreathCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GrainBreath", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>能力编号、灵力代价和点选距离。</summary>
    internal const string AbilityId = "basic.grain_breath";
    internal const float Cost = 3f, Range = 4f;

    /// <summary>出手、触穗和两种收势的世界秒数。</summary>
    internal const float ReleaseAt = .07f, ContactAt = .34f, SettleFor = .30f, EmptyFor = .13f;

    /// <summary>支付前只读检查距离和麦株是否可以生长。</summary>
    /// <param name="source">准备施放的人物。</param>
    /// <param name="target">正式入口收到的点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => FindTile(source, target) != null;

    /// <summary>从地图点选取唯一的一格，以麦株所在位置量距离。</summary>
    /// <param name="source">用当前位置判断距离的人物。</param>
    /// <param name="target">玩家点选的地图位置。</param>
    private static WorldTile FindTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2 point = target.Position;
        if (!((point - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile site = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        Building candidate = site?.building;
        return candidate != null && candidate.current_tile == site &&
               ((Vector2)site.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
               CanGrow(site, candidate, target.WorldScope) ? site : null;
    }

    /// <summary>只接受能在当前时代生长、种在田里且未成熟的原版麦株。</summary>
    /// <param name="tile">作物占据的一格田。</param>
    /// <param name="crop">当时占据该格的作物。</param>
    /// <param name="scope">本次施放的世界许可。</param>
    internal static bool CanGrow(WorldTile tile, Building crop, ConstructionWorldScope scope) =>
        GrowthBlock(tile, crop, scope) == null;

    /// <summary>在受理和触穗时共用的生长检查。触穗落空时记录实际拦下它的条件。</summary>
    /// <param name="tile">麦株占据的田格。</param>
    /// <param name="crop">正在检查的麦株。</param>
    /// <param name="scope">本次施放的世界许可。</param>
    private static string GrowthBlock(WorldTile tile, Building crop, ConstructionWorldScope scope)
    {
        if (crop.data == null || crop.asset.id != "wheat" || !crop.asset.can_be_grown ||
            crop.component_wheat is not { } growth) return "催穗失效·已非可生长麦株";
        if (growth.isMaxLevel()) return "催穗失效·麦株已熟";
        if (!crop.isUsable() || !crop.isNormal() || crop.getHealth() <= 0) return "催穗失效·麦株状态异常";
        if (!crop.isAnimationState(BuildingAnimationState.Normal)) return "催穗失效·麦株动作未结束";
        if (!World.world_era.flag_crops_grow) return "催穗失效·时令不宜";
        if (!tile.Type.farm_field) return "催穗失效·田格已变";
        if (tile.isFrozen()) return "催穗失效·田格已冻";
        if (!tile.canGrow()) return "催穗失效·田格不能生长";
        return scope == null || scope.IsValid() && scope.Allows(AbilityId, tile) ? null : "催穗失效·世界许可已变";
    }

    internal static int AdvanceOneStep(Building crop)
    {
        Wheat growth = crop.component_wheat;
        int before = growth.getCurrentLevel();
        float nextStep = crop.asset.growth_time * (before + 1);
        growth.update(Mathf.Max(0f, nextStep - crop.data.grow_time));
        return growth.getCurrentLevel() - before;
    }
}
