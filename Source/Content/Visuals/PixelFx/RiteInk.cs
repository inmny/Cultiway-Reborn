using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>四卷借用实际行迹，而非在终点重复摆放大图。所有采样都在已冻结的画稿内完成。</summary>
internal static partial class RiteInk
{
    private static readonly Pigment Red=new("#3c142e","#871932","#c32a4c","#ff7680","#ffe0ad","#db4137");
    private static readonly Pigment Cold=new("#0b2135","#254659","#378e94","#53e6d6","#ceffed","#87dac9");

    /// <summary>飘带、血线与束魂索共用弧长。走过的路不够时只展到手边。</summary>
    private static void Tail(InkLines l,in InkPose p,in Pigment c,int strands,bool links=false)
    {
        if (p.Path==null) return;
        float r=p.Scale;
        int n=l.Detail<.43f?7:14;
        for(int s=0;s<strands;s++)
        {
            var prev=p.At;
            for(int i=1;i<=n;i++)
            {
                float f=i/(float)n;
                var mid=InkPose.Project(p.Path.Behind(f*r*2.64f,out float rest));
                if(rest>.06f)break;
                var pt=mid+p.Y*((.16f+f*.41f)*Sin(s*2.1f+6*f-11*p.Time+p.Seed));
                float w=r*(.22f-.16f*f);
                float a=p.Working*(1-f*.61f);
                if(links)l.Between(T.JadeKnot,prev,pt,w*1.84f,a,rear:p.Behind);
                else
                {
                    l.Line(prev,pt,w*1.63f,c.Base,a,p.Behind);
                    l.Line(prev+Vector2.up*w*.3f,pt+Vector2.up*w*.3f,w*.65f,c.Lit,a,p.Behind);
                }
                prev=pt;
            }
        }
    }

    internal static void Artery(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Red,3);
        float r=p.Scale;
        float flare=.75f+.18f*Sin(p.Time*13);
        l.Between(T.BloodPetal,p.At-p.X*r,p.At+p.X*r*.96f,r*flare,p.Working,rear:p.Behind);
        l.Picture(T.RedPearl,p.At,r*.63f,.2f,p.Working,p.Behind);
        l.Spot(p.At+p.X*r*.54f,r*.14f,Red.Core,p.Working,p.Behind);
    }

    internal static void Sickle(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Red,1);
        float r=p.Scale;
        var last=p.At-p.Y;
        for(int j=1;j<=9;j++)
        {
            float f=j/9f;
            var point=p.At+p.Y*(2*f-1)+p.X*(r*.72f*Sin(PI*f));
            l.Line(last,point,r*.23f,Red.Base,p.Working,p.Behind);
            l.Line(last,point,r*.095f,Red.Lit,p.Working,p.Behind);
            last=point;
        }
        l.Picture(T.RedPearl,p.At,r*.44f,0,p.Working,p.Behind);
    }

    internal static void Thread(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Red,2);
        l.Picture(T.RedPearl,p.At,p.Scale*.84f,0,p.Working,p.Behind);
    }

    internal static void Wisp(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Cold,3);
        float r=p.Scale;
        var crown=p.At+Vector2.up*.23f*r;
        l.Picture(T.Pale,crown,r*.93f,.18f*Sin(p.Time*6),p.Working,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            var wrist=p.At+p.Y*j*(.65f+.19f*Cos(p.Time*8+j));
            l.Between(T.EchoRobe,wrist-p.X*r*.88f,wrist,r*.38f*j,p.Working,rear:p.Behind);
        }
    }

    internal static void Lantern(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Cold,1);
        l.Picture(T.Lamp,p.At,p.Scale*.89f,.18f*Sin(8*p.Time),p.Working,p.Behind);
        l.Spot(p.At+Vector2.up*.36f*p.Scale,p.Scale*.18f,Cold.Lit,p.Working,p.Behind);
    }

    internal static void Chain(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Cold,1,true);
        l.Picture(T.JadeKnot,p.At,p.Scale,7*p.Time,p.Working,p.Behind);
    }

    /// <summary>掌骨、指骨、钩爪先后内扣，指节从掌心伸向实际接触截面。</summary>
    internal static void Claw(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,gather=SmoothStep(.03f,.89f,p.Phase);
        l.Between(T.Ivory,p.At-p.X*r*.88f,p.At,r*.94f,p.Working,rear:p.Behind);
        for(int j=-2;j<=2;j++)
        {
            float s=j*.39f;
            var root=p.At+p.Y*(s*.4f)-p.X*r*.25f;
            var knuckle=p.At+p.Y*s+p.X*(r*(.48f-.22f*s*s));
            var tip=knuckle+p.X*(.42f*r)-p.Y*(s*gather*.48f);
            l.Between(T.Marrow,root,knuckle,r*.246f,p.Working,rear:p.Behind);
            l.Between(T.Marrow,knuckle,tip,r*.17f,p.Working,rear:p.Behind);
        }
    }

    internal static void Spear(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Cold,1);
        float r=p.Scale;
        for(int i=0;i<3;i++)
        {
            var a=p.At+p.X*(r*(i*.87f-1.38f));
            l.Between(T.Marrow,a,a+p.X*r*1.09f,r*(.45f+.07f*i),p.Working,rear:p.Behind);
        }
        l.Picture(T.Skull,p.At-p.X*r*.41f,r*.78f,.06f*Sin(9*p.Time),p.Working,p.Behind);
    }

    internal static void Verdict(InkLines l,in InkPose p,in Pigment c)
    {
        l.Picture(T.Writ,p.At,p.Scale*.77f,.25f*Sin(10*p.Time),p.Working,p.Behind);
        l.Picture(T.Skull,p.At+Vector2.up*p.Scale*.28f,p.Scale*.59f,0,p.Working,p.Behind);
    }

    /// <summary>鞘翅先开，薄翼交替拍动。群中小蛊只保留背甲与翼。</summary>
    private static void Beetle(InkLines l,Vector2 at,Vector2 dir,float r,float t,float a,bool rear,bool full)
    {
        var side=Vector2.Perpendicular(dir);
        for(int s=-1;s<=1;s+=2)
        {
            float flap=Cos(25*t+s*.21f);
            var outer=at+r*(side*s*(.67f+.34f*flap)-dir*.16f+Vector2.up*.16f*Sin(t*25));
            l.Between(T.VeinWing,at,outer,r*s*.48f,a*.91f,rear:rear||outer.y>at.y);
            if(!full)continue;
            for(int j=-1;j<=1;j++)
            {
                var joint=at+side*r*s*.3f+dir*r*j*.24f;
                l.Line(joint,joint+side*r*s*.23f+dir*r*(.15f*Sin(t*14+j)),r*.074f,"#2b1d36",a,rear);
            }
        }
        l.Between(T.Carapace,at-dir*r*.59f,at+dir*r*.61f,r*.63f,a,rear:rear);
    }

    internal static void Wasp(InkLines l,in InkPose p,in Pigment c) =>
        Beetle(l,p.At,p.X,p.Scale,p.Time+p.Seed*.31f,p.Working,p.Behind,true);

    internal static void Borer(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,c,2);
        Beetle(l,p.At,p.X,p.Scale*.9f,p.Time,p.Working,p.Behind,true);
        l.Between(T.Needle,p.At,p.At+p.X*p.Scale,p.Scale*.18f,p.Working,rear:p.Behind);
    }

    internal static void Moth(InkLines l,in InkPose p,in Pigment c) => FlightInk.Moth(l,p,c);
}
