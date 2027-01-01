using System;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.YaoBeasts;

public static partial class YaoBloodlineService
{
    /// <summary>初代只判一次。在天然物种和允许的真身中择取。已有家谱优先，读旧档不重掷。</summary>
    internal static void Awaken(ActorExtend actor)
    {
        if(!actor.TryGetComponent(out YaoBody body)||!body.TryGetActiveForm(out var form))return;
        if(!actor.TryGetComponent(out YaoGenome genome))
        {
            uint seed=FortuneSample.Mix(World.world.map_stats.life_dna,actor.Base.id,251);
            genome=new YaoGenome {Version=1,Seed=(int)(seed&0x7fffffff)};
            foreach(var blood in YaoBloodlines.All)
            {
                if(Array.IndexOf(blood.AllowedBodyPlanIds,form.BodyPlanId)<0)continue;
                foreach(var origin in blood.Founders)
                {
                    if(origin.Species!=actor.Base.asset.id || seed%100>=origin.Chance)continue;
                    genome.PrimaryBloodlineId=blood.Id;
                    genome.PrimaryPurity=.52f+.004f*((seed>>9)%110);
                    break;
                }
                if(genome.PrimaryBloodlineId!=null)break;
            }
            genome.EnsureLoci();
            foreach(var part in form.Organs)
            {
                int i=ResolveLocusIndex(part.SlotId);
                if(i<0)continue;
                ref var inherited=ref genome.Loci[i];
                if(inherited.DominantOrganId==null)
                {
                    inherited.DominantOrganId=part.OrganId;
                    inherited.DominantWeight=.6f;
                }
                else if(inherited.RecessiveOrganId==null)
                {
                    inherited.RecessiveOrganId=part.OrganId;
                    inherited.RecessiveWeight=.32f;
                }
            }
            actor.E.AddComponent(genome);
        }
        ExpressAtAwakening(actor,ref genome);
    }

    /// <summary>血脉只能提出器官，身体编排仍要核对容量、必备器官、等级与形态。不能挤走已炼成的器官。</summary>
    private static bool Express(ActorExtend owner,string key,int rank,YaoOrganOrigin origin)
    {
        if(string.IsNullOrEmpty(key) || !owner.TryGetComponent(out YaoBody body) ||
           !body.TryGetForm(YaoFormIds.TrueForm,out var form))return false;
        var organ=Libraries.Manager.CreatureOrganLibrary.get(key);
        if(organ?.SlotRequirements is not {Length:>0})return false;
        string slot=organ.SlotRequirements[0].SlotId;
        foreach(var held in form.Organs)
            if(held.OrganId==key)return false;
        int pick=0;
        foreach(string node in organ.RankIds)
        {
            int level=Libraries.Manager.CreatureOrganRankLibrary.get(node)?.Rank??0;
            if(level>0 && (pick==0 || level>pick&&level<=rank || pick>rank&&level<pick))pick=level;
        }
        if(pick==0)return false;
        if(YaoFormPlanService.TryAddOrgan(owner,form.FormId,slot,key,pick,origin))return true;
        if(origin!=YaoOrganOrigin.BloodlineExpressed || slot!=YaoContent.Slots.Surface)return false;
        foreach(var current in form.Organs)
            if(current.SlotId==slot)
                return current.Origin==YaoOrganOrigin.Innate && current.Rank==1 &&
                    YaoFormPlanService.TryReplaceOrgan(owner,form.FormId,slot,key,pick,origin);
        return false;
    }

    /// <summary>潜血不直接授术。确已长出该血脉的一件特征器官时，才可与主脉并用。</summary>
    internal static bool Available(ActorExtend owner,YaoBloodlineAsset line)
    {
        if(line==null || !owner.TryGetComponent(out YaoGenome genes))return false;
        if(genes.PrimaryBloodlineId==line.Id&&genes.PrimaryPurity>0)return true;
        if(genes.HiddenBloodlineId!=line.Id||genes.HiddenPurity<=0||
           !owner.TryGetComponent(out YaoBody body)||!body.TryGetForm(YaoFormIds.TrueForm,out var form))return false;
        foreach(var organ in form.Organs)
            if(Array.IndexOf(line.HiddenAllelePool,organ.OrganId)>=0 &&
               Semantics.OrganMaterial.Damage(owner.Base,organ.SlotId,organ.OrganId)==0)return true;
        return false;
    }
}
