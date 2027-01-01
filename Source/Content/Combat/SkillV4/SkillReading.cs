using System.Linq;
using Cultiway.Content.Libraries;
using Cultiway.Content.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>目录项只保存来源提供的事实，昂贵的正文和画面均在真正展示时生成。</summary>
internal sealed partial class SkillReading
{
    internal readonly string Name, Id, Authored, Trigger;
    internal readonly SpellFacts Facts;
    internal readonly SpellV4Design Design;
    private readonly string basis;
    /// <summary>器身投射也可以提供完整的分组与变阵，不要求它是创法稿。</summary>
    private readonly SpellSwarm formation;
    private SkillEmblem? emblem;
    /// <summary>检索未显示的条目时不构建图样或查询画稿缓存。</summary>
    internal SkillEmblem Emblem => emblem ??= new SkillEmblem(basis,Facts,Design);
    internal readonly float Cost;
    internal readonly float Range, Radius;
    private readonly (string Key, SpellEventKind Kind, float Amount, bool Friendly)? change;
    private readonly string surface, step;
    private readonly Core.Visuals.ActorActions.ActorActionId action;
    internal readonly bool OnEffect;

    private SkillReading(string id, string name, string basis, SpellRecipe recipe, SpellV4Design design,
        string authored, float cost, bool onEffect, string trigger = null, float range = 0, float radius = 0)
    {
        Id = id;
        Name = name;
        Authored = authored;
        Trigger = trigger;
        Design = design;
        Cost = cost;
        Range = range;
        Radius = radius;
        OnEffect = onEffect;
        formation = recipe?.Swarm ?? design?.Swarm;
        Facts = recipe == null ? null : new SpellFacts(recipe);
        if (recipe != null)
        {
            action = SpellActorActions.Resolve(basis,recipe);
            change = RecipientChange.For(recipe)?.Describe();
            if (change == null)
                foreach (var effect in recipe.Effects)
                    if (effect.Apply.Target is SpellOperations.StatusApplication application)
                    {
                        var state = application.Status;
                        change = (state.Key,SpellEventKind.StatusApplied,state.Seconds,recipe.SelfTarget);
                        break;
                    }
            if (recipe.Shape is ICombatTravel travel) step = travel.Step.ToString();
        }
        if (recipe?.Shape is GroundAreaV4.AreaShape area) surface = area.Ring ? "Ring" : area.Surface.ToString();
        this.basis = basis;
    }

    internal static SkillReading Spell(string id, CompiledSpellV4 draft = null)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var definition = draft?.Definition;
        if (definition == null && !SpellV4Catalog.TryGet(id, out definition)) return null;
        var design = draft?.Design ?? SpellV4Creations.DesignOf(id);
        return new SkillReading(id, LMTools.GetOrFallback(definition.Label, Term("Unavailable")),design?.Basis ?? id,
            draft?.Recipe ?? SpellV4Catalog.RecipeFor(id),design,
            design == null || HeavenScrolls.Title(id)!=null ? LMTools.GetOrFallback(definition.Label+".Use",null) : null,definition.Cost,definition.PayOnEffect, range:definition.Range, radius:definition.Radius);
    }

    internal static SkillReading Technique(KnightTechniqueAsset asset, string group, CompiledSpellV4 draft = null)
    {
        group ??= draft?.Design.WeaponGroup ?? asset.WeaponGroup ?? asset.Style?.WeaponGroups.FirstOrDefault();
        return new SkillReading(draft?.Id ?? asset.id, asset.ResolveName(), asset.id+"."+group,
            draft?.Recipe,draft?.Design,asset.ResolveDescription(),draft?.Knight?.Cost ?? asset.VigorCost,false);
    }

    // 实物的动态参数、词条和图样仍归实物持有，不能按能力编号合并不同实例。
    internal static SkillReading Artifact(ArtifactAbilityAsset asset, ArtifactAbilityInstance instance) =>
        new(asset.id, asset.GetName(), null,null,null,asset.GetDescription(instance),0,false);

    internal static SkillReading Passive(CoreFormationEffectDefinition effect) =>
        new(effect.id,effect.GetName(),null,null,null,effect.GetDescription(),0,false,effect.triggers.ToString());
}
