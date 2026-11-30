using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选处压下一圈水，浪头沿地面向外走一遍。</summary>
/// <param name="order">正式受理的点选、伤害倍率和地块许可。</param>
/// <param name="appearance">浪身的离地厚度与增长时间。</param>
/// <param name="radiusScale">本阵位的真实浪头外沿倍率。</param>
/// <param name="targets">整阵只伤同一人物一次时的共用记录。</param>
internal static class ShoreRingCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ShoreRing", "element_root/water",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>供基础法术登记及实录使用的编号。</summary>
    internal const string AbilityId = "basic.shore_ring";

    /// <summary>灵力费用、最远点选距离、浪头外沿与中心干地半径。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = 2.75f, DryRadius = .55f;

    /// <summary>水环压到地面时的外沿，以及压水、外翻和收水所需的世界秒数。</summary>
    internal const float PressRadius = .94f, PressAt = .17f, Travel = .48f, Drain = .26f;

    /// <summary>交给普通受击规则处理的基础水伤。</summary>
    internal const float BaseDamage = 10f;

    /// <summary>浪头到最远处的时点，也是最后可以触敌的一拍。</summary>
    internal const float EndOfTravel = PressAt + Travel;

    /// <summary>受理前检查近处可以落水的地面，允许点选空地。</summary>
    /// <param name="source">正在施法的人物。</param>
    /// <param name="target">实际点选和地块许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>核对地面点选、距离和任务许可。</summary>
    /// <param name="source">正在施法的人物。</param>
    /// <param name="point">用于作画和结算的实际中心。</param>
    /// <param name="target">本次任务许可及是否点了人物。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && ShoreRingGround.Allows(World.world, point, target);

    internal static bool HasFooting(Actor actor, Vector3 foot) =>
        foot.z <= .05f && actor.move_jump_offset.y <= .05f && !actor.isInAir() && !actor.asset.is_boat;

    internal static bool TrySweepFoot(Vector2 centre, float reach, Vector3 before, Vector3 after, float previous,
        float time, out Vector3 point, out float at)
    {
        point = default;
        at = 0f;
        if (time <= previous) return false;
        float firstAt = Mathf.Max(previous, PressAt);
        float lastAt = Mathf.Min(time, EndOfTravel);
        Vector3 first = Vector3.Lerp(before, after, (firstAt - previous) / (time - previous));
        Vector3 last = Vector3.Lerp(before, after, (lastAt - previous) / (time - previous));
        float firstRadius = Front(firstAt, reach);
        if (((Vector2)first - centre).sqrMagnitude <= firstRadius * firstRadius)
        {
            point = first;
            at = firstAt;
            return previous < PressAt;
        }
        if (firstAt >= lastAt) return false;

        var waveStart = new AbilityCapsule(0, centre, centre, firstRadius, null);
        var waveEnd = new AbilityCapsule(0, centre, centre, Front(lastAt, reach), null);
        var footStart = new AbilityCapsule(0, (Vector2)first, (Vector2)first, 0f, null);
        var footEnd = new AbilityCapsule(0, (Vector2)last, (Vector2)last, 0f, null);
        if (!AbilityPairSweep.Find(waveStart, waveEnd, footStart, footEnd, out float fraction, out _, out _))
            return false;
        point = Vector3.Lerp(first, last, fraction);
        at = Mathf.Lerp(firstAt, lastAt, fraction);
        return true;
    }

    /// <summary>取得实际向外行进的浪头半径。</summary>
    /// <param name="elapsed">正式受理以来的世界秒数。</param>
    /// <param name="elapsed">已经经过的世界秒数。</param>
    /// <param name="reach">该阵位的浪头外沿。</param>
    internal static float Front(float elapsed, float reach) =>
        Mathf.Lerp(PressRadius, reach, (elapsed - PressAt) / Travel);

    /// <summary>取得浪头第一次到某个地面半径的时点。</summary>
    /// <param name="distance">从干点中心量起的地面距离。</param>
    /// <param name="distance">从干眼量起的距离。</param>
    /// <param name="reach">该阵位的浪头外沿。</param>
    internal static float Arrival(float distance, float reach) =>
        PressAt + Travel * Mathf.InverseLerp(PressRadius, reach, distance);
}
