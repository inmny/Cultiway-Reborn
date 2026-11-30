using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在干地槽口的两侧各划一次砂板，整次只把最先碰到的敌人交给受击结算。</summary>
/// <param name="order">点选请求、伤害倍率与允许使用的地图范围。</param>
internal static partial class SandJawsCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SandJaws", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记编号、灵力代价和以施术者为中心的点选距离。</summary>
    internal const string AbilityId = "basic.sand_jaws";
    internal const float Cost = 5f, Range = 3.8f;

    /// <summary>两扇各自只滑行一小段，收势只留下很短的落砂。</summary>
    internal const float Stroke = .23f, Crumble = .26f;
    internal const float GrandCrumble = .78f;
    internal const float FirstStroke = .12f, SecondStroke = .165f;
    internal const float Outside = 1.74f, Inside = .435f, Damage = 13f;

    /// <summary>支付前检查点选距离、干地和地图许可。</summary>
    /// <param name="source">以当前脚位量距的施术者。</param>
    /// <param name="target">实际的点地请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null ||
            !(((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range) ||
            target.WorldScope?.IsValid() == false) return false;

        WorldTile tile = TileAt(World.world, target.Position);
        return IsDry(tile) && target.WorldScope?.Allows(AbilityId, tile) != false;
    }
}
