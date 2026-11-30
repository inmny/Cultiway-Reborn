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

/// <summary>从脚下的原版浅水送出小水梭，只伤到第一个真正触梭的敌方泳者。</summary>
/// <param name="order">正式点选、伤害倍率和地块许可。</param>
/// <param name="path">出手时选定的浅水直线。</param>
/// <param name="appearance">水梭卷起的水脊形态。</param>
internal static class SeaSkimCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SeaSkim", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>基础法术登记编号、灵力费用、最大点选距离与减伤前的水伤。</summary>
    internal const string AbilityId = "basic.sea_skim";
    internal const float Cost = 5f, Range = 4f, BaseDamage = 12f;

    /// <summary>梭尖速度按每世界秒的地格数计，尾涡寿命用世界秒计。</summary>
    internal const float Speed = 5.8f, Fade = .37f;

    /// <summary>在支付前确认施术者在浅水水线旁，并点选四格内的地面位置。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式点选和本次地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target) =>
        FindPath(source, target.Position, target) != null;

    /// <summary>取施术者脚下的原版浅水，点选位置可以隔着岸以便直线遇岸收住。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="aim">实际点选的平面坐标。</param>
    /// <param name="target">本次目标和地块许可。</param>
    /// <param name="widthScale">梭面的横向展开倍率。</param>
    private static SeaSkimPath FindPath(Actor source, Vector2 aim, in ActiveAbilityTarget target, float widthScale = 1f)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !AtWaterline(source) ||
            source.position_height > .06f || target.Object != null || target.WorldScope?.IsValid() == false)
            return null;

        Vector2 foot = source.current_position;
        float squared = (aim - foot).sqrMagnitude;
        if (!(squared > .0001f && squared <= Range * Range)) return null;
        var route = new SeaSkimPath(map, target.WorldScope, foot, aim, widthScale);
        WorldTile tile = route.TileAt(aim);
        return route.IsWater(foot) && tile != null && target.WorldScope?.Allows(AbilityId, tile) != false ? route : null;
    }

    /// <summary>排除原版飞行、悬浮、跳起、乘船及藏在容器里的角色。</summary>
    /// <param name="actor">要检查的原版人物。</param>
    private static bool AtWaterline(Actor actor) => !actor.isInAir() && !actor.isInsideSomething() &&
        !actor.asset.is_boat && actor.move_jump_offset.y == 0f;

    internal static long FirstSwimmer(SeaSkimPath path, in AbilityCapsule start, in AbilityCapsule finish,
        IReadOnlyDictionary<long, AbilityCapsule> before, IReadOnlyDictionary<long, AbilityCapsule> after,
        float from, float to, float blockedAt, out float earliest, out Vector3 point)
    {
        earliest = 1f;
        point = default;
        long first = 0L;
        foreach (var sample in after)
        {
            bool known = before.TryGetValue(sample.Key, out AbilityCapsule last);
            if (!known && to < 1f) continue;

            AbilityCapsule oldBody = known ? last.At(sample.Value, from) : sample.Value;
            AbilityCapsule newBody = known ? last.At(sample.Value, to) : sample.Value;
            bool touched = known
                ? AbilityPairSweep.Find(start, finish, oldBody, newBody, out float at, out Vector3 touch, out _)
                : AbilityPairSweep.Find(finish, finish, newBody, newBody, out at, out touch, out _);
            if (!known) at = 1f;
            if (!touched || at >= blockedAt || at > earliest || at == earliest && first != 0 && sample.Key >= first ||
                !path.IsWater(touch) || !path.IsWater(Vector3.Lerp(oldBody.A, newBody.A, at))) continue;

            first = sample.Key;
            earliest = at;
            point = touch;
        }

        return first;
    }

    internal static void Capture(SeaSkimPath path, in CombatTargeting.CastEnemies enemies,
        Dictionary<long, AbilityCapsule> samples)
    {
        samples.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(path.Origin, path.Reach + 2f, enemies))
        {
            if (!AtWaterline(actor) || actor.position_height > 0f || !actor.isAffectedByLiquid() ||
                !SwimSlapPath.IsShallow(actor.current_tile) || !path.IsWater(actor.current_position)) continue;

            float height = SpatialActorPose.Height(actor);
            Vector3 foot = SpatialActorPose.Foot(actor);
            foot.z -= height * .24f;
            samples[actor.id] = ActorHitBoundary.Create(foot, height, Vector3.zero);
        }
    }
}
