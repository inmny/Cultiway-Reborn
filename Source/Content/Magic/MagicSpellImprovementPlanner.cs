using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>魔网研究从同一基础术的四代配方中寻找下一次改进。</summary>
internal static class MagicSpellImprovementPlanner
{
    /// <summary>在施法者已掌握的范围内，选同族、未学且强度增幅最小的一招。</summary>
    internal static Entity SelectCandidate(ActorExtend actor, Entity source, MagicSpellProfile sourceProfile, int maxRing)
    {
        string sourceId = source.GetComponent<SkillContainer>().SkillEntityAssetID;
        if (!LearnedSpellV4Abilities.IsRecipe(sourceId)) return default;

        var known = LearnedSpellV4Abilities.KnownRecipes(actor);
        int sourceLevel = source.GetComponent<ItemLevel>();
        int bestLevel = int.MaxValue;
        Entity best = default;
        foreach (string id in LearnedSpellV4Abilities.MagicRecipes(sourceProfile.FamilySignature))
        {
            if (id == sourceId || known.Contains(id)) continue;
            Entity candidate = LearnedSpellV4Abilities.CreateMagicRecipe(id, actor.Base);
            int level = candidate.GetComponent<ItemLevel>();
            if (level <= sourceLevel || level >= bestLevel || MagicSpellProfile.Evaluate(candidate).Ring > maxRing)
            {
                SkillBlueprintCompiler.Recycle(candidate);
                continue;
            }
            SkillBlueprintCompiler.Recycle(best);
            best = candidate;
            bestLevel = level;
        }
        return best;
    }
}
