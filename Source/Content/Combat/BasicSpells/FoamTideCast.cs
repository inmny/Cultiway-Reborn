using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在原版浅水聚浪，越进近岸后只碰一次接地敌人。</summary>
/// <param name="order">正式施放提供的点选、伤害倍率和许可。</param>
/// <param name="path">本次实际取水点与固定路线。</param>
/// <param name="appearance">阵位选择的巨相规模与增长时间。</param>
internal static class FoamTideCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FoamTide", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>登记编号、灵力费用、点选范围和减伤前的水伤。</summary>
    internal const string AbilityId = "basic.foam_tide";
    internal const float Cost = 4f, Range = 3.5f, BaseDamage = 12f;

    /// <summary>起浪、压岸及散沫的时长，水上和岸上速度按每世界秒的地格数计。</summary>
    internal const float Gather = .19f, Fold = .09f, Fade = .25f;
    internal const float WaterSpeed = 5.6f, LandSpeed = 4.5f;

    /// <summary>支付前检查能否就近取真实浅水，且只接受近处干岸点选。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次点选和许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target) =>
        FindPath(source, target.Position, target) != null;

    /// <summary>检查点选和接地条件，以原版地图确定取水位置。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="aim">用于定向的地图点。</param>
    /// <param name="target">本次选点和许可。</param>
    private static FoamTidePath FindPath(Actor source, Vector2 aim, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !HasFeet(source) ||
            Foot(source).z > .045f || target.Object != null || target.WorldScope?.IsValid() == false)
            return null;

        Vector2 foot = source.current_position;
        float length = (aim - foot).sqrMagnitude;
        return length > .000001f && length <= Range * Range ? FoamTidePath.Find(map, foot, aim, target.WorldScope) : null;
    }

    internal static long FindFirstFoot(FoamTidePath path, Dictionary<long, Vector3> previousFeet,
        Dictionary<long, Vector3> currentFeet, float start, float end, float begin, float finish, float limit,
        out float touch, out Vector3 foot)
    {
        touch = limit;
        foot = default;
        long first = 0;
        foreach (var entry in currentFeet)
        {

            if (!previousFeet.TryGetValue(entry.Key, out Vector3 previous)) previous = entry.Value;
            Vector3 before = Vector3.Lerp(previous, entry.Value, begin), after = Vector3.Lerp(previous, entry.Value, finish);
            if (!path.TryFoot(before, after, start, end, touch, out float at) ||
                at == touch && first != 0 && entry.Key >= first) continue;
            first = entry.Key;
            touch = at;
            foot = Vector3.Lerp(before, after, at);
        }
        return touch >= limit && limit < 1f ? 0 : first;
    }

    internal static void CaptureFeet(FoamTidePath path, CombatTargeting.CastEnemies enemies, Dictionary<long, Vector3> feet)
    {
        feet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(path.Origin, path.Reach + 1f, enemies))
            if (HasFeet(actor)) feet[actor.id] = Foot(actor);
    }

    /// <summary>排除飞行、乘船和容器里的角色。</summary>
    /// <param name="actor">要检查的原版人物。</param>
    private static bool HasFeet(Actor actor) => !actor.asset.is_boat && !actor.isInsideSomething() && !actor.isInAir();

    /// <summary>沿用原版脚点，同时算入跳跃的画面高度。</summary>
    /// <param name="actor">要取脚点的原版人物。</param>
    private static Vector3 Foot(Actor actor)
    {
        Vector3 point = SpatialActorPose.Foot(actor);
        point.z = Mathf.Max(0f, point.z) + Mathf.Max(0f, actor.move_jump_offset.y);
        return point;
    }
}
