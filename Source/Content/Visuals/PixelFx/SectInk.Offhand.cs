using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using T=Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>灵征压在肩背外侧，人物起手时收，发力时沿同一身法送出。</summary>
    internal static InkPattern Spurs(PixelImage token)=>(InkLines l,in InkPose p,in Pigment c)=>
    {
        float s=p.Scale,t=p.Time;
        for(int k=-1;k<=1;k+=2)
        {
            var stem=p.At+new Vector2(k*(.61f+.094f*Sin(t*2.34f)+.11f*p.Flow.Drive),.53f+.16f*Cos(2*t+k))*s;
            var end=stem+new Vector2(k*(.24f+.084f*Sin(t*2+k)),.47f+.146f*p.Flow.Gather)*s+p.Flow.Follow*.27f;
            l.Between(token,stem,end,s*.36f*k,.96f,rear:true);
            l.Spot(end,.064f*s,c.Lit,.93f,true);
        }
    };

    private static Vector2 TotemRoot(in InkPose p) => p.At+Vector2.up*(p.Scale*
        (1.28f+.081f*Sin(2.18f*p.Time)+.12f*p.Flow.Rise))+p.Flow.Train*.38f;

    internal static void FeralHands(InkLines l,in InkPose p,in Pigment c)
    {
        var root=TotemRoot(p);
        for(int i=-1;i<=1;i+=2)
            Grasp(l,root+new Vector2(i*.7f,.05f)*p.Scale,new Vector2(i*.64f,-1),p.Scale*.86f,
                .19f+.25f*Sin(3*p.Time)+p.Flow.Gather,.89f,true,3);
    }
    internal static void FeralTeeth(InkLines l,in InkPose p,in Pigment c)
    {
        var root=TotemRoot(p);
        l.Picture(T.Hunt,root,.94f*p.Scale,.08f*Sin(3*p.Time),.87f,true);
        for(int i=-1;i<=1;i+=2)
        {
            var at=root+new Vector2(.34f*i,-.19f)*p.Scale;
            l.Between(T.ToothRoot,at,at+new Vector2(i*(.17f+.23f*p.Flow.Drive),-.62f)*p.Scale,.27f*p.Scale,.95f,rear:true);
        }
    }

    internal static void FeralWings(InkLines l,in InkPose p,in Pigment c)
    {
        var root=TotemRoot(p);
        for(int k=-1;k<=1;k+=2)FanWing(l,root,k,p.Scale*1.11f,p.Time*3.4f+p.Flow.Drive,.83f,false);
    }
    internal static void FeralHorns(InkLines l,in InkPose p,in Pigment c)
    {
        var root=TotemRoot(p);
        for(int k=-1;k<=1;k+=2)
        {
            var at=root+new Vector2(.19f*k,-.22f)*p.Scale;
            var tip=root+new Vector2(k*(.66f+.091f*Cos(p.Time*2)),.73f)*p.Scale;
            BendingHorn(l,at,tip,p.Scale*.43f,k,.89f);
            l.Spot(tip,p.Scale*.082f,c.Core,.78f);
        }
    }

    internal static void FeralShield(InkLines l,in InkPose p,in Pigment c)
    {
        var root=TotemRoot(p);
        for(int j=0;j<3;j++)
        for(int k=j-2;k<=2-j;k++)
            l.Picture(T.Plate,root+new Vector2(k*.34f,.34f*j-.077f*k*k)*p.Scale,.54f*p.Scale,
                .17f*k+.1f*Sin(3*p.Time-j),.92f,true);
    }
    internal static void FeralTail(InkLines l,in InkPose p,in Pigment c)
    {
        var last=p.At;
        for(int i=1;i<=8;i++)
        {
            float f=i/8f;
            var at=p.At+new Vector2((.64f+.44f*f)*Cos(f*3-1.1f+.57f*Sin(2*p.Time-f*4)),1.78f*f)*p.Scale
                +p.Flow.Train*f;
            Vertebra(l,last,at,p.Scale*(.34f-.17f*f),.88f,i==8,true);
            last=at;
        }
    }
    internal static void FeralDragon(InkLines l,in InkPose p,in Pigment c)
    {
        FeralHorns(l,p,c);
        var root=TotemRoot(p);
        l.Picture(T.DragonBrow,root,p.Scale*1.09f,.086f*Sin(2*p.Time),.92f,true);
    }
    internal static void FeralFox(InkLines l,in InkPose p,in Pigment c)
    {
        var root=TotemRoot(p);
        for(int j=-2;j<=2;j++)
        {
            float t=j*.65f+.19f*Cos(3*p.Time-j);
            l.Between(T.MoonFur,root,root+new Vector2(Sin(t),Cos(t))*p.Scale,.48f*p.Scale,.9f,rear:true);
        }
        l.Picture(T.MoonEar,root,.91f*p.Scale,.1f*Sin(2*p.Time),.92f,true);
    }
    internal static void FeralCrow(InkLines l,in InkPose p,in Pigment c)
    {
        var root=TotemRoot(p);
        l.Spot(root,.58f*p.Scale,c.Lit,.77f,true);
        for(int k=-1;k<=1;k+=2)FanWing(l,root,k,p.Scale*1.06f,p.Time*4.19f+p.Flow.Gather,.91f,true);
        l.Picture(T.DawnCrow,root,.74f*p.Scale,.067f*Sin(3*p.Time),.98f,true);
    }
}
