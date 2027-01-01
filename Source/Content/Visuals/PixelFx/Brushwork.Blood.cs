using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>形体按动作分件。只消费在场快照，不读取人物和地图。</summary>
internal static partial class Brushwork
{
    /// <summary>首端与末端之间的黏液，流颈周期性变细，凝珠沿同一曲线移动。</summary>
    private static void Vein(InkLines l,Vector2 from,Vector2 end,Vector2 sag,float r,float time,in Pigment c,float a)
    {
        var old=from;
        for(int i=1;i<=17;i++)
        {
            float f=i/17f;
            float bulge=Pow(.5f+.5f*Cos(14*f-time),3);
            var q=Vector2.Lerp(from,end,f)+sag*Sin(PI*f)*(1+.18f*Sin(f*10-time));
            float width=r*(.41f+.72f*bulge);
            l.Line(old,q,width+.1f,c.Edge,a);
            l.Line(old,q,width,c.Mid,a);
            if(bulge>.54f)l.Spot(q+Vector2.up*width*.21f,.24f*width,c.Lit,a);
            old=q;
        }
    }

    /// <summary>血液先聚成厚背，刃口凝实后仍拖着几滴没来得及收回的血。</summary>
    internal static void Clot(InkLines l,in InkPose p,in Pigment c)
    {
        var arc=new FrontArc(p);
        float a=p.Working;
        var last=arc.Point(0);var back=last;
        for(int i=1;i<=arc.Count;i++)
        {
            float f=i/(float)arc.Count;
            float mass=Sin(PI*f)*Min(arc.Radius*.53f,.83f+.16f*Sin(p.Time*19));
            var outer=arc.Point(f);
            var inner=arc.Point(f,-mass);
            l.Face(last,outer,back,c.Base,a);
            l.Face(back,outer,inner,c.Base,a);
            l.Line(last,outer,.21f,c.Mid,a);
            l.Line(last,outer,.078f,c.Core,a);
            if(i%5==2)
            {
                float t=Repeat(2*p.Time+f,1);
                var drip=inner-arc.Normal(f)*mass*t-Vector2.up*(.45f*t*t);
                l.Line(inner,drip,.13f,c.Base,a*(1-t));
                l.Picture(T.RedPearl,drip,.35f,0,a*(1-t));
            }
            last=outer;back=inner;
        }
    }

    /// <summary>中空的倒刺箭。真实速度引导后面的液态尾羽。</summary>
    internal static void Barb(InkLines l,in InkPose p,in Pigment c)
    {
        float r=Clamp(p.Scale,.46f,1.45f),a=p.Working;
        var tip=p.At+p.X*r;
        var basePoint=p.At-p.X*r;
        var n=p.Y.normalized;
        for(int i=-1;i<=1;i+=2)
        {
            var barb=basePoint+n*(r*i*.64f);
            l.Face(tip,p.At-p.X*(.29f*r),barb,i>0?"#e92833":"#5f0e20",a);
            l.Line(tip,barb,.09f,"#ffb983",a);
            Vein(l,barb-p.X*r,barb,n*(i*.24f*r),.24f,p.Time*16,Blood,a*.78f);
        }
        l.Picture(T.RedPearl,p.At,.69f*r,0,a);
    }

    /// <summary>宽袖从肩上垂下，衣摆和腰带在人物身后错开。</summary>
    internal static void Mantle(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?p.Phase:1,r=p.Scale;
        var shoulder=p.At+Vector2.up*1.04f;
        for(int j=-4;j<=4;j++)
        {
            float f=j*.25f;
            var root=shoulder+Vector2.right*(f*.5f);
            var end=root+new Vector2(f*.51f-.34f*p.X.x+.11f*Sin(p.Time*8+j),-1.18f+.23f*Cos(j*2+p.Time*6))*t*r;
            l.Between(T.BloodPetal,root,end,r*.54f,p.Working,rear:Abs(j)<3);
            l.Line(root,end,.094f,j%2==0?c.Base:c.Lit,p.Working*.81f,Abs(j)<3);
        }
        Vein(l,shoulder-Vector2.right*.44f,shoulder+Vector2.right*.44f,Vector2.down*.48f,.19f,p.Time*9,c,p.Working);
    }

    /// <summary>从胸口到四肢的两级分脉。搏动逐渐加快。</summary>
    internal static void Incense(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time*(10+9*p.Phase+2*p.Tension),a=p.Working;
        var q=p.At+Vector2.up*.72f;
        for(int i=0;i<6;i++)
        {
            var n=Ray(i*PI/3+.21f);
            var end=q+n*.67f;
            l.Line(q,end,.13f,c.Edge,a);
            l.Line(q,end,.077f,c.Lit,a);
            var peak=end+Turn(n,.65f)*.24f+Vector2.up*(.44f+.26f*Sin(t+i));
            l.Between(T.FireQuill,end,peak,.28f,a);
        }
        l.Spot(q,.24f+.1f*Sin(t),c.Core,a);
    }

    /// <summary>血遁沿脚下真实轨迹散成一束血珠，再向新脚点靠拢。</summary>
    internal static void Mist(InkLines l,in InkPose p,in Pigment c)
    {
        float scatter=p.ActionAge<0?p.Phase:Sin(PI*p.Phase);
        var root=p.At+Vector2.up*.53f;
        for(int i=0;i<13;i++)
        {
            var d=Ray(i*2.4f+p.Time*4)*(.51f+.19f*(i%4));
            var tip=root+(d-p.X*(i*.13f))*scatter;
            l.Line(tip,tip+p.X*.26f,.12f,c.Mid,p.Working,true);
            l.Picture(T.RedPearl,tip,.27f+.086f*(i%4),i,p.Working,i%3==0);
        }
    }

    /// <summary>收取必须有实收。只接触时留下短促的采血针。</summary>
    internal static void Drain(InkLines l,in InkPose p,in Pigment c)
    {
        var from=p.At+Vector2.up*.65f;
        var tip=from+p.Section;
        float a=p.Working;
        l.Between(T.BloodPetal,from-p.X*.32f,from+p.X*.52f,.38f,a);
        if(p.Section.sqrMagnitude<.01f)return;
        if(p.Extrusion.y<=0){l.Line(from,tip,.075f,c.Lit,a*.55f);return;}
        for(int i=0;i<3;i++)
        {
            float t=Window(p.Phase,.29f+.079f*i,.82f+.08f*i);
            var start=Vector2.Lerp(tip,from,t);
            Vein(l,start,from,(Vector2.down*.58f+p.Y*(i-1)*.76f)*(1-t),.21f,p.Time*27,c,a);
            l.Picture(T.RedPearl,start,.43f,0,a);
        }
    }

    /// <summary>根须沿真实热区伸出，随落拍逐层揭开花萼。</summary>
    internal static void RootedBloom(InkLines l,in InkPose p,in Pigment c)
    {
        float open=Clamp01((p.Extrusion.x+p.Phase)/4),a=p.Working;
        for(int i=0;i<7;i++)
        {
            var n=Ray(i*2.4f);
            Strand(l,p.At,p.At+n*p.Scale,Vector2.Perpendicular(n)*.38f,.12f,p.Time*3,.14f,Blood.Base,a,true);
        }
        for(int j=0;j<2;j++)
        for(int i=0;i<7;i++)
        {
            var n=Ray((i+j*.5f)*2*PI/7+.14f*Sin(p.Time*4));
            var root=p.At+Vector2.up*.38f;
            var q=root+n*open*p.Scale*(.65f-.24f*j)+Vector2.up*(.81f+j*.34f-open*.64f);
            l.Part(n.y*open);
            l.Between(T.BloodPetal,root,q,.73f+.35f*open,a,n.y*open,n.y>0);
        }
        l.Picture(T.RedPearl,p.At+Vector2.up*.73f,.52f,0,a);
    }

    /// <summary>按凝血、血浆、鲜血、薄边逐级提亮。</summary>
    internal static readonly Pigment Blood=new("#430f27","#7c1227","#ce1931","#ff6853","#ffe2b0","#ff9f74");
}
