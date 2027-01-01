using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    private static Vector2 Rim(in InkPose p,float angle,float r=1) =>
        p.At+new Vector2(Cos(angle),.76f*Sin(angle))*(p.Scale*r);

    private static void Ring(InkLines l,in InkPose p,in Pigment c,float radius,float alpha)
    {
        var last=Rim(p,0,radius);
        for(int i=1;i<=16;i++)
        {
            var next=Rim(p,i*PI/8,radius);
            l.Line(last,next,.047f*p.Scale,c.Lit,p.Working*alpha,true);
            last=next;
        }
    }

    internal static void SwordFall(InkLines l,in InkPose p,in Pigment c)
    {
        Ring(l,p,c,.87f,.42f);
        float length=Min(2.73f,p.Scale*.94f);
        for(int i=0;i<8;i++)
        {
            float t=p.ActionAge<0 ? 0 : SmoothStep(0,1,p.Phase*1.94f-i*.115f);
            var at=Rim(p,i*PI/4+p.Seed,.84f);
            var point=at+Vector2.up*(length*.61f*(1-t*t));
            l.Spot(at,p.Scale*.11f,c.Edge,p.Working*.55f,true,.4f);
            var lean=(at-p.At).normalized*(length*.29f);
            l.Between(T.LongEdge,point+Vector2.up*length+lean,point,length*.31f,
                p.Working,at.y-point.y,at.y>p.At.y);
        }
    }

    internal static void Rend(InkLines l,in InkPose p,in Pigment c)
    {
        float w=p.ActionAge<0 ? .03f:.03f+.28f*Sin(p.Phase*PI);
        for(int s=-1;s<=1;s+=2)
        {
            var prev=p.At-p.X*p.Scale;
            for (int i=1;i<=12;i++)
            {
                float f=i/6f-1;
                var pos=p.At+p.X*(f*p.Scale)+p.Y*(s*w*(1-f*f)+.058f*Sin(i*8+p.Seed));
                l.Line(prev,pos,p.Scale*.14f,c.Edge,p.Working,true);
                l.Line(prev,pos,p.Scale*.052f,c.Lit,p.Working,true);
                if (i%2==0) l.Picture(T.Shale,pos+p.Y*(s*w),.21f*p.Scale,s*p.Phase,p.Working,true);
                prev=pos;
            }
        }
    }

    internal static void Quake(InkLines l,in InkPose p,in Pigment c)
    {
        Ring(l,p,c,.42f+.56f*p.Phase,1-p.Phase*.75f);
        for(int i=0;i<7;i++)
        {
            var rock=Rim(p,i*.8976f+p.Seed,.65f+.25f*p.Phase);
            l.Picture(T.Shale,rock+Vector2.up*p.Scale*(.3f*Sin(PI*p.Phase)),p.Scale*.23f,
                p.Phase*2+i,p.Working,rock.y>p.At.y);
        }
    }

    /// <summary>肩甲、面甲、两腕沿不同节拍起落，落脚处的震纹按本拍实际半径展开。</summary>
    internal static void Colossus(InkLines l,in InkPose p,in Pigment c)
    {
        Quake(l,p,c);
        float r=p.Scale,breath=SmoothStep(0,1,p.Time*3)*p.Working;
        var waist=p.At+Vector2.up*(r*(.24f+.42f*breath));
        var chest=waist+Vector2.up*(.46f*r*breath);
        l.Between(T.Lamellar,waist-Vector2.up*r*.47f,chest+Vector2.up*r*.1f,r*.94f,breath,rear:true);
        for(int s=-1;s<=1;s+=2)
        {
            float fall=Pow(Max(0,Sin(PI*p.Phase)),2)*(.68f+.32f*s*Cos(p.Extrusion.x*PI));
            var shoulder=chest+Vector2.right*s*r*.42f;
            var fist=shoulder+new Vector2((.34f-.18f*fall)*s,-.14f-1.01f*fall)*r;
            var elbow=shoulder+new Vector2(.32f*s,-.35f-.2f*fall)*r;
            l.Between(T.ScalePlate,shoulder,elbow,r*.32f,breath,rear:true);
            l.Between(T.CloudCuff,elbow,fist,r*.31f,breath,rear:true);
            l.Picture(T.Gauntlet,shoulder,r*.47f,s*.21f,breath,true);
            l.Picture(T.Gauntlet,fist,r*(.4f+.15f*fall),-s*.36f,breath,fall<.73f);
            if(fall>.7f) l.Spot(fist-Vector2.up*.16f*r,r*.33f,c.Lit,(fall-.7f)*breath,true,.28f);
        }
        l.Picture(T.Visor,chest+Vector2.up*.24f*r,r*.56f,.037f*Sin(p.Time*6),breath,true);
    }

    internal static void Hands(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        Ring(l,p,c,.86f,.48f);
        for(int i=0;i<6;i++)
        {
            float t=p.Time*2.3f+i*PI/3;
            var at=Rim(p,t,.71f);
            float open=SmoothStep(0,1,p.Time*4-i*.13f)*p.Working;
            HandInk.Hold(l,c,at,r*.31f*open,Cos(t)>0?1:-1,p.Phase);
            l.Picture(T.HawkEye,at+Vector2.up*r*.11f,r*.23f,0,open,Sin(t)>0);
        }
    }

    internal static void Pulses(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<3;i++)
        {
            float t=Repeat(p.Phase+i*.33333f,1);
            Ring(l,p,c,t,1-t);
        }
        l.Picture(T.BronzeFinial,p.At,p.Scale*.35f,.21f*Sin(p.Time*8),p.Working);
    }

    internal static void Mirrors(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        l.Spot(p.At,r*.87f,c.Base,.31f*p.Working,true,.68f);
        Ring(l,p,c,.82f,.47f);
        for(int i=0;i<4;i++)
        {
            float t=p.Time*1.46f+i*PI*.5f;
            var at=Rim(p,t,.72f);
            float turn=Sin(t*2)*.11f;
            l.Picture(T.EchoRobe,at-Vector2.up*.12f*r,-r*.27f,-turn,p.Working*.24f,true);
            l.Picture(T.EchoRobe,at+Vector2.up*.19f*r,r*.36f,turn,p.Working*(.48f+.33f*Cos(t)),Sin(t)>0);
        }
        l.Picture(T.DreamPetal,p.At+Vector2.up*(r*.17f*Sin(p.Time*3)),.42f*r,p.Time,p.Working);
    }

    internal static readonly InkPattern Mist=ThreadInk.Eddy(T.DreamPetal,4,-2.7f,.39f);
    internal static readonly InkPattern Orbit=ThreadInk.Eddy(T.StarCore,5,2.4f,.34f);

    internal static void Rampart(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,unit=Min(r*.23f,1.31f);
        for(int i=0;i<4;i++)
        {
            var pos=Rim(p,i*.5f*PI);
            var edge=Rim(p,(i+1)*.5f*PI);
            float t=SmoothStep(0,1,(p.Extrusion.x-i-1+p.Phase)*2);
            l.Spot(pos,unit*.52f,c.Edge,.54f*p.Working,true,.45f);
            if(t<=0) continue;
            for(int j=0;j<6;j++)
            {
                var a=Vector2.Lerp(pos,edge,j/6f*t);
                var b=Vector2.Lerp(pos,edge,(j+1)/6f*t);
                l.Between(T.ScalePlate,a,b,unit*.23f,p.Working,rear:true);
                l.Line(a,b,.043f,c.Lit,p.Working,true);
            }
            var top=pos+Vector2.up*unit*1.24f*t;
            l.Between(T.Pillar,pos,top,unit*.52f,p.Working,rear:pos.y>p.At.y);
            l.Picture(T.Eave,top,unit*1.33f,0,p.Working*t,pos.y>p.At.y,pos.y-top.y);
        }
        l.Picture(T.JadeSeal,p.At+Vector2.up*unit*(1.34f-p.Phase),unit*1.53f,.1f*Sin(p.Time*4),p.Working);
    }

    internal static void Flags(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<4;i++)
        {
            var foot=Rim(p,i*.5f*PI,.79f);
            var top=foot+Vector2.up*(.84f*p.Scale);
            l.Line(foot,top,.084f,c.Base,p.Working,foot.y>p.At.y);
            var tip=top+new Vector2(.42f,.08f*Sin(p.Time*9+i))*p.Scale;
            l.Between(T.Writ,top,tip,.27f*p.Scale,p.Working,rear:foot.y>p.At.y);
        }
    }

    internal static void Shower(InkLines l,in InkPose p,in Pigment c)
    {
        Ring(l,p,c,.9f,.33f);
        for(int j=0;j<5;j++)
        {
            float t=p.ActionAge<0 ? 0:Clamp01(1.6f*p.Phase-j*.13f);
            var at=Rim(p,2.4f*j+p.Extrusion.x,.18f+.16f*j);
            var top=at+new Vector2(-.35f,1.12f)*p.Scale*(1-t*t);
            l.Spot(at,p.Scale*.13f,c.Mid,p.Working*.53f,true,.52f);
            l.Line(top,top+new Vector2(-.11f,.37f)*p.Scale,.09f*p.Scale,c.Lit,p.Working*.7f,true);
            l.Picture(T.StarCore,top,.32f*p.Scale,t*2+j,p.Working,at.y>p.At.y,at.y-top.y);
        }
    }
}
