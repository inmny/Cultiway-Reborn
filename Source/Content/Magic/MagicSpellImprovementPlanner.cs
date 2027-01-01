using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>带着原术的实际结构推演同族变式，继续用原有魔法环位限制。</summary>
internal static class MagicSpellImprovementPlanner
{
    /// <summary>优先沿原编排研究，候选仍须符合原有环位限制。</summary>
    internal static Entity SelectCandidate(ActorExtend actor, Entity source, int maxRing, int seed, out bool added)
    {
        added = false;
        string sourceId = source.GetComponent<SkillContainer>().SkillEntityAssetID;
        if (!LearnedSpellV4Abilities.IsRecipe(sourceId)) return default;

        var request = SpellV4Creations.Capture(actor, actor.GetCultisys<Magic>().CurrLevel, mana: true);
        int sourceLevel = source.GetComponent<ItemLevel>();
        var previous = SpellV4Creations.DesignOf(sourceId);
        var upgrades = previous == null ? [] : SpellV4Catalog.ImproveCadence(previous).ToArray();
        string refinedDamage = previous?.RefineDamage(request.Level)?.Identity();
        bool RefinesExisting(CompiledSpellV4 spell) => spell.Id == refinedDamage || RefinesCadence(spell);
        bool RefinesCadence(CompiledSpellV4 spell) => spell.Design.Cadence is { } cadence &&
            upgrades.Contains(cadence) && spell.Design.Affixes.SequenceEqual(previous.Affixes) &&
            spell.Design.Follow == previous.Follow && spell.Design.On == previous.On &&
            spell.Design.DamageFrequency == previous.DamageFrequency;

        var use = actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(source);
        bool inaccurate = use.TotalCastCount >= 3 && use.Effective * 2 < use.TotalCastCount;
        // 经常落空时先尝试覆盖范围较大的合法结构，再比较代价。
        var notes = actor.GetCultisys<Magic>().research;
        var books = HeavenScrolls.Research(sourceId, actor.GetCultisys<Magic>().CurrLevel,request.Known);
        foreach (var (spell, original) in books.Concat(SpellV4Creations.Generate(request, seed, sourceId))
            .Take(32)
            .OrderByDescending(candidate => HeavenScrolls.Title(candidate.Spell.Id)!=null)
            .ThenByDescending(candidate => notes?.Rank(Lineage.Operation(candidate.Spell.Design, candidate.Spell.Recipe), sourceId) ?? 0)
            .ThenByDescending(candidate => inaccurate ? candidate.Spell.Recipe.Radius : 0f)
            .ThenByDescending(candidate => RefinesExisting(candidate.Spell)).ThenBy(candidate => candidate.Spell.Definition.Cost))
        {
            if ((!HeavenScrolls.Scholarly(spell.Recipe) && !LearnedSpellV4Abilities.CanUseMana(spell.Definition)) ||
                !SpellV4Creations.TryRegister(spell, out bool registered)) continue;
            string id = spell.Definition.Id;
            Entity candidate = LearnedSpellV4Abilities.CreateMagicRecipe(id, actor.Base);
            int candidateLevel = candidate.GetComponent<ItemLevel>();
            if ((candidateLevel > sourceLevel || candidateLevel == sourceLevel && RefinesExisting(spell)) &&
                MagicSpellProfile.Evaluate(candidate).Ring <= maxRing)
            {
                candidate.AddComponent(new SpellV4Author { ActorId = actor.Base.id, Source = original });
                added = registered;
                return candidate;
            }
            SpellV4Creations.Discard(candidate, id, registered);
        }
        return default;
    }
}
