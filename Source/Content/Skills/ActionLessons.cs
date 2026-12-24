using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Utils;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Skills;

/// <summary>固定动作只登记一次。已学、冷却、归属和存读都由正式技能容器负责。</summary>
public static partial class ActionLessons
{
    /// <summary>初始化后不再改写。工作线程只接收已冻结的编译计划。</summary>
    private static readonly Dictionary<string, AbilityDefinition> definitions = new(StringComparer.Ordinal);

    /// <summary>与当前构造对应的共享执行计划。</summary>
    private static readonly Dictionary<string, CompiledAbility> compiled = new(StringComparer.Ordinal);

    /// <summary>按已登记的构造编号复用编译计划。</summary>
    /// <param name="id">正式构造编号。</param>
    internal static CompiledAbility PlanFor(string id) => compiled[id];

    /// <summary>在资源初始化期编译固定动作，运行期间只读，不从存档登记定义。</summary>
    private static void Register(AbilityDefinition definition)
    {
        var plan = ActionSimulation.ValidateDefinition(definition);
        definitions.Add(definition.Id, definition);
        compiled.Add(definition.Id, plan);
        RegisterSkill(definition, plan);
    }

    /// <summary>资源就绪后登记一次，跨世界复用编译结果。</summary>
    internal static void Initialize()
    {
        // 普通掌击由先天入口提供，不能经由练习或书籍重复取得第二份。
        foreach (AbilityDefinition body in BodyActionCatalog.All)
            if (body != BodyActionCatalog.Palm) Register(body);
        Register(MartialWorkConstruction.Create());
        RegisterDailyLessons();
    }

    private static readonly Dictionary<string, SkillEntityAsset> assets = new();
    private static readonly ConditionalWeakTable<ActorExtend, Index> indices = new();

    /// <summary>仅缓存已学视图，换人、遗忘和重新授予都跟随技能版本。</summary>
    internal sealed class Index
    {
        internal uint Revision;
        internal string[] Ids;
        internal readonly Dictionary<string, Entity> ById = new();
    }

    /// <summary>一次修订只扫描一次已学表，不为未显化人口建立索引。</summary>
    internal static bool TryKnown(ActorExtend actor, out Index index)
    {
        index = indices.GetValue(actor, static _ => new Index());
        if (index.Ids == null || index.Revision != actor.LearnedSkillRevision)
        {
            index.ById.Clear();
            foreach (var skill in actor.GetLearnedSkillsInOrder())
                if (!skill.IsNull && skill.TryGetComponent(out SpecializedActiveAbility entry) &&
                    entry.ProviderId == ActionSimulation.ProviderId && assets.ContainsKey(entry.EntryId))
                    index.ById[entry.EntryId] = skill;
            index.Revision = actor.LearnedSkillRevision;
            index.Ids = index.ById.Keys.ToArray();
        }
        return index.Ids.Length > 0;
    }

    /// <summary>城市规划只查询能影响环境的动作。</summary>
    internal static bool IsWork(SpecializedActiveAbility entry) =>
        entry.ProviderId == ActionSimulation.ProviderId && assets.TryGetValue(entry.EntryId, out var asset) &&
        (asset.UseProfile.Channels & ActiveAbilityChannel.World) != 0;

    /// <summary>课程和人物所学共用技能资源的图标。按实际用途、持物和作用选择现有图件。</summary>
    internal static UnityEngine.Sprite Icon(string id) => assets[id].ResolveIcon(0);

    private static string Symbol(CompiledAbility plan)
    {
        if (plan.Body != null)
        {
            if (plan.Body.Guard.Enabled) return "knight/guard_stance";
            if (plan.Body.WeaponGround) return "knight/skyfall_strike";
            if (plan.Body.WeaponForm != null) return "knight/armor_piercing_thrust";
            return plan.Body.Construction.FootworkTravel > .01f ? "knight/formation_charge" : "knight/repulse";
        }
        if (plan.Inventory.Length > 0) return "guard_blessing";
        if (plan.HasWorldEffects) return "rejuvenation_field";
        return plan.Impact.Statuses.Count > 0 ? "healing_light" : "haste_blessing";
    }

    private static void RegisterSkill(AbilityDefinition definition, CompiledAbility plan)
    {
        var impact = new SkillImpactProfileAsset
        {
            id = definition.Id + ".Impact", Kind = SkillImpactKind.Wave, CollisionRadius = .01f,
            ContinueAfterHit = true, HitOncePerTarget = true, Lifetime = .8f, CostMultiplier = 1f, ExpectedTargets = 1f
        };
        var use = new SkillUseProfileAsset
        {
            TargetMode = plan.Use.Target, TargetRelation = plan.Impact.Targets, Channels = plan.Use.Channels,
            Multiplicity = SkillUseMultiplicity.Single,
            Placement = plan.Use.Target == ActiveAbilityTargetMode.Self ? SkillUsePlacement.CasterSelf :
                plan.Use.Target == ActiveAbilityTargetMode.Point ? SkillUsePlacement.WorldPoint :
                SkillUsePlacement.EnemyObjectOrPoint
        };
        var asset = new SkillEntityAsset
        {
            id = definition.Id, NamingBaseKey = definition.Name, Element = new ElementComposition(),
            EditorSelectable = false,
            Type = plan.Body?.Guard.Enabled == true ? SkillEntityType.Defense :
                plan.Body != null && plan.Power > 0 ? SkillEntityType.Attack : SkillEntityType.Utility
        };
        var resource = ConstructionResources.Resolve(plan.Resources[0]);
        // 无耗体术占用零点体力，实际支付仍按编译计划处理。
        asset.SetIcon("cultiway/icons/skills/" + Symbol(plan)).RequireCastResource(resource ?? SkillCastResources.Stamina);
        asset.SetBaseCastDemand(resource == null ? 0f : plan.Cost).SetupSpecializedExecution(ActionSimulation.ProviderId,
            impact, use, EquippedWeaponTrajectories.Motion);
        ModClass.I.SkillServices.SkillLib.add(asset);
        assets.Add(asset.id, asset);
    }

    /// <summary>授予正式目录内的动作，重复调用不会新建容器或刷新冷却。</summary>
    public static bool Learn(ActorExtend actor, string id)
    {
        if (!CanLearn(actor, id)) return false;
        if (TryKnown(actor, out var known) && known.ById.ContainsKey(id)) return false;
        var skill = new SkillContainerBuilder(assets[id]).Build(SkillContainerBuildMode.Restored);
        skill.AddComponent(new EntityName(LessonName(id)));
        if (SkillOwnershipService.Learn(actor, skill) == SkillOwnershipResult.Added) return true;
        SkillBlueprintCompiler.Recycle(skill);
        return false;
    }

    /// <summary>固定动作仅允许从登记时的资源通道和轨迹重新建立。</summary>
    internal static bool TryRestore(SkillBlueprint blueprint, out Entity skill)
    {
        skill = default;
        if (!assets.TryGetValue(blueprint.EntityAssetId, out var asset)) return false;
        var expected = asset.DefaultCastResourceRequirement;
        if (blueprint.AnimationIndex != 0 || blueprint.Modifiers.Count != 0 ||
            blueprint.CastResourceRequirement?.Mode != expected.Mode ||
            blueprint.CastResourceRequirement.ResourceAssetIds?.SequenceEqual(expected.ResourceAssetIds) != true ||
            blueprint.TrajectoryAssetId != SkillBlueprintTrajectory.ResolveDefaultId(asset))
            throw new InvalidDataException("固定动作资料不一致 " + blueprint.EntityAssetId);
        skill = new SkillContainerBuilder(asset).Build(SkillContainerBuildMode.Restored);
        return true;
    }

    /// <summary>取得本人的已学容器或借用动作的实际容器。</summary>
    internal static Entity Container(ActorExtend caster, string id)
    {
        if (TryKnown(caster, out var own) && own.ById.TryGetValue(id, out var skill)) return skill;
        if (ArtifactCastingLink.TryResolve(caster, out var link) && TryKnown(link.Owner, out var borrowed) &&
            borrowed.ById.TryGetValue(id, out skill)) return skill;
        return default;
    }

    internal static float Remaining(ActorExtend actor, string id)
    {
        var skill = Container(actor, id);
        return skill.IsNull ? 0 : SkillCooldownService.GetRemaining(actor, skill);
    }

    internal static void Start(ActorExtend actor, string id, float seconds)
    {
        var skill = Container(actor, id);
        if (!skill.IsNull) SkillCooldownService.Start(actor, skill, seconds);
    }
}
