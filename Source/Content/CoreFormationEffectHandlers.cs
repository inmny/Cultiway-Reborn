using System;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.Status;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>核心形成原子使用的被动事件和主动能力实现。</summary>
internal static class CoreFormationEffectHandlers
{
    private const float MinimumHealth = 1f;

    /// <summary>处理金行破甲和对已破甲目标的金行二次伤害。</summary>
    internal static void Iron(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            !TryGetActor(evt.Other, out Actor target) || !Eligible(effect, owner)) return;
        if (Trigger(effect, owner, effect.Definition.TriggerSkill, target, evt.Damage)) Commit(effect, owner);
    }

    /// <summary>处理木行中毒，并在击杀自身毒伤目标后恢复生命和灵气。</summary>
    internal static void Wood(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (!TryGetActor(evt.Other, out Actor target, evt.Kind == CoreFormationEffectEventKind.Kill)) return;
        if (evt.Kind == CoreFormationEffectEventKind.Kill)
        {
            if (!CombatStatusEffects.HasStatus(target, StatusEffects.Poison, owner.Base)) return;
            Trigger(effect, owner, CoreFormationSkills.WoodLifeReturn, owner.Base, SkillContext.DefaultStrength);
            return;
        }
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            !Eligible(effect, owner)) return;
        if (Trigger(effect, owner, effect.Definition.TriggerSkill, target, evt.Damage)) Commit(effect, owner);
    }

    /// <summary>处理水行减速，并把再次命中的同源减速升级为短暂冻结。</summary>
    internal static void Water(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            !TryGetActor(evt.Other, out Actor target) || !Eligible(effect, owner)) return;
        if (Trigger(effect, owner, effect.Definition.TriggerSkill, target, evt.Damage)) Commit(effect, owner);
    }

    /// <summary>处理火行灼烧，并在再次命中同源灼烧时引爆周围敌人。</summary>
    internal static void Fire(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            !TryGetActor(evt.Other, out Actor target) || !Eligible(effect, owner)) return;
        Entity skill = CombatStatusEffects.HasStatus(target, StatusEffects.Burn, owner.Base)
            ? CoreFormationSkills.FireEmberBurst
            : CoreFormationSkills.FireBrand;
        if (Trigger(effect, owner, skill, target, evt.Damage)) Commit(effect, owner);
    }

    /// <summary>根据输出伤害积累土行护盾，并在最终伤害阶段消耗护盾。</summary>
    internal static void Earth(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind == CoreFormationEffectEventKind.FinalDamageIncoming)
        {
            if (evt.Damage <= 0f) return;
            Entity status = CoreFormationStateService.Find(owner, effect);
            if (status.IsNull) return;
            ref float remaining = ref status.GetComponent<CoreFormationWard>().Remaining;
            if (remaining <= 0f) return;
            float before = evt.Damage;
            CombatDamageEffects.AbsorbDamage(ref evt.Damage, ref remaining, owner);
            if (remaining <= 0f) CoreFormationStateService.Remove(owner, status);
            if (evt.Damage < before)
                Trigger(effect, owner, CoreFormationSkills.EarthWardImpact, owner.Base, before - evt.Damage);
            return;
        }
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction || evt.Damage <= 0f ||
            !Eligible(effect, owner)) return;
        float cap = owner.Base.stats[S.health] * 0.18f;
        float absorbed = evt.Damage * 0.25f * effect.Potency;
        Entity ward = CoreFormationStateService.Apply(owner, effect, status =>
        {
            ref float remaining = ref status.GetComponent<CoreFormationWard>().Remaining;
            remaining = Mathf.Min(cap, remaining + absorbed);
        });
        if (ward.IsNull) return;
        Commit(effect, owner);
        Trigger(effect, owner, CoreFormationSkills.EarthWard, owner.Base, evt.Damage);
    }

    /// <summary>处理阴行灵气汲取，并对无灵气目标施加衰弱和阴行二次伤害。</summary>
    internal static void Yin(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            !TryGetActor(evt.Other, out Actor target) || !Eligible(effect, owner)) return;
        if (Trigger(effect, owner, effect.Definition.TriggerSkill, target, evt.Damage)) Commit(effect, owner);
    }

    /// <summary>在角色自行支付的技能完成后按概率净化自身并恢复生命。</summary>
    internal static void Yang(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.SkillCastCompleted || !Eligible(effect, owner)) return;
        if (Trigger(effect, owner, effect.Definition.TriggerSkill, owner.Base, SkillContext.DefaultStrength)) Commit(effect, owner);
    }

    /// <summary>对命中目标产生一种随机元素的混沌二次反应伤害。</summary>
    internal static void Chaos(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            !TryGetActor(evt.Other, out Actor target) || !Eligible(effect, owner)) return;
        int element = Randy.randomInt(ElementIndex.Iron, ElementIndex.Entropy + 1);
        if (Trigger(effect, owner, effect.Definition.TriggerSkill, target, evt.Damage, Element(element))) Commit(effect, owner);
    }

    /// <summary>跟踪连续承受的主元素，并逐步建立最高三成的对应伤害适应。</summary>
    internal static void Balanced(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.FinalDamageIncoming || evt.Damage <= 0f) return;
        int element = DominantElement(evt.Composition);
        if (!owner.TryGetComponent(out FormationDamageAdaptation adaptation) || adaptation.Element != element)
            adaptation = new FormationDamageAdaptation { Element = element };
        if (adaptation.ConsecutiveHits < int.MaxValue) adaptation.ConsecutiveHits++;
        bool strengthened = adaptation.ConsecutiveHits >= 2 && Eligible(effect, owner);
        if (strengthened) Commit(effect, owner);
        if (strengthened) adaptation.Reduction = Mathf.Min(.3f, adaptation.Reduction + .05f * effect.Potency);
        evt.Damage *= 1f - adaptation.Reduction;
        owner.E.AddComponent(adaptation);
        if (strengthened) Trigger(effect, owner, effect.Definition.TriggerSkill, owner.Base, SkillContext.DefaultStrength);
    }

    /// <summary>在技能完成后积累一次凝元蓄力，并由下一次有效命中释放范围爆发。</summary>
    internal static void Condensed(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind == CoreFormationEffectEventKind.SkillCastCompleted)
        {
            if (!Eligible(effect, owner)) return;
            if (CoreFormationStateService.Apply(owner, effect).IsNull) return;
            Commit(effect, owner);
            Trigger(effect, owner, CoreFormationSkills.ReservoirOrb, owner.Base, SkillContext.DefaultStrength);
            return;
        }
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            !TryGetActor(evt.Other, out Actor target)) return;
        Entity charge = CoreFormationStateService.Find(owner, effect);
        if (charge.IsNull || !Trigger(effect, owner, effect.Definition.TriggerSkill, target, evt.Damage, evt.Composition)) return;
        CoreFormationStateService.Remove(owner, charge);
        CombatResourceEffects.RestoreWakan(owner.Base, 8f * effect.Potency);
    }

    /// <summary>储存部分实际承伤，并在三秒未受击后用五秒逐步恢复。</summary>
    internal static void Vital(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind == CoreFormationEffectEventKind.DamageTaken)
        {
            if (evt.Damage <= 0f || !owner.Base.isAlive()) return;
            owner.TryGetComponent(out FormationVitalRecovery recovery);
            recovery.RemainingHealth = Mathf.Min(owner.Base.stats[S.health] * .3f,
                recovery.RemainingHealth + evt.Damage * .35f * effect.Potency);
            recovery.WaitRemaining = 3f;
            recovery.RecoveryRemaining = 0f;
            owner.E.AddComponent(recovery);
            return;
        }
        if (evt.Kind != CoreFormationEffectEventKind.Tick || !owner.TryGetComponent(out FormationVitalRecovery stored)) return;
        stored.RemainingHealth = Mathf.Min(stored.RemainingHealth, owner.Base.stats[S.health] * .3f);
        if (stored.WaitRemaining > 0f)
        {
            stored.WaitRemaining = Mathf.Max(0f, stored.WaitRemaining - evt.DeltaTime);
            owner.E.AddComponent(stored);
            return;
        }
        if (stored.RecoveryRemaining <= 0f) stored.RecoveryRemaining = 5f;
        float remaining = stored.RemainingHealth;
        float healed = Mathf.Min(remaining,
            remaining * evt.DeltaTime / Mathf.Max(evt.DeltaTime, stored.RecoveryRemaining));
        stored.RemainingHealth -= healed;
        stored.RecoveryRemaining = Mathf.Max(0f, stored.RecoveryRemaining - evt.DeltaTime);
        // 普通生命按剩余总量跨过的整数结算，读回后仍用同一份剩余量。
        float recoveryAmount = owner.HasComponent<YuanshenSoulCarrierState>()
            ? healed
            : Mathf.RoundToInt(remaining) - Mathf.RoundToInt(stored.RemainingHealth);
        if (stored.RemainingHealth <= 0f) owner.E.RemoveComponent<FormationVitalRecovery>();
        else owner.E.AddComponent(stored);
        float restored = CombatResourceEffects.RestoreHealthResult(owner.Base, recoveryAmount);
        StatusService.RecordResult(owner.Base, FormationPassiveVisuals.RecoveryId,
            FormationPassiveVisuals.Recovery, restored, effect.Potency);
    }

    /// <summary>在自行支付技能后产生一次预付费单步回响，灵台形态激活时最多回响四次。</summary>
    internal static void Spiritual(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.SkillCastCompleted) return;
        Entity status = effect.Definition.rank >= 2 ? CoreFormationStateService.Find(owner, effect) : default;
        bool empowered = !status.IsNull && status.GetComponent<CoreFormationEchoes>().Remaining > 0;
        if (evt.ReleasedPart == null || !empowered && !Eligible(effect, owner)) return;
        if (!EchoOneStep(owner, evt.SkillContainer, evt.ReleasedPart)) return;
        if (empowered) status.GetComponent<CoreFormationEchoes>().Remaining--;
        else Commit(effect, owner);
        Trigger(effect, owner, effect.Definition.TriggerSkill, owner.Base, SkillContext.DefaultStrength);
    }

    /// <summary>处理剑道二次剑气；剑胎激活时改为至多每秒一次的稳定追击。</summary>
    internal static void Sword(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            !TryGetActor(evt.Other, out Actor target)) return;
        bool empowered = effect.Definition.rank >= 2 &&
                         !CoreFormationStateService.Find(owner, effect).IsNull;
        if (!SkillCooldownService.IsReady(owner, effect.Definition.CooldownSkill) ||
            !empowered && !Roll(effect, owner) ||
            !Trigger(effect, owner, effect.Definition.TriggerSkill, target, evt.Damage)) return;
        SkillCooldownService.Start(owner, effect.Definition.CooldownSkill, empowered ? 1f : effect.Definition.cooldown);
    }

    /// <summary>在近战承伤后反击并推开攻击者。</summary>
    internal static void Body(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind == CoreFormationEffectEventKind.FinalDamageIncoming)
        {
            float limit = owner.Base.stats[S.health] * .15f;
            if (effect.Definition.rank < 2 || evt.Damage <= limit) return;
            Entity state = CoreFormationStateService.Find(owner, effect);
            if (state.IsNull) return;
            evt.Damage = limit;
            if (!state.HasComponent<StatusAnimationState>()) return;
            ref var view = ref state.GetComponent<StatusAnimationState>();
            view.PulseTime = ModClass.I.SubWorldManager.TimeOf(owner.Base);
            view.ContactDirection = TryGetActor(evt.Other, out Actor source)
                ? FormationSpace.Direction(owner.Base, source) : Vector2.zero;
            return;
        }
        if (evt.Kind != CoreFormationEffectEventKind.DamageTaken || evt.IsReaction ||
            !TryGetActor(evt.Other, out Actor attacker) || !IsMelee(owner.Base, attacker, evt.AttackType) ||
            !Eligible(effect, owner)) return;
        if (Trigger(effect, owner, effect.Definition.TriggerSkill, attacker, evt.Damage)) Commit(effect, owner);
    }

    /// <summary>把超过最大生命八成之一的单次命中化为幻影并短暂隐匿。</summary>
    internal static void Illusion(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.FinalDamageIncoming ||
            evt.Damage <= owner.Base.stats[S.health] * 0.08f || !Eligible(effect, owner)) return;
        Commit(effect, owner);
        evt.Damage = 0f;
        CombatStatusEffects.ApplyStatus(owner.Base, StatusEffects.Concealed, 1.5f, owner.Base);
        Trigger(effect, owner, effect.Definition.TriggerSkill, owner.Base, SkillContext.DefaultStrength);
    }

    /// <summary>在主灵气充盈时从环境积蓄灵气，并在主灵气不足时定速释放。</summary>
    internal static void Reservoir(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.Tick || !owner.HasCultisys<Xian>()) return;
        float maxWakan = Mathf.Max(0f, owner.Base.stats[BaseStatses.MaxWakan.id]);
        if (maxWakan <= 0f) return;
        float wakan = owner.GetCultisys<Xian>().wakan;
        bool hasReserve = owner.TryGetComponent(out FormationSpiritReserve reserve);
        float cap = 80f * effect.Potency;
        float stored = Mathf.Min(reserve.Wakan, cap);
        float released = 0f;
        if (wakan >= maxWakan * .9f && stored < cap && owner.Base.current_tile != null)
        {
            var worlds = ModClass.I.SubWorldManager;
            float taken = Mathf.Min(cap - stored, 4f * effect.Potency * evt.DeltaTime);
            if (worlds?.IsAway(owner.Base) == true)
            {
                if (worlds.Locate(owner.Base, out var space, out _))
                    stored += space.WithdrawClean(taken);
            }
            else
            {
                Vector2Int tile = owner.Base.current_tile.pos;
                stored += Combat.SkillV4.SpiritFlow.Take(WorldWakanService.GetTileId(tile.x, tile.y), taken, surplus: false);
            }
        }
        else if (wakan < maxWakan * .3f && stored > 0f)
        {
            released = Mathf.Min(stored, 16f * effect.Potency * evt.DeltaTime, maxWakan - wakan);
            stored -= released;
        }
        if (stored != reserve.Wakan)
        {
            if (stored > 0f) owner.E.AddComponent(new FormationSpiritReserve { Wakan = stored });
            else if (hasReserve) owner.E.RemoveComponent<FormationSpiritReserve>();
        }
        if (released > 0f) WakanResourceService.Gain(owner, ref owner.GetCultisys<Xian>(), released);
    }

    /// <summary>从攻防事件积累龙威，满五层后震慑并推开周围敌人。</summary>
    internal static void Dragon(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt &&
            evt.Kind != CoreFormationEffectEventKind.DamageTaken || evt.IsReaction ||
            !SkillCooldownService.IsReady(owner, effect.Definition.CooldownSkill) || !Roll(effect, owner)) return;
        owner.TryGetComponent(out FormationDragonMomentum momentum);
        string effectId = effect.Definition.id;
        if (!string.Equals(momentum.EffectId, effectId, StringComparison.Ordinal))
            momentum = new FormationDragonMomentum { EffectId = effectId };
        momentum.Stacks++;
        if (momentum.Stacks < 5)
        {
            owner.E.AddComponent(momentum);
            return;
        }
        if (!Trigger(effect, owner, effect.Definition.TriggerSkill, owner.Base, SkillContext.DefaultStrength)) return;
        owner.E.RemoveComponent<FormationDragonMomentum>();
        Commit(effect, owner);
    }

    /// <summary>在致命伤阶段保留生命；混沌归墟覆盖灵胎并附带净化和隐匿。</summary>
    internal static void Survival(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        if (evt.Kind != CoreFormationEffectEventKind.FinalDamageIncoming ||
            !SkillCooldownService.IsReady(owner, effect.Definition.CooldownSkill) ||
            evt.Damage < owner.Base.data.health || !Roll(effect, owner, FortuneUse.Survival)) return;
        float leaveRatio = effect.Definition.rank >= 2 ? 0.3f : 0.1f;
        float leaveHealth = Mathf.Max(MinimumHealth, Mathf.Ceil(owner.Base.stats[S.health] * leaveRatio));
        if (owner.Base.data.health < leaveHealth)
            CombatResourceEffects.RestoreHealth(owner.Base, leaveHealth - owner.Base.data.health);
        evt.Damage = Mathf.Max(0f, owner.Base.data.health - leaveHealth);
        SkillCooldownService.Start(owner, effect.Definition.CooldownSkill, effect.Definition.cooldown);
        if (effect.Definition.rank >= 2)
        {
            CombatStatusEffects.CleanseNegativeStatuses(owner.Base);
            CombatStatusEffects.ApplyStatus(owner.Base, StatusEffects.Concealed, 2f, owner.Base);
        }
        Trigger(effect, owner, effect.Definition.TriggerSkill, owner.Base, SkillContext.DefaultStrength);
    }

    /// <summary>推进五相主动形态，并在当前相位上提供减伤与每秒一次的追加伤害。</summary>
    internal static void FivePhase(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        CoreFormationEffectEvent evt)
    {
        Entity status = CoreFormationStateService.Find(owner, effect);
        if (status.IsNull) return;
        ref var phase = ref status.GetComponent<CoreFormationPhase>();
        if (evt.Kind == CoreFormationEffectEventKind.Tick)
        {
            phase.UntilNextElement -= evt.DeltaTime;
            phase.HitCooldown = Mathf.Max(0f, phase.HitCooldown - evt.DeltaTime);
            if (phase.UntilNextElement <= 0f)
            {
                phase.Element = (phase.Element + 1) % 5;
                phase.UntilNextElement += 2f;
            }
            return;
        }
        if (evt.Kind == CoreFormationEffectEventKind.FinalDamageIncoming)
        {
            if (DominantElement(evt.Composition) == phase.Element) evt.Damage *= 0.75f;
            return;
        }
        if (evt.Kind != CoreFormationEffectEventKind.DamageDealt || evt.IsReaction ||
            phase.HitCooldown > 0f || !TryGetActor(evt.Other, out Actor target)) return;
        if (Trigger(effect, owner, effect.Definition.TriggerSkill, target, evt.Damage, Element(phase.Element)))
            phase.HitCooldown = 1f;
    }

    /// <summary>判断一个以当前战斗目标为环境依据的主动形态是否值得准备。</summary>
    internal static bool PrepareCombatBuff(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        BaseSimObject target)
    {
        return !target.isRekt() &&
               SkillTargetRelationResolver.IsHostile(owner.Base, target);
    }

    /// <summary>只检查概率和普通内部冷却，尚未消费。</summary>
    private static bool Eligible(in CoreFormationResolvedEffect effect, ActorExtend owner) =>
        SkillCooldownService.IsReady(owner, effect.Definition.CooldownSkill) && Roll(effect, owner);

    /// <summary>只在成功受理后提交本族冷却。</summary>
    private static void Commit(in CoreFormationResolvedEffect effect, ActorExtend owner) =>
        SkillCooldownService.Start(owner, effect.Definition.CooldownSkill, effect.Definition.cooldown);

    /// <summary>只执行效果概率判定，不修改任何运行时计时器。</summary>
    private static bool Roll(in CoreFormationResolvedEffect effect, ActorExtend owner, FortuneUse use = FortuneUse.Reaction)
    {
        return effect.ProcChance >= 1f || Fortune.Chance(owner, use, effect.ProcChance);
    }

    /// <summary>安全地把事件关联对象解析为仍然有效的角色。</summary>
    private static bool TryGetActor(BaseSimObject value, out Actor actor, bool allowRekt = false)
    {
        if (value != null && value.isActor() && (allowRekt || !value.isRekt()))
        {
            actor = value.a;
            return true;
        }
        actor = null;
        return false;
    }

    /// <summary>返回伤害构成中权重最高的元素索引。</summary>
    private static int DominantElement(ElementComposition composition)
    {
        int best = ElementIndex.Iron;
        float value = composition[best];
        for (var i = ElementIndex.Wood; i <= ElementIndex.Entropy; i++)
        {
            if (composition[i] <= value) continue;
            best = i;
            value = composition[i];
        }
        return best;
    }

    /// <summary>构造单一元素组成。</summary>
    private static ElementComposition Element(int index)
    {
        var composition = new ElementComposition();
        composition[index] = 1f;
        return composition;
    }

    /// <summary>判断一次武器伤害是否来自近身攻击者。</summary>
    private static bool IsMelee(Actor owner, Actor attacker, AttackType attackType)
    {
        if (attackType != AttackType.Weapon) return false;
        float range = 2.5f + owner.stats[S.size] + attacker.stats[S.size];
        return FormationSpace.Together(owner, attacker, out _, out var first, out var second) &&
               ((Vector2)(first - second)).sqrMagnitude <= range * range;
    }

    /// <summary>只借用真实施放的当前阵位，放出后报告一份预付效果。</summary>
    private static bool EchoOneStep(ActorExtend owner, Entity skill, Core.Skills.Spells.SpellInstance part)
    {
        if (skill.IsNull || part.Step.World is not Combat.SkillV4.WorldSpellCast cast) return false;
        var identity = owner.Base.data;
        return cast.Echo(part, _ =>
        {
            if (owner.Base?.data == identity && !skill.IsNull && owner.Base.isAlive())
                owner.OnSkillCastCompleted(skill, 1, SkillCastFundingSource.Prepaid,
                    SkillCastRuntimeData.Create(1f, DamageOrigin.Reaction));
        });
    }

    /// <summary>把一次被动形成效果提交为跟踪明确目标的标准预付费技能。</summary>
    private static bool Trigger(
        in CoreFormationResolvedEffect effect,
        ActorExtend owner,
        Entity skill,
        Actor target,
        float strength,
        ElementComposition? element = null)
    {
        SkillCastRuntimeData runtimeData = element.HasValue
            ? SkillCastRuntimeData.Create(effect.Potency, DamageOrigin.Reaction, element.Value)
            : SkillCastRuntimeData.Create(effect.Potency, DamageOrigin.Reaction);
        if (owner?.Base == null || owner.Base.isRekt() || skill.IsNull || target.isRekt()) return false;
        if (!FormationSpace.Together(owner.Base, target, out var space, out var from, out var to)) return false;
        if (space != null)
        {
            if (space.Combat?.Scene is not { Closed: false } scene) return false;
            return ModClass.I.SkillServices.EmitSkill(new SkillEmission
            {
                Scene = scene, Source = owner.Base, SpatialSource = owner.Base, Target = target,
                SkillContainer = skill, SourcePos = from, TargetPos = to, HasSourcePosition = true,
                Strength = strength, PowerLevel = owner.GetPowerLevel(), AttackKingdom = owner.Base.kingdom,
                RuntimeData = runtimeData
            });
        }
        var source = owner.Base;
        var sourceId = source.id;
        var targetId = target.id;
        runtimeData.WorldScope = new ConstructionWorldScope(
            () => source.data?.id == sourceId && target.data?.id == targetId &&
                  FormationSpace.Together(source, target, out var current, out _, out _) && current == null,
            (_, _) => true);
        var plan = new SkillCastPlan();
        plan.Steps.Add(new SkillCastStep(target, 0f));
        return ModClass.I.SkillServices.QueueSkillSequence(
            owner,
            skill,
            plan,
            strength,
            owner.GetPowerLevel(),
            SkillCastFundingSource.Prepaid,
            owner.Base.kingdom,
            runtimeData);
    }
}
