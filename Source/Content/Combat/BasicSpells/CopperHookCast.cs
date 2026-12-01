using Cultiway.Core.Visuals.ActorActions;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>甩出一枚低飞铜钩，首触接地敌人后只结算一次短拉。</summary>
/// <param name="order">点地请求和本次施放的地块许可。</param>
/// <param name="anchor">城区术的实际发钩位置。</param>
/// <param name="drawInAt">同拍钩索一起收线的时刻。</param>
/// <param name="shared">本阵已扣中的人物。</param>
/// <param name="appearance">城区巨相的外观大小和生长时间。</param>
internal static partial class CopperHookCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CopperHook", "element_root/iron",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>登记编号、点地距离和施放灵力。</summary>
    internal const string AbilityId = "basic.copper_hook";
    internal const float Range = 4f, Cost = 5f;

    /// <summary>收腕、勾扣、贴地拉动和收钩的世界秒数。</summary>
    internal const float Windup = .115f, CaughtBeat = .055f;
    internal const float SlideTime = .12f, ReturnTime = .165f;

    /// <summary>钩头的低飞高度、最大半径和每秒飞过的格数。</summary>
    internal const float HookHeight = .36f, MaxRadius = .235f, Speed = 15f;

    /// <summary>畅通时的拉距，以及停在格边前和区分有效位移所留的余量。</summary>
    internal const float PullDistance = .52f, StopGap = .015f;

    /// <summary>区分铜钩仍在外飞、勾扣、撞到硬面或到点落空。</summary>
    internal enum Ending { Flying, Caught, Wall, Empty }

    /// <summary>支付前检查脚点和选点。可隔墙瞄准，让实际钩头在途中撞墙。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">正式入口收到的选点和地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || target.WorldScope?.IsValid() == false ||
            !WindStepCast.CanStartGroundStep(source) || ActorActionControl.IsBusy(source.id))
            return false;

        Vector2 start = source.current_position;
        float distance = ((Vector2)target.Position - start).sqrMagnitude;
        return distance > .000001f && distance <= Range * Range &&
            Grounded(map, source) && Allowed(TileAt(map, start), target) &&
            Allowed(TileAt(map, target.Position), target);
    }
}
