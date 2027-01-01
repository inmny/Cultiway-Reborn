using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>没有实体剑柄的弧刃。两尖沿撞击横截面收细，内侧淡痕滞后。</summary>
    internal static void WaveBlade(InkLines l, in InkPose p, in Pigment c)
    {
        Wake(l,p,c,2.15f,.09f);
        var last = p.At-p.Y-p.X*(p.Scale*.48f);
        for(int i=1;i<=12;i++)
        {
            float x = i/6f-1, f = 1-x*x;
            var q = p.At+p.Y*x+p.X*(p.Scale*(f-.48f));
            l.Line(last,q,p.Scale*(.09f+.36f*f),c.Base,p.Working,p.Behind);
            var bevel = p.X*(f*.12f*p.Scale);
            l.Line(last+bevel,q+bevel,p.Scale*(.04f+.17f*f),c.Core,p.Working,p.Behind);
            l.Line(last-p.X*.17f,q-p.X*.17f,.054f*p.Scale,c.Lit,p.Working*.65f,p.Behind);
            last = q;
        }
    }

    /// <summary>剑光贴着人物脚下，云尾顺行进方向落后。</summary>
    internal static void SwordBoard(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At-Vector2.up*.08f;
        l.Between(T.LongEdge,root-p.X*p.Scale,root+p.X*p.Scale*1.22f,.55f*p.Scale,p.Working,rear:true);
        for(int i=0;i<5;i++)
        {
            float f=Repeat(p.Time*2.6f+i*.21f,1);
            var point=root-p.X*p.Scale*(.41f+f*1.42f)+p.Y*(.23f*Sin(i)*f);
            l.Spot(point,.19f*p.Scale,c.Lit,p.Working*(1-f),true,.48f);
        }
    }

    /// <summary>剑牢四面按实落拍数竖起。每支剑都有独立根部，剑尖向内倾斜。</summary>
    internal static void Palisade(InkLines l,in InkPose p,in Pigment c)
    {
        for(int k=0;k<4;k++)
        {
            if ((p.Contents & (1<<k))!=0) continue;
            float azimuth=(k+.5f)*PI*.5f;
            var axis=new Vector2(Cos(azimuth),Sin(azimuth));
            var cross=Vector2.Perpendicular(axis);
            float edge= k<p.Extrusion.x ? p.Extrusion.y : 1;
            float height = k<p.Extrusion.x ? 1 : k==p.Extrusion.x ? p.Phase*.6f : .07f;
            for(int j=-1;j<=1;j++)
            {
                var site=(axis*edge+cross*j*.36f)*p.Scale;
                var at=p.At+site;
                var tip=at+(Vector2.up*.92f-axis*.21f)*Min(3,p.Scale)*height;
                l.Spot(at,p.Scale*.10f,c.Mid,p.Working,true,.41f);
                l.Between(T.LongEdge,at,tip,Min(.81f,.196f*p.Scale),p.Working,at.y-tip.y,site.y>0);
            }
        }
    }

    /// <summary>剑穗拖在飞剑后，实轨经过的每节先后绷直。</summary>
    internal static void FlyingCord(InkLines l,in InkPose p,in Pigment c)
    {
        JadeBlade(l,p,c);
        if(p.Path==null)return;
        var last=p.At;
        for(int k=1;k<=7;k++)
        {
            var q=InkPose.Project(p.Path.Behind(k*p.Scale*.34f,out var gap));
            if(gap>.03f)break;
            l.Between(T.JadeKnot,q,last,p.Scale*.23f,p.Working,rear:p.Behind);
            last=q;
        }
    }

    /// <summary>残剑高低翻飞，断面露出余火。</summary>
    internal static void Broken(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Flame,2.38f,.25f,2);
        float t=p.Time*6+p.Seed;
        var at=p.At-p.X*p.Scale*.61f;
        l.Between(T.RuinEdge,at,p.At+p.X*p.Scale,p.Scale*(.32f+.45f*Abs(Sin(t))),p.Working,rear:p.Behind);
        l.Spot(at,.18f*p.Scale,Pigment.Flame.Core,p.Working,p.Behind);
    }

    /// <summary>断流刀口上下两折，先截住横势，再向两端退潮。</summary>
    internal static void Cleft(InkLines l,in InkPose p,in Pigment c)
    {
        var dir=p.Y.normalized;
        for(int j=-1;j<=1;j+=2)
        {
            var prev=p.At;
            for(int k=1;k<=9;k++)
            {
                float f=k/9f;
                var q=p.At+p.X*(j*f*p.Scale)+dir*(.08f*p.Scale*Sin(k*2.34f+j));
                l.Line(prev,q,p.Scale*.17f,c.Edge,p.Working,true);
                l.Line(prev,q,p.Scale*.04f,c.Lit,p.Working,true);
                var top=q+Vector2.up*(p.Scale*.45f*Sin(PI*Repeat(f*.63f-p.Phase,1)));
                l.Between(T.Sabre,q,top,p.Scale*.19f*j,p.Working,q.y-top.y,q.y>p.At.y);
                prev=q;
            }
        }
    }

    /// <summary>拳裹碎岩，裂隙中的泥砂逐层剥落。</summary>
    internal static void ShaleFist(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        for(int j=0;j<6;j++)
        {
            float a=j*PI/3+p.Time*2.4f;
            var q=Rim(p,a,.77f);
            l.Picture(T.Shale,q-p.X*(.38f*r),.61f*r,a,p.Working,Sin(a)>0);
        }
        l.Picture(T.Crag,p.At,r*1.59f,Sin(p.Time*4)*.21f,p.Working,p.Behind);
        l.Picture(T.Gauntlet,p.At+p.X*(r*.45f),r*1.06f,Atan2(p.X.y,p.X.x)-PI/2,p.Working,p.Behind);
    }

    /// <summary>依次睁开的瞳孔朝阵心扫视。</summary>
    internal static void Torch(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<6;j++)
        {
            float a=j*PI/3+p.Time;
            var q=Rim(p,a,.81f);
            float reach=Repeat(p.Time*.93f+j*.167f,1);
            l.Line(q,Vector2.Lerp(q,p.At,reach),.024f*p.Scale,c.Core,p.Working*(1-reach),true);
            l.Picture(T.HawkEye,q,p.Scale*(.17f+.22f*Sin(PI*reach)),.21f*Sin(a),p.Working,Sin(a)>0);
        }
    }

    /// <summary>掌根居后，指尖向前展指。</summary>
    internal static void OpenPalm(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,2.28f,.15f,3);
        var heel=p.At-p.X*p.Scale*.56f;
        l.Between(T.CloudCuff,heel-p.X*p.Scale*.61f,heel,p.Scale*.83f,p.Working,rear:p.Behind);
        l.Spot(p.At,p.Scale*.51f,c.Mid,p.Working,p.Behind);
        for(int j=-2;j<=2;j++)
        {
            var q=p.At+p.Y*(j*.16f);
            var end=q+p.X*(p.Scale*(1.12f-.15f*Abs(j)))+p.Y*j*(.08f+.18f*p.Phase);
            l.Line(q,end,.16f*p.Scale,c.Lit,p.Working,p.Behind);
            l.Spot(end,.085f*p.Scale,c.Core,p.Working,p.Behind);
        }
    }

    /// <summary>念针由眼底发出，瞬间收为一线。</summary>
    internal static void Glint(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,2.62f,.22f);
        l.Between(T.Needle,p.At-p.X*p.Scale,p.At+p.X*p.Scale,p.Scale*.52f,p.Working,rear:p.Behind);
        l.Picture(T.HawkEye,p.At,p.Scale*(1.12f-.65f*p.Phase),0,p.Working,p.Behind);
    }

    /// <summary>淡翼与旋花遮住眼前的来路。</summary>
    internal static void Eyelid(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,1.95f,.21f,2);
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Y*(j*(.56f+.37f*Cos(p.Time*13)));
            l.Between(T.GlassWing,p.At,q-p.X*p.Scale*.47f,p.Scale*.78f*j,p.Working,p.At.y-q.y,p.Behind);
        }
        l.Picture(T.DreamPetal,p.At,p.Scale*.94f,p.Time*3,p.Working,p.Behind);
    }

    /// <summary>层纱随风回卷。五障逐向出现，重叠处露出阵心。</summary>
    internal static readonly InkPattern Veils=ThreadInk.Eddy(T.Silk,3,1.86f,.67f);
    internal static readonly InkPattern Petals=ThreadInk.Court(T.DreamPetal,5,.7f,-.65f,true);

    /// <summary>战旗在枪头后抖开。</summary>
    internal static void Standard(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,2.4f,.17f);
        var q=p.At-p.X*p.Scale;
        l.Line(q,p.At+p.X*p.Scale,.13f*p.Scale,c.Lit,p.Working,p.Behind);
        l.Between(T.Writ,q+p.Y*(.65f+.23f*Sin(p.Time*15)),p.At+p.X*p.Scale*.46f,p.Scale*.78f,p.Working,rear:p.Behind);
        l.Picture(T.JadeSeal,p.At+p.X*p.Scale*.72f,p.Scale*.42f,0,p.Working,p.Behind);
    }

    /// <summary>两翼军阵以阵心为界分列，从枪脚向上投影。</summary>
    internal static void Phalanx(InkLines l,in InkPose p,in Pigment c)
    {
        for(int side=-1;side<=1;side+=2)
        for(int j=-2;j<=2;j++)
        {
            var foot=p.At+p.X*(j*.287f*p.Scale)+p.Y*side*(.21f+.47f*p.Phase);
            var top=foot+Vector2.up*(.61f*p.Scale)+p.Y*(side*.24f);
            l.Between(T.LongEdge,foot,top,.21f*p.Scale,p.Working,foot.y-top.y,foot.y>p.At.y);
            l.Picture(T.Lamellar,foot,.35f*p.Scale,-.12f*side,p.Working,foot.y>p.At.y);
        }
    }

    /// <summary>星辉穿透云影，星核的两翼在转折处张开。</summary>
    internal static void Streak(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,2.64f,.21f);
        l.Picture(T.StarCore,p.At,p.Scale*1.3f,p.Time*4.2f,p.Working,p.Behind);
        l.Line(p.At-p.Y,p.At+p.Y,p.Scale*.09f,c.Core,p.Working,p.Behind);
        l.Line(p.At-p.X*p.Scale*1.34f,p.At+p.X*p.Scale*1.34f,p.Scale*.12f,c.Lit,p.Working,p.Behind);
    }

    /// <summary>星火外壳有厚度，三缕热尾朝飞行反向散开。</summary>
    internal static void Bolide(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Flame,2.5f,.26f,3);
        l.Picture(T.Obsidian,p.At,1.49f*p.Scale,p.Time*2.68f,p.Working,p.Behind);
        l.Picture(T.StarCore,p.At+Vector2.up*.18f*p.Scale,.84f*p.Scale,-p.Time*4,p.Working,p.Behind);
    }
}
