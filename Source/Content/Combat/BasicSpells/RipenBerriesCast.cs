using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using HarmonyLib;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让点中的原版果灌木提前完成一次结果。</summary>
internal static class RipenBerriesCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RipenBerries", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>共用登记编号、灵力消耗及点选距离。</summary>
    internal const string AbilityId = "basic.ripen_berries";
    internal const float Cost = 4f, Range = 5f;

    /// <summary>原版采摘后等待再次结果的时间。</summary>
    private static readonly AccessTools.FieldRef<BuildingFruitGrowth, float> GrowthDelay =
        AccessTools.FieldRefAccess<BuildingFruitGrowth, float>("_resource_reset_time");

    /// <summary>供正式点选入口在支付前验证。</summary>
    /// <param name="source">准备施术的人物。</param>
    /// <param name="target">点选坐标和许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => FindTile(source, target) != null;

    internal static bool CanChooseBush(Actor source, in ActiveAbilityTarget target) => FindTile(source, target, false) != null;

    /// <summary>只取点中的原株，成熟灌木在原版生成时有果，采空后才进入待结果状态。</summary>
    /// <param name="source">用当前位置判断点选距离的人物。</param>
    /// <param name="target">地块点选和世界许可。</param>
    private static WorldTile FindTile(Actor source, in ActiveAbilityTarget target, bool needsEmpty = true)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;

        Vector2 point = target.Position;
        if (!((point - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        Building candidate = tile?.building;
        if (!IsRipeBush(candidate) || needsEmpty && candidate.hasResourcesToCollect()) return null;

        WorldTile root = candidate.current_tile;
        return root?.building == candidate && ((Vector2)root.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
               IsAllowed(target.WorldScope, tile, root) ? tile : null;
    }

    /// <summary>判断原版果灌木仍活着、成熟且采空。</summary>
    /// <param name="candidate">当前占据目标格的灌木。</param>
    private static bool IsEmptyBush(Building candidate) =>
        IsRipeBush(candidate) && !candidate.hasResourcesToCollect();

    private static bool IsRipeBush(Building candidate) =>
        candidate?.data != null && candidate.asset.id == "fruit_bush" && candidate.component_fruit_growth != null &&
        candidate.isNormal() && candidate.isUsable() && candidate.getHealth() > 0 &&
        candidate.isAnimationState(BuildingAnimationState.Normal) && !candidate.isUnderConstruction() &&
        candidate.isFullyGrown();

    /// <summary>复核点中格和主格的行动许可。</summary>
    /// <param name="scope">任务给出的动态许可，手动点选时可为空。</param>
    /// <param name="picked">玩家点中的占地格。</param>
    /// <param name="root">该株的主格。</param>
    private static bool IsAllowed(ConstructionWorldScope scope, WorldTile picked, WorldTile root) =>
        scope == null || scope.IsValid() && scope.Allows(AbilityId, picked) &&
        (picked == root || scope.Allows(AbilityId, root));

    internal static float ReadDelay(Building plant) => GrowthDelay(plant.component_fruit_growth);

    internal static bool TryRipen(Building plant, float startDelay)
    {
        if (!IsEmptyBush(plant) || ReadDelay(plant) > startDelay) return false;
        BuildingFruitGrowth state = plant.component_fruit_growth;
        GrowthDelay(state) = 0f;
        state.update(0f);
        return plant.hasResourcesToCollect();
    }
}
