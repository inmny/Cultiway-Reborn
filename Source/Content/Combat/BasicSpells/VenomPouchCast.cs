using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一团浓毒抛到近处。只有碰到开放地面的一拍能给敌人上毒。</summary>
/// <param name="order">正式施放受理的目标、敌我归属及地图许可。</param>
/// <param name="appearance">本次浓滴外层的大小与增长时间。</param>
internal static partial class VenomPouchCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VenomPouch", "skill_modifiers/poison",
        Cost, Range, Radius)
;

    /// <summary>登记用的编号、灵力消耗、点选距离与落地半径。</summary>
    internal const string AbilityId = "basic.venom_pouch";
    internal const float Cost = 4f, Range = 4f, Radius = .90f;

    /// <summary>浓滴腹部半径，也是查找实际挡面和地面时使用的半径。</summary>
    internal const float DropRadius = .29f;

    /// <summary>起手、碰撞步长和溅滴收尾的世界秒数。</summary>
    internal const float ReleaseAt = .12f, SweepStep = .0125f, SplashTime = .34f;

    /// <summary>普通毒的标称秒数、基础每秒伤害与允许上毒的脚下高度。</summary>
    private const float PoisonDuration = 2.5f, PoisonPerSecond = 2f;
    internal const float GroundReach = .16f;

    internal static Vector3 ReadHand(Actor actor, Vector2 direction, float floor)
    {
        Vector3 hand = SpatialActorPose.Foot(actor);
        if (actor.getAnimationFrameData() is { } frame)
        {
            hand.x += frame.pos_item.x * actor.current_scale.x;
            hand.z += frame.pos_item.y * actor.current_scale.y;
        }
        else hand = SpatialActorPose.Hand(actor, direction, .13f);
        hand.z = Mathf.Max(DropRadius + .04f, hand.z) + floor;
        return hand;
    }

    internal static float TimeFor(float distance) => Mathf.Lerp(.17f, .28f, Mathf.Clamp01(distance / Range));

    internal static Vector3 DropPoint(Vector3 hand, Vector3 landing, float progress)
    {
        Vector3 centre = Vector3.Lerp(hand, landing, progress);
        centre.z = Mathf.LerpUnclamped(hand.z, landing.z, progress) + 1.70f * progress * (1f - progress);
        return centre;
    }

    internal static float PutPoison(Actor target, Actor owner, float power, float scale)
    {
        if (target.hasTrait(S_Trait.poison_immune) ||
            CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Poison, out _)) return 0f;
        var poison = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Poison, PoisonDuration, owner, power);
        if (poison.IsNull || !CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Poison, out var active) ||
            active != poison) return 0f;
        ref var tick = ref poison.GetComponent<StatusTickState>();
        tick.Timer = 0f;
        tick.Value = PoisonPerSecond * scale;
        tick.Element = ElementComposition.Static.Poison;
        return poison.GetComponent<AliveTimeLimit>().value;
    }
}
