using Friflo.Engine.ECS;
using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using Art = System.ValueTuple<Cultiway.Content.Combat.BasicSpells.BasicSpellDefinition,string,Cultiway.Core.Skills.Spells.SpellRecipe>;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    private sealed partial class School
    {
        /// <summary>闭合的边能承伤。关键位置缺失达到上限时余下各拍作废。</summary>
        internal Art Lattice(string key,InkPattern ink,float radius,int nodes,float interval,float span,
            int damage,EffectRule use,int strength,int losses)
        {
            var art=Ground(key,ink,radius,nodes,interval,span,10,damage,use,nodes);
            PlacedArt.Link(art.Item3,strength,losses);
            return art;
        }

        internal Art Call(string key,InkPattern ink,Func<ActorAsset> kin,int cost) =>
            Arts.Entry(key,key,material,icon,cost,1.22f,root,PlacedArt.Summon(ink,Dye,kin));

        internal Art Pact(string key,PixelImage tile,SummonAndPortalV4.Command act) =>
            Guard(key,tile,e=>
            {
                var cast=(WorldSpellCast)e.World;
                if(cast.Local==null&&cast.PresentAuthor is { } owner&&SummonAndPortalV4.OrderAt(owner,act,out var foot))
                    e.Emit(new(K.StatusApplied,cast.Foot,owner.id,1,recipientFoot:foot));
            },a=>SummonAndPortalV4.Order(a,act,false));
    }

    /// <summary>最后一个节点落定才能招来盟军。未付的、失守的阵与已满的同伴位都不能再生一只。</summary>
    private static void CompleteSummon(SpellEffectContext effect,Func<ActorAsset> kin)
    {
        var cast=(WorldSpellCast)effect.World;
        var part=effect.Part;
        if(part.Step.Shape is PlacedArt field && field.Complete(cast.PulseFor(part).Count) &&
            SummonAndPortalV4.Vacant(cast,part.Frame.Position))
            SummonAndPortalV4.Call(effect,kin(),part.Frame.Position,7);
    }

    private static void CommandPursuit(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.Local==null && cast.PresentAuthor is { } master &&
            new SpellOperations.Recipient(cast,e.Result.Target).Person is { } foe &&
            SummonAndPortalV4.Order(master,SummonAndPortalV4.Command.Pursue,true,foe))
            e.Emit(new(K.StatusApplied,e.Result.Point,e.Result.Target,1));
    }

    private static readonly EffectRule Diminish=new(K.Actor,e=>SpellOperations.Affect(e,"weaken",3,
        actor=>CombatStatusEffects.ApplyStatusResult(actor,StatusEffects.Dwindled,3,((WorldSpellCast)e.World).PresentAuthor)),
        SpellRepeat.OncePerTarget,emits:K.StatusApplied);
    private static void Enlarge(SpellEffectContext e)=>SpellOperations.Affect(e,"might",5,
        actor=>CombatStatusEffects.ApplyStatusResult(actor,StatusEffects.Towering,5,((WorldSpellCast)e.World).PresentAuthor));
    private static void ChangeSkin(SpellEffectContext e)=>SpellOperations.Affect(e,"guard",4,
        actor=>CombatStatusEffects.ApplyStatusResult(actor,StatusEffects.QuillHide,4,((WorldSpellCast)e.World).PresentAuthor));

    private static bool CanShareMana(Actor a) => a.TryGetExtend(out var owner)&&owner.HasCultisys<Magic>()&&a.getMana()<a.getMaxMana();

    /// <summary>双方在同一个战场。法力在原余额上直接转移，只认实收量。</summary>
    private static void MindLink(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        var friend=new SpellOperations.Recipient(cast,e.Result.Target);
        if(!friend.Alive||friend.Person is not { } ally||cast.PresentAuthor is not { } giver||
            giver==ally||!CanShareMana(ally))return;
        int n=Math.Min(16,Math.Min(giver.getMana(),ally.getMaxMana()-ally.getMana()));
        if(n<=0)return;
        int before=ally.getMana();
        ally.setMana(before+n,false);
        int gain=ally.getMana()-before;
        if(gain<=0)return;
        giver.setMana(giver.getMana()-gain,false);
        e.Emit(new(K.ResourceDrained,cast.Foot,cast.LocalCaster?.Id??giver.id,gain));
        e.Emit(new(K.ResourceRestored,friend.Foot,friend.Id,gain));
    }

    private static void InterruptMana(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        var target=new SpellOperations.Recipient(cast,e.Result.Target);
        if(!target.Alive)return;
        float loss;
        if(target.Person is { } actor)
        {
            int old=actor.getMana();
            if(old<=0)return;
            actor.setMana(Math.Max(0,old-13),false);
            loss=old-actor.getMana();
        }
        else
        {
            loss=Mathf.Clamp(target.Body.Resource,0,13);
            target.Body.Resource-=loss;
        }
        if(loss>0)e.Emit(new(K.ResourceDrained,target.Foot,target.Id,loss));
    }

    /// <summary>抄录只接触本人记下的原理。只找魔网公开教材，不从敌人身上搬走私有成品或其权限。</summary>
    private static string Pattern(Actor author)
    {
        if(!author.TryGetExtend(out var owner)||!owner.TryGetComponent(out Magic magic)||
            owner.E.GetRelations<MagicSpellKnowledgeRelation>().Length>=Cultisyses.GetKnownSpellCapacity(magic.CurrLevel))return null;
        return SpellInsights.Recall(author,LearnedSpellV4Abilities.KnownRecipes(owner,true),
            id=>MagicWebManager.Instance!=null&&MagicWebManager.Instance.Textbook(owner,id,out _));
    }

    private static void CopyModel(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.Local!=null||cast.PresentAuthor is not { } a||Pattern(a) is not { } id)return;
        var owner=a.GetExtend();
        if(MagicWebManager.Instance.Textbook(owner,id,out var page)&&MagicWebStudyService.Complete(owner,ref page))
            e.Emit(new(K.Grown,cast.Foot,a.id,1));
    }
}
