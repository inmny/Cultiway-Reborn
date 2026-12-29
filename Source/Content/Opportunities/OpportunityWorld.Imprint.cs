using System;
using System.Linq;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.Semantics;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>形态的运动特征，按实际证据选取。不对应职业或法术编号。</summary>
    internal enum Aspect : byte { None, Blade, Current, Flame, Growth, Stone, Storm, Circle, Vessel, Forge, Body, Spirit, Frost, Metal }

    /// <summary>同一形体可以作为内核、承托、容器或外围导流物。</summary>
    internal enum Role : byte { Ornament, Core, Foundation, Shell, Conduit, Mantle, Witness }

    /// <summary>在受理时汇总现有功法、成果和所学法术。只把权重最高的两个方向送入存档。</summary>
    private static void Attune(Origin source, ActorExtend actor)
    {
        var weights = new float[(int)Aspect.Metal + 1];
        void Add(Aspect shape, float value)
        {
            if (shape != Aspect.None && value > 0 && float.IsFinite(value)) weights[(int)shape] += value;
        }
        void Read(string id, float value)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (id == CultivationSemantics.Path.Sword?.id || id == CultivationSemantics.Form.Blade?.id ||
                id == SkillSemantics.Form.Slash?.id) Add(Aspect.Blade, value);
            else if (id == CultivationSemantics.Form.Array?.id) Add(Aspect.Circle, value);
            else if (id == CultivationSemantics.Form.Body?.id) Add(Aspect.Body, value);
            else if (id == CultivationSemantics.Craft.Alchemy?.id) Add(Aspect.Vessel, value);
            else if (id == CultivationSemantics.Craft.Refinement?.id) Add(Aspect.Forge, value);
            else if (id == CultivationSemantics.Theme.Soul?.id) Add(Aspect.Spirit, value);
            else if (id == SkillSemantics.Element.Lightning?.id) Add(Aspect.Storm, value);
            else if (id == SkillSemantics.Element.Fire?.id) Add(Aspect.Flame, value);
            else if (id == SkillSemantics.Element.Water?.id) Add(Aspect.Current, value);
            else if (id == SkillSemantics.Element.Wood?.id) Add(Aspect.Growth, value);
            else if (id == SkillSemantics.Element.Earth?.id) Add(Aspect.Stone, value);
            else if (id == SkillSemantics.Element.Ice?.id) Add(Aspect.Frost, value);
            else if (id == SkillSemantics.Element.Iron?.id) Add(Aspect.Metal, value);
        }
        void Contributions(SemanticContribution[] entries, float scale)
        {
            if (entries == null) return;
            foreach (var item in entries)
                if (item.polarity != SemanticPolarity.Negative)
                    Read(item.semantic_id, scale * item.confidence * item.strength);
        }

        if (source.Face != null && source.Style == 2)
        {
            var unit = actor.Base;
            source.Armored = unit.equipment?.armor?.isEmpty() == false;
            if (KnightTechniqueAccessService.TryResolveWeapon(actor, out var item, out var asset))
            {
                source.Grip = asset.group_id;
                if (actor.TryGetComponent(out KnightStyleMastery mastery) && mastery.style_ids != null)
                    foreach (var style in KnightStyles.TrainingStyles)
                        if (Array.IndexOf(mastery.style_ids, style.id) >= 0 && style.MatchesEquipment(actor, item, asset))
                            Add(Aspect.Body, 1);
            }
            // 用已有区块索引取样并核对父母。另一世界不接此处的线。
            if (actor.GetCultisys<Knight>().CurrLevel == KnightSetting.LevelNumber - 1 && source.Space == 0)
                source.Kin = Finder.getUnitsFromChunk(unit.current_tile, 2, 36).Take(128).Where(child => child?.data != null && child.isAlive() && child.isChildOf(unit) &&
                    !ModClass.I.SubWorldManager.IsAway(child)).Take(8).Select(child => child.id).ToArray();
        }
        if (source.Style == 0)
        {
            if (actor.TryGetComponent(out ActorCultibookState practice) && practice.HasMainCultibook)
                Contributions(practice.MainCultibook?.Semantics?.contributions, 1 + practice.MainMastery * .01f);
            if (CoreFormationEffectResolver.TryGetFormation(actor, out var current))
            {
                var core = current.Snapshot;
                Contributions(core.semantics, 3);
                if (core.atoms != null && core.atoms.Any(a => a.IsActive(current.Stage) &&
                    (a.atom_id == CoreFormationAtoms.PathSword.id || a.atom_id == CoreFormationAtoms.ManifestSwordEmbryo.id)))
                    Add(Aspect.Blade, 3);
                if (!string.IsNullOrEmpty(core.representative_skill_id))
                    Read(SpellV4Catalog.ResolveElement(SpellV4Catalog.RecipeFor(core.representative_skill_id))?.id, 1.5f);
                Contributions(core.element_semantics, 2);
                Read(SkillSemantics.Element.Wood?.id, core.composition.wood);
                Read(SkillSemantics.Element.Water?.id, core.composition.water);
                Read(SkillSemantics.Element.Fire?.id, core.composition.fire);
                Read(SkillSemantics.Element.Earth?.id, core.composition.earth);
                Read(SkillSemantics.Element.Iron?.id, core.composition.iron);
                source.Lineage = Math.Clamp(core.source_refinement, 0, 32);
            }
        }
        if (source.Style is 0 or 1)
        {
            foreach (string key in LearnedSpellV4Abilities.KnownRecipes(actor, source.Style == 1))
                Read(SpellV4Catalog.ResolveElement(SpellV4Catalog.RecipeFor(key))?.id, .32f);
        }
        if (source.Item.HasValue) Add(Aspect.Metal, .65f);
        Add(MaterialAspect(source.Ink), 3);
        Add(NativeAspect(source.Element), .28f);
        for (int i = 1; i < weights.Length; i++)
        {
            float weight = weights[i];
            if (weight <= 0) continue;
            if (weight > weights[(int)source.Primary])
            {
                source.Secondary = source.Primary;
                source.Primary = (Aspect)i;
            }
            else if (weight > weights[(int)source.Secondary]) source.Secondary = (Aspect)i;
        }
        if (weights[(int)source.Secondary] < .16f * weights[(int)source.Primary]) source.Secondary = Aspect.None;
    }

    /// <summary>已有材质也为读回的旧异象提供取向。</summary>
    internal static Aspect MaterialAspect(string material) => material switch
    {
        "lightning" => Aspect.Storm,
        "water" => Aspect.Current,
        "ice" => Aspect.Frost,
        "wood" => Aspect.Growth,
        "earth" => Aspect.Stone,
        "fire" => Aspect.Flame,
        "metal" => Aspect.Metal,
        "yin" => Aspect.Spirit,
        _ => Aspect.None
    };

    /// <summary>没有形成资料时沿用来源自身的元素。</summary>
    internal static Aspect NativeAspect(int element) => element switch
    {
        0 => Aspect.Metal,
        1 => Aspect.Growth,
        2 => Aspect.Current,
        3 => Aspect.Flame,
        4 => Aspect.Stone,
        6 => Aspect.Storm,
        _ => Aspect.Spirit
    };
}
