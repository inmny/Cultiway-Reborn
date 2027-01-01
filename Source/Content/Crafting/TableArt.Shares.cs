using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Crafting;

internal sealed partial class TableArt
{
    /// <summary>从原件取一份入术。过期、借来、未酿到能饮时均不可取，开坛后按开坛的年份计算。</summary>
    internal static int Portion(ActorExtend hand,CultivateMethodAsset method,bool pay,bool drink=false)
    {
        if (method.Course is not ArtCourse {Tradition:TableArt table} ||
            ArtCourse.Read(hand,method.id) is not { } note || !OpportunityWorld.Station(hand.Base,out _,out _))return 0;
        var item=Find(hand,method.id);
        if (item.IsNull || !Free(item))return 0;
        var dish=item.GetComponent<Serving>();
        double now=Today(hand.Base);
        if(!dish.Valid||table.Recipe.Maturity>0 && (dish.Open?dish.Opened:now)-dish.Made<table.Recipe.Maturity)return 0;
        float value=table.Recipe.Strength(dish,now);
        if(value<=0)return 0;
        int enough=dish.Left;
        if(!pay)return enough;
        table.Divide(hand,hand,item,ref dish,note,now);
        if(drink&&table.Recipe.Maturity>0)
        {
            // 酒龄提升酒劲。用当地剩余日数计算醉意，不给每个人挂逐帧系统。
            note.TipsyUntil=Math.Max(now,note.TipsyUntil)+Math.Min(4,1+value);
            if(note.TipsyUntil-now>=7&&!hand.Base.isLying())DuskLullCast.TrySleep(hand.Base);
        }
        return enough;
    }

    internal static double Wine(ActorExtend person)
    {
        var diary=ArtCourse.Read(person,CultivateMethods.VintageWay.id);
        return diary==null?0:Math.Max(0,diary.TipsyUntil-Today(person.Base));
    }

    /// <summary>施术和设宴的最后一份都只删一次原物。余量随物交接，宾客与经手人分开。</summary>
    private void Divide(ActorExtend owner,ActorExtend guest,Friflo.Engine.ECS.Entity item,ref Serving dish,ArtStudy page,double today)
    {
        var person=guest.Base;
        if (!dish.Open) { dish.Open=true;dish.Opened=today; }
        dish.Next=today+2;
        dish.LastGuest=person.id;
        dish.Left--;
        page.Reviewed++;
        if(guest!=owner)page.Effective++;
        page.Subject=person.getName();
        page.Next=page.Days+2;
        HistoryFacts.Item(person,item,"Consume");
        if(guest!=owner)ActorChronicle.Add(person,"ReceiveTable",item.Name.value,person:owner.Base);
        if(dish.Left==0)item.DeleteEntity();
        else item.GetComponent<Serving>()=dish;
    }
    /// <summary>与商席共用同一盘菜和受领规则。开席只邀同场且愿意同食的有缺者，每人一份。</summary>
    internal static bool Offer(ActorExtend owner,CultivateMethodAsset method,bool feast,bool commit,
        Action<UnityEngine.Vector2,UnityEngine.Vector2?> delivered=null)
    {
        if (method.Course is not ArtCourse {Tradition:TableArt table} ||
            ArtCourse.Read(owner,method.id) is not { } page || !OpportunityWorld.Station(owner.Base,out _,out _))return false;
        var item=Find(owner,method.id);
        if(item.IsNull||!Free(item)||table.Recipe.Strength(item.GetComponent<Serving>(),Today(owner.Base))<=0)return false;
        if(!feast||!commit)return table.Serve(owner,page,item,false,commit,delivered:delivered);
        var served=new System.Collections.Generic.HashSet<long>();
        for(int i=0;i<5 && !item.IsNull;i++)
            if(!table.Serve(owner,page,item,false,true,previous:i,served:served,delivered:delivered))break;
        if(served.Count>1)page.Feasts++;
        return served.Count>0;
    }
}
