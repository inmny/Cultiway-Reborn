using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>通过专用执行逻辑向玩家和 AI 公开角色已经学会的骑士战技。</summary>
internal sealed class KnightTechniqueAbilityProvider : Combat.ISpatialAbility, IAbilityAimPreview
{
    internal const string ProviderId = "content.knight_techniques";

    public string Id => ProviderId;

    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        if (!GeneralSettings.EnableSkillSystems) return;
        IReadOnlyList<Entity> learnedSkills = caster.GetLearnedSkillsInOrder();
        for (var i = 0; i < learnedSkills.Count; i++)
        {
            Entity skill = learnedSkills[i];
            if (skill.IsNull || !skill.HasComponent<SkillContainer>() ||
                !skill.HasComponent<SpecializedActiveAbility>()) continue;
            SpecializedActiveAbility specialized = skill.GetComponent<SpecializedActiveAbility>();
            if (specialized.ProviderId != Id) continue;
            var handle = new ActiveAbilityHandle(Id, skill, specialized.EntryId);
            if (TryResolveHandle(caster, handle, out _, out _)) output.Add(handle);
        }
    }

    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle)
    {
        return TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out _) &&
               KnightTechniqueAccessService.TryResolveCurrentWeapon(caster, technique, out _, out _)
            ? technique.ActiveUse.Channels
            : ActiveAbilityChannel.None;
    }

    /// <inheritdoc/>
    public ActiveAbilityExecution Execution(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out _)) return default;
        return Rules(caster, handle, technique);
    }

    private static ActiveAbilityExecution Rules(ActorExtend caster, ActiveAbilityHandle handle, KnightTechniqueAsset technique)
    {
        KnightTechniqueActiveUseProfile profile = technique.ActiveUse;
        var construction = Variant(handle)?.Knight.Motion ??
            profile.ConstructionFor(caster.Base.getWeaponAsset()?.group_id);
        return new ActiveAbilityExecution(
            profile.Channels,
            profile.TargetMode,
            profile.ActivationMode,
            profile.CastMobility,
            profile.TargetRelation,
            canCastConcurrently: false,
            plan: construction == null ? null : Core.Skills.AbilityCompiler.Published(construction));
    }

    /// <inheritdoc/>
    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out Entity container)) return default;
        return new ActiveAbilityDescriptor(
            container.GetComponent<EntityName>().value,
            SkillIcons.Draw(SkillReading.Technique(technique, caster.Base.getWeaponAsset()?.group_id, Variant(handle)).Emblem) ?? technique.ResolveIcon(),
            Rules(caster, handle, technique));
    }

    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle)
        => Readiness(caster, handle, false);

    /// <summary>在自己的收势中允许预看下一招。实际起手仍需通过完整的行动检查。</summary>
    internal static ActiveAbilityControlState Readiness(ActorExtend caster, ActiveAbilityHandle handle, bool anticipating)
    {
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out Entity container) ||
            !KnightTechniqueAccessService.TryResolveCurrentWeapon(caster, technique, out _, out _) ||
            Concord.Holding(caster.Base) || !KnightTechniqueRuntimeService.CanAct(caster, anticipating))
        {
            return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Unavailable);
        }

        float cooldown = SkillCooldownService.GetRemaining(caster, CooldownContainer(caster, handle, technique, container));
        if (cooldown > 0f)
            return new ActiveAbilityControlState(ActiveAbilityControlBlockReason.Cooldown, cooldown);
        return SkillCastCost.CanPayStep(caster, container)
            ? ActiveAbilityControlState.Ready
            : new ActiveAbilityControlState(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out Entity container) ||
            !KnightTechniqueRuntimeService.CanAct(caster) ||
            !SkillCooldownService.IsReady(caster, CooldownContainer(caster, handle, technique, container)) ||
            !SkillCastCost.CanPayStep(caster, container)) return false;
        var activeTarget = new ActiveAbilityTarget(
            target,
            target?.GetSimPos() ?? caster.Base.GetSimPos());
        if (!TryResolveContext(caster, technique, activeTarget, false, out KnightTechniqueContext context))
            return false;
        return technique.ActiveUse.PrepareCondition?.Invoke(context) ?? true;
    }

    /// <summary>显示玩家这次动作的末步。自动选招才有的转向和追步不套到手动输入上。</summary>
    public void Preview(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, AbilityAimPreview result)
    {
        if (target.Object is not Actor foe || !TryResolveHandle(caster, handle, out var technique, out _)) return;
        var actor = caster.Base;
        if (!CanUse(caster, handle, target) || !KnightFootwork.TryPlan(actor, foe, technique,
                technique.ActiveUse.Maneuver, false, default, 0, out var mirrored, out _, out var end) || mirrored)
        {
            result.Mark(foe.current_position, true);
            return;
        }
        if ((end - actor.current_position).sqrMagnitude < .01f) return;
        result.Segments.Add((actor.current_position, end, false));
        result.Mark(end, false);
    }

    public bool SupportsSpace(ActorExtend caster, ActiveAbilityHandle handle) =>
        Execution(caster, handle).Plan?.Body != null;

    public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target)
    {
        if (target.Space is { } order)
        {
            if (!order.Valid(caster.Base) || !Readiness(caster, handle, false).CanUse ||
                !TryResolveHandle(caster, handle, out var move, out _)) return false;
            var plan = Rules(caster, handle, move).Plan;
            float distance = Vector3.Distance(order.Source.Foot, order.Target.Foot);
            return plan?.Body != null && (plan.Body.Guard.Enabled ||
                distance >= move.ActiveUse.Maneuver.Min && distance <= move.ActiveUse.Maneuver.Range);
        }
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out Entity container) ||
            !KnightTechniqueRuntimeService.CanAct(caster) ||
            !SkillCooldownService.IsReady(caster, CooldownContainer(caster, handle, technique, container)) ||
            !SkillCastCost.CanPayStep(caster, container) ||
            !TryResolveContext(caster, technique, target, true, out KnightTechniqueContext context)) return false;
        KnightTechniqueActiveUseProfile profile = technique.ActiveUse;
        return (profile.PrepareCondition?.Invoke(context) ?? true) &&
               (profile.UseCondition?.Invoke(context) ?? true);
    }

    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out _)) return 0;
        var activeTarget = new ActiveAbilityTarget(
            target,
            target?.GetSimPos() ?? caster.Base.GetSimPos());
        if (!TryResolveContext(caster, technique, activeTarget, false, out KnightTechniqueContext context)) return 0;
        KnightTechniqueActiveUseProfile profile = technique.ActiveUse;
        if ((profile.PrepareCondition?.Invoke(context) ?? true) == false ||
            (profile.UseCondition?.Invoke(context) ?? true) == false ||
            profile.ResolveAiWeight == null) return 0;
        int weight = profile.ResolveAiWeight(context);
        if (weight > 0 && caster.TryGetComponent(out Knight fighter) && Experience.Familiar(fighter, technique)) weight++;
        return Mathf.Clamp(weight > 0 && Variant(handle) != null ? weight + 1 : weight, 0, 10);
    }

    public ActiveAbilityTacticalProfile ResolveTacticalProfile(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        BaseSimObject target)
    {
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out _)) return default;
        var activeTarget = new ActiveAbilityTarget(
            target,
            target?.GetSimPos() ?? caster.Base.GetSimPos());
        if (!TryResolveContext(caster, technique, activeTarget, false, out KnightTechniqueContext context))
            return default;
        ActiveAbilityTacticalProfile profile = technique.ActiveUse.ResolveTacticalProfile?.Invoke(context) ?? default;
        float attackDamage = KnightTechniqueAiRules.ResolveAttackDamage(caster);
        float multiplier = technique.ActiveUse.ResolveAiDamageMultiplier?.Invoke(context) ??
                           technique.AiDamageMultiplier;
        var variant = Variant(handle);
        float segments = variant?.Design.Cadence is { Layout: SpellV4Layout.Fan } fan
            ? fan.Count : Mathf.Max(1, technique.AiAttackSegments);
        float primaryPower = attackDamage * Mathf.Max(0f, multiplier) * segments;
        float expectedTargets = Mathf.Max(1f, profile.ExpectedTargets);
        if (technique.AiSecondaryDamageMultiplier > 0f)
        {
            expectedTargets = Mathf.Max(expectedTargets, 1f + profile.ExpectedTargets - 1f);
            primaryPower += attackDamage * technique.AiSecondaryDamageMultiplier *
                            Mathf.Max(0f, expectedTargets - 1f);
        }

        float maxVigor = caster.Base.stats[BaseStatses.MaxVigor.id];
        float availableVigor = caster.GetCultisys<Knight>().vigor;
        float demand = variant?.Knight.Cost ?? technique.VigorCost;
        var follow = variant?.Knight.FollowTactics ?? default;
        // 后招只有在前招打实后才成立，保守估算收益并保留原来的用招时机。
        float followAttack = profile.Offensive > 0f ? follow.Offensive * .6f : 0f;
        float followControl = profile.Offensive > 0f ? follow.Control * .6f : 0f;
        float followUtility = Mathf.Max(follow.Defensive, follow.Support) * .6f;
        float resourceCost = maxVigor > 0f ? demand / maxVigor : 1f;
        float availableRatio = maxVigor > 0f ? availableVigor / maxVigor : 0f;
        return new ActiveAbilityTacticalProfile(
            profile.Offensive + followAttack,
            profile.Defensive,
            profile.Support,
            profile.Control + followControl,
            Mathf.Max(profile.Power, primaryPower),
            demand,
            expectedTargets,
            profile.ImpactKind,
            Mathf.Max(profile.Utility, primaryPower * 0.08f) + followUtility,
            resourceCost,
            availableRatio,
            technique.AiIgnoreResourceReserveWhenCritical);
    }

    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out _)) return 0f;
        var activeTarget = new ActiveAbilityTarget(
            target,
            target?.GetSimPos() ?? caster.Base.GetSimPos());
        return TryResolveContext(caster, technique, activeTarget, false, out KnightTechniqueContext context)
            ? Mathf.Max(0f, technique.ActiveUse.ResolveRange?.Invoke(context) ?? 0f)
            : 0f;
    }

    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (!TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out _) ||
            !TryResolveContext(caster, technique, default, false, out KnightTechniqueContext context)) return 0f;
        return Mathf.Max(0f, technique.ActiveUse.ResolveEffectRadius?.Invoke(context) ?? 0f);
    }

    public bool TryUse(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin)
    {
        if (!CanUse(caster, handle, target) ||
            !TryResolveHandle(caster, handle, out KnightTechniqueAsset technique, out Entity container)) return false;
        KnightTechniqueContext context = default;
        if (target.Space == null && !TryResolveContext(caster, technique, target, true, out context)) return false;
        using SkillCastPayment payment =
            SkillCastCost.TryBeginStep(caster, container, SkillCastFundingSource.CasterResources);
        if (payment == null) return false;
        var variant = Variant(handle);
        var group = caster.Base.getWeaponAsset().group_id;
        var construction = variant?.Knight.Motion ?? technique.ActiveUse.ConstructionFor(group);
        bool started;
        if (target.Space is { } order)
        {
            if (construction == null) return false;
            var weapon = new KnightDuel(technique, group, AbilityCompiler.Published(construction), order.Root, variant?.Design.Cadence)
            {
                Strength = Mathf.Max(1, caster.Base.stats[S.damage])
            };
            weapon.Start(order.Scene, false, order.Source, order.Target);
            if (variant?.Recipe != null)
                order.Follow = WorldSpellCast.ExternalLocal(order.Scene, order.Root, variant.Recipe, new LocalSpellModels(),
                    order.Source, order.Target);
            order.Source.Animate(weapon.Motion, order.Scene.Time, weapon.Preparation);
            order.Source.Weapon = weapon;
            order.ReadyAt = order.Scene.Time + weapon.Preparation;
            order.Scene.Runtime.Battle.WeaponUses++;
            started = true;
        }
        else started = construction == null
            ? technique.ActiveUse.TryUse(context, origin)
            : UseConstruction(context, construction, origin, payment, container.Id, variant);
        if (!started) return false;
        if (!payment.IsCommitted) payment.Commit();
        if (caster.HasCultisys<Knight>())
        {
            ref var fighter = ref caster.GetCultisys<Knight>();
            fighter.practice.Record(fighter.level, 1);
            fighter.breath.Exercise(technique);
            if (variant?.Design.Follow != null) VigorArt.Show(caster.Base, Vigor.Use.Aspect, .8f);
            else if (fighter.level >= 3) VigorArt.Show(caster.Base, Vigor.Use.Edge, .48f);
        }
        SkillCooldownService.Start(caster, CooldownContainer(caster, handle, technique, container),
            technique.Cooldown * (caster.TryGetComponent(out Knight trained) ? PersonalCore.Tempo(trained, technique) : 1f)
            * (1 - Armament.Read(caster.Base, Armament.Form) * .0015f));
        // 两种空间均以整招提交为准。持械连段、箭矢和落地波不会再报一遍。
        var receipt = target.RuntimeData;
        receipt.Origin = origin;
        caster.OnSkillCastCompleted(container, 1, SkillCastFundingSource.CasterResources, receipt, spent: payment.HasSpend);
        return true;
    }

    /// <summary>将原入口已选定的对象和本次斗气交给共同动作。</summary>
    /// <param name="context">已核对原兵器、掌握和目标的实际来源。</param>
    /// <param name="construction">按实际兵器采用的正式动作。</param>
    /// <param name="origin">真实调用方式。</param>
    /// <param name="payment">原来源的本次费用。</param>
    /// <param name="sourceInstance">本次已学执行容器。</param>
    /// <param name="variant">这次选中的实际自创成品。</param>
    private static bool UseConstruction(KnightTechniqueContext context, Core.Skills.AbilityDefinition construction, ActiveAbilityUseOrigin origin,
        SkillCastPayment payment, int sourceInstance, CompiledSpellV4 variant)
    {
        ActiveAbilityTarget choice = context.ActiveTarget;
        var runtime = choice.RuntimeData;
        runtime.Origin = origin;
        var target = new ActiveAbilityTarget(choice.Object, choice.Position, choice.SelectionArea,
            choice.ExplicitTargets, choice.AttackKingdom, runtime, choice.WorldScope);
        Vector3? direction = context.Technique.ActiveUse.TargetMode == ActiveAbilityTargetMode.Self
            ? KnightTechniqueRuntimeService.ResolveDirection(context.Caster.Base) : null;
        var follows = KnightSpellV4.ForCast(variant, context.Caster.Base, target,
            out string[] decorations, out var finished, out var flight);
        var launch = context.Technique.ActiveUse.Release;
        var groundImpact = context.Technique.ActiveUse.GroundImpact;
        bool SameWeapon() => KnightTechniqueAccessService.TryResolveCurrentWeapon(
            context.Caster, context.Technique, out Item current, out _) && ReferenceEquals(context.Weapon, current);
        bool canPractice = origin is ActiveAbilityUseOrigin.Autonomous or ActiveAbilityUseOrigin.Player or ActiveAbilityUseOrigin.Practice;
        bool released = false, grounded = false;
        int releaseStage = 0;
        long observedCast = 0;
        Action<SpellEvent, Vector2> effects = follows;
        if (launch != null || groundImpact != null || canPractice || context.Technique.ActiveUse.Maneuver.Motion != KnightManeuver.None)
        {
            effects = (result, forward) =>
            {
                if (result.Kind == SpellEventKind.Released && (!released || context.Technique.ActiveUse.ReleasesEachStage))
                {
                    bool first = !released;
                    released = true;
                    if (SameWeapon())
                    {
                        Action<SpellEvent, Vector2> arrow = follows;
                        if (launch != null && observedCast > 0)
                            arrow = (hit, heading) =>
                            {
                                KnightTechniqueChains.Observe(context.Caster.Base, observedCast, hit);
                                follows?.Invoke(hit, heading);
                            };
                        launch?.Invoke(context, result.Point, forward, releaseStage++, variant?.Design.Cadence, arrow, decorations, flight);
                        if (canPractice && first)
                            SkillStudy.NotifyKnightPractice(context.Caster, context.Technique,
                                context.WeaponAsset.group_id, variant);
                    }
                }
                if (observedCast > 0) KnightTechniqueChains.Observe(context.Caster.Base, observedCast, result);
                if (result.Kind != SpellEventKind.Ground || groundImpact == null)
                {
                    follows?.Invoke(result, forward);
                    return;
                }
                if (grounded || !SameWeapon()) return;
                grounded = true;
                // 有实际震波的武技在结算入口交出完整范围，兵器触地点仍供原动作使用。
                groundImpact.Release(context, result.Point, forward, (hit, heading) =>
                {
                    if (hit.Kind == SpellEventKind.Ground && hit.Ground is { } area)
                        WorldInfluence.Apply(area, SpellV4Decorations.Earth, Mathf.Max(1f, area.Volume.Reach), context.Caster.Base);
                    if (observedCast > 0 && hit.Kind == SpellEventKind.Damage)
                        KnightTechniqueChains.GroundDamage(context.Caster.Base, observedCast, hit);
                    follows?.Invoke(hit, heading);
                });
            };
        }
        bool started = ActionSimulation.StartPrepaid(context.Caster, construction,
            target, null, payment, sourceInstance: sourceInstance,
            direction: direction, buildingContact: LegacyBuildingContact.ForWeapon(choice.Object as Building),
            selectionAlreadyChecked: true,
            spellResult: effects, spellDecorations: decorations,
            castStillValid: launch == null ? null : SameWeapon,
            spellFinished: finished);
        if (started) observedCast = KnightTechniqueChains.CurrentCast(context.Caster.Base, context.Technique);
        return started;
    }

    /// <summary>按施放编号取已经装配好的持械成品。</summary>
    private static CompiledSpellV4 Variant(ActiveAbilityHandle handle) =>
        SpellV4Creations.Find(handle.EntryId) is { Knight: not null } spell ? spell : null;

    /// <summary>变式沿用人物已掌握原招的冷却，原招直接用自己的容器。</summary>
    internal static Entity CooldownContainer(ActorExtend caster, ActiveAbilityHandle handle, KnightTechniqueAsset technique,
        Entity container) => Variant(handle) != null ? KnightTechniqueSkills.LearnedBaseContainer(caster, technique.id) : container;

    private static bool TryResolveHandle(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        out KnightTechniqueAsset technique,
        out Entity container)
    {
        technique = null;
        container = default;
        if (handle.ProviderId != ProviderId || handle.Source.IsNull ||
            !caster.OwnsLearnedSkill(handle.Source) ||
            !handle.Source.HasComponent<SkillContainer>() ||
            !handle.Source.HasComponent<SpecializedActiveAbility>()) return false;
        SpecializedActiveAbility specialized = handle.Source.GetComponent<SpecializedActiveAbility>();
        if (specialized.ProviderId != ProviderId || specialized.EntryId != handle.EntryId) return false;
        container = handle.Source;
        if (Variant(handle) is { } variant)
        {
            technique = variant.Knight.Technique;
            return caster.HasCultisys<Knight>() && caster.GetCultisys<Knight>().CurrLevel >= 3 &&
                caster.Base.getWeaponAsset()?.group_id == variant.Design.WeaponGroup &&
                KnightTechniqueSkills.HasLearnedTechnique(caster, technique.id);
        }
        if (!KnightTechniqueCatalog.TryGet(handle.EntryId, out technique)) return false;
        return technique.ActiveUse != null;
    }

    private static bool TryResolveContext(
        ActorExtend caster,
        KnightTechniqueAsset technique,
        in ActiveAbilityTarget requestedTarget,
        bool requireConcreteTarget,
        out KnightTechniqueContext context)
    {
        context = default;
        if (!KnightTechniqueAccessService.TryResolveCurrentWeapon(
                caster, technique, out Item weapon, out EquipmentAsset weaponAsset)) return false;
        KnightTechniqueActiveUseProfile profile = technique.ActiveUse;
        BaseSimObject target = profile.TargetMode == ActiveAbilityTargetMode.Self
            ? caster.Base
            : requestedTarget.Object;
        if (requireConcreteTarget && target == null && profile.TargetMode == ActiveAbilityTargetMode.Object) return false;
        if (target != null && target != caster.Base &&
            !SkillTargetRelationResolver.Matches(
                profile.TargetRelation,
                caster.Base,
                target,
                requestedTarget.AttackKingdom)) return false;
        if (target?.isActor() == true && target != caster.Base && target.a.isFlying() && !RidingSystem.HasSeat(caster.Base)) return false;
        Vector3 position = target?.GetSimPos() ?? requestedTarget.Position;
        var normalized = new ActiveAbilityTarget(
            target,
            position,
            requestedTarget.SelectionArea,
            requestedTarget.ExplicitTargets,
            requestedTarget.AttackKingdom,
            requestedTarget.RuntimeData,
            requestedTarget.WorldScope);
        return KnightTechniqueAccessService.TryCreateContext(
            caster,
            technique,
            weapon,
            weaponAsset,
            target,
            normalized,
            out context);
    }
}
