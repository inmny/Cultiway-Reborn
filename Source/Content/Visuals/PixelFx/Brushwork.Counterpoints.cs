using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>实有法体上的局部构图。角度、张力与错拍可分别在手上、波面上、悬物侧边使用。</summary>
internal static partial class Brushwork
{
    /// <summary>旁支的局部笔架。手程、已连成的端点、波动半径和随实体转向的切线均取原术的当拍输入。</summary>
    private readonly struct Accent
    {
        internal readonly Vector2 Root,X,Y,Tip;
        internal readonly float T,Time,A,R;
        internal readonly int Beat;
        internal readonly bool Inside,Behind;
        internal Accent(in InkPose p)
        {
            Root=p.At;
            X=p.X.sqrMagnitude>.0001f?p.X.normalized:Vector2.right;
            Y=Vector2.Perpendicular(X);
            A=p.Working;
            T=p.Phase;
            Time=p.Time;
            R=Clamp(p.Scale,.72f,1.46f);
            Beat=(int)p.Extrusion.x;
            Behind=p.Behind;
            Inside=p.ActionAge<0;
            // 引线可随手起伏。直至本招已经取到端点，不能先行连到计划目标。
            Tip=Inside?Root+X*.42f:Root+p.Section;
        }
        internal Vector2 Point(float f,float s,float lift=0) => Root+X*(f*R)+Y*(s*R)+Vector2.up*(lift*R);
        internal Vector2 At(float u,float arch=0) => Vector2.Lerp(Root,Tip,u)+Vector2.up*(.55f+arch*Sin(u*PI));
        internal Vector2 Palm(in InkPose p,float lift=.72f) => Joint(p)+Vector2.up*lift;
    }

    /// <summary>缩口、展开的丝带沿真实来向转面。受风处露出浅色里衬，末端渐细。</summary>
    private static void Selvedge(InkLines l,Vector2 root,Vector2 end,Vector2 bulge,float twist,
        float time,float width,in Pigment c,float a,bool back=false)
    {
        var v=Vector2.Perpendicular((end-root).normalized);
        var last=root;var old=v*width;
        int n=l.Detail<.29f?6:12;
        for(int j=1;j<=n;j++)
        {
            float t=j/(float)n;
            var q=Vector2.Lerp(root,end,t)+Sin(t*PI)*(bulge+v*Sin(time+t*6)*.17f);
            var arm=v*(Cos(t*twist+time*.21f)*width*(1-.71f*t));
            var side=Vector2.Dot(arm,v)>0;
            var tone=side?c.Base:c.Lit;
            l.Face(last-old,last+old,q-arm,tone,a,back);
            l.Face(q-arm,last+old,q+arm,tone,a,back);
            l.Line(last+old,q+arm,.063f,side?c.Fleck:c.Core,a,back);
            last=q;old=arm;
        }
    }

    /// <summary>从一段真实波面钩出一枚翻卷的刃。去势与回波均服从原招的时间。</summary>
    private static void WaveTooth(InkLines l,in FrontArc f,float u,float width,float lift,float turn,
        in Pigment c,float a)
    {
        var toe=f.Point(u,0,.26f);
        var d=Turn(f.Normal(u),turn);
        var tip=toe+d*width+Vector2.up*lift;
        Spine(l,toe,tip,Vector2.Perpendicular(d)*width*.37f,.137f,c,a);
        Gloss(l,tip,.096f,.72f,c,a);
    }

    /// <summary>在行进中围绕切线转动，近处翻过亮面，后侧收窄。以当前法体为唯一轴心。</summary>
    private static Vector2 Whorl(in Accent s,float a,float w,float h)=>
        s.Root+s.Y*(s.R*w*Cos(a))+Vector2.up*(s.R*h*Sin(a));
}
