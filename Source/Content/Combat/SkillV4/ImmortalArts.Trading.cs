using Cultiway.Content.YaoBeasts;
using System.Linq;
using Friflo.Engine.ECS;
using Cultiway.Content.Crafting;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Utils;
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
    /// <summary>做过生意的人、当事货主或承运人可从工坊经历里悟出营生诸术。旧账不给新主代办。</summary>
    private static bool Dealer(ActorExtend p)
    {
        if(TradePractice.Claim(p) is {Ticket:not null} claim && PracticeShares.Today(p)<claim.Until)return true;
        return CultivateMethods.Active(p) is {Course:ArtCourse {Tradition:TradePractice}} m &&
            ArtCourse.Read(p,m.id) is {Received:>0} or {House:not null};
    }
    private static IEnumerable<Art> Trading()
    {
        var right=new ArtRoot(PracticeLine.None,(a,_)=>Dealer(a)?1:0,Dealer,scroll:true,exact:true);
        var market=new School(right,M.Metal,"iron",E.Iron);
        var guard=new School(right,M.Fire,"fire",E.IronFire);
        var pact=new School(right,M.Yang,"pos",new ElementComposition(pos:1));
        yield return Ledger(market,"assay",T.Magnifier,K.Arrived,(p,pay)=>Estimate(p,pay,false),true);
        yield return Ledger(market,"price_lot",T.Abacus,K.Arrived,(p,pay)=>Estimate(p,pay,true),true);
        yield return market.Work("swap_stock",T.Abacus,K.Arrived,Barter);
        yield return Ledger(market,"borrow_gold",T.Coin,K.ResourceRestored,(p,pay)=>TradePractice.Margin(p,pay,1));
        yield return market.Work("share_gold",T.Coin,K.ResourceRestored,Tip);
        yield return market.Edge("abacus_bead",A.Throw,G.Orb,I.Counting,.49f,.39f,.65f,.77f,.38f,4,11,Stagger);
        yield return market.Edge("money_line",A.Pull,G.Lash,I.Cash,.51f,.33f,.89f,-1.36f,.23f,5,10,ArtFlight.Move(-1.76f));
        yield return market.Edge("weigh_fate",A.Heavy,G.Falling,I.LeadWeight,.77f,.59f,1.1f,-.68f,1.42f,7,18,Weak);
        yield return market.Ground("gather_wealth",I.GoldenStore,3.09f,5,.67f,.91f,10,6,Centre);

        yield return guard.Guard("guard_patron",T.BattleFlag,Shroud,Unarmoured,true);
        yield return guard.Edge("clear_pass",A.Throw,G.Needle,I.FlagArrow,.52f,.26f,.85f,.43f,.32f,4,11,Expose);
        yield return Ledger(guard,"lock_goods",T.Dispatch,K.StatusApplied,TradePractice.Lock);
        yield return guard.Edge("follow_track",A.Cast,G.Bolt,I.TrailSpike,.47f,.34f,.71f,-.72f,.12f,5,13,Delay);
        yield return guard.Edge("rear_guard",A.Slash,G.Blade,I.RearBlade,.68f,.51f,.59f,1.24f,.11f,6,17,ArtFlight.Move(2.13f));
        yield return With(guard.Network("guard_cart",I.Escort,3.12f,.79f,.91f,5,Stagger,31),Triage(13));
        yield return guard.Travel("rush_pass",I.FlagArrow,.71f,.63f,Landing);
        yield return guard.Wall("call_flag",I.BannerScreen,.39f,3.74f,28);

        yield return Ledger(pact,"sign_note",T.Dispatch,K.StatusApplied,OpenOrder);
        yield return Ledger(pact,"test_seal",T.Magnifier,K.Arrived,(p,pay)=>TradePractice.Inspect(p,pay,false));
        yield return Ledger(pact,"reclaim_gold",T.Coin,K.ResourceRestored,(p,pay)=>TradePractice.Margin(p,pay,0));
        yield return Ledger(pact,"seal_bond",T.Dispatch,K.StatusApplied,(p,pay)=>TradePractice.Inspect(p,pay,true));
        yield return Ledger(pact,"stand_surety",T.JadeKnot,K.ResourceDrained,(p,pay)=>TradePractice.Margin(p,pay,-2));
        yield return Ledger(pact,"broken_word",T.Dispatch,K.ResourceDrained,TradePractice.BreakWord);
        yield return pact.Edge("vermillion",A.Cast,G.Seal,I.RedMark,.52f,.39f,.77f,-.47f,.57f,5,9,Mute);
        yield return pact.Network("bond_law",I.Parchment,3.11f,.77f,.91f,5,Bind,23);
        yield return pact.Edge("ink_clamp",A.PalmPush,G.Lash,I.TwinDeed,.62f,.41f,.92f,1.37f,.38f,6,11,Bind);
        yield return pact.Edge("pledge_arrow",A.Throw,G.Needle,I.Edict,.41f,.27f,.63f,-.81f,.12f,5,13,Daze);
    }

    /// <summary>从原坊的账上取同一名委托人。垫付、归还和担保统一读取本人实际钱袋差额。</summary>
    private static Art Ledger(School trade,string key,PixelImage stamp,K result,Func<ActorExtend,bool,bool> job,
        bool stock=false)
    {
        (SpellEvent,PracticeStep,Vector2[]) Run(Actor actor)
        {
            var owner=actor.GetExtend();
            if(CultivateMethods.Active(owner) is not { } method || ArtCourse.Read(owner,method.id) is not { } notes)
                return default;
            long prior=notes.House?.Client??0;
            int pocket=actor.money;
            if(!job(owner,true))return default;
            long client=prior!=0?prior:notes.House?.Client??0;
            Actor guest=stock || client<=0 ? null : World.world.units.get(client);
            if(guest!=null&&(!guest.isAlive()||ModClass.I.SubWorldManager.IsAway(guest)))guest=null;
            int change=actor.money-pocket;
            var step=change>0?PracticeStep.Received:change<0?PracticeStep.Paid:PracticeStep.None;
            Vector2 home=actor.current_position;
            Vector2 other=guest?.current_position??home;
            float amount=stock?Math.Max(1,notes.House?.Offer??0):Math.Max(1,Math.Abs(change));
            var give=change>0?other:home;
            var take=change>0?home:other;
            return (new SpellEvent(result,take,change>0?actor.id:guest?.id??actor.id,amount,
                from:give,subject:stock?SpellSubject.Object:SpellSubject.Actor),step,null);
        }
        var art=trade.Work(key,stamp,result,null,stock?4:0,Run);
        var ready=art.Item1.Ready;
        art.Item1.Ready=a=>ready(a)&&job(a.GetExtend(),false);
        return art;
    }

    /// <summary>与行坊自己挑选客户的条件相同。不把自制单冒充客单。</summary>
    private static bool OpenOrder(ActorExtend owner,bool commit)
    {
        if(CultivateMethods.Active(owner) is not {Course:ArtCourse {Tradition:TradePractice trade}} method ||
            ArtCourse.Read(owner,method.id) is not {} page || page.House?.Ticket!=null ||
            !OpportunityWorld.Station(owner.Base,out var land,out _) || land.Id!=0)return false;
        double day=PracticeShares.Today(owner);
        int price=trade.Quote(page.House);
        return WayInsight.Near(owner,p=>!p.Base.hasTrait(ActorTraits.DepositOrder.id)&&trade.Wants(p,0,day,price))!=null &&
            ArtCourse.Act(owner,commit);
    }

    private static bool Estimate(ActorExtend owner,bool pay,bool price)
    {
        if(CultivateMethods.Active(owner) is not {Course:ArtCourse {Tradition:TradePractice}} method ||
           ArtCourse.Read(owner,method.id) is not {House:{ } stall})return false;
        Entity best=default;int largest=0;
        foreach(var item in owner.GetItems())
        {
            if(!StockFree(owner,item)||price&&!Matches(item,stall))continue;
            int value=TradeHouse.Worth(item);
            if(value<=largest)continue;
            best=item;largest=value;
        }
        if(best.IsNull)return false;
        if(!pay)return true;
        var lot=best.GetComponent<MaterialLot>();
        stall.Sample=lot.Batch;
        stall.Title=best.Name.value;
        stall.Quantity=lot.Units;
        stall.Dross=lot.Impurity;
        stall.Offer=price?largest:0;
        return true;
    }

    private static bool Matches(Entity item,TradeHouse shop) => item.TryGetComponent(out MaterialLot lot) &&
        shop.Sample==lot.Batch && lot.Units==shop.Quantity && Math.Abs(lot.Impurity-shop.Dross)<1e-6f;

    /// <summary>只对换双方在手的两件等价货，交割后原先报价作废。</summary>
    private static SpellEvent Barter(WorldSpellCast cast,Actor actor,Vector2 aim,string key)
    {
        var owner=actor.GetExtend();
        if(CultivateMethods.Active(owner) is not {} method ||
           ArtCourse.Read(owner,method.id)?.House is not {Offer:>0} house ||
           HeavenArts.Nearest(cast,actor,aim,key) is not { } friend || !friend.hasTrait(ActorTraits.KeepShop.id) ||
           friend.isFighting())return default;
        var other=friend.GetExtend();
        var stock=owner.GetItems().FirstOrDefault(i=>StockFree(owner,i)&&Matches(i,house));
        if(stock.IsNull||TradeHouse.Worth(stock)!=house.Offer)return default;
        var parcel=other.GetItems().FirstOrDefault(i=>StockFree(other,i)&&TradeHouse.Worth(i)==house.Offer);
        if(parcel.IsNull)return default;
        owner.ExtractSpecialItem(stock);other.ExtractSpecialItem(parcel);
        owner.AddSpecialItem(parcel);other.AddSpecialItem(stock);
        house.Sample=null;
        return new(K.Arrived,friend.current_position,friend.id,house.Offer,from:actor.current_position);
    }

    private static SpellEvent Tip(WorldSpellCast cast,Actor actor,Vector2 aim,string key)
    {
        if(actor.money<1||HeavenArts.Nearest(cast,actor,aim,key) is not { } guest || guest.money>=99999)return default;
        actor.spendMoney(1);guest.addMoney(1);
        return new(K.ResourceRestored,guest.current_position,guest.id,1,from:actor.current_position);
    }
}
