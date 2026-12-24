using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Content.WeaponControl;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Persistence;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Visuals;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Patch;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ActionSimulation
{
    private static readonly LearnedActionProvider learnedActions = new();

    /// <summary>只接收实际掌握的动作。物件、劫雷和战技直接提交各自已核验的执行计划。</summary>
    private sealed class LearnedActionProvider : ISpatialAbility
    {
        string IActiveAbilityProvider.Id => ProviderId;

        /// <summary>向现有玩家与自主出手入口公开真正已经学会的能力。</summary>
        /// <param name="caster">当前修士。</param>
        /// <param name="output">统一能力集合。</param>
        public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
        {
            if (!GeneralSettings.EnableSkillSystems) return;
            ActionLessons.TryKnown(caster, out var known);
            if (known.Ids != null)
                foreach (string id in known.Ids)
                    if (ActionLessons.Contains(id))
                    {
                        if (ActionLessons.PlanFor(id).Binding?.Anchor == AbilityAnchor.Carrier)
                            foreach (Entity artifact in ConstructedArtifactCarrier.Equipped(caster))
                                output.Add(new ActiveAbilityHandle(ProviderId, artifact, id));
                        else output.Add(new ActiveAbilityHandle(ProviderId, caster.E, id));
                    }

            if (!ArtifactCastingLink.TryResolve(caster, out ArtifactCastingLink link) ||
                !ActionLessons.TryKnown(link.Owner, out var borrowed)) return;
            foreach (string id in borrowed.Ids)
                if (known.Ids?.Contains(id) != true && ActionLessons.Contains(id) && AllowsArtifactCasting(ActionLessons.PlanFor(id)))
                    output.Add(new ActiveAbilityHandle(ProviderId, link.Owner.E, id));
        }

        /// <summary>只有本人掌握、有实际身体动作且不依赖主图物资和设施的战斗课可在当地施放。</summary>
        public bool SupportsSpace(ActorExtend caster, ActiveAbilityHandle handle)
        {
            var plan = ActionLessons.PlanFor(handle.EntryId);
            return handle.Source == caster.E && plan.Body != null && plan.Inventory.Length == 0 &&
                !plan.HasWorldEffects && plan.SoulPact == null && plan.Binding?.Anchor != AbilityAnchor.Carrier &&
                (plan.Use.Channels & ActiveAbilityChannel.Combat) != 0;
        }

        /// <summary>公开当前构造实际声明的战斗或世界用途。</summary>
        /// <param name="caster">持有者。</param>
        /// <param name="handle">当前能力。</param>
        public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle) =>
            ActionLessons.PlanFor(handle.EntryId).Use.Channels;

        /// <inheritdoc/>
        public ActiveAbilityExecution Execution(ActorExtend caster, ActiveAbilityHandle handle)
        {
            CompiledAbility plan = ActionLessons.PlanFor(handle.EntryId);
            return Rules(plan);
        }

        private static ActiveAbilityExecution Rules(CompiledAbility plan)
        {
            bool mobile = plan.Body?.ControlsStance != true;
            return new ActiveAbilityExecution(
                plan.Use.Channels, plan.Use.Target, ActiveAbilityActivationMode.Instant,
                mobile ? ActiveAbilityCastMobility.Mobile : ActiveAbilityCastMobility.StationaryDuringRecovery,
                plan.Impact.Targets, mobile, plan);
        }

        /// <inheritdoc/>
        public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle)
        {
            CompiledAbility plan = ActionLessons.PlanFor(handle.EntryId);
            bool carried = plan.Binding?.Anchor == AbilityAnchor.Carrier;
            string name = ActionLessons.LessonName(handle.EntryId);
            Sprite icon = ActionLessons.Icon(handle.EntryId);
            if (carried)
            {
                name += " · " + (handle.Source.HasName ? handle.Source.Name.value : handle.Source.GetComponent<ItemShape>().Type.id);
                icon = handle.Source.GetComponent<ItemShape>().Type.GetIcon?.Invoke(handle.Source) ?? icon;
            }
            return new ActiveAbilityDescriptor(name, icon, Rules(plan));
        }

        /// <summary>按本能力独立冷却及实际真元报告可用状态。</summary>
        /// <param name="caster">持有者。</param>
        /// <param name="handle">当前能力。</param>
        public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle) =>
            ResolveUseControl(caster, handle, out _, out _, out _, out _);

        /// <summary>共用前置条件，保留本次真正的归属、出手载体和已取得的位置。</summary>
        /// <param name="caster">主动入口收到的施法者。</param>
        /// <param name="handle">本次使用的能力。</param>
        /// <param name="context">实际归属及人物载体。</param>
        /// <param name="plan">本次能力的共同计划。</param>
        /// <param name="node">若借用分念等非人物来源，记录原节点。</param>
        /// <param name="position">原节点的本次选取位置。</param>
        private ActiveAbilityControlState ResolveUseControl(ActorExtend caster, ActiveAbilityHandle handle,
            out SkillCasterContext context, out CompiledAbility plan, out YuanshenNodeHandle node, out Vector3 position)
        {
            node = default;
            position = default;
            if (!TryResolveUseContext(caster, handle, out context, out plan)) return new(ActiveAbilityControlBlockReason.Unavailable);
            caster = context.Owner;
            if (context.EffectScale <= 0f || ActiveAbilityService.IsSilenced(in context) ||
                !caster.Base.isAlive() || !caster.Base.hasHealth() || caster.HasComponent<YuanshenBodilessTransitState>() ||
                !context.Carrier.Base.isAlive() || !context.Carrier.Base.hasHealth() ||
                plan.Body != null && (context.Kind != SkillCarrierKind.Physical || !context.HasPhysicalBody) ||
                !YuanshenNodeCastingService.TryResolveConstruction(in context, plan, out node, out position))
                return new(ActiveAbilityControlBlockReason.Unavailable);
            if (plan.Binding?.Anchor == AbilityAnchor.Carrier &&
                !ConstructedArtifactCarrier.CanBorrow(caster, handle.Source))
                return new(ActiveAbilityControlBlockReason.Unavailable);
            if (plan.Body?.ControlsStance == true && caster.Base.attack_timer > 0f)
                return new(ActiveAbilityControlBlockReason.Cooldown, caster.Base.attack_timer);
            if (!BodyReady(caster, plan) || !CanApplyWeaponStance(caster, plan) ||
                !ConstructedInventoryInputs.CanAcquire(caster, plan)) return new(ActiveAbilityControlBlockReason.Unavailable);
            float cooldown = ActionLessons.Remaining(caster, handle.EntryId);
            if (cooldown > 0f) return new(ActiveAbilityControlBlockReason.Cooldown, cooldown);
            return ConstructionResources.CanPay(caster, plan)
                ? ActiveAbilityControlState.Ready
                : new(ActiveAbilityControlBlockReason.InsufficientResource);
        }

        /// <summary>检查真实知识及来源状态。</summary>
        /// <param name="caster">持有者。</param>
        /// <param name="handle">当前能力。</param>
        /// <param name="target">当前目标。</param>
        public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
            GeneralSettings.EnableSkillSystems && ResolveUseControl(caster, handle, out SkillCasterContext context,
                out CompiledAbility plan, out _, out _).CanUse &&
            (plan.Body?.ControlsStance != true || context.Owner.Base.isAttackPossible());

        /// <summary>选取和实际接触共用明确的目标关系，仍需实际活体及选择距离。</summary>
        /// <param name="caster">持有者。</param>
        /// <param name="handle">当前能力。</param>
        /// <param name="target">本次选择。</param>
        public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target) =>
            CanUseFrom(caster, handle, target, out _, out _, out _);

        /// <summary>选择距离与正式受理共同解析同一个源节点。</summary>
        /// <param name="caster">持有法术的修士。</param>
        /// <param name="handle">当前能力。</param>
        /// <param name="target">本次选择。</param>
        /// <param name="node">通过检查后准备借用的节点。</param>
        /// <param name="context">实际人物归属和空间载体。</param>
        /// <param name="plan">正式受理使用的同一份计划。</param>
        private bool CanUseFrom(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target,
            out YuanshenNodeHandle node, out SkillCasterContext context, out CompiledAbility plan)
        {
            ActiveAbilityControlState control = ResolveUseControl(caster, handle, out context,
                out plan, out node, out Vector3 origin);
            if (!GeneralSettings.EnableSkillSystems || !control.CanUse ||
                target.Space == null && plan.Body?.ControlsStance == true && !context.Owner.Base.isAttackPossible() ||
                target.WorldScope != null && !target.WorldScope.IsValid())
                return false;
            caster = context.Owner;
            if (target.Space is { } order)
                return order.Valid(caster.Base) && !order.Source.Forced && order.Source.Foot.z < .1f &&
                    (plan.Body.Guard.Enabled || order.Scene.ClearPath(order.Source.Foot, order.Target.Foot) &&
                     Vector2.Distance(order.Source.Foot, order.Target.Foot) <= Range(caster, plan, order.Target.Person, handle.Source));
            Actor carrier = context.Carrier.Base;
            return TryResolveUseTarget(caster, plan, target, out Actor actor, out Vector3 point, out _, self: carrier) &&
                   (plan.SoulPact == null || CanBeginSoulPact(caster.Base, actor, plan.SoulPact)) &&
                   (node.OwnerActorId != 0 ? Vector2.Distance(origin, point) : StartingDistance(carrier, point)) <=
                   Range(caster, plan, actor, handle.Source);
        }

        /// <summary>作为独立法术参与已有自主释放选择。</summary>
        /// <param name="caster">持有者。</param>
        /// <param name="handle">当前能力。</param>
        /// <param name="target">当前目标。</param>
        public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
        {
            if (!TryResolveUseContext(caster, handle, out SkillCasterContext context, out CompiledAbility plan)) return 0;
            return IsPureAging(plan) && AgingCombatValue(context.Owner, plan, target) <= 0f ? 0 : 12;
        }

        /// <summary>向既有决策报告威力与实际消耗。</summary>
        /// <param name="caster">持有者。</param>
        /// <param name="handle">当前能力。</param>
        /// <param name="target">当前目标。</param>
        public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle handle,
            BaseSimObject target)
        {
            if (!TryResolveUseContext(caster, handle, out SkillCasterContext context, out CompiledAbility plan)) return default;
            float aging = AgingCombatValue(context.Owner, plan, target);
            if (IsPureAging(plan) && aging <= 0f) return new(0f, 0f, 0f, 0f, 0f, plan.Cost, 1f);
            bool hostile = plan.Impact.Targets == SkillUseTargetRelation.Hostile;
            return new(hostile && (plan.ContactDamageScale > 0f || aging > 0f) ? 1f : 0f, plan.HasBarrier ? 1f : 0f, hostile ? 0f : 1f,
                plan.ContactControl > 0f ? 1f : 0f,
                Mathf.Max(
                    context.Owner.Base.stats["damage"] * plan.Power * context.EffectScale *
                    Mathf.Max(plan.ContactDamageScale, plan.HasBarrier ? 1f : 0f), Mathf.Max(plan.ContactControl, aging)),
                plan.Cost, 1f);
        }

        /// <summary>首轮生长构造的目标放置距离，不代替作用形状。</summary>
        /// <param name="caster">持有者。</param>
        /// <param name="handle">当前能力。</param>
        /// <param name="target">当前目标。</param>
        public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
            TryResolveUseContext(caster, handle, out SkillCasterContext context, out CompiledAbility plan)
                ? Range(context.Owner, plan, target, handle.Source) : 0f;

        /// <summary>本构造没有固定圆形伤害区，使用实际部位接触。</summary>
        /// <param name="caster">持有者。</param>
        /// <param name="handle">当前能力。</param>
        public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle) => 0f;

        /// <summary>受理后一次支付，独立运行；失败不创建形体或启动冷却。</summary>
        /// <param name="caster">施法者。</param>
        /// <param name="handle">已经学会的构造。</param>
        /// <param name="target">实际敌方。</param>
        /// <param name="origin">玩家、脚本或自主选择。</param>
        public bool TryUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target,
            ActiveAbilityUseOrigin origin)
        {
            if (!CanUseFrom(caster, handle, target, out YuanshenNodeHandle node, out SkillCasterContext context,
                    out CompiledAbility plan)) return false;
            using var scope = SkillCasterContextService.Enter(in context);
            if (target.Space is { } order)
            {
                using var payment = ConstructionResources.TryBegin(context.Owner, plan);
                if (payment == null) return false;
                var group = plan.Body.WeaponForm == null ? null : caster.Base.getWeaponAsset()?.group_id;
                var local = new KnightDuel(null, group, plan, order.Root, null)
                    { Strength = Mathf.Max(1f, caster.Base.stats["damage"]) * context.EffectScale };
                if (!local.BeginLesson(order)) return false;
                payment.Commit();
                SkillStudy.RecordInspirationUse(context.Owner, plan);
                if (plan.Cooldown > 0f) ActionLessons.Start(context.Owner, plan.Id, plan.Cooldown);
                if (payment.HasSpend)
                {
                    var receipt = target.RuntimeData;
                    receipt.Origin = origin;
                    context.Owner.OnSkillCastCompleted(ActionLessons.Container(context.Owner, plan.Id), 1,
                        SkillCastFundingSource.CasterResources, receipt, spent: true);
                }
                return true;
            }
            return Start(context.Owner, plan, target, origin, out _,
                carrierSource: handle.Source, spatialSource: context.Carrier.Base, effectScale: context.EffectScale,
                trackSource: node.OwnerActorId != 0 ? YuanshenNodeCastingService.TrackNode(node) : null);
        }
    }
}
