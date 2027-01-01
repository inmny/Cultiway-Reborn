using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.AIGCLib;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Components;
using Cultiway.Core.Components.AnimOverwrite;
using Cultiway.Core.Progression;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Utils;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Patch;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.KnightCombat;

/// <summary>建立九个可学习战技原型，并注册骑士战技运行时入口。</summary>
[Dependency(
    typeof(SkillCastResources),
    typeof(SkillMotionProfiles),
    typeof(SkillVfxElements),
    typeof(StatusEffects),
    typeof(EquippedWeaponTrajectories),
    typeof(KnightTechniqueCatalog),
    typeof(LearnedSpellV4Abilities))]
public sealed class KnightTechniqueSkills : ICanInit
{
    private static readonly Dictionary<string, SkillEntityAsset> Assets = new();
    private static readonly Dictionary<string, Entity> Containers = new();
    /// <summary>仅当前世界领悟的持械法术模板。</summary>
    private static readonly Dictionary<string, SkillEntityAsset> Variants = new();

    public static Entity GetContainer(Libraries.KnightTechniqueAsset technique)
    {
        if (Containers.TryGetValue(technique.id, out Entity container) && !container.IsNull) return container;

        container = BuildContainer(technique, Assets[technique.id]);
        Containers[technique.id] = container;
        return container;
    }

    /// <summary>正式旧档中的专用战技按当前定义重建，不经过只允许可编辑法术的导入入口。</summary>
    /// <param name="blueprint">世界存档已有的稳定技能编号与原有描述。</param>
    /// <param name="container">新建的独立已学容器；后续继续恢复原存档的名称和关系。</param>
    internal static bool TryRestoreSavedContainer(SkillBlueprint blueprint, out Entity container)
    {
        container = default;
        if (Variants.ContainsKey(blueprint.EntityAssetId))
        {
            ValidateBlueprint(blueprint);
            container = CreateVariant(SpellV4Creations.Find(blueprint.EntityAssetId), null);
            return true;
        }
        foreach (var pair in Assets)
        {
            if (pair.Value.id != blueprint.EntityAssetId) continue;
            ValidateBlueprint(blueprint);
            container = BuildContainer(KnightTechniqueCatalog.Get(pair.Key), pair.Value);
            container.RemoveTag<TagOccupied>();
            return true;
        }
        return false;
    }

    /// <summary>战技从已经编译的世界资料恢复自己的动作和词条。</summary>
    private static void ValidateBlueprint(SkillBlueprint blueprint)
    {
        if (blueprint.AnimationIndex != 0 || blueprint.Modifiers.Count != 0 ||
            blueprint.TrajectoryAssetId != EquippedWeaponTrajectories.Motion.id)
            throw new System.IO.InvalidDataException("骑士战技含有不受支持的改造资料：" + blueprint.EntityAssetId);
    }

    /// <summary>为已核对的持械成品登记斗气模板。</summary>
    internal static void RegisterVariant(CompiledSpellV4 spell)
    {
        var asset = BuildAsset(spell.Knight.Technique, spell.Id, spell.Knight.Cost);
        ModClass.I.SkillServices.SkillLib.AddDynamic(asset);
        Variants.Add(spell.Id, asset);
    }

    /// <summary>回收未被学习或离开当前世界的模板。</summary>
    internal static void RemoveVariant(string id)
    {
        if (Variants.Remove(id)) ModClass.I.SkillServices.SkillLib.RemoveAll([id]);
    }

    /// <summary>赋予个人名称，战技词条的名字来自实际节拍和后招。</summary>
    internal static Entity CreateVariant(CompiledSpellV4 spell, Actor namingActor)
    {
        var asset = Variants[spell.Id];
        Entity container = new SkillContainerBuilder(asset).Build(SkillContainerBuildMode.Restored);
        container.AddComponent(new SpecializedActiveAbility
        {
            ProviderId = KnightTechniqueAbilityProvider.ProviderId, EntryId = spell.Id,
        });
        if (namingActor == null) return container;
        var naming = SkillRuleNameComposer.CreateContext(container);
        SpellProjectileOptions.AddNaming(naming, spell.Design);
        if (spell.Design.Follow is { } id && SpellV4Catalog.TryGet(id, out var follow))
            naming.Modifiers.Add(new SkillNamingModifier
            {
                Id = "v4.follow", Kind = "Follow", LocalizedName = spell.Design.DamageFrequency == default ? LMTools.GetOrKey(follow.Label) :
                    LMTools.GetOrKey("Cultiway.SkillV4.DamageFollow." + spell.Design.DamageFrequency) + "·" + LMTools.GetOrKey(follow.Label),
                Rarity = SkillModifierRarity.Rare, ValueTier = System.Math.Max(1, (int)spell.Design.DamageFrequency),
            });
        if (spell.Design.Cadence is { } cadence)
            naming.Modifiers.Add(new SkillNamingModifier
            {
                Id = "v4.cadence", Kind = cadence.Layout.ToString(),
                LocalizedName = LMTools.GetOrKey(cadence.Layout == SpellV4Layout.Tempo
                    ? "Cultiway.SkillV4.KnightTempo" : "Cultiway.SkillV4.KnightFan"),
                Value = (cadence.Layout == SpellV4Layout.Tempo ? cadence.Extent : cadence.Count)
                    .ToString(System.Globalization.CultureInfo.InvariantCulture),
                ValueTier = cadence.Layout == SpellV4Layout.Tempo ? cadence.Extent / 32 : cadence.Count,
            });
        container.AddComponent(new EntityName(KnightLessons.Title(spell.Id) is { } title ? LMTools.GetOrKey(title) : SkillNameGenerator.ComposeRuleName(naming, namingActor)));
        return container;
    }

    /// <summary>取人物已经掌握的四代武器变式。</summary>
    internal static IEnumerable<CompiledSpellV4> KnownVariants(ActorExtend actor)
    {
        foreach (var skill in actor.GetLearnedSkillsInOrder())
            if (!skill.IsNull && skill.TryGetComponent(out SpecializedActiveAbility execution) &&
                execution.ProviderId == KnightTechniqueAbilityProvider.ProviderId &&
                SpellV4Creations.Find(execution.EntryId) is { Knight: not null } variant)
                yield return variant;
    }

    /// <summary>补齐指定流派在当前骑士等级已经解锁的战技，并返回本次新增数量。</summary>
    public static int LearnStyle(ActorExtend actor, Libraries.KnightStyleAsset style)
    {
        var learnedCount = 0;
        IReadOnlyList<Libraries.KnightTechniqueAsset> techniques = KnightTechniqueCatalog.GetByStyle(style);
        for (var i = 0; i < techniques.Count; i++)
        {
            Libraries.KnightTechniqueAsset technique = techniques[i];
            if (TryLearnTechnique(actor, technique)) learnedCount++;
        }
        return learnedCount+KnightLessons.Train(actor);
    }

    private static bool TryLearnTechnique(ActorExtend actor, Libraries.KnightTechniqueAsset technique)
    {
        if (actor.GetCultisys<Knight>().CurrLevel < technique.MinimumKnightLevel ||
            HasLearnedTechnique(actor, technique.id)) return false;
        Entity learned = BuildContainer(technique, Assets[technique.id], actor.Base);
        if (SkillOwnershipService.Learn(actor, learned) == SkillOwnershipResult.Added) return true;
        SkillBlueprintCompiler.Recycle(learned);
        return false;
    }

    internal static bool HasLearnedTechnique(ActorExtend actor, string techniqueId) =>
        !LearnedBaseContainer(actor, techniqueId).IsNull;

    /// <summary>同一家族共用人物已经学会的原招冷却。</summary>
    internal static Entity LearnedBaseContainer(ActorExtend actor, string techniqueId)
    {
        IReadOnlyList<Entity> learnedSkills = actor.GetLearnedSkillsInOrder();
        for (var i = 0; i < learnedSkills.Count; i++)
        {
            Entity skill = learnedSkills[i];
            if (skill.IsNull || !skill.HasComponent<SpecializedActiveAbility>()) continue;
            SpecializedActiveAbility specialized = skill.GetComponent<SpecializedActiveAbility>();
            if (specialized.ProviderId == KnightTechniqueAbilityProvider.ProviderId &&
                specialized.EntryId == techniqueId) return skill;
        }
        return default;
    }

    public void Init()
    {
        Assets.Clear();
        Containers.Clear();
        KnightTechniqueStatuses.Init();
        for (var i = 0; i < KnightTechniqueCatalog.All.Count; i++)
        {
            Libraries.KnightTechniqueAsset technique = KnightTechniqueCatalog.All[i];
            var asset = BuildAsset(technique, technique.id + ".Execution", technique.VigorCost);
            ModClass.I.SkillServices.SkillLib.add(asset);
            Assets.Add(technique.id, asset);
        }

        KnightWeaponStrikeResolver.Init();
        KnightTechniqueStatusBridge.Init();
        KnightTechniqueChains.Init();
        ActiveAbilityService.Register(new KnightTechniqueAbilityProvider());
        CombatWorldService.AdditionalTechniquePreference += actor =>
            actor.HasCultisys<Knight>() && actor.GetCultisys<Knight>().CurrLevel >= 3;
        ProgressionLifecycle.RegisterCommitted(OnProgressionCommitted);
        PatchMapBox.RegisterActionOnClearWorld(ClearWorldState);
    }

    private static void OnProgressionCommitted(ProgressionCommittedEvent evt)
    {
        if (evt.Cultisys != Cultisyses.Knight || evt.Kind != ProgressionKind.Major) return;

        IReadOnlyList<Libraries.KnightTechniqueAsset> techniques = KnightTechniqueCatalog.All;
        for (var i = 0; i < techniques.Count; i++)
        {
            Libraries.KnightTechniqueAsset technique = techniques[i];
            if (KnightStyleMasteryService.IsMastered(evt.Actor, technique.Style))
                TryLearnTechnique(evt.Actor, technique);
        }
        KnightLessons.Train(evt.Actor);
    }

    private static SkillEntityAsset BuildAsset(Libraries.KnightTechniqueAsset technique, string assetId, float cost)
    {
        var impact = new SkillImpactProfileAsset
        {
            id = assetId + ".Impact",
            Kind = technique.Style == KnightStyles.Guardian ? SkillImpactKind.GroundWave : SkillImpactKind.Wave,
            CollisionRadius = 0.01f,
            DamageMultiplier = 0f,
            ContinueAfterHit = true,
            HitOncePerTarget = true,
            Lifetime = 0.8f,
            CostMultiplier = 1f,
            ExpectedTargets = technique.ActiveUse.ResolveEffectRadius == null ? 1f : 2f,
        };
        var asset = new SkillEntityAsset
        {
            id = assetId,
            NamingBaseKey = technique.NameKey,
            Element = new ElementComposition(),
            Type = technique.Style == KnightStyles.Guardian
                ? SkillEntityType.Defense
                : SkillEntityType.Attack,
            EditorSelectable = false,
            EditorCategoryKey = "Cultiway.SkillEntity.Category.Attack",
            EditorDescriptionKey = technique.DescriptionKey,
        };
        asset.AddSemantics(
                SkillSemantics.Element.Generic,
                technique.Style == KnightStyles.Guardian
                    ? SkillSemantics.Role.Defensive
                    : SkillSemantics.Role.Offensive)
            .RequireCastResource(SkillCastResources.Vigor)
            .SetBaseCastDemand(cost)
            .SetDealsBaseDamage(false)
            .SetIcon(technique.IconPath)
            .SetupCommonPrefab("cultiway/effect/flying_sword/1/runtime", 1f, true)
            .SetupImpactProfile(impact, new ColliderConfig
            {
                Enabled = false,
                Actor = false,
                Building = false,
                Enemy = false,
            })
            .SetupDefaultTraj(EquippedWeaponTrajectories.Motion)
             .SetupUseProfile(technique.ActiveUse.TargetMode == ActiveAbilityTargetMode.Self
                 ? SkillUseProfileLibrary.CasterSelf
                 : SkillUseProfileLibrary.EnemyObjectOrPoint)
             .AcceptTrajectoryDomains(SkillTrajectoryDomain.Melee)
            .SetupVisualRotation(VisualRotation.FollowRotation())
            .RequireCarrier(SkillCarrierRequirement.PhysicalBody)
            .AllowLearning();
        asset.PrefabEntity.AddComponent(new AnimRuntimeFrames());
        asset.PrefabEntity.AddComponent(new AnimAfterimageOverride());
        asset.PrefabEntity.AddComponent(new MotionRibbonTrail());
        asset.PrefabEntity.AddComponent(new MotionRibbonTrailBinder());
        return asset;
    }

    private static Entity BuildContainer(
        Libraries.KnightTechniqueAsset technique,
        SkillEntityAsset asset, Actor namingActor = null)
    {
        Entity container = new SkillContainerBuilder(asset).Build(
            namingActor == null ? SkillContainerBuildMode.Preview : SkillContainerBuildMode.RuleOnly, namingActor);
        container.AddComponent(new SpecializedActiveAbility
        {
            ProviderId = KnightTechniqueAbilityProvider.ProviderId,
            EntryId = technique.id,
        });
        if (namingActor == null) container.GetComponent<EntityName>().value = technique.ResolveName();
        return container;
    }

    private static void ClearWorldState()
    {
        Containers.Clear();
        KnightWeaponStrikeResolver.ClearWorldState();
        KnightTechniqueChains.Clear();
    }
}
