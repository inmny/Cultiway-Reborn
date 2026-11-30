using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚边送出一片贴地流银，沿选定的方向滑到第一个触点。</summary>
/// <param name="order">施放的选点、伤害倍率和地块许可。</param>
/// <param name="spread">银带横向的铺开倍数。铺得越宽，滑行越短。</param>
/// <param name="appearance">随行程增长的银带外观。</param>
/// <param name="targets">同阵去重时，各路共享的人物选择记录。</param>
internal static partial class FlowSilverCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlowSilver", "element_root/iron",
        Cost, Range, 0f)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>正式登记用的编号、灵力费用、最大射程和基础金伤。</summary>
    internal const string AbilityId = "basic.flow_silver";
    internal const float Cost = 5f, Range = 7f, BaseDamage = 22f;

    /// <summary>第一段从脚边展开，第二段以固定速度贴地滑行。</summary>
    internal const float OpenAt = .21f, LaunchLead = .06f, OpenLead = 1.84f, Speed = 9.2f;

    /// <summary>碰上地块后多留一拍让银带压折和银屑散开。</summary>
    internal const float ObstacleFade = .37f, FoldFade = .22f;

    /// <summary>检查能否从当前脚点出手。点在范围内即可瞄准岸外或墙后。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选或用于定向的对象。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !HasFeet(source) ||
            FootHeight(source) > .16f || target.WorldScope?.IsValid() == false) return false;

        Vector2 aim = target.Object?.current_position ?? (Vector2)target.Position;
        float distance = (aim - source.current_position).sqrMagnitude;
        if (!(distance > .000001f && distance <= Range * Range)) return false;
        WorldTile aimTile = TileAt(map, aim);
        return aimTile != null && target.WorldScope?.Allows(AbilityId, aimTile) != false &&
            IsDry(TileAt(map, source.current_position), target.WorldScope);
    }
}
