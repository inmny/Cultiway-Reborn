using Cultiway.Core.Visuals.ActorActions;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>拂翼以脚下为轴扫过一条弧带，只给实际碰到的接地敌人一次短推。</summary>
/// <param name="order">本次施放的选点许可和攻击阵营。</param>
/// <param name="arcScale">阵位给弧带的角度倍率。</param>
/// <param name="outward">主翼把触到的人沿径向拨离脚下。</param>
/// <param name="appearance">风翼画法的实际增长时间和上限。</param>
/// <param name="sharedTargets">整阵只对同一个敌人出力一次时的共用记录。</param>
internal static partial class WingSweepCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WingSweep", "skills/haste_blessing",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, order) => CanAimFrom(caster, order.Position, order),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>供基础法术登记使用的编号、灵力花费和选点距离。</summary>
    internal const string AbilityId = "basic.wing_sweep";
    internal const float Cost = 4f, Range = 3f;

    /// <summary>风翼的内外半径和起始角度，以施放方向的左侧为起点。</summary>
    internal const float Inner = 1.08f, Outer = 2.65f, BaseHalfSweep = 55f;

    /// <summary>起扫、扫完、回正和余风散尽的世界时刻。</summary>
    internal const float ReleaseAt = .12f, SweepEnd = .36f, RecoverAt = .46f, FinishAt = .64f;

    /// <summary>无阻时的最大推距、推行时长及墙前留量。</summary>
    internal const float PushDistance = .72f, SlideTime = .11f, StopGap = .02f;

    /// <summary>沿已扫角度保留风翼实际到过的边缘，每隔二点五度采一次。</summary>
    internal const float AngleStep = 2.5f;

    private static bool CanAimFrom(Actor actor, Vector2 point, ActiveAbilityTarget order)
    {
        MapBox map = World.world;
        if (map == null || !CanStart(actor) || order.WorldScope?.IsValid() == false) return false;
        Vector2 start = actor.current_position;
        float distance = (point - start).sqrMagnitude;
        return distance > StopGap * StopGap && distance <= Range * Range &&
            WindStepCast.GroundStepPathIsOpen(actor, map, start, start, order.WorldScope, AbilityId);
    }

    /// <summary>施术者必须在原版地面站稳，并且能取得站姿控制。</summary>
    /// <param name="actor">本次实际施术者。</param>
    internal static bool CanStart(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor) &&
        !ActorActionControl.IsBusy(actor.id);

    /// <summary>确认脚贴原版地面，排除腾空、漂浮和搭乘中的人物。</summary>
    /// <param name="actor">弧带附近的候选人物。</param>
    internal static bool Grounded(Actor actor) => actor.position_height == 0f && !actor.isInAir() &&
        !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    internal static float OpenDistance(Actor actor, MapBox map, Vector2 start, Vector2 direction, float distance,
        ConstructionWorldScope scope)
    {
        if (WindStepCast.GroundStepPathIsOpen(actor, map, start, start + direction * distance, scope, AbilityId))
            return distance;
        float open = 0f, closed = distance;
        for (int check = 0; check < 8; check++)
        {
            float middle = (open + closed) * .5f;
            if (WindStepCast.GroundStepPathIsOpen(actor, map, start, start + direction * middle, scope, AbilityId)) open = middle;
            else closed = middle;
        }
        return Mathf.Max(0f, open - StopGap);
    }

    internal static Vector2 Axis(Vector2 aim, float half, float travel)
    {
        float angle = (half - travel) * Mathf.Deg2Rad;
        float sine = Mathf.Sin(angle), cosine = Mathf.Cos(angle);
        return new Vector2(aim.x * cosine - aim.y * sine, aim.y * cosine + aim.x * sine);
    }

    /// <summary>取这一道径向上实际扫过的顺时针切线。</summary>
    /// <param name="axis">从脚下指向接触点的单位方向。</param>
    internal static Vector2 Tangent(Vector2 axis) => new(axis.y, -axis.x);
}
