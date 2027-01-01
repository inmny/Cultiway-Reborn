using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>活动部件的顶面、立面和地影分别按本拍受力取样。</summary>
internal static partial class Brushwork
{
    /// <summary>受力点附近垂直折断的一道短芒。</summary>
    internal static void PinStrike(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-t;
        var eye=p.At+Vector2.up*.83f;
        var d=Turn(p.X,.63f);
        l.Line(eye-d*t,eye+d*.79f,.12f*a,c.Core,a);
        Glint(l,eye,.7f*a,.31f,c,a);
    }

    /// <summary>受击处的水向受力方向翻卷，脚点仍落在地面。</summary>
    internal static void CrestFoam(InkLines l,in InkPose p,in Pigment c)
    {
        var d=Push(p);var n=Vector2.Perpendicular(d);
        float t=p.Phase;
        for(int j=-2;j<=2;j++)
        {
            var b=p.At+t*(d*(.71f+.28f*Cos(j))+n*j*.38f);
            var up=Vector2.up*(Sin(PI*t)*(.84f+.21f*j));
            Spine(l,b,b+up,d*.21f,.123f,c,1-t);
            l.Spot(b+up*1.23f,.077f,c.Core,1-t);
        }
    }

    /// <summary>护甲碎片沿甲缝斜飞。只供实有破防或状态变化调用。</summary>
    internal static void BurstPlate(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<5;i++)
        {
            float t=p.Phase;
            var d=Ray(i*2.38f);
            var root=p.At+d*(1.28f*t)+Vector2.up*(.48f+.79f*Sin(PI*t));
            Facet(l,root,root+Turn(d,t*5)*.46f,Vector2.Perpendicular(d)*.16f,c,1-t);
        }
    }

    /// <summary>沿觌面的一道血焰。</summary>
    internal static void Wick(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int i=-1;i<=1;i++)
        {
            var foot=p.At+p.Y*(i*.27f);
            var tip=foot-p.X*(t*.4f)+Vector2.up*(.33f+(.76f+.27f*Cos(i))*Sin(PI*t));
            Spine(l,foot,tip,p.Y*(Sin(i+t*8)*.18f),.17f,Pigment.Flame,1-t);
        }
    }

    /// <summary>贴地滑尘与抬离地面的碎片各读实际推力。</summary>
    internal static void GroundScud(InkLines l,in InkPose p,in Pigment c)
    {
        var d=Push(p);float t=p.Phase;
        for(int i=-2;i<=2;i++)
        {
            var at=p.At+d*(t*(.83f+.51f*Cos(i*2)))+Vector2.Perpendicular(d)*(i*t*.31f);
            l.Spot(at,.13f+.19f*t,i==0?c.Base:Pigment.Rock.Lit,(1-t)*.74f,true,.61f);
        }
    }

    /// <summary>一段叶脉沿着被切断的一边翻飞。</summary>
    internal static void FrayedLeaf(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var root=p.At+p.Y*(p.Phase*j)+Vector2.up*(.21f+.86f*Sin(p.Phase*PI));
            Facet(l,root,root+Turn(p.X,p.Phase*j*5)*.44f,p.Y*.123f,c,1-p.Phase);
        }
    }

    /// <summary>实际拦截的刃口火星，从相交处反弹。</summary>
    internal static void Clang(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var centre=p.At+Vector2.up*Max(.53f,p.Extrusion.y*.63f);
        for(int i=0;i<5;i++)
        {
            var d=Turn(-p.X,i*.62f-1.24f);
            var end=centre+d*(1.01f*Sqrt(t))+Vector2.up*(.43f-t)*t;
            l.Line(end,end-d*(.48f*(1-t)),.078f,Pigment.Bronze.Lit,1-t);
        }
        Glint(l,centre,1.23f*(1-t),.57f,c,1-t);
    }
}
