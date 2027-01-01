using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>只在第一次实际离手时建账。同阵、再出、分裂和同源后招共用。</summary>
    private HashSet<string> offerings;
    private Dictionary<ArtRoot,Cultiway.Content.Visuals.PixelFx.InkToken> held;

    /// <summary>同一依托只取一次，随施法实例回收；在分身和无主留场时不串取其他人的器物。</summary>
    internal Cultiway.Content.Visuals.PixelFx.InkToken Prop(ArtRoot school)
    {
        if(school?.Prop==null)return default;
        held??=new();
        if(!held.TryGetValue(school,out var view))
            held[school]=view=PresentAuthor is { } actor?school.Prop(actor.GetExtend()):default;
        return view;
    }

    /// <summary>在当前场中已经交付的依托，不向原人重复索取。</summary>
    internal bool AlreadyOffered(SpellRecipe recipe) =>
        recipe.Requirement is { } id && ArtRoot.For(recipe) is {Each:false} root &&
        offerings?.Contains(root.Share ?? id) == true;

    /// <summary>支点失效不能再借力。没有真实人物的练习单位沿用本场独立账本。</summary>
    internal bool Supported(SpellRecipe recipe)=>ArtRoot.For(recipe)?.Attached is not { } test ||
        (PresentAuthor is { } actor ? actor.isAlive() && actor.TryGetExtend(out var owner) && test(owner) :
            Local!=null&&LocalCaster?.Active==true);

    /// <summary>排位只问价，所有场地条件通过后才支出。演武替身只在本场记账。</summary>
    private bool CheckOffering(SpellInstance part, bool release)
    {
        var recipe = part.Recipe;
        if (recipe.Shape is PlacedArt site && !site.Accessible(this, part, release)) return false;
        return Offer(part,recipe,release);
    }

    /// <summary>同一张收据既可供后招持有，也可供一段借来的本领持有。</summary>
    internal bool Offer(SpellInstance part,SpellRecipe recipe,bool release)
    {
        if(recipe.Requirement==null)return true;
        if(AlreadyOffered(recipe))return Supported(recipe);
        if (Order.WorldScope != null || ArtRoot.For(recipe) is not { } root || Local != null && root.NeedsLand) return false;
        if (root.Voluntary && (part.IsFollowUp || HasPrepaidSource!=null || externalSource!=null ||
            Order.RuntimeData.Origin is not (Cultiway.Core.Skills.ActiveAbilities.ActiveAbilityUseOrigin.Player or
                Cultiway.Core.Skills.ActiveAbilities.ActiveAbilityUseOrigin.Script))) return false;
        if (PresentAuthor is { } actor)
        {
            if (!actor.TryGetExtend(out var owner) || root.At?.Invoke(owner,part.Step.Origin)==false || root.Take(owner, release) <= 0) return false;
        }
        else if (Local == null || LocalCaster?.Active != true) return false;
        if (release && !root.Each) (offerings ??= new()).Add(root.Share ?? recipe.Requirement);
        return true;
    }

    /// <summary>同修画法只取已经受理的供力。</summary>
    internal WayGift Gift => support == null ? default : (WayGift)support.Form;

    /// <summary>原术没有指定候发、出口或词条时，按当前供力与可动用的实物选用已有阵势。</summary>
    private SpellRecipe ArrangeNatural(SpellRecipe recipe, float power)
    {
        if (recipe.Requirement!=null && PresentAuthor is { } actor && ArtRoot.For(recipe)?.Sway is { } amplitude)
        {
            float width=amplitude(actor.GetExtend());
            if(Mathf.Abs(width)>.001f)
            {
                var next=recipe.Copy();
                var route=recipe.Trajectory;
                float duration=recipe.Duration;
                next.Trajectory=(in CastStep step,float time)=>
                {
                    float t=Mathf.Clamp01(time/duration);
                    float side=width*Mathf.Sin(t*Mathf.PI)*Mathf.Sin(t*Mathf.PI*2);
                    return route(step,time)+new Vector3(-step.Forward.y,step.Forward.x)*side;
                };
                recipe=next;
            }
        }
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
