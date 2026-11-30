using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿瞄准方向举起一柄临时铁槌，只在槌脚落地时结算一次。</summary>
/// <param name="order">正式受理交来的目标、倍率和任务边界。</param>
/// <param name="headScale">槌头及真实落击范围的尺寸倍率。</param>
/// <param name="appearance">铁槌巨相的尺寸和成形速度。</param>
/// <param name="targets">同一阵中已经受击的人。</param>
internal static class IronHammerCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.IronHammer", "element_root/iron",
        Cost, Range, 0f)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>正式登记编号、受理灵力和可选方向的最远瞄准距离。</summary>
    internal const string AbilityId = "basic.iron_hammer";
    internal const float Cost = 6f, Range = 2.5f;

    /// <summary>槌脚中心离施术者的距离，及椭圆沿出手方向与横向的半径。</summary>
    internal const float Reach = 1.8f, HalfDepth = .46f, HalfWidth = .72f;

    /// <summary>向下发力和触地的时点，以及触地后还身与散尽的时长。</summary>
    internal const float ReleaseAt = .20f, LandAt = .32f, RecoverAfter = .17f, FinishAfter = .31f;
    internal const float GrandReleaseAt = .74f, GrandLandAt = 1.22f, GrandFinishAfter = .68f;
    internal const float HeadHeight = .33f;

    /// <summary>槌脚够得到的离地高度，以及交给普通减伤和屏障的基础铁伤。</summary>
    internal const float GroundReach = .30f, BaseDamage = 28f;

    /// <summary>受理前核对真正要砸的地块，地图边缘或任务禁区内的落点可以提前拒绝。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">公共入口已确认过的目标请求。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        Vector2 aim = target.Object?.current_position ?? (Vector2)target.Position;
        Vector2 point = (Vector2)source.current_position + AimDirection(source, aim) * Reach;
        return Allows(World.world, target.WorldScope, point);
    }

    /// <summary>取实际瞄准方向，原地选点时沿用人物当前朝向。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="aim">地图上指向的位置。</param>
    internal static Vector2 AimDirection(Actor source, Vector2 aim)
    {
        Vector2 direction = (aim - (Vector2)source.current_position).normalized;
        return direction != Vector2.zero ? direction : source.flip ? Vector2.right : Vector2.left;
    }

    /// <summary>核对地块存在且仍在世界任务允许的范围内。</summary>
    /// <param name="map">本次施放所属的世界。</param>
    /// <param name="scope">可选的世界任务边界。</param>
    /// <param name="point">要核对的地图坐标。</param>
    private static bool Allows(MapBox map, ConstructionWorldScope scope, Vector2 point)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && scope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>用槌脚的长宽判断一个脚点是否位于击中区内。</summary>
    /// <param name="offset">从槌脚中心到脚点的地面偏移。</param>
    internal static bool InFootprint(Vector2 offset, Vector2 forward, Vector2 side, float halfDepth, float halfWidth)
    {
        float depth = Vector2.Dot(offset, forward) / halfDepth;
        float across = Vector2.Dot(offset, side) / halfWidth;
        return depth * depth + across * across <= 1f;
    }
}
