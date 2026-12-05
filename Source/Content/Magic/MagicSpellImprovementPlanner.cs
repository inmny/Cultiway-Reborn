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
    /// <summary>只返回有实际变化且等级上升、仍能掌握的版本。</summary>
    internal static Entity SelectCandidate(ActorExtend actor, Entity source, int maxRing, int seed, out bool added)
    {
        added = false;
        string sourceId = source.GetComponent<SkillContainer>().SkillEntityAssetID;
        if (!LearnedSpellV4Abilities.IsRecipe(sourceId)) return default;

        var request = SpellV4Creations.Capture(actor, actor.GetCultisys<Magic>().CurrLevel, mana: true);
        int sourceLevel = source.GetComponent<ItemLevel>();
        foreach (var (spell, original) in SpellV4Creations.Generate(request, seed, sourceId)
            .OrderBy(candidate => candidate.Spell.Definition.Cost))
        {
            if (!LearnedSpellV4Abilities.CanUseMana(spell.Definition) ||
                !SpellV4Creations.TryRegister(spell, out bool registered)) continue;
            string id = spell.Definition.Id;
            Entity candidate = LearnedSpellV4Abilities.CreateMagicRecipe(id, actor.Base);
            if ((int)candidate.GetComponent<ItemLevel>() > sourceLevel && MagicSpellProfile.Evaluate(candidate).Ring <= maxRing)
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
