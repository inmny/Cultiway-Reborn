using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;
using A = Cultiway.Core.Visuals.ActorActions.ActorActionId;
using E = Cultiway.Core.ElementComposition.Static;
using G = Cultiway.Core.Skills.Spells.SpellGesture;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using I = Cultiway.Content.Visuals.PixelFx.SectInk;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;
using R = Cultiway.Core.Skills.Spells.SpellRepeat;
using Art = System.ValueTuple<Cultiway.Content.Combat.BasicSpells.BasicSpellDefinition,string,Cultiway.Core.Skills.Spells.SpellRecipe>;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>同一修行篇下可有主辅两种用法。每门按人物真实运转的法门取用，不能在同属厨房的茶、膳之间串用。</summary>
    private static School Course(Func<CultivateMethodAsset> lesson,string material,string icon,ElementComposition element,
        ArtOffering consume=null,string share=null,bool land=false)
    {
        bool Has(ActorExtend person) => Ways.Practising(person,lesson().id)!=null;
        int Offer(ActorExtend person,bool pay) => !Has(person) ? 0 : consume?.Invoke(person,pay) ?? 1;
        return new School(new ArtRoot(PracticeLine.None,Offer,Has,scroll:true,land:land,share:share,
            exact:true,discipline:()=>lesson().Course.Line),
            material,icon,element);
    }

    private sealed partial class School
    {
        /// <summary>借力过水。途中可以经过无害水面，起落和中断回收仍按身体位移的共用限制。</summary>
        internal Art Cross(string key,InkPattern ink,float reach,float seconds,float rise,params EffectRule[] onArrival)
        {
            string id="v4."+key;
            var ability=new BasicSpellDefinition(id,"Cultiway.SkillV4."+key,"element_root/"+icon,8,reach,0,ActiveAbilityTargetMode.Point)
            {AimRule=(actor,target)=>StoneHopCast.CanCross(actor,target,reach,id)};
            var recipe=FootJumpV4.Soar(ink,Dye,reach,seconds,rise);
            recipe.Effects=onArrival;
            return Require((ability,material,recipe));
        }

        /// <summary>将有真实承力的挡面纳入一门功课。厚度、朝向、破裂与所有挡面一致。</summary>
        internal Art Wall(string key,InkPattern ink,float prepare,float duration,float strength) =>
            Require(HeavenArts.Wall(key,key,material,icon,6,IceScreenV4.Barrier(material,ink,prepare,duration,strength,ScaleChange.Grow)));

        /// <summary>以实际阵位的边为受击面，打碎哪处，哪处不再有伤害。</summary>
        internal Art Network(string key,InkPattern ink,float radius,float interval,float extent,int damage,
            EffectRule effect,float strength=20)
        {
            var art=Ground(key,ink,radius,4,interval,extent,8,damage,effect,4);
            PlacedArt.Link(art.Item3,strength);
            return art;
        }

        /// <summary>交给事务本身问价并履行，只在本人脚下的实际交易完成后付法力。</summary>
        internal Art Perform(string key,PixelImage image,K result,Func<ActorExtend,bool,bool> job,float cost=0)
            => Operate(key,image,result,job,4+cost);

        /// <summary>续作、撤笔与跨界这类工序把实际作用点交回来，不以瞄准位置代替原件。</summary>
        internal Art AtWork(string key,PixelImage image,K result,
            Func<ActorExtend,bool,Action<Vector2,Vector2?>,bool> job,float price=4)
        {
            (SpellEvent,PracticeStep,Vector2[]) Visit(Actor person)
            {
                Vector2 from=person.current_position;
                SpellEvent receipt=default;
                List<Vector2> stops=null;
                bool joined=false;
                void Record(Vector2 site,Vector2? far)
                {
                    if(receipt.Amount>0 && !far.HasValue)
                    {
                        stops??=new List<Vector2>(5){receipt.Point};
                        stops.Add(site);
                        return;
                    }
                    joined=far.HasValue;
                    receipt=new SpellEvent(result,far??site,person.id,1,
                        from:far.HasValue?site:from,subject:SpellSubject.Position);
                }
                if(!job(person.GetExtend(),true,Record))return default;
                var step=joined?PracticeStep.Joined:PracticeStep.None;
                return (receipt,step,stops?.ToArray());
            }
            var art=Work(key,image,result,null,price,Visit);
            var ready=art.Item1.Ready;
            art.Item1.Ready=a=>ready(a)&&job(a.GetExtend(),false,null);
            return art;
        }

        /// <summary>接管已有玩法工序。原工序自己收费时，外层不重复冻款。</summary>
        internal Art Operate(string key,PixelImage image,K result,Func<ActorExtend,bool,bool> job,float price=0)
        {
            var art=Work(key,image,result,(_,person,_,_)=>
            {
                var start=person.current_position;
                return job(person.GetExtend(),true)?new SpellEvent(result,person.current_position,person.id,1,from:start):default;
            },price);
            var ready=art.Item1.Ready;
            art.Item1.Ready=a=>ready(a)&&job(a.GetExtend(),false);
            return art;
        }
    }

    /// <summary>几种基础作用供各门合用。治疗只记实际回复量，驱散按既有可解状态表。</summary>
    private static Action<SpellEffectContext> RestoreVitality(float amount) => e=>Soothe(e,amount);
    private static bool Hurt(Actor unit) => unit.isAlive() && !unit.hasMaxHealth();
    /// <summary>选人、估价与最后的净化共用可解状态和次序，原版与模组的毒、咒和控制均以实际剩余为准。</summary>
    private static bool Afflicted(Actor unit) => CombatStatusEffects.ResolveHighestNegativePriority(unit) > 0;
    private static EffectRule Centre => new(K.Actor,DrawToCentre,R.OncePerTarget,emits:K.Pulled);
    private static EffectRule Expose => new(K.Actor,HeavenArts.Reveal,R.OncePerTarget,emits:K.StatusCleared);
    private static EffectRule Stagger => ArtFlight.Bind(()=>StatusEffects.Stagger);
    private static EffectRule Delay => ArtFlight.Bind(()=>StatusEffects.Slow);
    private static EffectRule Bind => ArtFlight.Bind(()=>StatusEffects.Bound);
    private static EffectRule Mute => ArtFlight.Bind(()=>StatusEffects.Silence);
    private static EffectRule Weak => ArtFlight.Bind(()=>StatusEffects.Weaken);
    private static EffectRule Daze => ArtFlight.Bind(()=>StatusEffects.Daze);
    private static EffectRule LifeReturn => new(K.Damage,ArtFlight.Feed,R.OncePerFormationTarget,emits:K.Healed);
}
