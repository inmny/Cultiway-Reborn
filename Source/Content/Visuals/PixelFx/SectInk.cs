using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>只读本拍的锋向、实际行迹和阵眼。离体飘带不参与命中。</summary>
internal static partial class SectInk
{
    /// <summary>沿走过的路径退回，飞得还不够远时缩短尾迹。</summary>
    private static void Wake(InkLines l,in InkPose p,in Pigment c,float length,float width,int trails=1)
    {
        if (p.Path == null) return;
        float r=p.Scale;
        for (int j=0;j<trails;j++)
        {
            Vector2 last=p.At;
            for (int n=1;n<=8;n++)
            {
                float f=n*.125f;
                var at=InkPose.Project(p.Path.Behind(f*length*r,out float remains));
                if (remains>.04f) break;
                float wobble=Sin(17*p.Time-7*f+j*2.1f);
                var pos=at+p.Y*(f*wobble*(trails==1?.17f:.54f));
                l.Line(last,pos,r*width*(1.05f-f),j==0?c.Lit:c.Mid,p.Working*(1-f*.85f),p.Behind);
                last=pos;
            }
        }
    }

    internal static void JadeBlade(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float lift=p.ActionAge<0?1-SmoothStep(0,1,p.Phase):0;
        var dir=(p.X+Vector2.up*(lift*1.5f+.096f*Sin(8*p.Time+p.Seed))).normalized;
        var pommel=p.At-dir*r*1.36f;
        var tip=p.At+dir*r*1.49f;
        Wake(l,p,Pigment.Jade,2.5f,.17f);
        l.Between(T.LongEdge,pommel,tip,r*(.81f+.16f*Cos(p.Time*12)),a,rear:p.Behind);
        l.Line(pommel,pommel-p.X*r*.62f+p.Y*(Sin(p.Time*13)*.32f),r*.12f,"#df4645",a,p.Behind);
        l.Spot(tip,r*.092f,c.Core,a,p.Behind);
    }

    /// <summary>刀身先横收，再由背脊领刃。前方亮弧按实际横截面弯曲。</summary>
    internal static void Crescent(InkLines l,in InkPose p,in Pigment c) => Cut(l,p,c,true);
    internal static void Draw(InkLines l,in InkPose p,in Pigment c) => Cut(l,p,c,false);
    private static void Cut(InkLines l,in InkPose p,in Pigment c,bool broad)
    {
        float r=p.Scale,a=p.Working;
        float angle=p.ActionAge<0?-1.41f*p.Phase:SmoothStep(-1.38f,.28f,p.Phase*3.7f);
        var axis=p.X*Cos(angle)+p.Y.normalized*Sin(angle);
        Wake(l,p,Pigment.Flame,2.1f,.21f,2);
        if (broad && p.ActionAge>=0)
        {
            Vector2 previous=default;
            for (int j=-6;j<=6;j++)
            {
                float u=j/6f;
                var next=p.At+p.Y*u+p.X*(r*(.44f-u*u*.76f));
                if (j>-6)
                {
                    l.Line(previous,next,r*.21f,c.Base,a*.82f,p.Behind);
                    l.Line(previous,next,r*.09f,c.Lit,a,p.Behind);
                }
                previous=next;
            }
        }
        l.Between(T.Sabre,p.At-axis*r,p.At+axis*r*.93f,r*.86f,a,rear:p.Behind);
    }

    /// <summary>腕、护袖和四枚指节先后咬合，重心随出拳前移。</summary>
    internal static void Knuckle(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float bend=p.ActionAge<0?.55f*(1-p.Phase):-.16f*Sin(PI*p.Phase);
        var wrist=p.At-p.X*r*.54f+p.Y*bend;
        l.Between(T.CloudCuff,wrist-p.X*r*.68f,wrist,r*1.02f,a,rear:p.Behind);
        l.Between(T.Gauntlet,wrist,p.At+p.X*r*.53f,r*1.34f,a,rear:p.Behind);
        for(int i=0;i<4;i++)
        {
            float y=(i-1.5f)*.31f;
            var root=p.At+p.Y*y;
            var tip=root+p.X*(r*(.84f-y*y-.18f*bend));
            l.Between(T.ScalePlate,root,tip,r*.38f,a,rear:p.Behind);
        }
        l.Between(T.Gauntlet,wrist-p.Y*.4f,p.At-p.Y*.54f+p.X*r*.24f,r*.53f,a,rear:p.Behind);
    }

    internal static void Eye(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,2.48f,.095f,3);
        float r=p.Scale,open=.24f+.76f*Abs(Sin(6*p.Time+.53f));
        l.Spot(p.At,r*.86f,c.Edge,p.Working,p.Behind,.57f*open);
        l.Spot(p.At,r*.69f,c.Core,p.Working,p.Behind,.49f*open);
        l.Spot(p.At+p.X*r*.21f,r*.26f,c.Base,p.Working,p.Behind,open);
        l.Spot(p.At+Vector2.up*r*.12f,r*.091f,c.Lit,p.Working,p.Behind);
    }

    internal static void Filament(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,2.56f,.11f,3);
        l.Picture(T.JadeKnot,p.At,p.Scale*1.2f,p.Time*5,p.Working,p.Behind);
    }

    internal static void Heart(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,2.45f,.18f);
        l.Spot(p.At,p.Scale*.63f,c.Base,p.Working,p.Behind);
        l.Picture(T.GoldCore,p.At,p.Scale*.84f,p.Time*4,p.Working,p.Behind);
        l.Line(p.At-p.X*p.Scale,p.At+p.X*p.Scale,.084f,c.Core,p.Working,p.Behind);
    }

    internal static void Butterfly(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time*16+p.Seed,flap=Cos(t);
        Wake(l,p,c,2.6f,.09f,2);
        for (int s=-1;s<=1;s+=2)
        {
            Vector2 tip=p.At+p.Y*(s*(.58f+.42f*flap))+Vector2.up*(r*.4f*Sin(t));
            l.Between(T.GlassWing,p.At-p.X*r*.34f,tip+p.X*r*.5f,r*s*.84f,p.Working,rear:p.Behind || tip.y>p.At.y);
        }
        l.Between(T.SilkBody,p.At-p.X*r*.63f,p.At+p.X*r*.59f,r*.28f,p.Working,rear:p.Behind);
    }

    internal static void Seal(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale*(.91f+.09f*Sin(PI*p.Phase));
        l.Picture(T.JadeSeal,p.At,r*1.37f,.26f*Sin(6*p.Time)*(1-p.Phase),p.Working,p.Behind);
        var tassel=p.At+Vector2.up*r*.33f;
        for(int j=1;j<6;j++)
        {
            Vector2 next=tassel-p.X*r*.25f+p.Y*(.11f*Sin(12*p.Time-j));
            l.Line(tassel,next,r*.089f,"#ce4131",p.Working,p.Behind);
            tassel=next;
        }
    }

    internal static void Comet(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        Wake(l,p,c,2.7f,.32f,3);
        l.Picture(T.StarCore,p.At,r*1.37f,p.Time*4+p.Seed,p.Working,p.Behind);
        for (int i=0;i<3;i++)
        {
            float angle=p.Time*5+2.0944f*i;
            var pos=p.At+p.Y*(Sin(angle)*.87f)+p.X*(Cos(angle)*.69f*r);
            l.Spot(pos,r*.096f,c.Core,p.Working,p.Behind||pos.y>p.At.y);
        }
    }
}
