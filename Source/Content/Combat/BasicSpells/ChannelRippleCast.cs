using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从原版浅水送出一次水脉，在最先触到的敌人脚边收束。</summary>
/// <param name="order">正式入口提供的选点和任务许可。</param>
/// <param name="appearance">巨相潮翼和卷脊的外观规模与增长时间。</param>
internal static class ChannelRippleCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ChannelRipple", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>基础法术编号、灵力费用、直行格数和减伤前的水伤。</summary>
    internal const string AbilityId = "basic.channel_ripple";
    internal const float Cost = 4f, Range = 4f, BaseDamage = 16f;

    /// <summary>水脉每世界秒走过的格数及散沫时长。</summary>
    internal const float Speed = 8f, Fade = .34f;

    /// <summary>支付前验证低脚点确实在浅水里，选点在地图内并给出明确方向，允许向岸边出手。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">用于定向的选点与地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !HasFeet(source) ||
            WetFoot(source).z > ChannelRipplePath.FootHeight ||
            target.Object != null || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 aim = target.Position;
        float lengthSquared = (aim - source.current_position).sqrMagnitude;
        if (!(lengthSquared > .000001f && lengthSquared <= Range * Range)) return false;
        WorldTile aimTile = ChannelRipplePath.TileAt(map, aim);
        return aimTile != null && target.WorldScope?.Allows(AbilityId, aimTile) != false &&
            ChannelRipplePath.Boundary(ChannelRipplePath.TileAt(map, source.current_position), target.WorldScope) ==
            ChannelRipplePath.Edge.None;
    }

    /// <summary>取得实际平面脚点，并计入原版跳跃或离地高度。</summary>
    /// <param name="actor">实际人物。</param>
    internal static Vector3 WetFoot(Actor actor)
    {
        Vector3 point = SpatialActorPose.Foot(actor);
        point.z = Mathf.Max(0f, point.z) + Mathf.Max(0f, actor.move_jump_offset.y);
        return point;
    }

    /// <summary>排除没有可接触脚点的载具、乘员和离水飞行者。</summary>
    /// <param name="actor">本次要核对脚点的原版人物。</param>
    internal static bool HasFeet(Actor actor) =>
        !actor.asset.is_boat && !actor.isInsideSomething() && !actor.isInAir();
}
