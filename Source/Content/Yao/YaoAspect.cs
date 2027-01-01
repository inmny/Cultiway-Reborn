using System;
using Cultiway.Content.Components;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.YaoBeasts;

/// <summary>神通向器官、真身或已表达的血脉问价。读同一处伤损，失去支点后不能再发起新的一击。</summary>
internal sealed class YaoAspect
{
    private readonly Func<YaoOrganRecord,bool> part;
    private readonly Func<YaoBloodlineAsset> lineage;

    private YaoAspect(Func<YaoOrganRecord,bool> filter)=>part=filter;
    private YaoAspect(Func<YaoBloodlineAsset> source)=>lineage=source;

    internal static readonly YaoAspect
        Claws=new(o=>OrganMaterial.For(o.OrganId).Shape==ItemShapes.Claw),
        Fangs=new(o=>OrganMaterial.For(o.OrganId).Shape==ItemShapes.Tooth),
        Wings=new(o=>OrganMaterial.For(o.OrganId).Shape==ItemShapes.Wing),
        Scales=new(o=>OrganMaterial.For(o.OrganId).Shape==ItemShapes.Shell),
        Tail=new(o=>o.SlotId==YaoContent.Slots.Tail),
        Horns=new(o=>OrganMaterial.For(o.OrganId).Shape==ItemShapes.Horn),
        Flood=new(()=>YaoBloodlines.Jiaolong),
        Fox=new(()=>YaoBloodlines.MoonFox),
        Crow=new(()=>YaoBloodlines.GoldenCrow);

    /// <summary>主血只影响入门倾向。能否表达、器官是否完好仍须按身体复查。</summary>
    internal bool Primary(ActorExtend owner)=>lineage!=null&&owner.TryGetComponent(out YaoGenome genes)&&
        genes.PrimaryPurity>0&&genes.PrimaryBloodlineId==lineage().Id;

    private static readonly YaoAspect[] lineages=[Flood,Fox,Crow];

    /// <summary>只为已进入近景的人分辨主相。按主血、未折的器官等级与显眼程度选取，兼修不改身体记录。</summary>
    internal static YaoAspect Visible(ActorExtend owner)
    {
        if(!owner.TryGetComponent(out YaoBody body) || !body.TryGetActiveForm(out var form))return null;
        foreach(var candidate in lineages)
            if(candidate.Primary(owner))return candidate;
        if(form.Kind==YaoFormKind.HumanForm&&body.TryGetForm(YaoFormIds.TrueForm,out var source))form=source;
        YaoAspect chosen=null;
        int best=0;
        foreach(var organ in form.Organs)
        {
            int weight=organ.Rank*8;
            for(int j=0;j<displayOrder.Length;j++)
            {
                var kind=displayOrder[j];
                if(!kind.part(organ))continue;
                int score=weight-j;
                if(score>best&&OrganMaterial.Damage(owner.Base,organ.SlotId,organ.OrganId)==0)
                {
                    best=score;
                    chosen=kind;
                }
                break;
            }
        }
        return chosen;
    }

    private static readonly YaoAspect[] displayOrder=[Wings,Horns,Tail,Claws,Fangs,Scales];

    private bool Locate(ActorExtend owner,bool intact,out YaoOrganRecord found,out bool manifest)
    {
        found=default;manifest=false;
        if(!owner.TryGetComponent(out YaoBody body)||!body.TryGetActiveForm(out var form))return false;
        if(lineage!=null)return YaoBloodlineService.Available(owner,lineage());
        if(Read(owner,form,intact,out found))return true;
        if(form.Kind!=YaoFormKind.HumanForm||owner.GetCultisys<Yao>().CurrLevel<4||
           !body.TryGetForm(YaoFormIds.TrueForm,out var origin))return false;
        manifest=true;
        return Read(owner,origin,intact,out found);
    }

    private bool Read(ActorExtend owner,YaoFormRecord form,bool intact,out YaoOrganRecord found)
    {
        found=default;
        if(form.Organs==null)return false;
        foreach(var organ in form.Organs)
            if(organ.Rank>found.Rank&&part(organ)&&
                (!intact||OrganMaterial.Damage(owner.Base,organ.SlotId,organ.OrganId)==0))found=organ;
        return found.Rank>0;
    }

    internal bool Known(ActorExtend owner)=>Locate(owner,false,out _,out _);

    /// <summary>出手后的支点存续只看身体。已付过的化形体力不再作第二次门槛。</summary>
    internal bool Present(ActorExtend owner)=>Locate(owner,true,out _,out _) && owner.GetCultisys<Yao>().BodyStability>=20;

    /// <summary>化形借真身的部分要另出体力。脱鳞、断尾走正常再生流程，不能借一次变化接回伤处。</summary>
    internal int Draw(ActorExtend owner,bool pay,bool shed)
    {
        if(!Locate(owner,true,out var organ,out bool project)||owner.GetCultisys<Yao>().BodyStability<20)return 0;
        if(project && owner.Base.data.stamina<4)return 0;
        if(pay)
        {
            if(shed&&!OrganMaterial.Shed(owner,organ,4))return 0;
            if(project)owner.Base.data.stamina-=4;
        }
        return Math.Max(1,organ.Rank);
    }
}
