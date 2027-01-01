using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>本人另一门已学原术决定第二笔费用。寄物、转发与替身不能凭别人的术谱向原主记账。</summary>
    internal bool Partner(SpellEffectContext e,string id,SpellRecipe source,out string resource)
    {
        resource=null;
        if (Order.WorldScope!=null || SealedBalance.HasValue || prepaidItem || reflectionCount!=0 ||
            HasPrepaidSource!=null || externalSource!=null || PresentAuthor is not { } actor || !actor.isAlive() ||
            Local!=null && (LocalCaster?.Active!=true || LocalCaster.Person!=actor) ||
            !actor.TryGetExtend(out var person) || !Allows(Foot) || !Supported(e.Part.Recipe)) return false;
        var known=person.GetLearnedSkillsInOrder();
        for (int i=0;i<known.Count;i++)
        {
            var skill=known[i];
            if (skill.IsNull || !skill.TryGetComponent(out SkillContainer data) || data.SkillEntityAssetID!=id ||
                !LearnedSpellV4Abilities.HasSource(person,skill) ||
                !SkillCastRequirements.Check(person,skill,SkillCastFundingSource.CasterResources)) continue;
            if (!Offer(e.Part,source,false)) return false;
            resource=LearnedSpellV4Abilities.CostResource(skill);
            return true;
        }
        return false;
    }

    /// <summary>依托丢失后不再借阵口施法。已经离手的攻势仍走原有轨迹。</summary>
    internal bool Post(SpellInstance part,out Vector3 position)
    {
        position=default;
        return part.Recipe.Shape is PlacedArt field && PresentAuthor is { } actor &&
            ArtRoot.For(part.Recipe)?.Take(actor.GetExtend(),false)!=0 &&
            field.Post(part,ReadPulse(part.Step.Index),out position) && Allows(position);
    }
}
