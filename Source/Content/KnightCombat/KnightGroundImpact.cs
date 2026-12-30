using System;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SubWorlds.Runtime;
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

    internal void Release(KnightTechniqueContext context, Vector3 point, Vector2 forward,
        Action<SpellEvent, Vector2> confirm)
    {
        Actor source = context.Caster.Base;
        if (!GroundCoverageV4.OpenGround(GroundCoverageV4.At(point))) return;
        Resolve(source, context.Technique, source.stats[strings.S.damage], point, forward, confirm);
    }

    internal void Release(SubWorldCombat scene, SubWorldCombat.Fighter caster, KnightTechniqueAsset technique,
        float damage, Vector3 point, Vector2 forward, double time, float pushTime, Action<SpellEvent> report) =>
        Resolve(caster.Person, technique, damage, point, forward, (hit, _) => report?.Invoke(hit), scene, caster, time, pushTime);

    /// <summary>地波在触地的一拍确定范围、元素与衰减。各场只提供可见目标、实伤和受力的写入方式。</summary>
    private void Resolve(Actor source, KnightTechniqueAsset technique, float power, Vector2 center, Vector2 forward,
        Action<SpellEvent, Vector2> confirm, SubWorldCombat scene = null, SubWorldCombat.Fighter caster = null,
        double time = 0, float pushTime = 0)
    {
        var ground = Area(center, forward);
        confirm(new SpellEvent(SpellEventKind.Ground, center, direction: forward, ground: ground), forward);
        var damage = CombatDamageEffects.PrepareEffect(source, Strength(technique, power), ElementComposition.Static.Earth,
            attackerPowerLevel: source == null ? caster?.Power : Ways.Power(source.GetExtend(), Cultisyses.Knight));
        MapBox map = scene == null ? World.world : null;
        ActorData identity = source?.data;
        long cast = scene == null ? KnightTechniqueChains.CurrentCast(source, technique) : 0;
        if (scene == null)
            CombatTargeting.ForEachHostile(source, center, Radius, target => Contact(target, null));
        else
            foreach (var body in scene.Fighters)
                if (body.Alive && !body.Allied(caster)) Contact(body.Person, body);

        void Contact(Actor actor, SubWorldCombat.Fighter body)
        {
            var foot = body?.Foot ?? SpatialActorPose.Foot(actor);
            if (body == null && (actor.isFlying() || requireLanding && actor.isInAir())) return;
            if (!Reach((Vector2)foot - center, forward, foot.z, out var normal, out float factor)) return;
            if (!(scene?.ClearPath(center, foot) ?? KnightTechniqueRuntimeService.IsStraightPathClear(center, foot))) return;
            var targetData = actor?.data;
            var id = body?.Id ?? actor.id;
            Vector3 point = body?.Foot ?? actor.GetSimPos();
            if (scene == null) CombatDamageEffects.QueueContact(damage, id, point, factor, Finish);
            else Finish(WorldSpellCast.ResolveLocal(scene, body, damage.Damage * factor, damage.Element,
                damage.AttackerPowerLevel ?? caster.Power, point, caster));

            void Finish(DamageSettlement result)
            {
                if (scene == null && World.world != map) return;
                if (result.HealthLost > 0)
                {
                    if (body != null)
                    {
                        if (body.Alive) body.Push(time, normal * Slide, 0, pushTime);
                    }
                    else if (source.data == identity && source.isAlive() && actor.data == targetData && actor.isAlive())
                    {
                        bool moved = ActionSimulation.ApplyLegacyGroundSlide(actor, source, normal.x * Slide, normal.y * Slide);
                        if (moved && trackSlide) KnightTechniqueChains.GroundSlide(source, cast, id);
                    }
                }
                var hit = new SpellEvent(SpellEventKind.Actor, point, id, direction: normal, ground: ground);
                var receipt = WorldSpellEffects.DamageResult(hit, normal, result, point);
                if (receipt.Kind != SpellEventKind.None) confirm(receipt, normal);
            }
        }
    }
}
