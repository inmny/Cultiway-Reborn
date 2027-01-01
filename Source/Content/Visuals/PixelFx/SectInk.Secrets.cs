using UnityEngine;
using static UnityEngine.Mathf;
using T=Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    internal static readonly InkPattern HexStep=ThreadInk.Eddy(T.RedLot,3,4.8f,.23f);
    internal static readonly InkPattern SplitShell=ThreadInk.Flight(T.Tortoise,3,2.17f);
    internal static readonly InkPattern AnchorPin=ThreadInk.Flight(T.Plumb,3,1.45f);
    internal static readonly InkPattern RockPin=ThreadInk.Court(T.Crag,4,.53f,2.76f);
    internal static readonly InkPattern StellarRay=ThreadInk.Flight(T.StarCore,5,2.89f,true);
    internal static readonly InkPattern StarTrace=ThreadInk.Eddy(T.StarCore,4,-3.1f,.18f);
    internal static readonly InkPattern FallingStar=ThreadInk.Court(T.StarCore,3,.61f,-4.3f,true);

    internal static void CoinToss(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Bronze,1.73f,.13f);
        for(int j=0;j<3;j++)
        {
            float t=p.Time*7+j*PI*2/3;
            var at=Rim(p,t,.46f)+Vector2.up*(.47f*p.Scale*Abs(Cos(.5f*t)));
            l.Part(at.y-p.At.y);
            l.Picture(T.Coin,at,p.Scale*(.37f+.43f*Abs(Sin(t*2))),t,p.Working,p.Behind);
        }
    }

    /// <summary>卦线分实虚，河图黑白点沿四处卦座展开。受击缺角从原阵读取。</summary>
    internal static void RiverPlan(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        for(int j=0;j<4;j++)
        {
            if(j>=p.Extrusion.x || (p.Contents&1<<j)!=0)continue;
            var seat=Node(p,j);
            var inwards=p.At-seat;
            var along=Vector2.Perpendicular(inwards)*.29f;
            l.Part(seat.y-p.At.y);
            l.Spot(seat,.15f*s,"#222439",a*.52f,true,.6f);
            l.Picture(T.Tortoise,seat,.36f*s,.15f*Sin(t*2-j),a);
            for(int i=0;i<3;i++)
            {
                var mid=seat+inwards*(.27f+.112f*i);
                float seam=((j+1+i*2)&2)>0?.23f:0;
                for(int k=-1;k<=1;k+=2)
                    l.Line(mid+along*(k*seam),mid+along*k,.052f*s,i==1?"#fcbd51":"#fffbc8",a,true);
            }
            for(int n=0;n<=j+1;n++)
            {
                var pos=seat+inwards*.7f+along*((n-.5f*(j+1))*.38f);
                l.Spot(pos,.039f*s,j%2==0?"#fff9cc":"#242439",a,true,.81f);
            }
        }
        l.Part(-.03f*s);
        l.Picture(T.RedLot,p.At+Vector2.up*(.26f+.03f*Cos(t*3))*s,s*.22f,.21f*Cos(t*2),a);
    }

    internal static void Lode(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Jade,2.23f,.14f,2);
        float a=p.Working,s=p.Scale;
        l.Picture(T.NorthPlate,p.At,1.29f*s,.21f*Sin(p.Time*4),a,p.Behind);
        l.Between(T.Needle,p.At-p.X*.49f*s,p.At+p.X*.56f*s,s*.12f,a,rear:p.Behind);
    }

    /// <summary>由分金钉向内垒出岩脊，露出的脉纹分段追上石皮。</summary>
    internal static void Strata(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        for(int i=0;i<4;i++)
        {
            if(i>=p.Extrusion.x || (p.Contents&1<<i)!=0)continue;
            var seat=Node(p,i);
            var old=seat;
            for(int j=1;j<=6;j++)
            {
                float rise=Clamp01((t-.15f*i-j*.061f)*3);
                var next=Vector2.Lerp(seat,p.At,j*.136f)+Vector2.Perpendicular(p.At-seat)*(.09f*Sin(j*4+i));
                l.Part(next.y-p.At.y);
                l.Picture(T.Crag,next,s*(.33f-.015f*j),.18f*Cos(j),rise*a);
                l.Line(old,next,.039f*s,"#71f0c9",a*rise);
                old=next;
            }
            l.Part(seat.y-p.At.y);
            l.Picture(T.Plumb,seat+Vector2.up*(.14f+.25f*(1-Clamp01(t*3-i*.48f)))*s,.25f*s,.12f*Sin(i*3),a);
        }
        l.Part(-.19f*s);
        l.Picture(T.NorthPlate,p.At,.47f*s,.15f*Sin(t),a);
    }

    /// <summary>倾斜的浑仪沿三条不同的轨道运转。星点过近端抬高，穿远端变暗。</summary>
    internal static void CelestialSphere(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        int segments=l.Detail>.45f?26:14;
        l.Spot(p.At,s*.79f,"#2b2363",a*.41f,true,.7f);
        for(int j=0;j<3;j++)
        {
            float tilt=j*PI/3+t*.23f;
            var x=new Vector2(Cos(tilt),Sin(tilt)*.86f)*s*.92f;
            var y=new Vector2(-Sin(tilt),Cos(tilt)*.83f)*s*.36f;
            var last=p.At+x;
            for(int k=1;k<=segments;k++)
            {
                float r=k*PI*2/segments;
                bool rear=Sin(r)>0;
                var at=p.At+x*Cos(r)+y*Sin(r);
                l.Part(Sin(r)*.24f*s);
                l.Line(last,at,s*.018f,j==0?"#ffcf7a":"#91e3ff",a*(rear?.5f:.91f),rear);
                last=at;
            }
            for(int k=0;k<4;k++)
            {
                float r=k*PI/2+t*(1.41f+j*.26f)+j*.84f;
                var at=p.At+x*Cos(r)+y*Sin(r);
                l.Part(Sin(r)*.24f*s);
                l.Picture(T.StarCore,at,s*(.143f-.05f*Sin(r)),t*2,a,Sin(r)>0);
            }
        }
        l.Part(-.08f*s);
        l.Picture(T.StarCore,p.At,s*(.37f+.057f*Cos(t*4)),t,a);
    }
}
