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

/// <summary>地面受力的实际轮廓与衰减。构造接触、演武和画稿都从同一份资料取得。</summary>
internal sealed class KnightGroundImpact(float radius, float arc, float? scale, float attenuation, float slide,
    bool requireLanding, bool trackSlide)
{
    internal static readonly KnightGroundImpact Slam = new(1.72f, 360, .40f, .35f, 2.8f, true, true);
    internal static readonly KnightGroundImpact Dive = new(1.05f, 360, .64f, .35f, 2.8f, true, true);
    internal static readonly KnightGroundImpact Bash = new(1.55f, 106, null, .27f, 2.95f, false, false);
    internal readonly float Radius = radius;
    internal readonly float Slide = slide;
    internal readonly float Arc = arc;
    private readonly float minimumDot = Mathf.Cos(arc * .5f * Mathf.Deg2Rad);

    internal float Strength(KnightTechniqueAsset technique, float damage) =>
        damage * (scale ?? technique.AiDamageMultiplier);

    internal SpellGroundFootprint Area(Vector2 point, Vector2 forward) => Arc < 360
        ? SpellGroundFootprint.Sector(point, Radius, forward, Arc)
        : SpellGroundFootprint.Circle(point, Radius, forward);

    internal bool Reach(Vector2 offset, Vector2 forward, float height, out Vector2 direction, out float factor)
    {
        float distance = offset.magnitude;
        direction = distance <= (Arc < 360 ? .09f : .032f) ? forward : offset / distance;
        factor = 1f - attenuation * Mathf.Clamp01(distance / Radius);
        return height <= .09f && distance <= Radius && (Arc >= 360 || Vector2.Dot(direction, forward) >= minimumDot);
    }

    /// <summary>主图沿用实际人物、原伤害事件与路径检测，只有真实失血后才产生滑移。</summary>
    internal void Release(KnightTechniqueContext context, Vector3 point, Vector2 forward,
        Action<SpellEvent, Vector2> confirm)
    {
        Vector2 center = point;
        if (!GroundCoverageV4.OpenGround(GroundCoverageV4.At(center))) return;
        Actor source = context.Caster.Base;
        long cast = KnightTechniqueChains.CurrentCast(source, context.Technique);
        var ground = Area(center, forward);
        confirm(new SpellEvent(SpellEventKind.Ground, center, direction: forward, ground: ground), forward);
        float strength = Strength(context.Technique, source.stats[strings.S.damage]);
        var damage = CombatDamageEffects.PrepareEffect(source, strength, ElementComposition.Static.Earth);
        MapBox map = World.world;
        ActorData caster = source.data;
        CombatTargeting.ForEachHostile(source, center, Radius, target =>
        {
            if (target.isFlying() || requireLanding && target.isInAir() ||
                !Reach(target.current_position - center, forward, target.position_height, out var direction, out float factor) ||
                !KnightTechniqueRuntimeService.IsStraightPathClear(center, target.current_position)) return;
            ActorData identity = target.data;
            long targetId = target.id;
            Vector3 struck = target.GetSimPos();
            CombatDamageEffects.QueueContact(damage, targetId, struck, factor, settled =>
            {
                if (World.world != map || settled.HealthLost <= 0f) return;
                if (source.data == caster && source.isAlive() && target.data == identity && target.isAlive())
                {
                    bool moved = ConstructedAbilityService.ApplyLegacyGroundSlide(target, source, direction.x * Slide, direction.y * Slide);
                    if (moved && trackSlide) KnightTechniqueChains.GroundSlide(source, cast, targetId);
                }
                confirm(new SpellEvent(SpellEventKind.Damage, struck, targetId, settled.HealthLost, direction,
                    ground: ground, recipientFoot: struck), direction);
            });
        });
    }
}
