using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Visuals;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>锤面真正撞地才从那个触点向地面附近传力。</summary>
internal static class KnightHammerImpact
{
    /// <summary>真实震波覆盖，以格为单位。</summary>
    internal const float Radius = 1.72f;

    /// <summary>核对地面和障碍，从真实锤面落点影响可到达的地面敌人。</summary>
    internal static void Release(Actor source, long cast, Vector3 point, Vector2 forward, double time)
    {
        Vector2 center = point;
        if (!GroundCoverageV4.OpenGround(GroundCoverageV4.At(center))) return;
        KnightWeaponStroke.Ground(source, cast, point, forward, time);
        SpatialCombatFeedback.Shake(point, .13f);
        float strength = source.stats[strings.S.damage] * .40f;
        var damage = CombatDamageEffects.PrepareEffect(source, strength, ElementComposition.Static.Earth);
        MapBox map = World.world;
        ActorData caster = source.data;
        long sourceId = caster.id;
        CombatTargeting.ForEachHostile(source, center, Radius, target =>
        {
            Vector2 delta = target.current_position - center;
            if (delta.sqrMagnitude > Radius * Radius || target.isInAir() || target.isFlying() || target.position_height > .09f ||
                !KnightTechniqueRuntimeService.IsStraightPathClear(center, target.current_position)) return;
            ActorData identity = target.data;
            Vector3 direction = delta.sqrMagnitude > .001f ? delta.normalized : forward;
            long targetId = target.id;
            Vector3 struck = target.GetSimPos();
            CombatDamageEffects.QueueContact(damage, targetId, struck,
                1f - .35f * Mathf.Clamp01(delta.magnitude / Radius), settled =>
                {
                    if (World.world != map || settled.HealthLost <= 0f) return;
                    KnightTechniqueChains.RecordResult(sourceId, cast, KnightTechniques.HammerQuake.id, targetId, struck,
                        settled.HealthLost, "HammerWave");
                    if (source.data == caster && source.isAlive() && target.data == identity && target.isAlive())
                        ConstructedAbilityService.ApplyLegacyGroundSlide(target, source, direction.x * 2.8f, direction.y * 2.8f);
                });
        });
    }
}
