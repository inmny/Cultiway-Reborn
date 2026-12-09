using System;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>锤面真正撞地才从那个触点向地面附近传力。</summary>
internal static class KnightHammerImpact
{
    /// <summary>真实震波覆盖，以格为单位。</summary>
    internal const float Radius = 1.72f;
    /// <summary>空坠的力集中在锤印周围。</summary>
    internal const float DiveRadius = 1.05f;

    /// <summary>核对地面和障碍，从真实锤面落点影响可到达的地面敌人。</summary>
    internal static void Release(KnightTechniqueContext context, Vector3 point, Vector2 forward,
        Action<SpellEvent, Vector2> confirm)
    {
        Vector2 center = point;
        if (!GroundCoverageV4.OpenGround(GroundCoverageV4.At(center))) return;
        Actor source = context.Caster.Base;
        long cast = KnightTechniqueChains.CurrentCast(source, context.Technique);
        bool dive = context.Technique.ActiveUse.Maneuver.Motion == KnightManeuver.Skyfall;
        float radius = dive ? DiveRadius : Radius;
        var ground = SpellGroundFootprint.Circle(center, radius, forward);
        confirm(new SpellEvent(SpellEventKind.Ground, center, direction: forward, ground: ground), forward);
        float strength = source.stats[strings.S.damage] * (dive ? .64f : .40f);
        var damage = CombatDamageEffects.PrepareEffect(source, strength, ElementComposition.Static.Earth);
        MapBox map = World.world;
        ActorData caster = source.data;
        CombatTargeting.ForEachHostile(source, center, radius, target =>
        {
            Vector2 delta = target.current_position - center;
            if (delta.sqrMagnitude > radius * radius || target.isInAir() || target.isFlying() || target.position_height > .09f ||
                !KnightTechniqueRuntimeService.IsStraightPathClear(center, target.current_position)) return;
            ActorData identity = target.data;
            Vector3 direction = delta.sqrMagnitude > .001f ? delta.normalized : forward;
            long targetId = target.id;
            Vector3 struck = target.GetSimPos();
            CombatDamageEffects.QueueContact(damage, targetId, struck,
                1f - .35f * Mathf.Clamp01(delta.magnitude / radius), settled =>
                {
                    if (World.world != map || settled.HealthLost <= 0f) return;
                    if (source.data == caster && source.isAlive() && target.data == identity && target.isAlive() &&
                        ConstructedAbilityService.ApplyLegacyGroundSlide(target, source, direction.x * 2.8f, direction.y * 2.8f))
                        KnightTechniqueChains.GroundSlide(source, cast, targetId);
                    confirm(new SpellEvent(SpellEventKind.Damage, struck, targetId, settled.HealthLost, direction,
                        ground: ground, recipientFoot: struck), direction);
                });
        });
    }
}
