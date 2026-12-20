using System;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Visuals;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Visuals;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.Skills;

public static class SkillHitResolver
{
    /// <summary>一次真实对象接触的结果通知；订阅者只能在离开当前查询后安排额外作用。</summary>
    public static event System.Action<Entity, BaseSimObject> ContactResolved;

    /// <summary>实际刃面命中后应用法宝伤害与元素反馈。</summary>
    internal static void HitArtifact(SkillEntityAsset asset, ref SkillContext context,
        Entity execution, BaseSimObject target, Action<DamageSettlement> settled, Vector3 contactPoint,
        bool contactOwnsFeedback = false)
    {
        if (target == null || target.isRekt()) return;

        SkillVfxElementAsset element = execution.GetComponent<SkillEntity>().VfxElement;
        SkillGroundFx.OnImpact(target.GetSimPos(), element, 0f, isArea: false, sourceObj: context.SourceObj);
        ApplyDamage(asset, ref context, target, element.ImpactSound, settled, contactPoint, contactOwnsFeedback);
        NotifyContact(execution, target);
    }

    /// <summary>普通命中与身体接触共用的结果通知，不额外造成一次伤害。</summary>
    public static void NotifyContact(Entity skillEntity, BaseSimObject target)
    {
        ContactResolved?.Invoke(skillEntity,target);
    }

    private static void ApplyDamage(SkillEntityAsset asset, ref SkillContext context, BaseSimObject target,
        string contactSound, Action<DamageSettlement> settled, Vector3 contactPoint, bool contactOwnsFeedback)
    {
        float damage = context.Strength * context.EffectScale;
        if (!asset.DealsBaseDamage || damage <= 0f) return;
        BaseSimObject attacker = context.ResolveSpatialSource();
        if (attacker == null || attacker.isRekt()) attacker = context.SourceObj;
        if (target.isActor())
        {
            var evt = new GetHitEvent
            {
                TargetID = target.a.data.id,
                Damage = damage,
                Element = context.ResolveElement(asset.Element),
                AttackType = AttackType.Other,
                ContactSound = contactSound,
                ContactPoint = contactPoint,
                ContactOwnsFeedback = contactOwnsFeedback,
                AttackerPowerLevel = context.PowerLevel,
                DamageOrigin = context.RuntimeData.DamageOrigin,
            };
            evt.BindAttacker(attacker);
            if (settled != null)
                evt.Observation = new DamageObservation(evt.AttackerID, evt.TargetID, settled)
                    { Pending = true, TargetIdentity = target.a.data };
            EventSystem.Systems.GetHitEventSystem.Resolve(evt);
            return;
        }

        float before = target.getHealth();
        target.b.getHit(damage, pAttacker: context.SourceObj);
        if (target.getHealth() >= before) return;
        SpatialCombatFeedback.Sound(contactSound, contactPoint);
        settled?.Invoke(new DamageSettlement(Mathf.RoundToInt(before - target.getHealth()), 0f));
    }
}
