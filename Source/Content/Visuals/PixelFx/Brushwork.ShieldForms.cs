using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>盾缘和握点从同一个朝向、同一个时刻投影，盾前与脚下的余光不改变实际保护范围。</summary>
internal static partial class Brushwork
{
    /// <summary>盾的平面取原有持物矩阵。侧身时只剩一道窄边，不把盾面强转向镜头。</summary>
    private static void RimLight(InkLines l,in Held h,float start,float length,float width,
        in Pigment c,float a)
    {
        if(h.Left.sqrMagnitude+h.High.sqrMagnitude<.001f)return;
        Arc(l,h.Tip,h.Left,h.High,start,length,width,c,a,h.Back,true);
        var pin=h.Tip+h.Left*Cos(start)+h.High*Sin(start);
        l.Spot(pin,.103f*h.R,c.Core,a,h.Back);
    }

    /// <summary>沉肩立盾时亮边自上往下压，卸力后回到下沿。</summary>
    internal static void SetShield(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float set=h.Raise*h.Drop;
        RimLight(l,h,1.57f-PI*set,PI*set*2,.127f,c,h.A);
        if(!h.Reflection)
        {
            var toe=h.Ground+h.Front*.21f;
            var span=h.Across*.53f;
            l.Line(toe-span,toe+span,.19f,c.Edge,h.A,true);
            l.Line(toe-span*.73f,toe+span*.73f,.081f,c.Lit,h.A,true);
        }
    }

    /// <summary>盾脐向前撞，正面的同心环随推势挤紧。</summary>
    internal static void BucklerRam(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        for(int j=0;j<2;j++)
        {
            float r=.31f+.26f*j-.11f*h.Speed;
            Arc(l,h.Tip,h.Left*r,h.High*r,h.Time*7,5.97f,.079f,c,h.A,h.Back);
        }
        Glint(l,h.Tip,.19f+.29f*h.Speed,h.Time*6,c,h.A,h.Back);
    }

    /// <summary>靠步用盾角拨锋，重心保持在近腿一侧。</summary>
    internal static void BentKnee(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.21f,.29f,c);
        var q=h.Tip-h.High*.53f;
        var d=h.Left*(.71f*Sign(Vector2.Dot(h.Velocity,h.Across)));
        Facet(l,q,q+d,h.High*.17f,c,h.A,h.Back);
        RimLight(l,h,-1.57f,1.94f,.11f,c,h.A);
    }

    /// <summary>援护时从开步处连到新脚点，光面只沿真实盾缘出现。</summary>
    internal static void CoverStep(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var point=h.Ground-h.Start;
        if(point.sqrMagnitude>.01f)
        {
            var across=Vector2.Perpendicular(point.normalized)*.21f;
            l.Face(h.Start,h.Ground+across,h.Ground-across,c.Mid,.57f*h.A,true);
            l.Line(h.Start,h.Ground+across,.079f,c.Lit,h.A,true);
        }
        RimLight(l,h,0,PI,.139f,c,h.A);
        Glint(l,h.Tip+h.High*.81f,.27f,h.Time*3,c,h.A,h.Back);
    }

    /// <summary>守时亮两侧，发动反手才将两侧压在一起。真正格挡另有回声。</summary>
    internal static void ReturnForce(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float lift=Clamp01(h.Speed+.41f*h.Stage);
        for(int j=-1;j<=1;j+=2)
        {
            float angle=j*(1.23f-lift*.91f);
            RimLight(l,h,angle,1.67f*j,.127f,c,h.A);
            var edge=h.Tip+h.Left*j*(1-lift)*.69f;
            l.Line(edge-h.High*.43f,edge+h.High*.43f,.087f,c.Core,h.A,h.Back);
        }
    }

    /// <summary>掩盾撤步，盾前两道留痕缩回胸边，不在旧脚点留下虚假挡面。</summary>
    internal static void ShieldedExit(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.37f,.49f,c,true);
        for(int j=-1;j<=1;j+=2)
        {
            var d=h.Left*j*.47f;
            var toe=h.Tip+d;
            Facet(l,toe,toe-h.Front*.61f,h.Across*.11f,c,h.A,h.Back);
        }
        RimLight(l,h,-2.81f,2.53f,.11f,c,h.A);
    }

    /// <summary>飞盾离手前有双向游光。脱手后只保留原生飞盾，回到手中才有新的动作。</summary>
    internal static void ReleasedDisc(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float angle=h.Time*13;
        RimLight(l,h,angle,2.51f,.11f,c,h.A);
        RimLight(l,h,angle+PI,2.51f,.11f,c,h.A);
    }

    /// <summary>以盾缘开路，擦到身体的火星留给真实接触。</summary>
    internal static void StormDoor(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.53f,.71f,c,true);
        for(int j=-1;j<=1;j+=2)
        {
            var q=h.Tip+h.Left*(j*.81f);
            Spine(l,q,q-h.Front*(.47f+h.Speed*.63f),h.Across*.21f*j,.14f,c,h.A,h.Back);
        }
    }

    /// <summary>跃步举盾在脚下投压影，盾面收低时余光由上沿走到底。</summary>
    internal static void FallingGate(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float height=Max(0,p.At.y-p.Ground);
        if(!h.Reflection)Shade(l,h.Ground,h.R*.89f,h.A,height);
        var side=h.Left*.67f;
        var d=h.Tip+h.High*(.83f-1.67f*h.T);
        l.Line(d-side,d+side,.13f,c.Core,h.A,h.Back);
        RimLight(l,h,1.57f-h.T*PI,2.61f,.11f,c,h.A);
    }

    /// <summary>横盾以两侧外缘撬开围身的兵器，速度交替使其中一边收窄。</summary>
    internal static void Roundhouse(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float turn=Vector2.Dot(h.Velocity,h.Across);
        for(int j=-1;j<=1;j+=2)
        {
            var q=h.Tip+h.Left*.89f*j;
            float span=j*turn>0?.84f:.41f;
            var end=q-Vector2.ClampMagnitude(h.Velocity*.061f,span);
            Facet(l,q,end,h.High*.13f,c,h.A,h.Back);
        }
        RimLight(l,h,turn*.061f,3.39f,.11f,c,h.A);
    }
}
