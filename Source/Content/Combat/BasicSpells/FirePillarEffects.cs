using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>供炎柱不同施放入口共用的火伤、屏障和附身余焰。</summary>
internal static class FirePillarEffects
{
    /// <summary>按实际倍率和施术者火系精通准备标准伤害。</summary>
    /// <param name="source">本次火伤来源。</param>
    /// <param name="scale">本次实际施放倍率。</param>
    /// <param name="origin">主术或接续来源。</param>
    internal static GetHitEvent PrepareDamage(Actor source, float scale, DamageOrigin origin) =>
        CombatDamageEffects.PrepareDamage(source, 22f * scale, ElementComposition.Static.Fire, damageOrigin: origin);

    /// <summary>从实际柱脚到人物脚点确认普通屏障或环火拦截。</summary>
    /// <param name="centre">喷发时的柱脚。</param>
    /// <param name="foot">待受击人物的脚点。</param>
    /// <param name="kingdom">施放时的交战阵营。</param>
    /// <param name="source">施术者编号。</param>
    /// <param name="force">本次火伤提供的拦截强度。</param>
    /// <param name="point">拦截确实发生的位置。</param>
    /// <param name="orbit">是否由环火接住。</param>
    internal static bool TryBlock(Vector3 centre, Vector3 foot, Kingdom kingdom, long source, float force,
        out Vector3 point, out bool orbit)
    {
        bool blocked = ConstructedAbilityService.InterceptFireOrb(centre, foot, 0f, kingdom, source, force, false,
            out var barrier, out Vector3 orbitPoint);
        point = barrier?.Point ?? orbitPoint;
        orbit = blocked && barrier == null;
        return blocked;
    }

    /// <summary>让仍然存活的受伤人物承接原炎柱的附身余焰。</summary>
    /// <param name="map">伤害实际发生的世界。</param>
    /// <param name="target">已确认扣血的人物编号。</param>
    /// <param name="damage">原火伤的来源、强度与元素。</param>
    internal static bool Scorch(MapBox map, long target, in GetHitEvent damage) =>
        map.units.get(target) is { } victim && victim.isAlive() &&
        CombatStatusEffects.RefreshContactBurn(victim, map.units.get(damage.AttackerID), damage);
}
