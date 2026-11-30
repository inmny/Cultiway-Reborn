using System;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两片低位影钩合拢时，只剪掉点选敌人原有的一份疾行。</summary>
/// <param name="order">已经受理的点选请求。</param>
/// <param name="recipient">受理时选中的人物。</param>
/// <param name="haste">受理时选中的疾行实体。</param>
/// <param name="scale">两片的展开尺度。收窄时用更快的行程和更小的合口范围。</param>
/// <param name="appearance">影膜的外观尺度和成形时间。</param>
internal static class ShadowShearsCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ShadowShears", "element_root/neg",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>供基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.shadow_shears";

    /// <summary>一次受理消耗的灵力和可点选的最大距离。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>起势、送影和收势的世界秒数，以及合口开始和脚边接触的尺度。</summary>
    internal const float Gather = .12f, Travel = .28f, Settle = .20f, CloseFrom = .78f, FootReach = .11f;

    /// <summary>支付前确认目标可达、确实敌对且已经持有疾行。</summary>
    /// <param name="source">准备施法的人物。</param>
    /// <param name="target">点选请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TrySelect(source, target, out _);

    /// <summary>只接受站在可达陆地、仍带有效疾行的活敌人。</summary>
    /// <param name="source">准备施法的人物。</param>
    /// <param name="target">点选请求。</param>
    /// <param name="active">受理时选中的原状态。</param>
    private static bool TrySelect(Actor source, in ActiveAbilityTarget target, out Entity active)
    {
        active = default;
        return target.Object is Actor actor && CanReach(source, actor, target) &&
            actor.current_tile.Type is { block: false, wall: false } && actor.current_tile.top_type?.wall != true &&
            StatusEffects.HasteBlessing != null && CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.HasteBlessing, out active);
    }

    /// <summary>按当前关系、距离和实脚高度确认仍能碰到原目标。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="actor">点选的受术者。</param>
    /// <param name="target">本次施放的阵营与地图许可。</param>
    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget target) =>
        source?.data != null && actor?.data != null &&
        SkillTargetRelationResolver.IsHostile(source, actor, target.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .03f &&
        !actor.isAffectedByLiquid() && !actor.asset.is_boat &&
        actor.current_tile is { Type: { ground: true, liquid: false } } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    internal static Vector3 Tip(Vector3 centre, Vector2 axis, float amount, bool late, float scale)
    {
        float fold = late ? Mathf.InverseLerp(.46f, 1f, amount) : Mathf.InverseLerp(.27f, .86f, amount);
        float opening = (.28f + .52f * Mathf.Sin(Mathf.PI * amount)) * (1f - fold * fold);
        Vector3 side = new(-axis.y, axis.x, 0f);
        return centre + side * ((late ? opening : -opening) * scale) +
            Vector3.forward * (.07f * Mathf.Sin(Mathf.PI * amount));
    }

    internal static void FindBlock(MapBox map, Vector3 from, Vector3 to, Kingdom kingdom, long source,
        Func<WorldTile, bool> allows, ref float first, ref Vector3 point)
    {
        AbilityCapsule start = Point(from), end = Point(to);
        Bounds swept = AbilityContactIndex.Swept(start, end);
        for (int row = Mathf.CeilToInt(swept.min.y) - 1; row <= Mathf.FloorToInt(swept.max.y); row++)
        for (int column = Mathf.CeilToInt(swept.min.x) - 1; column <= Mathf.FloorToInt(swept.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                allows(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, swept.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, swept.extents.z + .01f));
            if (!AbilityPairSweep.Find(start, end, cell, cell, out float at, out Vector3 surface, out _) ||
                at >= first) continue;
            first = at;
            point = surface;
        }

        if (!ConstructedAbilityService.TryClipDampenRay(start, end, kingdom,
                source, out float shieldAt, out Vector3 shield) || shieldAt >= first) return;
        first = shieldAt;
        point = shield;
    }

    /// <summary>把刃尖和脚点交给共用的连续碰触判断。</summary>
    /// <param name="point">这一帧的真实位置。</param>
    /// <param name="radius">脚点附近的接触范围。</param>
    internal static AbilityCapsule Point(Vector3 point, float radius = 0f) => new(0, point, point, radius, null);

    internal static bool HasOriginalHaste(Actor recipient, Entity haste)
    {
        if (haste.IsNull || haste.Tags.Has<TagRecycle>() ||
            haste.GetComponent<StatusComponent>().Type != StatusEffects.HasteBlessing ||
            haste.TryGetComponent(out AliveTimeLimit limit) && haste.GetComponent<AliveTimer>().value >= limit.value)
            return false;

        foreach (var relation in recipient.GetExtend().E.GetRelations<StatusRelation>())
            if (relation.status == haste) return true;
        return false;
    }
}
