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

/// <summary>执行实物、身体动作和外部来源的连续接触。</summary>
public sealed partial class ActionSimulation : BaseSystem, ISkillBarrierBridge
{
    /// <summary>正式能力来源的稳定编号。</summary>
    internal const string ProviderId = "content.body_arts";

    private static List<RunningCast> casts;
    private readonly List<RunningCast> runningCasts = new();

    /// <summary>本进程内不重复的单次施放编号，不写进长期构造。</summary>
    private static long nextCastId;

    /// <summary>正式入口受理后发布，便于区别实际自主出手与脚本播放。</summary>
    public static event Action<ConstructedCastStarted> CastStarted;

    /// <summary>本次施放已经退出运行并解除控制后发布；世界清理不重放完成。</summary>
    public static event Action<ConstructedCastEnded> CastEnded;

    /// <summary>实际作用形状相交并进入正式结算后发布。</summary>
    public static event Action<ConstructedContact> ContactConfirmed;

    /// <summary>共用本帧显示缓冲。</summary>
    private readonly List<FormVisualInstance> visuals = new();

    /// <summary>登记两类正式保存。定义先于人物恢复，未知构造只丢弃对应学习关系。</summary>
    public static void Initialize()
    {
        ConstructionTileActions.Register();
        Core.Skills.SkillRuntime.ConstructionEmission = BindOriginalEmissions();
        ConstructedInventoryInputs.Initialize();
        ConstructedRainClouds.Initialize();
        ConstructedMatterCatalog.Initialize();
        ActorExtend.RegisterActionOnDeath(ReleaseDeceasedShadowTarget);
        Combat.GroundWeaponService.Initialize();
        var service = new ActionSimulation();
        ActorExtend.RegisterActionOnFinalDamage(FinalDamageStage.Transfer, ShareSoulPactDamage);

        simulation = service;
        casts = service.runningCasts;
        Core.Skills.SkillRuntime.Barriers = service;
        ModClass.I.GeneralLogicSystems.Add(service);
        ActiveAbilityService.Register(learnedActions);
        PatchMapBox.RegisterActionOnClearWorld(Clear);
        RegisterWorldConditionSave();
        PatchActor.RegisterHideHandItemPredicate(IsWeaponBorrowed);
        BodyRecoveryFloor.Height = (field, point, maximum, radius) => BodyLocomotion.Floor(field, point, maximum, radius);
        PalmExecution = ValidateDefinition(BodyActionCatalog.Palm);
        ActionLessons.Initialize();
        SkillStudy.InitializeCreation();
        InitializeWorldNeeds();
    }

    /// <summary>普攻独占原地直掌的正式入口，仍使用共同编译器与动作执行。</summary>
    internal static CompiledAbility PalmExecution { get; private set; }

    /// <summary>核对动作的资源、身体条件与支付渠道。</summary>
    /// <param name="definition">当前资料。</param>
    /// <param name="cache">正式验证共用计划，创法中间资料不留长期缓存。</param>
    internal static CompiledAbility ValidateDefinition(AbilityDefinition definition, bool cache = true)
    {
        using var observation = FrameWorkTrace.Measure("combat", "compile");
        CompiledAbility plan = AbilityCompiler.Compile(definition, cache);
        foreach (string matter in plan.Matters) Composition(matter);
        if (plan.Body != null) BodyActionBinding.ValidateResources(plan.Body);
        if (KnightTechniqueStatuses.RequiredTechnique(plan.Use.SelfStatus?.Asset) != null && plan.Body?.WeaponForm == null)
            throw new InvalidDataException("Use/SelfStatus：这项架势需要实际持握兵器的身体动作");
        ConstructedInventoryInputs.Validate(plan);
        ConstructionResources.Validate(plan);
        return plan;
    }

    /// <summary>原有身体能力的入口沿用统一执行，不要求每个人预先学会一份临时容器。</summary>
    /// <param name="caster">真实身体。</param>
    /// <param name="plan">本入口的制作计划。</param>
    /// <param name="target">实际目标。</param>
    /// <param name="origin">实际调用方式。</param>
    internal static bool Start(ActorExtend caster, CompiledAbility plan, in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin) => Start(caster, plan, target, origin, out _);

    /// <summary>已经由实际来源收费的功能步骤直接进入共同执行，不授予另一份知识或再次支付。</summary>
    /// <param name="caster">实际归属人物。</param><param name="definition">本步骤的完整纯资料。</param>
    /// <param name="target">已经确定的目标及任务边界。</param>
    /// <param name="sourcePosition">明确的出生位置，空值使用真实身体的脚下。</param>
    /// <param name="payment">原来源本次实际支付。</param><param name="damage">来源已经确定的绝对伤害及功率。</param>
    /// <param name="direction">来源确定的完整出手方向，空值保留普通身体的水平朝向。</param>
    /// <param name="sourceInstance">原来源的运行容器编号，仅用于本世界并存计数，不写入能力资料。</param>
    /// <param name="spatialSource">实际提供出生及随动位置的人物载体，省略时使用归属人物。</param>
    /// <param name="sourceIsWorld">已从同轮身体表面取得绝对坐标，无需再叠加地表。</param>
    /// <param name="groundTravel">已学法术原有的行进掠地规则。</param>
    /// <param name="groundContact">已学法术原有的命中地块规则。</param>
    /// <param name="buildingContact">已学法术原来允许接触建筑的规则。</param>
    /// <param name="explicitReactionTarget">延续旧反应的点名规则，仅对已经确定的原人物生效。</param>
    /// <param name="formationTarget">点名修炼效果在实际接触时产生的作用。</param>
    /// <param name="selectionAlreadyChecked">已从原入口按原射程核对选择，实际作用范围仍由构造接触决定。</param>
    /// <param name="artifactArea">原法宝圆面确认接触时兑现的状态、伤害或净化。</param>
    /// <param name="commitEffect">资料和位置通过核对后，提交必须成功的来源动作。</param>
    /// <param name="reportPreview">试放窗口接收本次执行的实际存续状态。</param>
    /// <param name="cacheDefinition">是否长期保留编译结果。逐发生成的临时资料由本次施放持有。</param>
    internal static bool StartPrepaid(ActorExtend caster, AbilityDefinition definition,
        in ActiveAbilityTarget target, Vector3? sourcePosition, SkillCastPayment payment = null,
        GetHitEvent? damage = null, Vector3? direction = null, int sourceInstance = 0, BaseSimObject spatialSource = null,
        bool sourceIsWorld = false, LegacyGroundTravel groundTravel = null,
        SkillVfxElementAsset groundContact = null, LegacyBuildingContact buildingContact = null,
        string formationFamily = null, FormationAreaContact? formationArea = null, bool explicitReactionTarget = false,
        FormationTargetContact formationTarget = default, bool selectionAlreadyChecked = false,
        ArtifactAreaContact? artifactArea = null, Func<bool> commitEffect = null,
        Action<Func<bool>> reportPreview = null, bool cacheDefinition = true, Action<SpellEvent, Vector2> spellResult = null,
        string[] spellDecorations = null, Func<bool> castStillValid = null, Action spellFinished = null)
    {
        if (spatialSource != null && (!spatialSource.isActor() || spatialSource.isRekt())) return false;
        CompiledAbility plan = ValidateDefinition(definition, cacheDefinition);
        if (plan.Body?.ContactHostileBuildings == true)
            buildingContact = LegacyBuildingContact.ForWeapon(target.Object as Building, sweep: true);
        // 原发射已核对点名建筑。共同空间输入使用它的位置，建筑身份仍由本次接触规则校验。
        ActiveAbilityTarget aim = target;
        if (buildingContact is { SelectedBuilding: > 0 } && target.Object?.isBuilding() == true &&
            !target.Object.isRekt() && target.Object.getID() == buildingContact.SelectedBuilding)
            aim = new ActiveAbilityTarget(null, target.Position, target.SelectionArea, target.ExplicitTargets,
                target.AttackKingdom, target.RuntimeData, target.WorldScope);
        bool accepted = Start(caster, plan, aim, target.RuntimeData.Origin, out long castId, sourcePosition,
            true, payment, sourceDamage: damage, sourceDirection: direction, sourceInstance: sourceInstance,
            spatialSource: spatialSource?.a, sourceIsWorld: sourceIsWorld,
            groundTravel: groundTravel, groundContact: groundContact, buildingContact: buildingContact,
            formationFamily: formationFamily, formationArea: formationArea, explicitReactionTarget: explicitReactionTarget,
            formationTarget: formationTarget, selectionAlreadyChecked: selectionAlreadyChecked || reportPreview != null,
            artifactArea: artifactArea, commitEffect: commitEffect,
            preview: reportPreview != null, spellResult: spellResult, spellDecorations: spellDecorations,
            castStillValid: castStillValid, spellFinished: spellFinished);
        if (accepted && reportPreview != null)
        {
            long id = castId;
            reportPreview(() => casts.Exists(running => running.Id == id));
        }
        return accepted;
    }

    /// <summary>固定环境位置直接进入共同执行，零编号表示未受理，不借人物提供身份或资源。</summary>
    /// <param name="definition">环境发出的普通构造。</param><param name="target">实际指定的人物或地点。</param>
    /// <param name="position">环境出生位置。</param><param name="damage">已经确定的无攻击者伤害及境界。</param>
    /// <param name="sourceInstance">原环境容器，供同来源并存计数。</param>
    /// <param name="sourceIsWorld">该出生位置是否已包含地形高度。</param>
    internal static long StartWorld(AbilityDefinition definition, in ActiveAbilityTarget target,
        Vector3 position, GetHitEvent damage, int sourceInstance = 0, bool sourceIsWorld = false)
    {
        CompiledAbility plan = ValidateDefinition(definition);
        if (plan.Body != null || plan.Binding?.Anchor == AbilityAnchor.Carrier || damage.HasAttacker) return 0;
        return Start(null, plan, target, target.RuntimeData.Origin, out long castId,
            position, prepaid: true, sourceDamage: damage, sourceInstance: sourceInstance,
            sourceIsWorld: sourceIsWorld) ? castId : 0;
    }

    /// <summary>发起来源主动撤销自己保存的施放；实际退出和额度归还仍由共同推进完成。</summary>
    /// <param name="castId">本次受理返回的编号。</param>
    internal static void Cancel(long castId)
    {
        RunningCast running = casts.Find(cast => cast.Id == castId);
        if (running == null) return;
        running.Cast.Cancel();
        running.Inventory?.Dispose();
        ReleaseBody(running);
    }

    /// <summary>来源物件的活动结束时，一并退出仍在播放的共同启动。</summary>
    /// <param name="ownerId">原持有者编号。</param><param name="itemId">本世界的原物件编号。</param>
    /// <param name="abilityId">该物件中正在结束的能力。</param>
    internal static void CancelFromItem(long ownerId, int itemId, string abilityId)
    {
        RunningCast running = casts.Find(cast => cast.SourceId == ownerId && cast.SourceInstance == itemId &&
            cast.Cast.Plan.Id == abilityId && !cast.Cast.Finished);
        if (running != null) Cancel(running.Id);
    }

    /// <summary>核对某次确实在运行的动作是否仍占用原身体。</summary>
    /// <param name="actorId">实际来源编号。</param><param name="castId">已受理的动作编号。</param>
    internal static bool IsBodyControlledBy(long actorId, long castId)
    {
        if (castId == 0) return false;
        foreach (RunningCast running in casts)
            if (running.Id == castId && running.SourceId == actorId && running.BodyControlled) return true;
        return false;
    }

    /// <summary>普通已学构造和已经收费的来源共用创建、接触、结束及清理。</summary>
    /// <param name="caster">实际归属人物。</param>
    /// <param name="plan">本次已编译计划。</param><param name="target">实际目标及边界。</param>
    /// <param name="castId">成功受理的实际施放编号。</param>
    /// <param name="origin">实际调用方式。</param><param name="sourcePosition">来源明确提供的出生点，空值读取实际身体。</param>
    /// <param name="prepaid">是否沿用原来源的支付。</param><param name="sourcePayment">原来源这次发射的交易。</param>
    /// <param name="carrierSource">实际借用的持物。</param><param name="sourceDamage">原来源确定的绝对伤害与功率。</param>
    /// <param name="sourceDirection">原来源确定的完整方向，空值保留普通身体的水平朝向。</param>
    /// <param name="sourceInstance">原运行容器的并存分组，普通构造为零。</param>
    /// <param name="spatialSource">本次真实人物载体，与资源及伤害归属分开保存。</param>
    /// <param name="practice">是否由实际训练任务练习姿态而不产生战斗接触。</param>
    /// <param name="sourceIsWorld">明确出生点已经采集世界高度。</param>
    /// <param name="groundTravel">已学法术原有的行进掠地规则。</param>
    /// <param name="groundContact">已学法术原有的命中地块规则。</param>
    /// <param name="buildingContact">已学法术原来允许接触建筑的规则。</param>
    /// <param name="formationFamily">实际修炼来源携带的自身法相，在首个生效时点提交。</param>
    /// <param name="formationArea">范围法相确认到人物后使用的原修炼规则。</param>
    /// <param name="explicitReactionTarget">延续旧反应的点名规则，仅对已经确定的原人物生效。</param>
    /// <param name="formationTarget">点名修炼效果在实际接触时产生的作用。</param>
    /// <param name="selectionAlreadyChecked">已从正式来源核对选择距离，仍要求实际形体接触。</param>
    /// <param name="artifactArea">原法宝圆面确认接触时兑现的状态、伤害或净化。</param>
    /// <param name="commitEffect">共同施放发布前在主线程确认来源动作。</param>
    /// <param name="effectScale">直接施放时当前载体的心神效果倍率。</param>
    /// <param name="trackSource">可随动的原空间载体，省略时读取已受理发射带来的载体。</param>
    private static bool Start(ActorExtend caster, CompiledAbility plan,
        in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin, out long castId, Vector3? sourcePosition = null,
        bool prepaid = false, SkillCastPayment sourcePayment = null, Entity carrierSource = default,
        GetHitEvent? sourceDamage = null, Vector3? sourceDirection = null, int sourceInstance = 0, Actor spatialSource = null,
        bool practice = false, bool sourceIsWorld = false,
        LegacyGroundTravel groundTravel = null, SkillVfxElementAsset groundContact = null,
        LegacyBuildingContact buildingContact = null, string formationFamily = null,
        FormationAreaContact? formationArea = null, bool explicitReactionTarget = false,
        FormationTargetContact formationTarget = default, bool selectionAlreadyChecked = false,
        ArtifactAreaContact? artifactArea = null, Func<bool> commitEffect = null, float effectScale = 1f,
        Func<Vector3?> trackSource = null, bool preview = false,
        Action<SpellEvent, Vector2> spellResult = null, string[] spellDecorations = null, Func<bool> castStillValid = null,
        Action spellFinished = null)
    {
        castId = 0;
        Actor sourceActor = caster?.Base;
        if (!practice && plan.Body?.ContactHostileBuildings == true)
            buildingContact ??= LegacyBuildingContact.ForWeapon(null, sweep: true);
        spatialSource ??= sourceActor;
        if (spatialSource != null && (!spatialSource.isAlive() || !spatialSource.hasHealth())) return false;
        long spatialSourceId = spatialSource?.id ?? 0;
        Func<bool> sourceAvailable = null;
        if (spatialSource != null && spatialSource.TryGetExtend(out ActorExtend spatialActor) &&
            ArtifactCastingLink.IsManifestation(spatialActor))
        {
            if (!ArtifactCastingLink.TryResolve(spatialActor, out ArtifactCastingLink link)) return false;
            sourceAvailable = link.IsCurrent;
        }
        if (prepaid && caster != null) trackSource ??= target.RuntimeData.TrackSource;
        if (trackSource != null)
        {
            sourcePosition = trackSource();
            if (!sourcePosition.HasValue || plan.Body != null) return false;
            sourceIsWorld = false;
        }
        string id = plan.Id;
        Actor targetActor = null;
        Vector3 point = target.Position;
        float targetHeight = 0f;
        if (!practice && !TryResolveUseTarget(caster, plan, target, out targetActor, out point, out targetHeight,
                explicitReactionTarget, self: prepaid ? null : spatialSource))
            return false;
        if (plan.SoulPact != null && (practice || !CanBeginSoulPact(sourceActor, targetActor, plan.SoulPact))) return false;
        if (plan.WorldCondition != null && (practice || sourceActor == null || !sourceActor.isAlive())) return false;
        if (plan.HasCorrespondences && plan.Nodes.Any(node => node.Correspondence != null &&
            (node.Correspondence.Target == ConstructionCorrespondenceTarget.Source ? sourceActor : targetActor) == null)) return false;
        if (caster != null && !selectionAlreadyChecked &&
            (trackSource != null ? Vector2.Distance(sourcePosition.Value, point) : StartingDistance(spatialSource, point)) >
            Range(caster, plan, targetActor, carrierSource) ||
            caster == null && Vector2.Distance(sourcePosition.Value, point) > (plan.TargetRange ?? 10000f)) return false;
        if (plan.Body?.Construction.HasControlRelations == true && (targetActor == null || targetActor == caster.Base))
            return false;
        if (caster != null && (!BodyReady(caster, plan) || !CanApplyWeaponStance(caster, plan)) ||
            target.WorldScope != null && !target.WorldScope.IsValid() ||
            !WorldMaterialService.CanReserve(plan) || !ConstructedInventoryInputs.CanAcquire(caster, plan)) return false;
        Vector2 from = sourcePosition ?? spatialSource.GetSimPos(), to = point;
        float propagationRange = plan.EventOperations.Where(operation => operation.Propagation != null)
            .Select(operation => operation.Propagation.Range * plan.Nodes[operation.Node].Scale).DefaultIfEmpty(0f).Max();
        if (simulation.pending == null)
            simulation.CaptureTerrain(Rect.MinMaxRect(Mathf.Min(from.x, to.x) - propagationRange, Mathf.Min(from.y, to.y) - propagationRange,
                Mathf.Max(from.x, to.x) + propagationRange, Mathf.Max(from.y, to.y) + propagationRange), plan.Body?.HasSupportMotion == true);
        if (targetActor == null) point.z += simulation.terrain?.Sample(point.x, point.y) ?? 0f;
        else StartingPose(targetActor, out point, out targetHeight);
        double startedAt = LogicTime;
        Vector3 source = sourcePosition.GetValueOrDefault();
        float sourceHeight = 0f;
        if (spatialSource != null && trackSource == null) StartingPose(spatialSource, out source, out sourceHeight);
        if (sourcePosition.HasValue)
        {
            source = sourcePosition.Value;
            if (!sourceIsWorld) source.z += simulation.terrain?.Sample(source.x, source.y) ?? 0f;
        }

        Vector3 direction = sourceDirection ?? point - source;
        if (!sourceDirection.HasValue) direction.z = 0f;
        direction = direction.sqrMagnitude > 1e-8f ? direction.normalized : Vector3.right;
        BodyActionBinding body = null;
        BodyLocomotion movement = null;
        BodyFrame? frame = null;
        if (plan.Body != null)
        {
            Vector3 targetSupport = targetActor != null ? RidingSystem.Offset(targetActor, targetHeight) : default;
            body = BodyActionBinding.TryCreate(caster.Base, plan.Body, direction, point + targetSupport, targetHeight);
            if (body == null) return false;
            body.WeaponInConstruction = plan.UsesHeldWeapon;
            frame = body.Frame(source, sourceHeight);
            if (!body.CanStart(frame.Value)) return false;
            if (!plan.Body.Strike.HasValue && plan.Body.ControlsStance &&
                (!plan.Body.Part.HasPartRotation || plan.Body.HasNamedSupportMotion || target.RuntimeData.FootworkLead.sqrMagnitude > 0f))
            {
                movement = new BodyLocomotion(caster.Base, plan.Body, frame.Value, simulation.terrain, body.Joint,
                    target.RuntimeData.MirrorFootwork, target.RuntimeData.FootworkLead);
                if (!movement.CanStart(simulation.terrain)) return false;
                BodyLocomotion.Pose pose = movement.Sample(0f, sourceHeight, simulation.terrain);
                frame = body.Frame(pose.Root, sourceHeight, pose.Support);
            }
        }

        var inputs = new AbilityInputs(source, point, direction, sourceHeight);
        // 原版肉身武技已经在伤害入口按残留心神结算。
        float power = plan.Body == null ? plan.Power * effectScale : plan.Power;
        GetHitEvent damage = sourceDamage ?? CombatDamageEffects.PrepareEffect(caster.Base,
            caster.Base.stats["damage"] * power, ElementComposition.Static.empty);
        if (!sourceDamage.HasValue) damage.DamageOrigin = target.RuntimeData.DamageOrigin;
        long sourceId = sourceActor?.id ?? 0, generation = worldGeneration;
        ActorActionControl bodyLease =
            plan.Body == null
                ? null
                : ActorActionControl.TryStart(sourceId, plan.Body.ControlsStance, movement != null);
        if (plan.Body != null && bodyLease == null) return false;
        WorldMaterialService.Reserve(plan.ResidueCount, plan.ResidueCells);
        bool accepted = false;
        ConstructedArtifactCarrier carrier = null;
        ConstructedInventoryInputs inventory = null;
        try
        {
            if (plan.Binding?.Anchor == AbilityAnchor.Carrier)
            {
                carrier = ConstructedArtifactCarrier.TryAcquire(caster, carrierSource);
                if (carrier == null) return false;
                inputs = new AbilityInputs(source, point, direction, sourceHeight, carrier.Pose);
            }
            if (plan.Inventory.Length > 0)
            {
                inventory = ConstructedInventoryInputs.TryAcquire(caster, plan);
                if (inventory == null) return false;
            }
            using var ownPayment = prepaid ? null : ConstructionResources.TryBegin(caster, plan);
            SkillCastPayment payment = sourcePayment ?? ownPayment;
            if (!prepaid && payment == null || sourceActor != null && (sourceActor.isRekt() || sourceActor.id != sourceId) ||
                spatialSource != null && (spatialSource.isRekt() || spatialSource.id != spatialSourceId ||
                                          !spatialSource.isAlive() || !spatialSource.hasHealth()) ||
                sourceAvailable != null && !sourceAvailable() ||
                trackSource != null && !trackSource().HasValue ||
                generation != worldGeneration || inventory != null && !inventory.IsValid) return false;
            // 本人招式取当次成交凭据，封存伤害和来招反射保留原值。
            if (!sourceDamage.HasValue && payment?.Entries is { } charges)
            {
                float paid = float.MaxValue;
                foreach (var entry in charges)
                    if (entry.Resource.Discipline?.Invoke() is { } path)
                        paid = Math.Min(paid, Ways.Power(caster, path));
                if (paid < float.MaxValue) damage.AttackerPowerLevel = paid;
            }
            if (plan.Body?.Construction.HasControlRelations == true)
            {
                if (!PrepareBodySurface(targetActor)) return false;
                BodySurfaceBinding surface = bodySurfaces[targetActor.id];
                surface.Capture(point, targetHeight, startedAt);
                CompiledBodyRelation aim = default;
                float first = float.PositiveInfinity;
                foreach (var relation in plan.Body.Construction.Relations)
                    if (relation.Kind is BodyRelationKind.Brace or BodyRelationKind.Grab or BodyRelationKind.Deflect or BodyRelationKind.Disarm)
                    {
                        if (!BodySurfaceAt(targetActor.id, startedAt).Supports(relation.To.Part))
                        {
                            if (!BodySurfaceInUse(targetActor.id)) bodySurfaces.Remove(targetActor.id);
                            return false;
                        }

                        if (relation.FromWorldTime < first)
                        {
                            first = relation.FromWorldTime;
                            aim = relation;
                        }
                    }

                if (plan.Body.MatchDistance)
                {
                    BodyFrame current = frame.Value;
                    BodyFrame reference = current;
                    if (movement != null)
                    {
                        var predicted = movement.Sample((aim.FromWorldTime + aim.UntilWorldTime) * .5f,
                            sourceHeight, simulation.terrain);
                        reference = body.Frame(predicted.Root, sourceHeight, predicted.Support);
                    }

                    body.AimAt(BodySurfaceAt(targetActor.id, startedAt), reference, aim);
                    frame = body.Frame(current.Foot, current.Height, current.Support);
                }
            }

            double principal = 0;
            MaterialFunding funding = payment == null
                ? new MaterialFunding(Array.Empty<MaterialFundingEntry>())
                : MaterialFunding.FromPayment(payment, out principal);
            var cast = new AbilityCast(plan, Matrix4x4.TRS(point, Quaternion.identity, Vector3.one), frame, inputs,
                damage.Damage, simulation.terrain, principal, plan.HasPropagation ? PropagationGroundMap.Capture(simulation.terrain) : null);
            bool fixedWorldUse = !prepaid && !preview && !practice && target.WorldScope == null &&
                                 trackSource == null && carrier == null && groundTravel == null &&
                                 groundContact == null && buildingContact == null && formationFamily == null &&
                                 !formationArea.HasValue && !formationTarget.TracksTarget && !artifactArea.HasValue;
            var running = new RunningCast
            {
                Id = ++nextCastId,
                SourceInstance = sourceInstance,
                SpellResult = spellResult,
                SpellDecorations = spellDecorations,
                CastStillValid = castStillValid,
                SpellFinished = spellFinished,
                Funding = funding,
                Credits = new MaterialRecoveryBook(),
                ReservedResidues = plan.ResidueCount,
                ReservedMaterialCells = plan.ResidueCells,
                Cast = cast,
                GroundTravel = groundTravel,
                GroundContact = groundContact,
                BuildingContact = buildingContact,
                FormationFamily = formationFamily,
                FormationArea = formationArea,
                FormationTarget = formationTarget,
                ArtifactArea = artifactArea,
                ExplicitReactionTarget = explicitReactionTarget,
                CorrespondenceEnded = plan.HasCorrespondences ? new bool[plan.FormCount] : null,
                WorldScope = target.WorldScope,
                Practice = practice,
                ObserveTactics = !preview && !practice && targetActor != null && targetActor != sourceActor &&
                    damage.DamageOrigin == DamageOrigin.Primary && body != null && plan.Body.HasAttackStages &&
                    (plan.Body.Strike.HasValue || plan.Body.Construction.HasTouchRelations),
                StandingWorldCondition = fixedWorldUse && plan.IsStandingWorldCondition,
                TerrainOnlyProcess = fixedWorldUse && plan.IsTerrainOnlyProcess && targetActor == null,
                CorrelationId = target.RuntimeData.CorrelationId,
                WorldHits = plan.HasWorldEffects ? new() : null,
                WorldTotals = plan.HasWorldEffects ? new() : null,
                Source = sourceActor,
                SourceId = sourceId,
                SpatialSource = spatialSource,
                SpatialSourceId = spatialSourceId,
                TrackSource = trackSource,
                Target = targetActor,
                TargetId = targetActor?.id ?? 0,
                LastTarget = point + Vector3.forward * targetHeight * .5f,
                Power = power,
                Body = body,
                Movement = movement,
                BodyControlled = body != null,
                ForceResponseRemaining = plan.Body?.ForceResponse?.Capacity ?? 0f,
                BodyLease = bodyLease,
                Carrier = carrier,
                Inventory = inventory,
                CarrierPose = inputs.Carrier,
                Direction = direction,
                LastTargetFoot = point,
                LastWorldTime = startedAt,
                StartedAt = startedAt,
                BodyGuardRemaining = practice ? 0f : (plan.Body?.Guard.Capacity ?? 0f) * plan.Power
            };
            running.InitialOwner = new CastAuthority(sourceActor, damage, targetActor, target.AttackKingdom,
                spatialSource, trackSource, sourceAvailable);
            running.InitialOwner.LastFoot = inputs.Source;
            running.Owners = new CastAuthority[plan.FormCount];
            for (int i = 0; i < running.Owners.Length; i++) running.Owners[i] = running.InitialOwner;
            running.LastSourceFoot = inputs.Source;
            running.LastSourceHeight = inputs.SourceHeight;
            if (plan.SoulPact != null && !CanBeginSoulPact(sourceActor, targetActor, plan.SoulPact)) return false;
            if (commitEffect != null && (!commitEffect() || generation != worldGeneration)) return false;
            if (!running.StandingWorldCondition && !simulation.actorsSampled &&
                (casts.Count == 0 || simulation.history.Count == 0))
                simulation.RememberActors(startedAt);
            if (inventory != null) inventory.CastId = running.Id;
            casts.Add(running);
            if (plan.SoulPact != null) RegisterSoulPact(running, plan.SoulPact);
            if (plan.WorldCondition != null) RegisterWorldCondition(running, point);
            if (movement != null) Cultiway.Content.Persistence.ActorPositionSaveService.Remember(caster);
            if (payment != null && !payment.IsCommitted) payment.Commit();
            accepted = true;
            ReplaceExcessInstances(running);
            PublishBarriers();
            TrackWorldRecovery(running, true);
            if (body != null && simulation.actorsSampled) NotifyActorChanged(caster.Base);
            if (caster != null && !practice && !preview) SkillStudy.RecordInspirationUse(caster, plan);
            if (!prepaid && caster != null && plan.Cooldown > 0f) ActionLessons.Start(caster, id, plan.Cooldown);
            if (plan.Body?.ControlsStance == true)
            {
                caster.Base.lookTowardsPosition(caster.Base.current_position + (Vector2)body.Direction);
                caster.Base.startAttackCooldown();
                caster.Base.attack_timer = Mathf.Max(caster.Base.attack_timer, plan.Body.Duration);
            }

            castId = running.Id;
            if (!practice && plan.Use.SelfStatus is { } stance)
            {
                var applied = ApplyStatus(targetActor, running.InitialOwner, stance, 1f, power);
                KnightTechniqueAsset technique = KnightTechniqueStatuses.RequiredTechnique(stance.Asset);
                if (applied.Changed && technique != null)
                    KnightTechniqueStatuses.BindStance(applied.Instance, technique, body.Weapon, running.Id);
                PublishStatusResult(running, running.InitialOwner, applied, BodyFoot(targetActor));
            }
            CastStarted?.Invoke(new ConstructedCastStarted(running.Id, id, sourceId, origin, startedAt,
                running.CorrelationId));
            if (generation == worldGeneration) PublishActionEvents(running);
            if (generation == worldGeneration && !prepaid && !practice && damage.DamageOrigin == DamageOrigin.Primary &&
                ownPayment.IsCommitted && ownPayment.HasSpend &&
                !sourceActor.isRekt() && sourceActor.id == sourceId && sourceActor.isAlive())
            {
                var receipt = target.RuntimeData;
                receipt.Origin = origin;
                caster.OnSkillCastCompleted(ActionLessons.Container(caster, id), 1,
                    SkillCastFundingSource.CasterResources, receipt, spent: true);
            }
            return true;
        }
        finally
        {
            if (!accepted)
            {
                bodyLease?.Dispose();
                carrier?.Dispose();
                inventory?.Dispose();
                if (generation == worldGeneration) WorldMaterialService.Release(plan.ResidueCount, plan.ResidueCells);
            }
        }
    }

    /// <summary>普通目录与外部来源共用已编译范围，不要求外部步骤重复登记为已学能力。</summary>
    /// <param name="caster">真实人物。</param><param name="plan">本次计划。</param><param name="target">实际目标。</param>
    internal static float Range(ActorExtend caster, CompiledAbility plan, BaseSimObject target, Entity carrier = default)
    {
        StartingPose(caster.Base, out Vector3 sourceFoot, out float height);
        float targetHeight = 0f;
        Vector3 targetFoot = default;
        if (target?.isActor() == true) StartingPose(target.a, out targetFoot, out targetHeight);
        float? organReach = plan.Body?.Part.IsJoint == true ? BodyJointBinding.TryCreate(caster.Base, plan.Body.Part.Id)?.Reach : plan.Body?.Part.IsOrgan == true
            ? BodyOrganBinding.Reach(caster.Base, plan.Body.Part.OrganPath)
            : null;
        float range = plan.Reach.Selection(height, targetHeight * .24f, organReach);
        if (plan.Binding?.Anchor == AbilityAnchor.Carrier && !carrier.IsNull &&
            Cultiway.Content.Artifacts.ArtifactAppearanceRenderer.TryGetSpatialPose(carrier, out var pose))
            range += Vector2.Distance(sourceFoot, pose.Position);
        if (target?.isActor() != true || plan.Body?.Construction.HasControlRelations != true ||
            Vector2.Distance(sourceFoot, targetFoot) <= range) return range;
        BodySurfacePose surface = BodySelectionSurface(target.a);
        if (surface == null) return range;
        float radius = targetHeight * .24f;
        foreach (CompiledBodyRelation relation in plan.Body.Construction.Relations)
            if (relation.Kind is BodyRelationKind.Grab or BodyRelationKind.Brace or BodyRelationKind.Deflect or BodyRelationKind.Disarm)
                radius = Mathf.Max(radius, surface.Radius(relation.To.Part));
        return plan.Reach.Selection(height, radius, organReach);
    }

    /// <summary>不同来源共用身体准入，实际部位不存在时不凭空生成人类手臂。</summary>
    /// <param name="caster">实际来源。</param>
    /// <param name="plan">当前计划。</param>
    private static bool BodyReady(ActorExtend caster, CompiledAbility plan) => plan.Body == null ||
        BodyActionBinding.CanBind(caster, plan.Body) && BodyAvailable(caster, plan.Body);

    /// <summary>原有武器架势在支付前核对实际兵器和流派。</summary>
    /// <param name="caster">当前真实人物。</param><param name="plan">已编译的完整计划。</param>
    private static bool CanApplyWeaponStance(ActorExtend caster, CompiledAbility plan) =>
        KnightTechniqueStatuses.RequiredTechnique(plan.Use.SelfStatus?.Asset) is not { } technique ||
        KnightTechniqueAccessService.TryResolveCurrentWeapon(caster, technique, out _, out _);

    /// <summary>暂时不能接管身体时，与缺少身体资料分别提示。</summary>
    /// <param name="caster">实际施法者。</param><param name="body">本次身体动作。</param>
    private static bool BodyAvailable(ActorExtend caster, CompiledBodyAction body) =>
        !ActorActionControl.IsBusy(caster.Base.id) &&
        (body.WeaponForm == null || !WeaponControlRuntimeService.IsCasting(caster) &&
         !WeaponControlFlight.IsBorrowed(caster.Base) && !HasReleasedWeapon(caster.Base.id)) &&
        !caster.Base.stats.hasTag("frozen_ai") &&
        !caster.Base.stats.hasTag("immovable");

    /// <summary>原有徒手入口可用性，不借用另一人物或已经失效的身体。</summary>
    /// <param name="caster">实际身体。</param>
    /// <param name="plan">本入口的制作计划。</param>
    internal static bool CanStartBody(ActorExtend caster, CompiledAbility plan) =>
        GeneralSettings.EnableSkillSystems && caster != null &&
        !caster.Base.isRekt() && caster.Base.isAlive() && caster.Base.hasHealth() && BodyReady(caster, plan);

    /// <summary>是否具有动作需要的真实身体，不因动作正在运行就让能力栏消失。</summary>
    /// <param name="caster">实际身体。</param>
    /// <param name="plan">本入口的制作计划。</param>
    internal static bool HasBodyFor(ActorExtend caster, CompiledAbility plan) => caster != null &&
        !caster.Base.isRekt() && caster.Base.isAlive() && plan.Body != null && BodyActionBinding.CanBind(caster, plan.Body);

    /// <summary>实际材料接到已有元素抗性；这不代表冻结或材料相撞等反应已经完成。</summary>
    /// <param name="matter">由构造明确指定的实际材料。</param>
    internal static ElementComposition Composition(string matter) => matter switch
    {
        "physical" => ElementComposition.Static.empty,
        "spirit" => new ElementComposition(),
        "earth" => ElementComposition.Static.Earth,
        "entropy" => new ElementComposition(entropy: 1f),
        "yin" => new ElementComposition(neg: 1f),
        "yang" => new ElementComposition(pos: 1f),
        "lightning" => ElementComposition.Static.Lightning,
        "poison" => ElementComposition.Static.Poison,
        "fire" => ElementComposition.Static.Fire,
        "wind" => ElementComposition.Static.Wind,
        "wood" => ElementComposition.Static.Wood,
        "iron" => ElementComposition.Static.Iron,
        "molten_iron" => ElementComposition.Static.IronFire,
        "water" => ElementComposition.Static.Water,
        "ice" => ElementComposition.Static.Ice,
        _ => throw new InvalidDataException("尚未提供实际材料规则：" + matter)
    };

    /// <summary>换世界时回收施放、缓存及恢复时点，不跨世界保留知识。</summary>
    private static void Clear()
    {
        simulation?.ClearWeaponSpellDecorations();
        ActorActions.Clear();
        SkillStudy.ClearCreation();

        worldGeneration++;
        simulation.timeline.Reset(Core.Performance.SimulationTime.WorldKey);
        steam.Clear();
        ClearFrostCoatings();
        ClearTerrainChanges();
        worldUtilityVisuals.Clear();
        CropGrowthPacing.Clear();
        ClearShadows();
        soulPacts.Clear();
        worldFireConditions.Clear();
        regionalFireConditions.Clear();
        restoredFireConditions.Clear();
        ClearConductionVisuals();
        ClearContactDebug();
        contactVolumes.Clear();
        mediumLinks.Clear();
        quenchingShapes.Clear();
        evaporatedSources.Clear();
        simulation?.ResetSimulation(cancel: true);
        simulation.terrain = null;
        CombatTerrain.BodyTerrain = null;
        simulation.terrainNeedsRefresh = false;
        PropagationGroundMap.Clear();
        BodyOrganBinding.ClearWorldState();
        presentation = default;
        foreach (RunningCast running in casts) ReleaseMaterialReservation(running);
        foreach (RunningCast running in casts)
        {
            ReleaseActorTransferHolds(running);
            ReleaseSpatialViews(running);
            ReleaseLandscapeSlices(running);
            ReleaseMaterialVortices(running);
            ReleaseWeaponChambers(running);
            ReleaseMirrorImages(running, worldChanged: true);
            ReleaseSupportGrips(running, "WorldChanged");
            ReleaseShadowHold(running, "WorldChanged", running.LastWorldTime);
            ReleaseBodyConnection(running, "WorldChanged", fade: false, time: running.LastWorldTime);
            running.BodyLease?.Dispose();
            running.Carrier?.Dispose();
            running.Inventory?.Dispose();
        }

        ClearShadowHolds();
        ClearFallingMirrors();
        ConstructedInventoryInputs.Clear();
        worldNeedQueue.Clear();
        worldNeeds.Clear();
        worldRecoveryCounts.Clear();
        worldNeedSelection.Clear();
        casts.Clear();
        ActorActionControl.Clear();
        bodySurfaces.Clear();
        selectionSurfaces.Clear();
        castingSurfaces.Clear();
        selectionSurfaceFrame = -1;
        presentedSurfaces = new();
        ConstructedActorImpulse.Clear();
        AbilityCompiler.Clear();
        FormVisualScene.Clear();
    }

    /// <summary>无论正常收势还是中断，解除本次控制，不销毁借用身体和器物。</summary>
    /// <param name="index">实际施放索引。</param>
    /// <param name="running">结束的施放。</param>
    private static void Finish(int index, RunningCast running)
    {
        ReleaseActorTransferHolds(running);
        ReleaseSupportGrips(running, "Finished");
        ReleaseShadowHold(running, "Finished", running.LastWorldTime);
        ReleaseSpatialViews(running);
        ReleaseLandscapeSlices(running);
        ReleaseMaterialVortices(running);
        ReleaseWeaponChambers(running);
        ReleaseMirrorImages(running);
        RemoveSoulPact(running);
        RemoveWorldCondition(running);
        ReleaseBody(running);
        ReleaseMaterialReservation(running);
        running.Inventory?.Dispose();
        casts.RemoveAt(index);
        long generation = worldGeneration;
        PublishActionEvents(running);
        if (generation != worldGeneration) return;
        running.SpellFinished?.Invoke();
        bool cancelled = running.Cast.Phase == AbilityCastPhase.Interrupted;
        if (running.Practice && !cancelled && running.Cast.BodyResult == null &&
            running.Cast.Age >= running.Cast.Plan.Body.Duration &&
            running.Source.data?.id == running.SourceId && running.Source.isAlive())
            SkillStudy.RecordInspirationUse(running.Source.GetExtend(), running.Cast.Plan);
        CastEnded?.Invoke(new ConstructedCastEnded(running.Id, running.Cast.Plan.Id, running.SourceId,
            running.CorrelationId, cancelled ? LogicTime : running.LastWorldTime, running.Cast.Age,
            cancelled, running.WorldChanges));
    }

    /// <summary>只选同一人物还没有离手的蓄势，保留已出手的事物。</summary>
    private static RunningCast Preparing(Actor actor) => actor == null ? null : casts.Find(running =>
        running.SourceId == actor.id && running.Source == actor && !running.Replaced &&
        running.Cast.Phase == AbilityCastPhase.Preparing);

    /// <summary>读当前能否打断一次构造技能的蓄势。</summary>
    internal static bool IsPreparing(Actor actor) => Preparing(actor) != null;

    /// <summary>受击已经确认后中断仍在蓄势的技能，并交回身体。</summary>
    internal static bool InterruptPreparing(Actor actor)
    {
        RunningCast running = Preparing(actor);
        if (running == null) return false;
        running.Cast.Cancel();
        ReleaseBody(running);
        return true;
    }

    /// <summary>新施放成功受理后，按同人、同能力、同来源替换最老实例；标记不随预测回退撤销。</summary>
    /// <param name="accepted">已经成功受理的本次施放。</param>
    private static void ReplaceExcessInstances(RunningCast accepted)
    {
        int limit = accepted.Cast.Plan.ConcurrentLimit;
        if (limit == 0) return;
        int count = 0;
        for (int i = casts.Count - 1; i >= 0; i--)
        {
            RunningCast running = casts[i];
            if (running.Replaced || running.Cast.Finished || running.SourceId != accepted.SourceId ||
                running.SourceInstance != accepted.SourceInstance || running.Cast.Plan.Id != accepted.Cast.Plan.Id) continue;
            if (++count <= limit) continue;
            running.Replaced = true;
            ReleaseSupportGrips(running, "Replaced");
            ReleaseShadowHold(running, "Replaced", LogicTime);
            ReleaseActorTransferHolds(running);
            running.Inventory?.Dispose();
            running.Cast.Cancel();
            ReleaseBody(running);
        }
    }

    /// <summary>身体收势或中断只释放本次身体控制，已经离手的形体继续运行。</summary>
    /// <param name="running">本次施放。</param>
    private static void ReleaseBody(RunningCast running)
    {
        ReleaseActorAction(running);
        ReleaseBodyConnection(running, "OwnerBodyEnded", fade: false);
        running.Carrier?.Dispose();
        running.Carrier = null;
        if (!running.BodyControlled) return;
        bool ownsMotion = running.Source.data?.id == running.SourceId && running.Source.isAlive() &&
                          running.Body.IsCurrent(running.Source, requireWeapon: false) &&
                          running.Movement?.OwnsPosition != false && !running.Source.under_forces;
        if (ownsMotion && running.Movement != null && running.Source.position_height > 0f)
        {
            if (OnSurface(running.Source))
                ConstructedActorImpulse.RestoreSurface(running.Source, running.Movement.Root.z, simulation.terrain);
            else ConstructedActorImpulse.BeginDirected(running.Source, running.Movement.Velocity, 0f, simulation.terrain);
        }

        running.BodyLease.Dispose();
        running.BodyLease = null;
        if (ownsMotion && running.Cast.Plan.Body.ControlsStance &&
            (running.Cast.Plan.Body.WeaponForm == null || running.Body.IsWeaponCurrent(running.Source)))
        {
            if (!running.Source.under_forces)
            {
                Vector3 forward = running.Cast.BodyPose.Value.Forward;
                running.Source.lookTowardsPosition(running.Source.current_position + (Vector2)forward);
                BodyActionBinding.FacingReleased?.Invoke(running.Source, forward);
            }

            running.Source.target_angle.z = 0f;
            // 三维模式不绘制原版精灵，不能等待其绘制回调才同步收势后的当前倾角。
            running.Source.updateRotation();
        }

        running.BodyControlled = false;
        Cultiway.Core.Combat.Tactical.CombatWorldService.EndExchange(running.Exchange);
        if (!BodySurfaceInUse(running.SourceId)) bodySurfaces.Remove(running.SourceId);
        if (!BodySurfaceInUse(running.TargetId)) bodySurfaces.Remove(running.TargetId);
        if (running.Cast.Plan.Body.HasSupportMotion && running.Source.data?.id == running.SourceId)
            NotifyActorChanged(running.Source);
    }

    /// <summary>单次施放的主线程对象绑定与去重记录。</summary>
    private sealed class RunningCast
    {
        /// <summary>每次施放独立保留经过的空间格，同一格内仍按真实形状逐段检查。</summary>
        internal readonly AbilityContactIndex.Cursor ActorCursor = new();
        /// <summary>需要上挑的动作保存选中目标的真实受力，在共同边界只决定一次。</summary>
        internal bool ConfirmedTargetLift, CheckedTargetLift;

        /// <summary>接触或伤害队列确认了所选目标实际向上受力。</summary>
        internal void ConfirmTargetLift(long target, bool applied, Vector3 change)
        {
            if (Cast.Plan.Body?.RequireLiftAt > 0f && target == TargetId && applied && change.z > .04f)
                ConfirmedTargetLift = true;
        }
        /// <summary>有接续规则的原招式接收自己已确认的结果。</summary>
        internal Action<SpellEvent, Vector2> SpellResult;

        /// <summary>同一配方已经登记的兵器附加表现。</summary>
        internal string[] SpellDecorations;
        /// <summary>外部发射方式沿用自己的装备资格，起手后失去资格便交还动作。</summary>
        internal Func<bool> CastStillValid;
        /// <summary>原动作结束后，接续自己完成已经开始的效果。</summary>
        internal Action SpellFinished;

        /// <summary>在本次出手生效后提交一次的修炼来源。</summary>
        internal string FormationFamily;

        /// <summary>本次实际承受者在受护者名下的独立份额。</summary>
        internal SoulPact Pact;

        /// <summary>随本次正式施放释放的世界条件。</summary>
        internal ActiveWorldCondition WorldCondition;

        /// <summary>范围法相的后续人物结算，只由共用确认接触驱动。</summary>
        internal FormationAreaContact? FormationArea;
        /// <summary>法宝在真正到达作用边界后产生的原有结果。</summary>
        internal ArtifactAreaContact? ArtifactArea;
        /// <summary>整片法器的真实冲击仅结算一次。</summary>
        internal bool AppliedGround;
        /// <summary>仅在本轮已有实际接触时安排一次合计返还。</summary>
        internal Action CompleteArtifactPulse;

        /// <summary>由点名修炼反应在真实接触时提交的效果。</summary>
        internal FormationTargetContact FormationTarget;

        /// <summary>原修炼反应在真实接触后只对原事件点名的人物结算。</summary>
        internal bool ExplicitReactionTarget;

        /// <summary>入口当前持有的原人物，沿真实接触顺序确认。</summary>
        internal List<ActorTransferHold> ActorTransferHolds;

        /// <summary>围合后曾走过正常抗性结算的人物，不因同一圈持续而重复刷新状态。</summary>
        internal HashSet<(int Node, long Actor)> EnclosedActors;

        /// <summary>只在带有实际配对的折景门时建立暂用地貌。</summary>
        internal SpatialDestinationRelief[] SpatialViews;

        /// <summary>同一步骤只让原人物暂存一次，避免重复接触延长控制。</summary>
        internal HashSet<(int Step, long Actor)> StagedActors;

        /// <summary>原已学容器的临时并存分组；不进入长期资料。</summary>
        internal int SourceInstance;

        /// <summary>已被后一次成功施放替换，预测回退不能恢复其作用。</summary>
        internal bool Replaced;

        /// <summary>本次已发布的实际烧损累计，纯数值恢复不发布旧结果。</summary>
        internal double[] ReportedBurned;

        /// <summary>一次施放的稳定运行编号。</summary>
        internal long Id;

        /// <summary>由任务给出的关联编号，不作为存档或全局施放编号。</summary>
        internal long CorrelationId;

        /// <summary>本次世界行动边界，只允许主线程读取。</summary>
        internal ConstructionWorldScope WorldScope;

        /// <summary>只在原训练任务中播放已学身体动作，接触形状不参与交锋。</summary>
        internal bool Practice;

        /// <summary>正式对敌身体动作可让当前目标看到真实起手。</summary>
        internal bool ObserveTactics;
        /// <summary>当前实际作用段在直接对手处的观察。</summary>
        internal Cultiway.Core.Combat.Tactical.CombatExchange Exchange;

        /// <summary>已经实际改变世界的提交次数，不是不同地块数或预估收益。</summary>
        internal int WorldChanges;

        /// <summary>本次施放等待的真实世界侵蚀，只保存运行关系。</summary>
        internal List<WorldErosionWatch> ErosionWatches;

        /// <summary>已经受理但尚未交给世界的记录与水格额度。</summary>
        internal int ReservedResidues, ReservedMaterialCells;

        /// <summary>开始时确定的原支付资源，不随反射或目录更新改变。</summary>
        internal MaterialFunding Funding;

        /// <summary>各真实资源已经确认的回收及精度余额。</summary>
        internal MaterialRecoveryBook Credits;

        /// <summary>主线程已经确认过的累计份额和材料转化量。</summary>
        internal double ConfirmedRecovery, ConfirmedVolume;

        /// <summary>纯数值运行状态。</summary>
        internal AbilityCast Cast;

        /// <summary>本次施放实际允许的原掠地作用，只在已经确认的行进中读取。</summary>
        internal LegacyGroundTravel GroundTravel;
        /// <summary>每次真实接触都可以生效的原地块作用，由共用接触规则控制频次。</summary>
        internal SkillVfxElementAsset GroundContact;
        /// <summary>原施放明确允许建筑接触时保存的关系和作用规则。</summary>
        internal LegacyBuildingContact BuildingContact;
        /// <summary>链雷已选中的各段建筑目标，只在真的跳到建筑时分配。</summary>
        internal Dictionary<int, long> ChainBuildings;

        /// <summary>实际归属及目标。</summary>
        internal Actor Source, Target;

        /// <summary>原人物失效后该部位的对应终止，不借用复活或对象池替身重新接续。</summary>
        internal bool[] CorrespondenceEnded;
        internal ShadowHold ShadowHold;
        /// <summary>实际出现的镜内映照，普通施放不分配。</summary>
        internal Dictionary<int, MirrorReflection> MirrorImages;
        /// <summary>仅景物构造保存实际带状取景。</summary>
        internal LandscapeSnapshot[] Landscapes;
        /// <summary>只有真实深口才保存散件牵引及临时厚面。</summary>
        internal VortexInstance[] Vortices;
        /// <summary>由实际击镜建立的有限裂势，普通施放不分配。</summary>
        internal Dictionary<int, MirrorCrack> MirrorCracks;

        /// <summary>本次已计入世界回收的占用，结束时只移除一次。</summary>
        internal bool WorldRecoveryTracked;

        /// <summary>对象池重用人物对象时仍能识别原始归属和目标。</summary>
        internal long SourceId, TargetId;

        /// <summary>实际采样位置的稳定人物载体，不代替归属人物。</summary>
        internal Actor SpatialSource;

        /// <summary>载体原身份，防止对象池替身接续随动。</summary>
        internal long SpatialSourceId;

        /// <summary>元神等独立的非人物载体，失效不回落到肉身。</summary>
        internal Func<Vector3?> TrackSource;

        /// <summary>实际载体仍是原来源且能够提供位置。</summary>
        internal bool SpatialSourceLive => InitialOwner.SpatialLive;

        /// <summary>借用实际身体和器物的绑定，非身体能力为空。</summary>
        internal BodyActionBinding Body;

        /// <summary>本次借用的原法宝；解除后不删除物件或继续占用。</summary>
        internal ConstructedArtifactCarrier Carrier;

        /// <summary>本次从原库存借到的实际材料，结束只归还未用部分。</summary>
        internal ConstructedInventoryInputs Inventory;

        /// <summary>最后确认的载体数值姿态，独立离手后保留原输入而不重借法宝。</summary>
        internal Matrix4x4? CarrierPose;

        /// <summary>全身动作共用实际足底锚点、支撑与中断速度；局部动作为空。</summary>
        internal BodyLocomotion Movement;

        /// <summary>一次实际防御动作共享的剩余作用量。</summary>
        internal float BodyGuardRemaining;

        /// <summary>预测推进前的实际防御面朝向。</summary>
        internal Vector3 BeforeGuardNormal;

        /// <summary>本次是否仍实际占用身体，收势后独立形体不再占用。</summary>
        internal bool BodyControlled;
        /// <summary>实际停顿或束缚的已受理截止时间，只允许本次收势与原状态共同存在。</summary>
        internal double BodyReactionUntil;

        /// <summary>已确认的双方连接或解除中的手部归还。</summary>
        internal BodyConnection Connection;

        /// <summary>独立部位取得的实际支撑抓持；每个分支本次只取得一次。</summary>
        internal List<SupportedGrip> SupportGrips;
        internal HashSet<int> UsedGripBranches;

        /// <summary>另一件真实兵器对本动作的约束；每步直接读取，不遍历全部施放。</summary>
        internal BodyConnection WeaponConstraint;

        /// <summary>每条关系只在真实接触处尝试一次，不重复夺取控制。</summary>
        internal HashSet<int> ConnectionAttempts;

        /// <summary>本次身体动作尚未用掉的承力额度，只在真实接触确认时扣除。</summary>
        internal float ForceResponseRemaining;

        /// <summary>本次取得的真实身体控制，结束只释放此凭据，不能释放后来的动作。</summary>
        internal ActorActionControl BodyLease;
        /// <summary>本次正式战技提交的整身显示。</summary>
        internal ActorAction ActionPresentation;
        /// <summary>已经选过样式的作用段。让位后不在后续绘制中抢回主动作。</summary>
        internal int PresentedBodyStage = -1;

        /// <summary>锁定的数值朝向。</summary>
        internal Vector3 Direction;

        /// <summary>最后有效的目标脚下，用于连接失去目标后的处理。</summary>
        internal Vector3 LastTargetFoot;

        /// <summary>最后有效目标点。</summary>
        internal Vector3 LastTarget;

        /// <summary>开始时确定的作用倍率。</summary>
        internal float Power;

        /// <summary>上次完整推进的实际世界时间；不使用可能未包含加速倍率的调度步长。</summary>
        internal double LastWorldTime;
        /// <summary>本轮可独立按绝对时刻求解的身体，不依赖其它施放的中间末态。</summary>
        internal bool IndependentPose;
        /// <summary>由自身阶段、步法、脉冲与转角共同给出的安全上界。只有无作用段可保留。</summary>
        internal float QuietBoundary;
        /// <summary>已确认较短时间后仍可继续使用的纯数值作用轨迹。</summary>
        internal StrikeForecast Forecast;

        /// <summary>没有附加行为的固定世界条件，可在没有其他交互时单独计时。</summary>
        internal bool StandingWorldCondition;

        /// <summary>整组都是纯地块过程时无需为本次作用建立人物接触索引。</summary>
        internal bool TerrainOnlyProcess;

        /// <summary>范围运动已经处理的共同整点；只有实际声明范围运动的施放才分配。</summary>
        internal int[] RadialTicks;

        /// <summary>每个槽携带的原物编号；结束时物件仍由原地面系统推进。</summary>
        internal List<long>[] ChannelItems;

        /// <summary>索引对应已编译的实际器口部位。</summary>
        internal Combat.GroundWeaponService.Chamber[] WeaponChambers;

        /// <summary>本次实际受理的世界时间，动作事实采用同一原点。</summary>
        internal double StartedAt;

        /// <summary>同组、当前归属及目标的实际接触次数和时间，身体与离手交接共用。</summary>
        internal readonly Dictionary<(int Group, long Owner, int Reflection, long Target), ContactMemory> Hits = new();

        /// <summary>地块接触与人物分别维护，部位、身体作用实例和操作之间不串次数。</summary>
        internal Dictionary<(int Node, int Stage, int Effect, int Tile, long Owner, int Reflection), ContactMemory>
            WorldHits;

        /// <summary>各世界操作已接受的不同地块及总次数。</summary>
        internal Dictionary<(int Node, int Stage, int Effect, long Owner, int Reflection), WorldContactTotals>
            WorldTotals;

        /// <summary>整次施放每组的总次数，不因反射重置。</summary>
        internal readonly Dictionary<int, int> GroupHits = new();

        /// <summary>实际已使用的介质通道，预测回退及反射不会重置。</summary>
        internal readonly HashSet<string> UsedMediumChannels = new();

        /// <summary>最初身份及各部位当前控制者，仍附着的部位共享交接。</summary>
        internal CastAuthority InitialOwner;

        /// <summary>生成部位的实际归属。</summary>
        internal CastAuthority[] Owners;

        /// <summary>曾发生归属交接，来源失效时逐部位处理。</summary>
        internal bool HasTransfers;

        /// <summary>来源失效后独立部位仍可使用的最后数值输入。</summary>
        internal Vector3 LastSourceFoot;

        /// <summary>最后实际来源体高。</summary>
        internal float LastSourceHeight;

        /// <summary>身体保留最初控制者，生成部位读取各自归属。</summary>
        /// <param name="node">实际部位。</param>
        internal CastAuthority Owner(int node) => node < 0 ? InitialOwner : Owners[Cast.AuthorityNode(node)];

        /// <summary>归属或反射次数变化后允许新的实际接触，不重用旧阵营的去重记录。</summary>
        /// <param name="node">实际部位。</param>
        /// <param name="target">目标身份。</param>
        internal (int, long, int, long) HitKey(int node, long target) =>
            (Cast.ContactGroup(node), Owner(node).Id, Cast.Reflections(node), target);

        /// <summary>预测跨身体作用边界时读取原实例的真实去重记录。</summary>
        /// <param name="node">实际部位。</param><param name="target">实际目标。</param><param name="stage">实际作用实例。</param>
        internal (int, long, int, long) HitKeyAtStage(int node, long target, int stage) =>
            (Cast.ContactGroupAtStage(node, stage), Owner(node).Id, Cast.Reflections(node), target);

        /// <summary>本步前后的作用形状，预测及回退时复用。</summary>
        internal readonly List<AbilityCapsule> Before = new(), After = new();
        internal AbilityPredictionPaths PredictedPaths;

        /// <summary>身体上一步的实际位移，用于运动目标的共同接触。</summary>
        internal Vector3 BeforeTorso;

        /// <summary>同一步原骨段的真实前态，精确接触不使用粗筛球结算。</summary>
        internal BodyJointPose BeforeJoint;
    }

}
