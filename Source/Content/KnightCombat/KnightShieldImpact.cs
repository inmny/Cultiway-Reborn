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

/// <summary>真正落下的盾面沿脚下向前传力。</summary>
internal static class KnightShieldImpact
{
    /// <summary>拍地只影响盾前这一小片地。</summary>
    internal const float Radius = 1.55f, HalfAngle = 53f;
    /// <summary>与地面画层用相同的开口。</summary>
    private static readonly float minimumDot = Mathf.Cos(HalfAngle * Mathf.Deg2Rad);

    /// <summary>从实际接触点对可到达的近敌结算，把已经扣下的血量交回施放。</summary>
    internal static void Release(KnightTechniqueContext context, Vector3 point, Vector2 forward,
        Action<SpellEvent, Vector2> confirm)
    {
        Vector2 center = point;
        if (!GroundCoverageV4.OpenGround(GroundCoverageV4.At(center))) return;
        Actor source = context.Caster.Base;
        ActorData caster = source.data;
        MapBox map = World.world;
        var ground = SpellGroundFootprint.Sector(center, Radius, forward, HalfAngle * 2f);
        confirm(new SpellEvent(SpellEventKind.Ground, center, direction: forward, ground: ground), forward);
        var damage = CombatDamageEffects.PrepareEffect(source, source.stats[strings.S.damage] * context.Technique.AiDamageMultiplier, ElementComposition.Static.Earth);
        CombatTargeting.ForEachHostile(source, center, Radius, target =>
        {
            Vector2 offset = target.current_position - center;
            float distance = offset.magnitude;
            Vector2 direction = distance < .09f ? forward : offset / distance;
            if (distance > Radius || Vector2.Dot(direction, forward) < minimumDot || target.isFlying() ||
                target.position_height > .09f || !KnightTechniqueRuntimeService.IsStraightPathClear(center, target.current_position)) return;
            long targetId = target.id;
            ActorData identity = target.data;
            Vector3 struck = target.GetSimPos();
            CombatDamageEffects.QueueContact(damage, targetId, struck, 1f - .27f * distance / Radius, settled =>
            {
                if (World.world != map || settled.HealthLost <= 0) return;
                if (source.data == caster && source.isAlive() && target.data == identity && target.isAlive())
                    ConstructedAbilityService.ApplyLegacyGroundSlide(target, source, direction.x * 2.95f, direction.y * 2.95f);
                confirm(new SpellEvent(SpellEventKind.Damage, struck, targetId, settled.HealthLost, direction,
                        ground: ground, recipientFoot: struck), direction);
            });
        });
    }
}
