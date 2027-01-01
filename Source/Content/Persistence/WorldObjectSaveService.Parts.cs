using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Cultiway.Utils.Extension;
using Cultiway.Content.CreatureCompositions.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Combat.SkillV4;

namespace Cultiway.Content.Persistence;

/// <summary>明确列出进入世界存档的玩法资料；新增玩法在这里登记稳定编号。</summary>
internal static partial class WorldObjectSaveService
{
    /// <summary>先登记物件资料，关系在第二次恢复时才生效。</summary>
    private static void RegisterParts()
    {
        Component<EntityName>("name");
        Component<SpecialItem>("item");
        Component<ItemShape>("item.shape", value => Require(ModClass.L.ItemShapeLibrary.get(value.shape_id) != null, "物品形状已移除"));
        Component<ItemIconData>("item.icon");
        Component<ItemLevel>("item.level");
        Component<ItemCreation>("item.creation");
        Component<MaterialLot>("item.material", lot => Require(lot.Units is > 0 and <= 100 && lot.Loss >= 0 &&
            lot.Impurity is >= 0 and <= 1 && lot.Activity is >= 0 and <= 1 && lot.Conduction is >= 0 and <= 1, "材料份量或物性无效"));
        Component<Crafting.CargoSeal>("item.cargo", seal => Require(seal.Client>0 && !string.IsNullOrEmpty(seal.Ticket) &&
            !double.IsNaN(seal.Until) && !double.IsInfinity(seal.Until), "货印缺少出料人、契号或期限"));
        Component<CraftIngredients>("item.ingredients", batch => Require(batch.Inputs != null, "缺少实际用料"));
        Component<ElementRoot>("item.root");
        Component<Jindan>("item.core");
        Component<Cultibook>("cultibook");
        Component<Elixirbook>("elixirbook");
        Component<Skillbook>("skillbook");
        Component<Core.Knowledge.Volume>("book.contents", volume =>
            Require(volume.Chapters is { Length: > 0 and <= Knowledge.Scholarship.Limit } &&
                (volume.Edition == null || volume.Edition.Valid && volume.Edition.Original.Length <= Knowledge.Scholarship.Limit) &&
                volume.Chapters.All(Knowledge.Scholarship.Valid), "书册目录无效"));
        Component<Knowledge.Inquiry>("study.inquiry", value => Require(value.Valid, "选题记录无效"));
        Component<Core.Knowledge.ResearchProject>("study.research", project =>
            Require(!string.IsNullOrEmpty(project.Reference), "研究底稿缺失"));
        Component<Core.Knowledge.StudyNotes>("study.notes", notes =>
            Require(notes.Entries != null && notes.Entries.All(x => Knowledge.Scholarship.Valid(x) && x.Skill.IsNull), "研读记录无效"));
        Component<Talisman>("talisman");
        Component<MagicScroll>("scroll");
        Component<Crafting.DeviceAttachment>("item.attachment", part => Require(part.Slot is >= 0 and < Crafting.InscribedDevices.SlotCount &&
            part.Tool is > Crafting.DeviceTool.Empty and <= Crafting.DeviceTool.Cloth, "装配位置无效"));
        Component<Crafting.DeviceCarrier>("actor.deviceCarrier");
        Component<Crafting.Serving>("item.serving", x => Require(x.Valid, "席间份额或年份不符"));
        Component<Crafting.Heirloom>("item.heirloom", x => Require(x.Maker>0 && !string.IsNullOrEmpty(x.Method) &&
            x.Uses>=0 && x.Wear>=0 && x.Wear<=Crafting.Heirloom.Life && x.Mended>=0 && x.Passed>=0 && x.Guard>=0,"器谱残损"));
        Component<Crafting.InscribedDevice>("item.device", device => Require(
            (!device.Autonomous || device.Owner == 0 && device.Cargo == null &&
                (device.Mobile ? device.Work == Crafting.DeviceWork.Cast && device.Pattern == null : device.Carrier == 0) &&
                !float.IsNaN(device.Power) && !float.IsInfinity(device.Power) &&
                device.Pattern is not { Mount: not (Crafting.ArrayMount.Conduit or Crafting.ArrayMount.Fixed) }) &&
            device.Nodes is { Length: > 0 and <= Crafting.InscribedDevices.MaxNodes } &&
            (device.Pattern == null || !device.Mobile && device.Pattern.Valid(device.Nodes.Length) &&
                device.Remaining >= 0 && device.Remaining <= device.Pattern.Waves && device.Turn >= 0 &&
                device.Turn < device.Nodes.Length && device.PreparingOutlet >= 0 && device.PreparingOutlet < device.Nodes.Length) &&
            device.Nodes.All(n => n.dx >= -.5f && n.dx < .5f && n.dy >= -.5f && n.dy < .5f) &&
            (device.Focus == null || device.Focus.Valid(device)) &&
            (device.BlockUntil == null || device.BlockUntil.Length == device.Nodes.Length) &&
            (device.Locks == null || device.Pattern != null && device.Locks.Length > 0 && device.Locks.Length <= device.Pattern.Targets) &&
            device.Momentum >= 0 && device.Momentum <= Crafting.InscribedDevices.MaxNodes &&
            device.Parts?.Length == device.Nodes.Length && (device.Fittings == null || device.Fittings.Length == Crafting.InscribedDevices.SlotCount) &&
            (device.FabricWear == null || device.FabricWear.Length == device.Nodes.Length && device.FabricWear.All(n => n is >= 0 and <= Crafting.InscribedDevices.FabricLife)) &&
            (device.Wear == null || device.Wear.Length == device.Nodes.Length && device.Wear.All(n => n is >= 0 and <= Crafting.InscribedDevices.Endurance)) &&
            (device.Cargo == null) == (device.Destination == null) && device.Charge >= 0 && !float.IsInfinity(device.Charge), "阵基或傀儡资料无效"));
        Component<Artifact>("artifact");
        Component<ArtifactInlay>("artifact.inlay", value => Require(value.Paths().All(path => path.Releases >= 0 && path.Remaining >= 0 && path.Remaining <= path.Limit),
            "导灵部件剩余次数无效"));
        Component<ArtifactAtomData>("artifact.atoms");
        Component<ArtifactMaterialData>("artifact.materials");
        Component<ArtifactAppearance>("artifact.appearance");
        Component<ArtifactAbilitySet>("artifact.abilities", value =>
        {
            foreach (var ability in value.abilities)
            {
                var asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
                Require(asset != null, "法宝能力已移除");
                if (ability.pattern == null && asset != ArtifactAbilities.Inscription) continue;
                asset.ValidateInstance(ability);
                if (ability.pattern.Spell != null) Artifacts.ArtifactPattern.Port(ability.pattern.Spell);
                if (ability.pattern.Follow != null) Artifacts.ArtifactPattern.Port(ability.pattern.Follow);
            }
        });
        Component<ArtifactControlProfile>("artifact.control");
        Component<ArtifactAttunement>("artifact.attunement");
        Component<ArtifactStorageState>("artifact.storage");
        Component<SpellPledge>("artifact.pledge", value => Require(value.Valid(), "器中寄念的约定或供养无效"));
        Component<ArtifactSpiritState>("artifact.spirit");
        Component<ArtifactDeployment>("artifact.deployment");
        Component<ArtifactManifestation>("artifact.manifestation");
        Component<ArtifactBody>("artifact.body");
        Component<ArtifactSpatialAttackMotion>("artifact.spatial-motion");
        Component<ArtifactIndependentMotion>("artifact.independent-motion");
        Component<ArtifactSummon>("artifact.summon");
        Component<ArtifactSpiritAvatar>("artifact.spirit-avatar");
        Component<ArtifactVehiclePassenger>("artifact.passenger");
        Component<SectTreasureLoan>("sect.loan");
        Component<MasterApprenticeState>("master");
        Component<ActorCultibookState>("cultibook.practice");
        Component<MagicStudyState>("magic.study");
        Component<MagicScrollStudyState>("magic.scroll-study");
        Component<SkillCooldownRuntime>("skill.cooldowns");
        Component<SkillBlueprintOrigin>("skill.origin");
        Component<SpecializedActiveAbility>("skill.specialized");
        Component<SpellV4Author>("skill.v4-author");
        Component<StatusComponent>("status", value => Require(ModClass.L.StatusEffectLibrary.get(value.id) != null, "状态定义已移除"));
        Component<StatusOverwriteStats>("status.stats");
        Component<StatusStatsMultiplier>("status.multiplier");
        Component<StatusPotency>("status.potency");
        Component<StatusTickState>("status.tick");
        Component<StatusAnimationState>("status.animation");
        Component<StatusActionWait>("status.wait");
        Component<VeilStatusAppearance>("status.veil-appearance");
        Component<CreatureEffectStatusSource>("status.organ-source");
        Component<KnightBoundWeaponStatus>("status.knight-weapon", value => Require(
            value.Weapon != null && value.Technique != null, "战技状态的武器或定义已移除"));
        Component<FormationDamageAdaptation>("formation.adaptation", value => Require(
            value.Element >= 0 && value.Element < ElementIndex.Count && value.ConsecutiveHits > 0 &&
            value.Reduction >= 0f && value.Reduction <= .3f, "混元适应的连续受击或减伤数值无效"));
        Component<FormationSpiritReserve>("formation.reserve", value => Require(
            value.Wakan > 0f && value.Wakan <= 200f, "灵渊储备的灵气数值无效"));
        Component<FormationVitalRecovery>("formation.recovery", value => Require(
            value.RemainingHealth > 0f && !float.IsInfinity(value.RemainingHealth) &&
            value.WaitRemaining >= 0f && value.WaitRemaining <= 3f && value.RecoveryRemaining >= 0f &&
            value.RecoveryRemaining <= 5f, "精元回生的剩余量或恢复时间无效"));
        Component<FormationDragonMomentum>("formation.dragon", value => Require(
            value.EffectId is "dragon" or "dragon_aspect" && value.Stacks is > 0 and < 5, "龙威所属效果或层数无效"));
        Component<CoreFormationWard>("status.formation-ward");
        Component<CoreFormationEchoes>("status.formation-echoes");
        Component<CoreFormationPhase>("status.formation-phase");
        Component<AliveTimer>("life.elapsed");
        Component<AliveTimeLimit>("life.duration");
        Component<Position>("position");
        Component<Rotation>("rotation");
        Component<Scale>("scale");
        Component<CraftSession>("craft.session");
        Component<CraftingElixir>("craft.elixir", value => Require(
            Libraries.Manager.ElixirLibrary.get(value.elixir_id) != null, "半成品丹方已移除"));
        Component<CraftingArtifact>("craft.artifact");
        Component<CraftWaste>("craft.waste");
        Component<YuanyingSoulState>("yuanying.soul");
        Component<YuanyingSeed>("yuanying.seed");
        Component<YuanshenRuntimeState>("yuanshen.runtime");
        Component<YuanshenSoulCarrierState>("yuanshen.soul-carrier");
        Component<YuanshenNodeState>("yuanshen.node", value => Require(
            World.world.units.get(value.owner_actor_id)?.GetExtend().HasComponent<Yuanshen>() == true, "元神节点所属人物或成果已不存在"));
        Component<YuanshenNodeTask>("yuanshen.node-task");
        Component<ArtifactYuanshenControl>("yuanshen.artifact-control");
        Component<YuanshenAnchorState>("yuanshen.anchor", value => Require(
            World.world.units.get(value.owner_actor_id) != null && World.world.buildings.get(value.building_id) != null,
            "元神设施所属人物或建筑已不存在"));
        Component<YuanshenAnchorNetworkRuntime>("yuanshen.network");
        Component<YuanshenAdvancedNodeState>("yuanshen.advanced-node");
        Component<YuanshenDharmaAppearance>("yuanshen.dharma");
        Component<YuanshenAnchorResidence>("yuanshen.anchor-residence");
        Component<YuanshenAnchorTransitState>("yuanshen.transit");
        Component<YuanshenBodilessTransitState>("yuanshen.bodiless-transit");
        Component<YuanshenAvatarPreparationState>("yuanshen.avatar-preparation");
        Component<BodylessYuanshenState>("yuanshen.bodyless");
        Component<YuanshenBodyConsent>("yuanshen.consent");
        Component<YuanshenPossessionState>("yuanshen.possession");
        Component<YuanshenBodyTransferLock>("yuanshen.body-lock");
        Component<YuanshenBodyRecoveryRuntime>("yuanshen.body-recovery");
        Component<YuanshenReconstructionState>("yuanshen.reconstruction");
        Component<YuanshenArtifactAnchorState>("yuanshen.artifact-anchor");
        Component<YuanshenArtifactAnchorBinding>("yuanshen.anchor-binding");
        Component<YuanshenArtifactRescueCooldown>("yuanshen.rescue-cooldown");
        Tag<TimedCultivationTag>("cultivation.timed-tags");
        Parts.Register(new SaveSection<Entity, ComponentSaveValue<CultivationBreakthroughState>>(
            "cultivation.breakthrough", "境界突破演出", 2,
            entity => entity.TryGetComponent(out CultivationBreakthroughState state) && state.Cues?.Count > 0
                ? new ComponentSaveValue<CultivationBreakthroughState> { Value = state } : null,
            (entity, data) => entity.AddComponent(data.Value),
            validate: data => Require(data.Value.Cues != null && data.Value.Cues.All(cue =>
                !string.IsNullOrEmpty(cue.SystemId) && !float.IsNaN(cue.Remaining) && !float.IsInfinity(cue.Remaining)),
                "突破演出缺少体系或有效时间"),
            migrations: [new CultivationBreakthroughV1ToV2()], settings: Json.Settings));
        Component<Elixir>("elixir", value =>
        {
            var asset = Libraries.Manager.ElixirLibrary.get(value.elixir_id);
            Require(value.Maker >= 0 && value.Purity >= 0 && value.Purity <= .5f && asset != null && (value.Parts == null || Crafting.DosePlan.ValidBindings(asset, value.Parts)), "丹方已移除或药效缺失");
        });
        Component<ArtifactAbilityRuntime>("artifact.runtime", normalize: NormalizeAbilities);
        Tag<TagIngredient>("ingredient");
        Tag<TagElixirDataGain>("elixir.data-gain");
        Tag<TagElixirStatusGain>("elixir.status-gain");
        Tag<TagElixirRestore>("elixir.restore");
        Tag<TagUncompleted>("craft.uncompleted");
        Parts.Register(new SaveSection<Entity, SavedTag>("craft.occupied", "craft.occupied", 1,
            entity => entity.Tags.Has<TagOccupied>() && !Cultiway.Content.Skills.ConstructedInventoryInputs.IsBorrowed(entity) ? new SavedTag() : null,
            (entity, _) => entity.AddTag<TagOccupied>()));
        Tag<TagConsumed>("craft.consumed");
        Tag<TagSuspendAliveTimeLimit>("life.suspended");
        Component<RelicSeal>("item.seal");
        Component<RelicOrigin>("item.origin");
        Link<InventoryRelation>("inventory");
        Link<StatusRelation>("status");
        Link<SkillMasterRelation>("skill");
        Link<MasterApprenticeRelation>("apprentice");
        Link<EquippedArtifactRelation>("equipped");
        Link<StoredEquipment>("resident-equipment");
        Link<SectTreasureRelation>("sect-owner");
        Link<CraftOccupyingRelation>("craft-ingredient");
        Link<MagicSpellKnowledgeRelation>("magic-knowledge");
        Link<ArtifactSectInstallationRelation>("sect-installation");
        Link<ArtifactSpiritAvatarRelation>("spirit-avatar");
        Link<ArtifactVehicleRelation>("vehicle");
        Link<ArtifactVehiclePassengerRelation>("passenger");
    }

    /// <summary>飞行中的短时施法会话在读档后结束；充能、冷却与部署继续保存。</summary>
    /// <param name="runtime">当前运行状态。</param>
    private static ArtifactAbilityRuntime NormalizeAbilities(ArtifactAbilityRuntime runtime)
    {
        runtime.abilities = (ArtifactAbilityRuntimeEntry[])(runtime.abilities ?? Array.Empty<ArtifactAbilityRuntimeEntry>()).Clone();
        for (int i = 0; i < runtime.abilities.Length; i++)
        {
            ref var ability = ref runtime.abilities[i];
            ability.active_execution = default;
            if (ability.activity_kind == ArtifactAbilityActivityKind.SkillExecution)
            {
                ability.activity_kind = ArtifactAbilityActivityKind.None;
                ability.activity_until = 0;
                ability.has_activity_position = false;
                ability.has_activity_direction = false;
            }
        }
        return runtime;
    }

    /// <summary>保存人物掌握的知识，不保存资产对象引用。</summary>
    /// <param name="actor">当前人物。</param>
    private static KnowledgeSaveData CaptureKnowledge(ActorExtend actor) => new()
    {
        Cultibooks = actor.GetAllMaster<CultibookAsset>().ToDictionary(entry => entry.Item1.id, entry => entry.Item2),
        Elixirs = actor.GetAllMaster<ElixirAsset>().ToDictionary(entry => entry.Item1.id, entry => entry.Item2),
        Bloodlines = actor.GetAllMaster<BloodlineAsset>().ToDictionary(entry => entry.Item1.id, entry => entry.Item2)
    };

    /// <summary>原版书籍保留其承载的功法、丹方和熟练程度。</summary>
    /// <param name="book">承载知识的原版书册。</param>
    private static KnowledgeSaveData CaptureKnowledge(BookExtend book) => new()
    {
        Cultibooks = book.GetAllMaster<CultibookAsset>().ToDictionary(entry => entry.Item1.id, entry => entry.Item2),
        Elixirs = book.GetAllMaster<ElixirAsset>().ToDictionary(entry => entry.Item1.id, entry => entry.Item2),
        Bloodlines = book.GetAllMaster<BloodlineAsset>().ToDictionary(entry => entry.Item1.id, entry => entry.Item2)
    };

    /// <summary>原版计算人物属性前重新掌握知识。</summary>
    /// <param name="actor">当前人物。</param>
    /// <param name="data">待保存或恢复的资料。</param>
    private static void RestoreKnowledge(ActorExtend actor, KnowledgeSaveData data)
    {
        if (data == null) return;
        RestoreMastery(data.Cultibooks, Libraries.Manager.CultibookLibrary, actor.Master);
        RestoreMastery(data.Elixirs, Libraries.Manager.ElixirLibrary, actor.Master);
        RestoreMastery(data.Bloodlines, Libraries.Manager.BloodlineLibrary, actor.Master);
    }

    /// <summary>恢复书籍承载的知识，不触发赠书或贡献奖励。</summary>
    /// <param name="book">承载知识的原版书册。</param>
    /// <param name="data">待保存或恢复的资料。</param>
    private static void RestoreKnowledge(BookExtend book, KnowledgeSaveData data)
    {
        if (data == null) return;
        RestoreMastery(data.Cultibooks, Libraries.Manager.CultibookLibrary, book.Master);
        RestoreMastery(data.Elixirs, Libraries.Manager.ElixirLibrary, book.Master);
        RestoreMastery(data.Bloodlines, Libraries.Manager.BloodlineLibrary, book.Master);
    }

    /// <summary>按条目恢复知识，删除的定义只影响对应一项。</summary>
    /// <param name="entries">按稳定编号排列的知识与熟练程度。</param>
    /// <param name="library">当前使用的知识定义库。</param>
    /// <param name="master">重新绑定知识与熟练程度的方法。</param>
    private static void RestoreMastery<T>(Dictionary<string, float> entries, AssetLibrary<T> library, Action<T, float> master)
        where T : Asset, IDeleteWhenUnknown
    {
        foreach (var entry in entries)
            Attempt(entry.Key, () =>
            {
                T asset = library.get(entry.Key);
                Require(asset != null, "知识定义已移除");
                master(asset, entry.Value);
            });
    }

    /// <summary>动态资产只采集公开资料；其中技能引用也加入同一物件集合。</summary>
    private static DynamicDefinitionSaveData CaptureDefinitions()
    {
        JsonSerializer serializer = JsonSerializer.Create(Json.Settings);
        return new DynamicDefinitionSaveData
        {
            Cultibooks = Libraries.Manager.CultibookLibrary.GetDynamicAssets().OrderBy(asset => asset.id, StringComparer.Ordinal).Select(asset => JObject.FromObject(asset, serializer)).ToList(),
            Elixirs = Libraries.Manager.ElixirLibrary.GetDynamicAssets().OrderBy(asset => asset.id, StringComparer.Ordinal).Select(asset => JObject.FromObject(asset, serializer)).ToList(),
            Bloodlines = Libraries.Manager.BloodlineLibrary.GetDynamicAssets().OrderBy(asset => asset.id, StringComparer.Ordinal).Select(asset => JObject.FromObject(asset, serializer)).ToList()
        };
    }

    /// <summary>恢复当前定义，丹方由现有生成器重新建立行为与药效状态。</summary>
    /// <param name="data">待保存或恢复的资料。</param>
    private static void RestoreDefinitions(DynamicDefinitionSaveData data)
    {
        JsonSerializer serializer = JsonSerializer.Create(Json.Settings);
        foreach (JObject item in data.Cultibooks)
            Attempt(item.Value<string>("id"), () =>
            {
                CultibookAsset asset = item.ToObject<CultibookAsset>(serializer);
                Require(!string.IsNullOrEmpty(asset.id) && asset.FinalStats != null &&
                    Libraries.Manager.CultivateMethodLibrary.get(asset.CultivateMethodId) != null, "功法定义无效或修炼方式已移除");
                Libraries.Manager.CultibookLibrary.AddDynamic(asset);
            });
        foreach (JObject item in data.Elixirs)
            Attempt(item.Value<string>("id"), () =>
            {
                ElixirAsset asset = item.ToObject<ElixirAsset>(serializer);
                Require(!string.IsNullOrEmpty(asset.id) && asset.ingredients?.Length > 0, "丹方定义无效");
                ElixirEffectGenerator.GenerateElixirActions(asset);
                Libraries.Manager.ElixirLibrary.AddDynamic(asset);
            });
        foreach (JObject item in data.Bloodlines)
            Attempt(item.Value<string>("id"), () => Libraries.Manager.BloodlineLibrary.AddDynamic(item.ToObject<BloodlineAsset>(serializer)));
    }

    /// <summary>在外部资料入口报告已经失效的定义。</summary>
    /// <param name="valid">外部资料是否有效。</param>
    /// <param name="message">失效资料的具体原因。</param>
    private static void Require(bool valid, string message)
    {
        if (!valid) throw new InvalidDataException(message);
    }

    /// <summary>读取后重建元神解析表和表现，缓存从稳定状态重新得到。</summary>
    private static void RestoreRuntimeIndexes()
    {
        YuanshenAnchorNetworkService.RestoreWorldObjects();
        ArtifactBellWard.Restore(Loaded.Values);
        foreach (Entity entity in ModClass.I.W.Query<YuanshenNodeState>().Entities.ToEntityList())
            YuanshenSaveVisuals.RestoreNode(entity);
    }

    /// <summary>结束缺少维持能力的旧器灵显化，避免读档把回收结算为真实死亡。</summary>
    private static void RemoveUnsupportedSpiritAvatars()
    {
        var units = World.world.units;
        bool scheduled = false;
        foreach (var entry in Loaded.ToArray())
        {
            Entity entity = entry.Value;
            if (entity.IsNull || !entity.TryGetComponent(out ArtifactSpiritAvatar avatar) ||
                !string.IsNullOrWhiteSpace(avatar.ability_instance_id) || !entity.TryGetComponent(out ActorBinder binder)) continue;

            if (!avatar.artifact.IsNull) avatar.artifact.RemoveRelation<ArtifactSpiritAvatarRelation>(entity);
            Loaded.Remove(entry.Key);
            units.scheduleDestroyOnPlay(binder.Actor);
            scheduled = true;
            Report.Skip(entry.Key, "器灵显化", "原档缺少维持该显化的能力编号");
        }
        if (scheduled) units.checkObjectsToDestroy();
    }

    /// <summary>半成品保留原材料和进度，读档后作为普通炼制继续，不复用已结束的界面命令编号。</summary>
    private static void RestoreCraftTasks()
    {
        Crafting.InscribedDevices.RestoreAttachments();
        foreach (Entity item in ModClass.I.W.Query<SpecialItem>().Entities.ToEntityList())
        {
            if (!item.Tags.Has<TagConsumed>()) continue;
            bool occupied = false;
            foreach (Entity owner in item.GetIncomingLinks<CraftOccupyingRelation>().Entities)
            { occupied = true; break; }
            // 对应半成品因定义失效而丢弃时，剩余材料重新可用。
            if (!occupied) item.RemoveTag<TagConsumed>();
        }
        foreach (Entity item in ModClass.I.W.Query<CraftSession>().Entities.ToEntityList())
        {
            ref CraftSession session = ref item.GetComponent<CraftSession>();
            Actor actor = World.world.units.get(session.actor_id);
            if (actor == null) continue;
            session.order_id = 0;
            actor.setTask(session.process == CraftProcessType.Alchemy
                ? ActorTasks.CraftElixir.id : ActorTasks.CraftArtifact.id, true, false, false);
        }
    }

    /// <summary>先结算人物与宗门装备加成，再结算引用驾驭者属性的器灵、召唤物和命魂载体。</summary>
    private static void RestoreDependentStats()
    {
        var actors = Loaded.Values.Where(entity => !entity.IsNull && entity.HasComponent<ActorBinder>())
            .OrderBy(entity => entity.HasComponent<ArtifactSpiritAvatar>() || entity.HasComponent<ArtifactSummon>() ||
                               entity.HasComponent<YuanshenSoulCarrierState>()).ToArray();
        foreach (Entity entity in actors) entity.GetComponent<ActorBinder>().AE.MarkCultiwayStatsDirty();
        foreach (Entity entity in actors)
        {
            var binder = entity.GetComponent<ActorBinder>();
            binder.Actor.updateStats();
            if (binder.AE.HasCultisys<Xian>() || CoreFormationPassiveLifecycle.HasProgress(entity))
                CoreFormationEffectResolver.RestoreGrant(binder.AE);
            ArtifactEquipmentManager.Resume(binder.AE);
        }
    }
}
