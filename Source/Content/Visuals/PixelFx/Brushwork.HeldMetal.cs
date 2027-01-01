using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>兵器投影、脚下轨迹、速度与承力边的共用采样。</summary>
internal static partial class Brushwork
{
    /// <summary>取已投影的握点与锋端。没有上一拍时不猜速度，离开上一个挥击段不补连线。</summary>
    private readonly struct Held
    {
        internal readonly Vector2 Grip,Tip,Axis,Side,Front,Across,Ground,Start,Velocity,Left,High;
        internal readonly float R,A,Time,T,Raise,Drop,Drive,Speed;
        internal readonly int Stage,Tier;
        internal readonly bool Back,Reflection;
        internal Held(in InkPose p)
        {
            Grip=p.At+p.X;Tip=p.At+p.Y;
            Front=p.Section.sqrMagnitude<.0001f?Vector2.right:p.Section.normalized;
            Across=Vector2.Perpendicular(Front);
            Axis=(Tip-Grip).sqrMagnitude<.0001f?Front:(Tip-Grip).normalized;
            Side=Vector2.Perpendicular(Axis);
            Ground=new Vector2(p.At.x,p.Ground);
            Start=p.At-p.Extrusion;
            Velocity=p.Flow.Train;
            Left=p.Flow.Reach;High=p.Flow.Follow;
            Speed=Clamp01(Velocity.magnitude/19);
            R=p.Scale;A=p.Working;Time=p.Time;T=p.Phase;
            Raise=p.Flow.Gather;Drop=p.Flow.Ready;Drive=p.Flow.Drive;
            Stage=p.Contents>>4;Tier=p.Contents&15;Back=p.Behind;Reflection=p.Flow.Carries;
        }
    }

    /// <summary>螺锋束沿本件真兵器的握点至受力端拧紧。交替从柄前柄后经过，不会伸到实际刃口之外。</summary>
    private static void TwistSteel(InkLines l,in Held h,float turns,float width,float bias,in Pigment c)
    {
        int sections=l.Detail>.31f?17:9;
        float time=h.Time*(4+7*h.Speed);
        float opening=(.47f+.53f*h.Raise)*width*h.R;
        var prev=h.Grip;
        for(int j=1;j<=sections;j++)
        {
            float v=j/(float)sections;
            float angle=v*2*PI*turns+bias-time;
            var rod=Vector2.Lerp(h.Grip,h.Tip,v);
            float cross=opening*Sqrt(Max(0,Sin(PI*v)))*(1-.27f*v);
            var next=rod+h.Side*(cross*Cos(angle))+h.Axis*(cross*.23f*Sin(angle));
            bool hidden=Sin(angle)<0;
            float a=hidden?h.A*.57f:h.A;
            l.Line(prev,next,cross*.31f+.057f,hidden?c.Base:c.Mid,a,hidden||h.Back);
            if(!hidden)l.Line(prev,next,.082f,c.Core,a,h.Back);
            prev=next;
        }
    }

    /// <summary>短缨按锋尖速度折回。缨结附在杆上，停住以后梢端还在晃。</summary>
    private static void Tassel(InkLines l,in Held h,float along,float span,float spread,
        in Pigment c,int count=3)
    {
        var q=Vector2.Lerp(h.Grip,h.Tip,along);
        var lag=Vector2.ClampMagnitude(-h.Velocity*.043f,1);
        var tail=Vector2.Lerp(-Vector2.up*.71f,lag,.29f+.67f*h.Speed)-h.Axis*.19f;
        Gloss(l,q,h.R*.11f,.81f,c,h.A,h.Back);
        for(int i=0;i<count;i++)
        {
            float u=(i-(count-1)*.5f)*spread;
            var end=q+(tail*span+h.Side*(u+.11f*Sin(11*h.Time+i)))*h.R;
            var bend=(h.Side*u+h.Axis*.061f)*h.R;
            Spine(l,q,end,bend,h.R*.059f,c,h.A,h.Back);
        }
    }

    /// <summary>向前、向后和横跨都以两次实际步点为准，脚下痕迹不画到赶路方向之外。</summary>
    private static void StepTrack(InkLines l,in Held h,float spacing,float span,
        in Pigment c,bool paired=false)
    {
        if(h.Reflection)return;
        var delta=h.Ground-h.Start;
        float d=delta.magnitude;
        if(d<.083f)return;
        var front=delta/d;var normal=Vector2.Perpendicular(front);
        int count=Clamp(CeilToInt(d/spacing),1,9);
        for(int j=0;j<count;j++)
        {
            float u=(j+.29f)/count;
            var foot=h.Start+delta*u;
            var side=normal*(.17f*(j%2==0?1:-1));
            float alpha=h.A*(.21f+.71f*u);
            l.Spot(foot+side,.16f*h.R,c.Edge,alpha*.73f,true,.47f);
            l.Line(foot+side,foot+side-front*Min(d*u,span*h.R),.081f*h.R,c.Lit,alpha,true);
            if(paired)l.Line(foot-side,foot-side-front*Min(d*u,span*.67f*h.R),.073f*h.R,c.Fleck,alpha,true);
        }
    }

    /// <summary>实际尖速拉出形体，起手与静持时收成一粒。</summary>
    private static void BladeFlash(InkLines l,in Held h,float span,float breadth,
        in Pigment c,bool rear=false)
    {
        var point=h.Tip;
        if(h.Speed<.063f)
        {
            l.Spot(point,.093f*h.R,c.Core,h.A,h.Back);return;
        }
        var d=h.Velocity.normalized;
        var tail=point-d*span*h.R*h.Speed;
        Facet(l,tail,point,Vector2.Perpendicular(d)*(h.R*breadth*(.31f+.69f*h.Speed)),c,h.A,rear||h.Back,.73f);
    }

    /// <summary>相邻两端的节拍线收向本招发力处，越是蓄力越靠近。</summary>
    private static void ChasingBands(InkLines l,in Held h,int bands,float span,in Pigment c,bool reversed=false)
    {
        for(int j=0;j<bands;j++)
        {
            float u=Repeat(h.Raise*.81f+j/(float)bands+h.Time*.73f,1);
            var q=Vector2.Lerp(h.Grip,h.Tip,reversed?1-u:u);
            var width=h.Side*span*h.R*(.43f+.57f*Sin(PI*u));
            l.Line(q-width,q+width,.083f,c.Lit,h.A*Sin(PI*u),h.Back);
            l.Spot(q,.093f,c.Core,h.A,h.Back);
        }
    }

    /// <summary>破开一瞬反光，不能把格挡失败画成穿透。</summary>
    internal static void PiercingStar(InkLines l,in InkPose p,in Pigment c)
    {
        float a=1-p.Phase;
        Glint(l,p.At,a*.47f,.27f+p.Phase,c,a);
        l.Line(p.At-p.X*.41f,p.At+p.X*.67f*p.Phase,.083f,c.Core,a);
    }

    /// <summary>格挡的迸光向受力面的两侧退开。</summary>
    internal static void DeflectArc(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,w=.31f+.47f*t;
        Arc(l,p.At,p.X*w,p.Y*w,-1.67f,3.34f,.113f,c,1-t,false,true);
        l.Spot(p.At,.171f,c.Core,1-t);
    }

    /// <summary>重击在盾缘分成两缕。</summary>
    internal static void SplitRing(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Y*j*(.19f+.51f*p.Phase);
            Facet(l,q-p.X*.21f,q+p.Y*.31f*j,p.X*.13f,c,1-p.Phase);
        }
    }
}
