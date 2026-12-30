using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>只在第一次实际离手时建账。同阵、再出、分裂和同源后招共用。</summary>
    private HashSet<string> offerings;

    /// <summary>在当前场中已经交付的依托，不向原人重复索取。</summary>
    internal bool AlreadyOffered(SpellRecipe recipe) =>
        recipe.Requirement is { } id && offerings?.Contains(id) == true;

    /// <summary>排位只问价，所有场地条件通过后才支出。演武替身只在本场记账。</summary>
    private bool CheckOffering(SpellInstance part, bool release)
    {
        var recipe = part.Recipe;
        if (recipe.Shape is PlacedArt site && !site.Accessible(this, part, release)) return false;
        if (recipe.Requirement == null || AlreadyOffered(recipe)) return true;
        if (Order.WorldScope != null || ArtRoot.For(recipe) is not { } root) return false;
        if (PresentAuthor is { } actor)
        {
            if (!actor.TryGetExtend(out var owner) || root.Take(owner, release) <= 0) return false;
        }
        else if (Local == null || LocalCaster?.Active != true) return false;
        if (release) (offerings ??= new()).Add(recipe.Requirement);
        return true;
    }

    /// <summary>同修画法只取已经受理的供力。</summary>
    internal WayGift Gift => support == null ? default : (WayGift)support.Form;

    /// <summary>原术没有指定候发、出口或词条时，按当前供力与可动用的实物选用已有阵势。</summary>
    private SpellRecipe ArrangeNatural(SpellRecipe recipe, float power)
    {
        if (recipe.Requirement == null || ability != recipe.Requirement || recipe.Arrangement != null || recipe.Swarm != null || recipe.Companions != null || recipe.Source != null ||
            recipe.Count != 1 || recipe.Opening.Seconds > 0 || recipe.Traits.Count != 0 ||
            recipe.Concentration != Vector3.one || ArtRoot.For(recipe)?.Array is not { } arrange) return recipe;
        if (naturalBodies == 0)
            naturalBodies = PresentAuthor is { } person ? Mathf.Max(1, ArtRoot.For(recipe).Take(person.GetExtend(), false)) : 1;
        var swarm = arrange(power, naturalBodies);
        if (swarm == null) return recipe;
        var result = recipe.Copy();
        result.Arrangement = swarm.Arrange(false);
        result.Count = swarm.Count;
        swarm.PrepareSlots(result.Count);
        result.Swarm = swarm;
        result.Windup = Mathf.Max(recipe.Windup, .15f + swarm.Shift * .001f);
        result.Potency = 1f / Mathf.Sqrt(result.Count);
        return result;
    }

    /// <summary>本次出手时实物数的快照，读档不因换器而重排。</summary>
    private int naturalBodies;
}
