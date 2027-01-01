using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>按在役幡的原物查找，未受托的幡和已经失效的受益关系不能凑数。</summary>
    private static IEnumerable<Entity> Banners(ActorExtend owner)
    {
        if (!owner.HasComponent<ArtifactLoadoutState>()) yield break;
        foreach (var item in owner.GetOperatingArtifacts())
            if (item.TryGetComponent(out ItemShape shape) && shape.Type==ItemShapes.Banner &&
                Pledges.Ready(owner,item,out _)) yield return item;
    }

    /// <summary>需要对方或落脚地才能兑现的术，等实际触及才消耗原约。</summary>
    private static int AwaitVessel(ActorExtend owner,bool spend)
    {
        foreach (var _ in Banners(owner)) return 1;
        return 0;
    }

    /// <summary>一组阴箭借一道念，箭阵不复制魂体。出手时仍须能压服原魂。</summary>
    private static int PayVessel(ActorExtend owner,bool spend)
    {
        foreach (var item in Banners(owner))
        {
            if (!spend) return 1;
            if (!Pledges.Support(owner,item,out var pledge)) return 0;
            Pledges.Finish(owner,item,pledge,false);
            return 1;
        }
        return 0;
    }

    /// <summary>还原幡上实际记录的那一招，接受者、前主与已付供养均由原契检查。</summary>
    private static void Borrow(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var victim=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (cast.PresentAuthor is not { } actor || !victim.Alive || victim.Person==null) return;
        var owner=actor.GetExtend();
        foreach (var item in Banners(owner))
        {
            Pledges.Borrow(owner,item,victim.Person,item.GetComponent<SpellPledge>(),false);
            return;
        }
    }

    /// <summary>在阵眼及其四邻找一个真正可落脚的位置，不在墙内借用别处的身体。</summary>
    private static bool Manifest(SpellEffectContext effect,int ordinal,float duration)
    {
        var cast=(WorldSpellCast)effect.World;
        Vector2 centre=effect.Part.Step.Origin;
        for (int i=0;i<5;i++)
        {
            float angle=(i+ordinal)*2.399963f;
            Vector2 point=centre+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(i==0&&ordinal==0?0:1.35f);
            if (!cast.Allows(point) || !GroundCoverageV4.Clear(cast,centre,point,true)) continue;
            if (SummonAndPortalV4.Call(effect,Actors.GhostFire,point,duration,ordinal>0)) return true;
        }
        return false;
    }

    /// <summary>幽门只交还本次已付的一道魂影。没有第二份实物便没有第二位友军。</summary>
    private static void OpenGate(SpellEffectContext effect) => Manifest(effect,0,4.7f);

    /// <summary>同一拍先逐件核对和压服，再对成功落地的每一道旧念分别销账。</summary>
    private static void Host(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } actor || cast.Local==null && !SummonAndPortalV4.Free(actor)) return;
        var owner=actor.GetExtend();
        var held=new List<(Entity Item,SpellPledge Pledge)>();
        foreach (var item in Banners(owner))
        {
            if (!Pledges.Support(owner,item,out var pledge)) break;
            held.Add((item,pledge));
        }
        int count=0;
        foreach (var (item,pledge) in held)
        {
            if (!item.TryGetComponent(out SpellPledge current) || !current.Equals(pledge) ||
                !current.Allows(actor.id) || !Manifest(effect,count,4.2f+.45f*pledge.Uses)) continue;
            Pledges.Finish(owner,item,pledge,false);
            count++;
        }
    }
}
