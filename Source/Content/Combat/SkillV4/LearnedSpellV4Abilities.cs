using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.AIGCLib;
using Cultiway.Core.Components;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using Random = System.Random;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>用人物已经领悟的法术记录受理四代施放。</summary>
[Dependency(typeof(SkillCastResources), typeof(SkillTrajectories))]
internal sealed class LearnedSpellV4Abilities : ICanInit, ISpatialAbility, IAbilityAimPreview, ICombatStepRoute, ICombatCounterTiming
{
    /// <summary>已学四代法术在主动能力系统中的来源。</summary>
    internal const string Provider = "content.learned_spell_v4";

    /// <summary>配方对应的学习模板，人物各自持有独立记录。</summary>
    private static readonly Dictionary<string, SkillEntityAsset> assets = new(StringComparer.Ordinal);

    /// <summary>供战斗和玩家能力栏识别。</summary>
    public string Id => Provider;

    /// <summary>登记学习资料和已学施放入口。</summary>
    public void Init()
    {
        SpellV4Catalog.Register();
        foreach (var (spell, recipe) in SpellV4Catalog.Recipes)
        {
            var asset = BuildAsset(spell, recipe);
            ModClass.I.SkillServices.SkillLib.add(asset);
            assets.Add(spell.Id, asset);
        }
        ActiveAbilityService.Register(this);
        CombatWorldService.TryFlyTo = CombatFlight.Launch;
        CombatWorldService.FlyingStep = CombatFlight.Active;
        CombatWorldService.FieldRisk = SpellFieldIndex.Main.CostAt;
    }

    /// <summary>能以灵力施展这批法术的在世修士。</summary>
    internal static bool Available(ActorExtend caster) => GeneralSettings.EnableSkillSystems &&
        caster?.Base?.data != null && caster.Base.isAlive() && (caster.HasCultisys<Xian>() || caster.HasCultisys<Yao>());

    /// <summary>共修时沿用人物的灵力通道。纯妖修按其真实妖力支付。</summary>
    internal static int StudyLevel(ActorExtend actor) => actor.HasCultisys<Xian>()
        ? actor.GetCultisys<Xian>().CurrLevel : actor.HasCultisys<Yao>() ? actor.GetCultisys<Yao>().CurrLevel : 0;

    private static bool UsesVigor(Entity skill) => SkillCastResourceResolver.UsesResource(skill, SkillCastResources.Vigor);

    private static bool UsesYao(Entity skill) => SkillCastResourceResolver.UsesResource(skill, SkillCastResources.YaoPower);

    internal static string CostResource(Entity skill) => IsMagicRecipe(skill) ? SkillCastResources.Mana.id :
        UsesVigor(skill) ? SkillCastResources.Vigor.id : UsesYao(skill) ? SkillCastResources.YaoPower.id : SkillCastResources.Wakan.id;

    internal static bool HasSource(ActorExtend actor, Entity skill) => IsMagicRecipe(skill)
        ? actor.HasCultisys<Magic>() : UsesVigor(skill) ? actor.HasCultisys<Knight>() : UsesYao(skill) ? actor.HasCultisys<Yao>() : actor.HasCultisys<Xian>();

    /// <summary>魔网沿用本招的目标与施法规则，收录可以直接以魔力支付的配方。</summary>
    internal static IEnumerable<string> MagicRecipes()
    {
        foreach (var (spell, _) in SpellV4Catalog.Recipes)
        {
            if (CanUseMana(spell)) yield return spell.Id;
        }
    }

    /// <summary>从四代模板建立正式的魔力版本，保留统一的法术编号与命名。</summary>
    internal static Entity CreateMagicRecipe(string id, Actor namingActor = null) =>
        CreateLearnable(id, namingActor, true);

    /// <summary>修士和魔法师把同一份术式装配为各自的资源与命名。</summary>
    internal static Entity CreateLearnable(string id, Actor namingActor, bool mana)
    {
        var builder = new SkillContainerBuilder(assets[id]);
        if (mana) builder.UseCastResources(SkillCastResourceRequirement.Single(SkillCastResources.Mana));
        else if (ArtRoot.For(SpellV4Catalog.RecipeFor(id))?.Martial==true)
            builder.UseCastResources(SkillCastResourceRequirement.Single(SkillCastResources.Vigor));
        else if (namingActor != null && namingActor.TryGetExtend(out var owner) &&
                 owner.HasCultisys<Yao>() && (!owner.HasCultisys<Xian>() || ArtRoot.For(SpellV4Catalog.RecipeFor(id)) is { Beast: true }))
            builder.UseCastResources(SkillCastResourceRequirement.Single(SkillCastResources.YaoPower));
        if (SpellV4Creations.Find(id) is not { } spell)
            return builder.Build(SkillContainerBuildMode.RuleOnly, namingActor);

        Entity container = builder.Build(SkillContainerBuildMode.Restored);
        var naming = SkillRuleNameComposer.CreateContext(container);
        SpellProjectileOptions.AddNaming(naming, spell.Design);
        if (spell.Design.Follow is { } follow && SpellV4Catalog.TryGet(follow, out var next))
            naming.Modifiers.Add(new SkillNamingModifier
            {
                Id = "v4.follow",
                Kind = "Follow",
                LocalizedName = spell.Design.DamageFrequency == default ? LMTools.GetOrKey(next.Label) :
                    LMTools.GetOrKey("Cultiway.SkillV4.DamageFollow." + spell.Design.DamageFrequency) + "·" + LMTools.GetOrKey(next.Label),
                Rarity = SkillModifierRarity.Rare,
                ValueTier = System.Math.Max(1, (int)spell.Design.DamageFrequency),
            });
        if (spell.Design.Cadence is { GroundPattern: not SpellGroundPattern.Native } cadence)
        {
            string key = "Cultiway.SkillV4.GroundPattern." + cadence.GroundPattern;
            naming.Modifiers.Add(new SkillNamingModifier
            {
                Id = key,
                Kind = "Arrangement",
                LocalizedName = LMTools.GetOrKey(key),
                ValueTier = 1,
            });
        }
        if (spell.Recipe.Count > SpellV4Catalog.RecipeFor(spell.Design.Basis).Count)
            naming.Modifiers.Add(new SkillNamingModifier
            {
                Id = SkillModifierLibrary.SalvoCount.id,
                Kind = "SalvoCount",
                LocalizedName = LMTools.GetOrKey(SkillModifierLibrary.SalvoCount.id),
                Value = spell.Recipe.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ValueTier = spell.Recipe.Count,
                Semantics = new() { SkillSemantics.Effect.Salvo },
            });
        container.AddComponent(new EntityName(HeavenScrolls.Title(id) is { } title
            ? LMTools.GetOrKey(title) : SkillNameGenerator.ComposeRuleName(naming, namingActor)));
        return container;
    }

    /// <summary>魔力版采用受理时支付的战斗配方，逐效果支付的招式保留自身原有媒介。</summary>
    internal static bool CanUseMana(BasicSpellDefinition spell) =>
        spell!=null && (HeavenScrolls.Scholarly(SpellV4Catalog.RecipeFor(spell.Id)) ||
            (SpellPort.For(spell).Needs & SpellNeed.Offering) == 0 && !spell.PayOnEffect && ((spell.Channel & ActiveAbilityChannel.Combat) != 0 ||
            SpellV4Catalog.RecipeFor(spell.Id)?.Shape is GroundAreaV4.AreaShape { Friendly: true }));

    internal static bool IsMagicRecipe(Entity skill) =>
        SkillCastResourceResolver.UsesResource(skill, SkillCastResources.Mana);

    /// <summary>只有单次主效能由一份载体承担，后招另付。不接受多笔独立效果共用一张纸。</summary>
    internal static BasicSpellDefinition PrepaidRecipe(Entity skill, bool mana) =>
        !skill.IsNull && skill.TryGetComponent(out SkillContainer container) &&
        SkillCastResourceResolver.UsesResource(skill, mana ? SkillCastResources.Mana : SkillCastResources.Wakan) &&
        SpellV4Catalog.TryGet(container.SkillEntityAssetID, out var spell) &&
        (!mana || CanUseMana(spell)) && SpellPort.For(spell).Prepay ? spell : null;

    /// <summary>本人和预付载体共用同一配方的准入后执行，保留所有阵位规则。</summary>
    internal static WorldSpellCast StartCast(Actor caster, BasicSpellDefinition spell,
        in ActiveAbilityTarget target, float? powerLevel = null)
    {
        if (target.Space != null) return target.Space.Launch(caster, spell, target, powerLevel);
        var runtime = target.RuntimeData;
        runtime.StoredPower = powerLevel;
        ActiveAbilityTarget order = target.WithRuntime(runtime);
        var input = new PixelWorldCastInput(caster, spell.AimPoint(caster, order), true,
            order.AttackKingdom, order, powerLevel);
        return PixelWorldCast.Start(spell.Id, input, value => spell.Start(value, order),
            allowDistant: order.WorldScope?.AllowsChange != null) as WorldSpellCast;
    }

    /// <summary>供境界组合评估已经登记的四代法术。</summary>
    internal static IEnumerable<SkillEntityAsset> BasisLearningAssets =>
        SpellV4Catalog.Recipes.Where(entry => entry.Recipe.Requirement == null).Select(entry => assets[entry.Definition.Id]);

    /// <summary>判断编号是否对应现役四代配方。</summary>
    internal static bool IsRecipe(string id) => assets.ContainsKey(id);

    /// <summary>记录人物已掌握的四代配方编号。</summary>
    internal static HashSet<string> KnownRecipes(ActorExtend actor, bool? mana = null) => ReadRecipes(actor, mana, false);

    /// <summary>炼制时额外检查本人能否提供力量。</summary>
    internal static HashSet<string> ReadRecipes(ActorExtend actor, bool? mana = null, bool requireSource = true)
    {
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (Entity skill in actor.GetLearnedSkillsInOrder())
            if (!skill.IsNull && skill.TryGetComponent(out SpecializedActiveAbility execution) &&
                execution.ProviderId == Provider && (!requireSource || HasSource(actor, skill)) &&
                (mana == null || !UsesVigor(skill) && mana == IsMagicRecipe(skill)))
                known.Add(execution.EntryId);
        return known;
    }

    /// <summary>找到能对敌施展的攻击法术形态，用于辨别领悟的是不同招路还是同一招的变式。</summary>
    internal static SpellShape AttackShape(string id)
    {
        if (!SpellV4Catalog.TryGet(id, out var spell) || (spell.Channel & ActiveAbilityChannel.Combat) == 0 ||
            spell.Role is not (BasicSpellRole.Attack or BasicSpellRole.Control) ||
            spell.TargetMode == ActiveAbilityTargetMode.Self || spell.Relation == SkillUseTargetRelation.Friendly) return null;
        return SpellV4Catalog.RecipeFor(id)?.Shape;
    }

    /// <summary>只认本人直接打出的近招。异地施法、远射和纯位移不占近战名额。</summary>
    internal static bool IsCloseStrike(string id) => SpellV4Catalog.RecipeFor(id)?.CloseStrike == true;

    /// <summary>从尚未领悟的配方中，用本次修炼机会的种子选出一招。</summary>
    internal static string ComprehendBasis(ActorExtend actor, int seed)
    {
        if (!Available(actor)) return null;
        var random = new Random(seed);
        var known = KnownRecipes(actor, false);
        if (known.Count >= 128) return null;
        var line = ImmortalPractice.Select(actor);
        bool Eligible(string id) => ArtRoot.For(SpellV4Catalog.RecipeFor(id)) is not { } root || root.Meditates && root.Knows(actor, line);
        if (SpellInsights.Recall(actor.Base, known, Eligible) is { } observed && TryLearn(actor, observed)) return observed;
        var roots = new HashSet<string>(known.Select(SpellV4Catalog.FamilyOf), StringComparer.Ordinal);
        // 先在本人正在修习的门路选原术和进阶。旁学、通用术及补近招仍保留独立机会。
        bool versed = known.Count < 3 || random.Next(5) != 0;
        if (versed && HeavenScrolls.Study(actor, known, random) is { } scroll) return scroll;
        var arts = ArtRoot.Lessons(actor, roots, line);
        if (arts.Count > 0)
        {
            string first = arts[random.Next(arts.Count)];
            if (TryLearn(actor, first)) return first;
        }
        string[] candidates = BasisLearningAssets.Select(asset => asset.id).Where(id => !roots.Contains(id))
            .OrderBy(id => id, StringComparer.Ordinal).ToArray();
        // 学会对敌手段后给尚无机动能力的人一次补缺机会，仍按本人的修炼种子选术。
        if (known.Count > 0 && !known.Any(HasRoute) && random.Next(3) == 0)
        {
            var routes = candidates.Where(HasRoute).ToArray();
            if (routes.Length > 0) candidates = routes;
        }
        else if (StudyLevel(actor) >= Const.XianLevels.Jindan && !known.Any(IsCloseStrike) && random.Next(3) == 0)
        {
            var close = candidates.Where(IsCloseStrike).ToArray();
            if (close.Length > 0) candidates = close;
        }
        if (candidates.Length == 0) return null;
        string selected = candidates[random.Next(candidates.Length)];
        return TryLearn(actor, selected) ? selected : null;
    }

    /// <summary>把确定的配方记到人物身上，并用现有规则为新法术取名。</summary>
    internal static bool TryLearn(ActorExtend actor, string id)
    {
        if (!GeneralSettings.EnableSkillSystems || actor?.Base?.data==null || !actor.Base.isAlive() || !assets.ContainsKey(id))return false;
        var root=ArtRoot.For(SpellV4Catalog.RecipeFor(id));
        bool model=root?.Mana==true;
        if ((root is { Meditates:false } ? root.Level(actor)<0 || !HeavenScrolls.Admitted(id,root.Level(actor)) : !Available(actor)) ||
            root is { Martial:true } && !root.Knows(actor,PracticeLine.None) ||
            actor.GetLearnedSkillsInOrder().Any(skill => !skill.IsNull && skill.TryGetComponent(out SkillContainer container) &&
                container.SkillEntityAssetID == id)) return false;
        Entity learned = CreateLearnable(id, actor.Base, model);
        if(model && (MagicSpellProfile.Evaluate(learned) is not { } profile || profile.Ring>Cultisyses.GetMaxSpellRing(actor.GetCultisys<Magic>().CurrLevel) ||
            actor.E.GetRelations<MagicSpellKnowledgeRelation>().Length>=Cultisyses.GetKnownSpellCapacity(actor.GetCultisys<Magic>().CurrLevel)))
        {
            SkillBlueprintCompiler.Recycle(learned);
            return false;
        }
        if (SkillOwnershipService.Learn(actor, learned) == SkillOwnershipResult.Added)
        {
            if(model)MagicKnowledgeService.Ensure(actor,learned);
            if (SpellV4Creations.DesignOf(id) is { } design)
                Knowledge.ResearchService.RecordSpell(actor, learned, model, design.Basis, design.Follow);
            return true;
        }
        SkillBlueprintCompiler.Recycle(learned);
        return false;
    }

    /// <summary>读回已学的固定配方，存档中的名字由统一物件存档恢复。</summary>
    internal static bool TryRestore(SkillBlueprint blueprint, out Entity skill)
    {
        skill = default;
        if (!assets.TryGetValue(blueprint.EntityAssetId, out SkillEntityAsset asset)) return false;
        var resources = blueprint.CastResourceRequirement;
        string resource = resources?.ResourceAssetIds?.Count == 1 ? resources.ResourceAssetIds[0] : null;
        bool usesMana = resource == SkillCastResources.Mana.id;
        bool usesVigor = resource == SkillCastResources.Vigor.id;
        SpellV4Catalog.TryGet(blueprint.EntityAssetId, out var spell);
        if (blueprint.AnimationIndex != 0 || blueprint.Modifiers.Count != 0 ||
            resources?.Mode != SkillCastResourceRequirementMode.Single ||
            (!usesMana && HeavenScrolls.Scholarly(SpellV4Catalog.RecipeFor(spell.Id))) ||
            usesVigor != (ArtRoot.For(SpellV4Catalog.RecipeFor(spell.Id))?.Martial==true) ||
            (usesMana ? !CanUseMana(spell) : !usesVigor && resource != SkillCastResources.Wakan.id && resource != SkillCastResources.YaoPower.id) ||
            blueprint.TrajectoryAssetId != SkillBlueprintTrajectory.ResolveDefaultId(asset))
            throw new InvalidDataException("四代法术含有不受支持的改造资料：" + blueprint.EntityAssetId);
        skill = new SkillContainerBuilder(asset).UseCastResources(resources).Build(SkillContainerBuildMode.Restored);
        return true;
    }

    /// <summary>只公开当前角色自己的已学四代法术。</summary>
    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        if (!GeneralSettings.EnableSkillSystems || caster?.Base?.data == null || !caster.Base.isAlive()) return;
        foreach (Entity skill in caster.GetLearnedSkillsInOrder())
        {
            if (skill.IsNull || !skill.TryGetComponent(out SpecializedActiveAbility execution) || execution.ProviderId != Provider)
                continue;
            if (HasSource(caster, skill))
                output.Add(new ActiveAbilityHandle(Provider, skill, execution.EntryId));
        }
    }

    /// <summary>读取法术本身登记的操作入口。</summary>
    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle) =>
        Resolve(caster, handle)?.Channel ?? ActiveAbilityChannel.None;

    /// <inheritdoc/>
    public ActiveAbilityExecution Execution(ActorExtend caster, ActiveAbilityHandle handle)
    {
        BasicSpellDefinition spell = Resolve(caster, handle);
        if (spell == null) return default;
        return Rules(caster, spell);
    }

    private static ActiveAbilityExecution Rules(ActorExtend caster, BasicSpellDefinition spell)
    {
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        bool mobile = SpellV4Catalog.CanMoveDuringCast(recipe);
        return new ActiveAbilityExecution(
            spell.Channel, spell.TargetMode, ActiveAbilityActivationMode.Instant,
            castMobility: mobile ? ActiveAbilityCastMobility.Mobile : spell.Mobility,
            targetRelation: spell.Relation, canCastConcurrently: mobile && CombatFlight.Active(caster.Base),
            plan: null, closeStrike: recipe?.CloseStrike == true);
    }

    /// <inheritdoc/>
    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle)
    {
        BasicSpellDefinition spell = Resolve(caster, handle);
        if (spell == null) return default;
        Entity skill = handle.Source;
        string name = skill.HasName ? skill.Name.value : string.Empty;
        return new ActiveAbilityDescriptor(
            name,
            SkillIcons.For(spell.Id) ?? assets[spell.Id].Icon,
            Rules(caster, spell));
    }

    /// <summary>检查人物当前动作、本招的自身条件和灵力余额。</summary>
    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle)
    {
        BasicSpellDefinition spell = Resolve(caster, handle);
        if (spell == null ||
            Concord.Holding(caster.Base) || PixelWorldCast.IsBusy(caster.Base) || ActorActionControl.IsBusy(caster.Base.id) || spell.Ready?.Invoke(caster.Base) == false ||
            !SkillCastRequirements.Check(caster, handle.Source, SkillCastFundingSource.CasterResources))
            return new(ActiveAbilityControlBlockReason.Unavailable);
        string resource = CostResource(handle.Source);
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        float cost = recipe == null ? spell.Cost : recipe.UpfrontCost + recipe.EffectCost;
        return ConstructionResources.CanPay(caster, resource, cost)
            ? ActiveAbilityControlState.Ready : new(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    /// <summary>选中对象时先用法术专有条件，否则按通用的目标方式检查。</summary>
    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
        => ResolveControlState(caster, handle).CanUse && Resolve(caster, handle).CanPrepareTarget(caster.Base, target);

    public bool SupportsSpace(ActorExtend caster, ActiveAbilityHandle handle) =>
        SpellV4Catalog.RecipeFor(handle.EntryId) != null;

    /// <summary>先确认目标和任务仍有效，再按本招登记的条件核对实际瞄准。</summary>
    public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target)
        => ResolveControlState(caster, handle).CanUse && target.WorldScope?.IsValid() != false &&
            (target.Space != null ? target.Space.Aim(caster.Base, Resolve(caster, handle), out _, CostResource(handle.Source)) :
                Resolve(caster, handle).CanPrepareTarget(caster.Base, target.Object, target.AttackKingdom) &&
                Resolve(caster, handle).CanAim(caster.Base, target));

    /// <summary>正常受理时支付灵力，登记为生效时支付的法术在自己的动作中结算。</summary>
    public bool TryUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin)
    {
        if (!CanUse(caster, handle, target)) return false;
        BasicSpellDefinition spell = Resolve(caster, handle);
        if (origin == ActiveAbilityUseOrigin.Autonomous && target.Object is Actor enemy &&
            SpellV4Catalog.RecipeFor(spell.Id)?.Shape == GustPalmV4.Recipe.Shape && !GustPalmCast.CanPush(enemy)) return false;
        var runtime = target.RuntimeData;
        runtime.Origin = origin;
        runtime.WorldScope = target.WorldScope;
        runtime.FundingResource = CostResource(handle.Source);
        runtime.PreparationDelta = IsMagicRecipe(handle.Source) ? Preparation.Delay(caster, handle.Source) : 0;
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        Vector3 point = target.Position;
        if (target.Space == null && origin == ActiveAbilityUseOrigin.Autonomous && recipe != null &&
            recipe.Shape.ContactOffset(recipe.Size) != 0f &&
            (!SpellActorActions.AimAtFoot(recipe, caster.Base.current_position, BattleSpellScale.Capacity(caster, CostResource(handle.Source)), ref point) ||
             !spell.CanAim(caster.Base, new ActiveAbilityTarget(null, point, attackKingdom: target.AttackKingdom,
                 worldScope: target.WorldScope)))) return false;
        if (target.Space == null && origin == ActiveAbilityUseOrigin.Autonomous && recipe is { CloseStrike: true })
        {
            Vector2 foot = caster.Base.current_position;
            var band = SpellActorActions.StraightReach(recipe, BattleSpellScale.Capacity(caster, CostResource(handle.Source)));
            float distance = Vector2.Distance(foot, point);
            if (distance < band.Min || distance > band.Max) return false;
            if (recipe.StrikesBehind)
            {
                point = foot + recipe.StrikeDirection((Vector2)point - foot);
                if (!spell.CanAim(caster.Base, new ActiveAbilityTarget(null, point, attackKingdom: target.AttackKingdom))) return false;
            }
        }
        var space = target.Space;
        var order = space != null ? target.WithRuntime(runtime) : new ActiveAbilityTarget(target.Object, point,
            target.SelectionArea, target.ExplicitTargets, target.AttackKingdom, runtime, target.WorldScope);
        var cast = BeginPaid(caster, handle.Source, spell, recipe, runtime,
            state => StartCast(caster.Base, spell, order.WithRuntime(state)),
            space == null ? null : () => space.Scene.Owns(space.Source) && space.Source.Alive,
            space == null ? null : () => space.Scene.Runtime.Battle.Releases++);
        if (cast == null) return false;
        if (target.WorldScope is { TileChanged: { } changed } scope)
        {
            cast.OnPrimaryResult += (result, _) =>
            {
                if (result.Tiles == null || !scope.IsValid()) return;
                foreach (var tile in result.Tiles) changed(tile);
            };
            cast.OnEnded += scope.Finished;
        }
        return true;
    }

    /// <summary>主图与洞天共用资源来源、受理前预留、失败退还和实际释放通知。</summary>
    internal static WorldSpellCast BeginPaid(ActorExtend caster, Entity skill, BasicSpellDefinition spell,
        SpellRecipe recipe, SkillCastRuntimeData runtime, Func<SkillCastRuntimeData,WorldSpellCast> start, Func<bool> present = null,
        Action released = null)
    {
        string resource = CostResource(skill);
        float cost = recipe?.UpfrontCost ?? spell.Cost;
        var aid=runtime.WorldScope==null && recipe is { Joint:false } && !spell.PayOnEffect && cost>0 &&
            spell.Role==BasicSpellRole.Attack && recipe.Source==null
            ? Ways.Match(caster,Ways.Source(resource)) : default;
        using var payment=cost>0?Ways.Pay(caster,resource,cost,ref aid):null;
        runtime.Extra=Ways.Freeze(caster,aid);
        if (cost > 0f && payment == null) return null;
        using var invocation = runtime.WorldScope == null && Ways.Source(resource) == Cultisyses.Xian ? ManualTraining.Invocation.Prepare(caster, spell, recipe) : null;
        var cast = start(runtime);
        if (cast == null) return null;
        invocation?.Commit();
        if (runtime.Extra!=null && ArtRoot.For(recipe) is not { Rhythm: true }) Ways.Release(caster,aid);
        cast.FundingResource = resource;
        if (IsMagicRecipe(skill))
        {
            Lineage.Track(caster, skill, cast, spell.Id, recipe);
            Concord.Observe(caster.Base, cast);
        }
        bool spent = spell.PayOnEffect || payment?.HasSpend == true;
        if (spell.PayOnEffect) cast.OnEffectPaid = () => Confirm(null);
        else cast.OnReleased = Confirm;
        payment?.Commit();
        return cast;

        void Confirm(SpellInstance part)
        {
            if (present?.Invoke() == false) return;
            cast.ReleasedForStudy = true;
            released?.Invoke();
            NotifyRelease(caster, skill, runtime, part, spent);
        }
    }

    /// <summary>正常施放和外部接续都在成品实际释放后回报这门已学法术。</summary>
    internal static void NotifyRelease(ActorExtend caster, Entity skill, SkillCastRuntimeData runtime, SpellInstance part = null, bool spent = false)
    {
        if (!skill.TryGetComponent<SpecializedActiveAbility>(out var entry) ||
            !assets.TryGetValue(entry.EntryId, out var asset)) return;
        var context = SkillCasterContextService.Resolve(caster);
        using var scope = SkillCasterContextService.Enter(in context);
        if (UsesVigor(skill))
        {
            if(caster.HasCultisys<Knight>())caster.GetCultisys<Knight>().practice.Record(caster.GetCultisys<Knight>().level,1);
        }
        else if (!IsMagicRecipe(skill)) SkillStudy.RecordSpellUse(caster, asset.Element);
        caster.OnSkillCastCompleted(skill, 1, SkillCastFundingSource.CasterResources, runtime, part, spent);
    }

    /// <summary>普通身法与沿用同一移动形态的自创术共用选点。</summary>
    bool ICombatStepRoute.HasStepRoute(ActiveAbilityHandle handle) => HasRoute(handle.EntryId);

    internal static bool HasRoute(string id) => SpellV4Catalog.RecipeFor(id)?.Shape is ICombatTravel;

    bool ICombatStepRoute.TryPlanStep(Actor actor, ActiveAbilityHandle handle, Vector2 goal, CombatExchange window,
        double now, out CombatStep step, Core.SubWorlds.Runtime.SubWorldCombat scene, Core.SubWorlds.Runtime.SubWorldCombat.Fighter body)
    {
        step = default;
        var caster = actor.GetExtend();
        var spell = Resolve(caster, handle);
        if (spell == null || !ResolveControlState(caster, handle).CanUse) return false;
        var recipe = SpellV4Catalog.RecipeFor(handle.EntryId);
        return CombatTravel.Plan(actor, spell, recipe, goal, window, now, out step, scene, body);
    }

    float ICombatCounterTiming.CounterSeconds(ActiveAbilityHandle handle, Actor target)
    {
        SpellRecipe recipe = SpellV4Catalog.RecipeFor(handle.EntryId);
        if (recipe == null) return float.PositiveInfinity;
        if (recipe.Shape == GustPalmV4.Recipe.Shape)
            return GustPalmCast.CanPush(target) ? recipe.Preparation + recipe.Duration : float.PositiveInfinity;
        return recipe.Preparation;
    }

    /// <summary>有明确战斗目标时使用法术登记的选招权重。</summary>
    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        var spell = Resolve(caster, handle);
        if (target == null || spell == null) return 0;
        if (spell.AdvancedCombat && !CombatWorldService.PrefersTechniques(caster, target) &&
            (target is not Actor || !HeavenScrolls.InReach(spell.Id, caster) ||
             IsMagicRecipe(handle.Source) && !HeavenScrolls.Scholarly(SpellV4Catalog.RecipeFor(spell.Id)))) return 0;
        int weight = spell.AiWeight(caster.Base, target);
        if (weight <= 0) return 0;
        if (IsMagicRecipe(handle.Source)) weight += Experience.Preference(caster, handle.Source);
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        if (recipe?.Shape is BeatShape stroke)
            weight=stroke.Preference(weight,Vector2.Distance(caster.Base.current_position,target.current_position));
        if (weight <= 0) return 0;
        if (recipe?.Shape is PlacedArt { Linked:true } && spell.Role==BasicSpells.BasicSpellRole.Control) weight+=12;
        if (recipe?.Shape is GroundAreaV4.AreaShape { Friendly: false } field)
        {
            if (target.isActor() && target.a.isFlying() || SpellFieldIndex.Main.Covers(caster.Base, field, target.current_position))
                return 0;
        }
        // 只有真实具备沿水传导效果的术式才优先打向水面。临时蓝色法域本身不能导电。
        if (SpellV4Creations.DesignOf(spell.Id) is not { } design) return weight;
        if (Array.IndexOf(design.Affixes, SpellMaterialEffects.ConductionId) >= 0 &&
            SpellMaterialEffects.IsWater(target.current_position)) weight += 10;
        if (design.Swarm == null && design.Stages == null) return weight;
        string resource = CostResource(handle.Source);
        if (!ConstructionResources.CanPay(caster, resource, spell.Cost)) return Mathf.Max(1, weight / 2);
        // 沿用战斗目标表，不为每个候选重新搜图。实际放行时再检查射程和阵营。
        int pressure = Mathf.Min(5, caster.Base._aggression_targets.Count);
        if (design.Swarm is { Distribute: true } && pressure > 1) weight += pressure * 4;
        if (design.Swarm is { Guided: true } group)
        {
            float distance = Vector2.Distance(caster.Base.current_position, target.current_position);
            if (group.Bond == SwarmBond.Enclose && pressure >= 2) weight += 12;
            if (group.Bond == SwarmBond.Converge && pressure <= 1) weight += 9;
            if (group.Bond == SwarmBond.Train && distance > spell.Range * .32f) weight += 8;
            if (distance < 2.4f && !recipe.GuardsOpening) weight = Mathf.Max(1, weight / 2);
            if (group.Returns > 0 && pressure >= 2) weight += 5;
        }
        if (design.Stages != null) weight += Mathf.Min(3, design.Stages.Length) * 3;
        return weight;
    }

    /// <summary>读取基础术的战斗用途与实际消耗。</summary>
    public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target)
    {
        var definition = Resolve(caster, handle);
        if (definition == null) return default;
        var profile = definition.TacticalProfile;
        if (target is Actor && ArtRoot.For(SpellV4Catalog.RecipeFor(definition.Id))?.Assistance is { } estimate)
            return profile.WithAssistance(estimate(caster));
        return profile;
    }

    /// <summary>实际可接受的瞄准距离。</summary>
    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target = null)
    {
        BasicSpellDefinition spell = Resolve(caster, handle);
        if (spell == null) return 0f;
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        if (target != null && (recipe is { CloseStrike: true } || recipe?.Shape is IStrikeReach)) return SpellActorActions.StraightReach(recipe, BattleSpellScale.Capacity(caster, CostResource(handle.Source))).Max;
        if (recipe?.Arrangement is not { Mode: SpellArrangementMode.Spread } arrangement)
            return spell.Range;
        float range = spell.Range;
        foreach (SpellSlot slot in arrangement.Slots)
        {
            float side = slot.Side * .25f;
            float allowed = Mathf.Sqrt(Mathf.Max(0f, spell.Range * spell.Range - side * side)) - slot.Forward * .25f;
            range = Mathf.Min(range, allowed);
        }
        return Mathf.Max(0f, range);
    }

    /// <summary>使用已学原术的编排和真实地面。</summary>
    public void Preview(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, AbilityAimPreview result) =>
        SpellAimPreview.Read(caster, handle.EntryId, target, result);

    /// <summary>仅以圆形落点作用的法术提供圆形范围预览。</summary>
    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle) => Resolve(caster, handle)?.Radius ?? 0f;

    /// <summary>凭人物真实已学记录和一致的招式编号取得施放资料。</summary>
    private static BasicSpellDefinition Resolve(ActorExtend caster, ActiveAbilityHandle handle)
    {
        Entity skill = handle.Source;
        if (skill.IsNull || !GeneralSettings.EnableSkillSystems || caster?.Base?.data == null || !caster.Base.isAlive())
            return null;
        bool eligible = HasSource(caster, skill);
        return eligible && caster.OwnsLearnedSkill(skill) &&
               skill.TryGetComponent(out SpecializedActiveAbility execution) &&
               execution.ProviderId == Provider && execution.EntryId == handle.EntryId &&
               SpellV4Catalog.TryGet(handle.EntryId, out BasicSpellDefinition spell) ? spell : null;
    }

    /// <summary>把实战的元素、用途、范围和轨迹交给原有的技能记录和取名流程。</summary>
    private static SkillEntityAsset BuildAsset(BasicSpellDefinition spell, SpellRecipe recipe, SpellV4Design design = null)
    {
        SkillUseTargetRelation relation = spell.Relation ?? SkillUseTargetRelation.Hostile;
        bool field = recipe.Trajectory == SpellTrajectories.Still && spell.Radius > 0f;
        var use = new SkillUseProfileAsset
        {
            TargetMode = spell.TargetMode,
            TargetRelation = relation,
            Channels = spell.Channel,
            Multiplicity = SkillUseMultiplicity.Single,
            Placement = relation switch
            {
                SkillUseTargetRelation.Self => SkillUsePlacement.CasterSelf,
                SkillUseTargetRelation.Friendly => spell.TargetMode == ActiveAbilityTargetMode.Object
                    ? SkillUsePlacement.FriendlyObject : SkillUsePlacement.FriendlyPoint,
                SkillUseTargetRelation.WorldTile => SkillUsePlacement.WorldPoint,
                _ => spell.TargetMode == ActiveAbilityTargetMode.Point
                    ? SkillUsePlacement.EnemyPoint : SkillUsePlacement.EnemyObjectOrPoint,
            },
        };
        var impact = new SkillImpactProfileAsset
        {
            Kind = field ? SkillImpactKind.Field : SkillImpactKind.Projectile,
            EffectRadius = spell.Radius,
            Lifetime = recipe.Duration + (recipe.Source?.Transit ?? 0f) + (recipe.Arrangement is { Slots.Length: > 0 } schedule
                ? schedule.Slots.Last().Delay * .001f : (recipe.Count - 1) * recipe.Interval),
            ExpectedTargets = (recipe.Arrangement?.Mode is SpellArrangementMode.Route or SpellArrangementMode.Pulse
                ? 1 : Mathf.Max(1, recipe.Count)) + (design?.Follow == null ? 0f : 1f),
            CostMultiplier = 1f,
        };
        var asset = new SkillEntityAsset
        {
            id = spell.Id,
            NamingBaseKey = spell.Label,
            IconPath = "cultiway/icons/" + spell.Icon,
            Type = spell.Role switch
            {
                BasicSpellRole.Guard => SkillEntityType.Defense,
                BasicSpellRole.Support => SkillEntityType.Support,
                _ => relation == SkillUseTargetRelation.WorldTile ? SkillEntityType.Utility : SkillEntityType.Attack,
            },
        };
        var (form, trajectory) = DescribeMotion(design?.Basis ?? spell.Id, recipe, field);
        var element = SpellV4Catalog.ResolveElement(recipe);
        asset.Element = ResolveComposition(element);
        asset.AddSemantics(element, form, spell.Role switch
        {
            BasicSpellRole.Guard => SkillSemantics.Role.Defensive,
            BasicSpellRole.Support => SkillSemantics.Role.Support,
            _ => SkillSemantics.Role.Offensive,
        });
        if (design?.Follow is string follow && SpellV4Catalog.TryGet(follow, out var next))
        {
            var secondary = SpellV4Catalog.ResolveElement(SpellV4Catalog.RecipeFor(next.Id));
            var composition = asset.Element;
            var after = ResolveComposition(secondary);
            for (int i = 0; i < ElementIndex.Count; i++) composition[i] += .4f * after[i];
            composition.Normalize();
            asset.Element = composition;
            if (secondary != element) asset.AddSemantics(secondary);
        }
        asset.RequireCastResource(SkillCastResources.Wakan)
            .SetBaseCastDemand(spell.Cost)
            .SetupSpecializedExecution(Provider, impact, use, trajectory);
        return asset;
    }

    /// <summary>动态模板与正式技能容器共用一个资产编号。</summary>
    internal static void RegisterCreated(CompiledSpellV4 spell)
    {
        var asset = BuildAsset(spell.Definition, spell.Recipe, spell.Design);
        ModClass.I.SkillServices.SkillLib.AddDynamic(asset);
        assets.Add(asset.id, asset);
    }

    /// <summary>移除已不属于当前世界的模板和四代查询。</summary>
    internal static void RemoveCreated(IEnumerable<string> ids)
    {
        foreach (string id in ids) assets.Remove(id);
        ModClass.I.SkillServices.SkillLib.RemoveAll(ids);
    }

    /// <summary>供创法倾向比较已学术式的实际元素。</summary>
    internal static ElementComposition ElementOf(string id) => assets.TryGetValue(id, out var asset) ? asset.Element : default;

    /// <summary>从配方取形态和运动，已知的特殊运动使用现有的精确语义。</summary>
    private static (SemanticAsset Form, TrajectoryAsset Trajectory) DescribeMotion(
        string id, SpellRecipe recipe, bool field) => id switch
    {
        "v4.ally_portal" => (SkillSemantics.Form.Rift, SkillTrajectories.AppearAtTarget),
        "v4.homing_volley" => (SkillSemantics.Form.Ball, SkillTrajectories.TowardsTarget),
        "v4.black_hole" or "v4.fire_tornado" or "v4.blizzard_vortex" =>
            (SkillSemantics.Form.Aoe, SkillTrajectories.SlowVortex),
        "v4.thunder_cloud" => (SkillSemantics.Form.Aoe, SkillTrajectories.RainFall),
        "v4.fireball" => (SkillSemantics.Form.Ball, SkillTrajectories.ArcToPosition),
        _ when field => (SkillSemantics.Form.Aoe, SkillTrajectories.FieldAtTarget),
        _ when recipe.Trajectory == SpellTrajectories.Still => (SkillSemantics.Form.Spell, SkillTrajectories.AppearAtTarget),
        _ => (SkillSemantics.Form.Spell, SkillTrajectories.TowardsPosition),
    };

    /// <summary>用修炼体系已有的配比表示法术元素，供金丹和元婴比较亲和。</summary>
    private static ElementComposition ResolveComposition(SemanticAsset element)
    {
        if (element == SkillSemantics.Element.Iron) return ElementComposition.Static.Iron;
        if (element == SkillSemantics.Element.Wood) return ElementComposition.Static.Wood;
        if (element == SkillSemantics.Element.Water) return ElementComposition.Static.Water;
        if (element == SkillSemantics.Element.Fire) return ElementComposition.Static.Fire;
        if (element == SkillSemantics.Element.Earth) return ElementComposition.Static.Earth;
        if (element == SkillSemantics.Element.Neg) return ElementComposition.Static.Neg;
        if (element == SkillSemantics.Element.Pos) return new ElementComposition(pos: 1f);
        if (element == SkillSemantics.Element.Entropy) return new ElementComposition(entropy: 1f);
        if (element == SkillSemantics.Element.Ice) return ElementComposition.Static.Ice;
        if (element == SkillSemantics.Element.Wind) return ElementComposition.Static.Wind;
        if (element == SkillSemantics.Element.Lightning) return ElementComposition.Static.Lightning;
        if (element == SkillSemantics.Element.Poison) return ElementComposition.Static.Poison;
        return default;
    }
}
