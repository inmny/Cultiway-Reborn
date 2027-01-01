using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>滴管和析出的两件实物都跟随工序。未接到交付回执前只呈现工具。</summary>
internal static partial class Brushwork
{
    /// <summary>滴管、蒸馏器和断口可以沿一条曲线递出实物。曲线两头只各用一次。</summary>
    private static void Drop(InkLines l,Vector2 from,Vector2 to,Vector2 bend,float t,float r,in Pigment c,float a)
    {
        var p=Vector2.Lerp(from,to,t)+bend*(4*t*(1-t));
        var d=(to-from+bend*(4-8*t)).normalized;
        Facet(l,p-d*(r*1.82f),p+d*r,Vector2.Perpendicular(d)*.64f*r,c,a);
        Gloss(l,p,r,.83f,c,a);
    }

    /// <summary>露珠拖着离枝的叶柄，叶面先翻出背光，水滴内的反光仍留在上侧。</summary>
    internal static void DewPetiole(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var leaf=p.At-p.X*(1.16f*r);
        Trail(l,p,r*2.88f,.12f*r,c,a,.14f);
        for(int j=-1;j<=1;j+=2)
        {
            var tip=leaf-p.X*r*.51f+p.Y*(j*(.67f+.29f*Sin(9*p.Time+j)));
            Facet(l,leaf,tip,p.X*r*.37f,Pigment.Spirit,a,p.Behind);
        }
        Spine(l,leaf,p.At,Vector2.up*r*.27f,r*.14f,c,a,p.Behind);
        Gloss(l,p.At,r*.74f,.89f,c,a,p.Behind);
        l.Spot(p.At+p.X*.09f*r,r*.29f,c.Base,a*.74f,p.Behind,.61f);
    }

    /// <summary>一瓶旧液在左，白气沿冷凝弯管回落，另一瓶只在实作已成时接到清液。</summary>
    internal static void Alembic(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var old=p.At+Vector2.left*1.23f;var fresh=p.At+Vector2.right*1.06f;
        Vessel(l,old,.71f,1.54f,.57f,1-t,Pigment.Bronze,Pigment.Rock,a);
        Vessel(l,fresh,.59f,1.29f,.65f,Window(t,.48f,.89f),c,c,a);
        var src=old+Vector2.up*1.09f;var end=fresh+Vector2.up*1.34f;
        var bend=Vector2.up*1.04f;
        Strand(l,src,end,bend,.01f,p.Time,.16f,c.Mid,a);
        Strand(l,src+Vector2.up*.08f,end+Vector2.up*.08f,bend,0,p.Time,.051f,c.Core,a);
        if(t>0)
        {
            Drop(l,src,end,bend,Window(t,.03f,.61f),.15f,c,a);
            Drop(l,end,end-Vector2.up*.51f,default,Window(t,.59f,.89f),.16f,c,a*Window(t,.42f,.71f));
        }
    }

    /// <summary>母液裹着两条反绕的毒丝，先剥离再穿入真脉。没有挂住就不向外吐丝。</summary>
    internal static void PoisonTwist(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*.71f;
        Gloss(l,q,.37f,.94f,c,a);
        if(p.Section.sqrMagnitude<.001f)return;
        Vector2 end=q+p.Section,prev=q,prevOther=q;
        for(int j=1;j<=12;j++)
        {
            float u=j/12f;
            var y=p.Y*(.26f*Sin(16*u-11*t)*Sin(PI*u));
            var mid=q+p.Section*u;
            l.Line(prev,mid+y,.096f,c.Lit,a);
            l.Line(prevOther,mid-y,.107f,c.Base,a);
            prev=mid+y;prevOther=mid-y;
        }
        Drop(l,q,end,p.Y*.16f,Window(t,.06f,.59f),.22f,c,a);
        Glint(l,end,.34f*Sin(PI*t),.73f,c,a);
    }

    /// <summary>药杵在臼中压碎真材。药液从石嘴沿槽进入收料盏。</summary>
    internal static void HandMill(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var toe=p.At-Vector2.right*1.03f;
        Vessel(l,toe,.84f,1.03f,.96f,Window(t,.16f,.54f),Pigment.Rock,c,a);
        var q=toe+Vector2.up*(.93f+.32f*Cos(16*t));
        var top=q+Turn(Vector2.up,-.53f+.29f*Sin(14*t))*1.08f;
        Bone(l,q,top,.19f,Pigment.Rock,a);
        var receiver=p.At+Vector2.right*.69f;
        Vessel(l,receiver,.52f,.84f,.84f,Window(t,.51f,.94f),c,c,a);
        if(t>0)
            Drop(l,toe+new Vector2(.67f,.86f),receiver+Vector2.up*.47f,new(.11f,.12f),Window(t,.42f,.84f),.19f,c,a);
    }

    /// <summary>顺原晶斜脉下凿。剖开前只有一块，剖开后晶心与伴矿落在不同侧。</summary>
    internal static void CrystalCleft(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float split=Window(t,.34f,.74f);
        var q=p.At+Vector2.up*.76f;
        if(split<.97f)l.Picture(T.Crag,q,1.61f,0,a*(1-split));
        var n=new Vector2(.41f,.79f);
        l.Line(q-n,q+n,.117f,c.Core,a*(1-split));
        Needle(l,q+n*(.97f-1.72f*Window(t,.09f,.39f)),q+new Vector2(.93f,1.21f),.39f,c,a*(1-split));
        if(split<=0)return;
        var sep=new Vector2(split*.98f,-.31f*split);
        Facet(l,q-sep-n*.61f,q-sep+n*.83f,Vector2.right*.36f,c,a*split);
        l.Picture(T.Crag,q+sep,.91f,.14f*split,a*split);
        Glint(l,q-sep,.47f*split,.52f,c,a);
    }

    /// <summary>酸雾前端带一枚发亮液泡，身后破开的空泡露出地色。</summary>
    internal static void Pockmark(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,3.53f*r,.16f*r,c,a,.21f);
        for(int j=0;j<5;j++)
        {
            float u=Repeat(1.73f*p.Time+.23f*j,1);
            var q=p.At-p.X*r*(1.78f*u)+p.Y*(Sin(7*j)*.57f*u);
            l.Spot(q,.39f*r,c.Mid,a*(1-u)*.71f,p.Behind,.83f);
            Arc(l,q,Vector2.right*(.46f*r*u),Vector2.up*(.41f*r*u),3*j,6.1f-2*u,.079f,c,a*(1-u),p.Behind);
        }
        Gloss(l,p.At+p.X*r*.34f,.37f*r,.91f,c,a,p.Behind);
    }

    /// <summary>用过精炼药液才在病人身上逐滴化开，瓶中不先飞出一整道疗光。</summary>
    internal static void PureDrops(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+(p.ActionAge<0?Vector2.zero:p.Section);
        var at=q+new Vector2(-.73f,1.71f);
        var turn=Turn(Vector2.up,-2.31f*Window(t,.02f,.51f));
        l.Part(q.y-p.Ground);
        Flask(l,at,turn,.54f,p.Time,c,a);
        if(t<=0)return;
        for(int j=0;j<3;j++)
        {
            float u=Window(t,.19f+j*.137f,.59f+j*.137f);
            if(u>0&&u<1)Drop(l,at+turn*.73f,q+Vector2.up*.54f,Vector2.right*.12f,u,.17f,c,a);
        }
    }

    /// <summary>玉髓自地面沉积，外圈晶枝向阵心生长。真气抽取交给实际损失者的回执。</summary>
    internal static void GemSpring(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        int n=Clamp((int)p.Extrusion.x+1,2,6);
        var q=p.At+Vector2.up*.49f;
        for(int i=0;i<n;i++)
        {
            var d=Ray(i*2.4f);
            var root=p.At+d*r*.74f;
            var tip=root+Vector2.up*(.88f+.27f*Sin(3*i))-d*(.44f*t);
            l.Part(root.y-p.Ground);
            Facet(l,root,tip,Vector2.Perpendicular(d)*.34f,c,a);
            Drop(l,tip,q,Vector2.up*.64f,Window(t,.07f,.88f),.18f,c,a);
        }
        l.Part(0);
        Gloss(l,q,.31f+n*.047f,.83f,c,a);
    }

    /// <summary>一滴演变为澄镜，巨相从镜心立起，液面倒影仍在脚下。</summary>
    internal static void WaterMother(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*r*.76f;
        l.Part(.81f);
        if(p.Seed>=2)
            Vessel(l,q,r*1.27f,.79f,.96f,.93f,Pigment.Steel,c,a);
        var mid=q+Vector2.up*1.3f*r;
        if(p.Seed>=3)
            Arc(l,mid,Vector2.right*r*1.28f,Vector2.up*r*1.39f,.1f,6.13f,.18f,c,a);
        if(p.Seed==4)
        {
            Robe(l,mid-Vector2.up*r,p.X,1.89f*r,.17f*Sin(6*p.Time),.41f,c,a);
            Knot(l,mid+Vector2.up*r*.97f,r*.42f,p.Phase,c,a);
            l.Spot(p.At,1.44f*r,c.Base,.31f*a,true,.43f);
        }
        else Gloss(l,mid,r*.59f,.91f,c,a);
    }

    internal static void PittedIron(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var at=p.At+Vector2.up;
        for(int i=0;i<5;i++)
        {
            var q=at+Ray(2.41f*i)*(.41f*t);
            l.Spot(q,.18f,c.Edge,1-t);
            l.Spot(q+Vector2.up*.064f,.11f,c.Fleck,1-t);
        }
    }
}
