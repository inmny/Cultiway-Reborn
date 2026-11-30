using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>直发一枚短毒矢，只对最先碰到的敌人结算一次。</summary>
/// <param name="order">正式受理确定的归属、倍率和任务边界。</param>
/// <param name="appearance">巨矢的展翼倍率和成形时间。</param>
internal static partial class VenomDartCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VenomDart", "skill_modifiers/poison",
        Cost, Range, 0f)
;

    /// <summary>公共接入使用的法术编号。</summary>
    internal const string AbilityId = "basic.venom_dart";

    /// <summary>公共接入使用的灵力价格。</summary>
    internal const float Cost = 5f;

    /// <summary>由出手处量到矢尖的最远距离，单位为地块。</summary>
    internal const float Range = 7f;

    /// <summary>矢头半径、矢头中心的起始前伸、整矢长度与飞行速度。</summary>
    internal const float HeadRadius = .22f, LaunchLead = .20f, DartLength = .94f, Speed = 16f;

    /// <summary>出手、回身、飞行上限和各类收尾的世界秒数。</summary>
    internal const float ReleaseAt = .13f, RecoverAt = .29f,
        ReachAt = ReleaseAt + (Range - LaunchLead - HeadRadius) / Speed,
        ImpactTime = .20f, MissTime = .13f, CueTime = .34f;

    /// <summary>一次基础伤害、已有毒的标称时长及每秒伤害。</summary>
    internal const float BaseDamage = 10f, PoisonDuration = 2.5f, PoisonPerSecond = 2f;

    /// <summary>各结局在结束飞行后只播放各自的画面。</summary>
    internal enum FlightEnd { Flying, Enemy, Blocked, Missed }

    internal static Vector3 LaunchCentre(Actor source, Vector2 forward)
    {
        Vector3 foot = SpatialActorPose.Foot(source);
        return foot + (Vector3)forward * LaunchLead +
            Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(source) * .56f, .24f, 1.10f);
    }

    internal static float FirstWall(MapBox map, ConstructionWorldScope scope, string ability, Vector2 forward,
        in AbilityCapsule first, in AbilityCapsule last, out Vector3 point, out Vector3 normal)
    {
        float nearest = float.PositiveInfinity;
        point = normal = default;
        float radius = Mathf.Max(first.Radius, last.Radius);
        int left = Mathf.CeilToInt(Mathf.Min(first.A.x, last.A.x) - radius) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(first.A.x, last.A.x) + radius);
        int bottom = Mathf.CeilToInt(Mathf.Min(first.A.y, last.A.y) - radius) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(first.A.y, last.A.y) + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile != null && scope?.Allows(ability, tile) != false &&
                !tile.Type.block && !tile.Type.wall && tile.top_type?.wall != true) continue;
            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, radius));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) || fraction >= nearest)
                continue;

            Vector3 head = Vector3.Lerp(first.A, last.A, fraction);
            Vector3 surface = new(Mathf.Clamp(head.x, column, column + 1f), Mathf.Clamp(head.y, row, row + 1f), head.z);
            Vector3 toward = surface - head;
            if (fraction == 0f && toward.sqrMagnitude >= (radius - .00001f) * (radius - .00001f) &&
                Vector2.Dot(toward, forward) <= 0f) continue;
            nearest = fraction;
            point = surface;
            normal = toward.sqrMagnitude > .000001f ? toward.normalized : forward;
        }
        return nearest;
    }

    internal static Entity ApplyPoison(Actor victim, Actor owner, float power)
    {
        if (victim?.data == null || !victim.isAlive() || victim.hasTrait(S_Trait.poison_immune) ||
            CombatStatusEffects.TryGetActiveStatus(victim, StatusEffects.Poison, out _)) return default;
        Entity poison = CombatStatusEffects.ApplyConfirmedStatus(victim, StatusEffects.Poison, PoisonDuration, owner, power);
        if (poison.IsNull || !CombatStatusEffects.TryGetActiveStatus(victim, StatusEffects.Poison, out Entity active) ||
            active != poison) return default;
        ref var tick = ref poison.GetComponent<StatusTickState>();
        tick.Value = PoisonPerSecond;
        tick.Element = ElementComposition.Static.Poison;
        return poison;
    }
}
