using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>起劲、护持与魅惑从脚、甲、风带和眼睑的不同受力点开始。</summary>
internal static partial class Brushwork
{
    /// <summary>扶稳用两根木止楔咬脚，朝相反方向卡紧；真正刹住才在地上留下短擦痕。</summary>
    internal static void Chocks(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?Window(p.Phase,0,.86f):1;
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.X*(.29f+.41f*(1-t))*j;
            var outwards=p.X*j*.39f;
            var height=Vector2.up*.31f*t;
            l.Part(q.y-p.Ground);
            l.Face(q,q+outwards,q+outwards+height,c.Base,p.Working);
            Plane(l,q,q+outwards+height,p.Y*.23f,c.Lit,p.Working);
            l.Line(q+outwards,q+outwards+height,.089f,c.Edge,p.Working);
        }
    }

    /// <summary>挺身的支柱从折膝处抬起，两段扣接的关节伸直，终点落在肩口。</summary>
    internal static void RaisingRest(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.19f,-.21f);
        var lower=m.Hand-Vector2.up*.41f;
        var elbow=lower+Vector2.up*.39f+m.X*(.47f*(1-m.Open));
        var shoulder=lower+Vector2.up*(.49f+.51f*m.Open);
        Bone(l,lower,elbow,.137f,c,m.Amplitude);
        Bone(l,elbow,shoulder,.147f,c,m.Amplitude);
        Gloss(l,elbow,.159f,.89f,Pigment.Bronze,m.Amplitude);
        Arc(l,shoulder+Vector2.up*.11f,m.Y*.34f,Vector2.up*.157f,PI,PI,.127f,c,m.Amplitude);
    }

    /// <summary>疏风从衣带绕行脱出，末梢渐次张开。</summary>
    internal static void LetOutSilk(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.21f);
        var loop=m.Hand;
        var root=m.Root-Vector2.up*.21f;
        for(int j=-1;j<=1;j+=2)
        {
            var head=loop+m.Y*(.17f*j);
            var end=head+m.X*.79f+m.Y*j*(.11f+.41f*m.Open);
            Strand(l,root,head,m.Y*j*.63f,.11f,m.Angle,.159f,c.Mid,m.Amplitude);
            Strand(l,head,end,-m.Y*j*.13f,.073f,m.Angle,.093f,c.Fleck,m.Amplitude);
        }
        Knot(l,loop,.23f,1-m.Open,Pigment.Bronze,m.Amplitude);
    }

    /// <summary>扫履是足下拂尘。束根跟着风头，长鬃只拂过刚刚走过的地方。</summary>
    internal static void HeelBrush(InkLines l,in InkPose p,in Pigment c)
    {
        var foot=p.At;
        var pin=foot+Vector2.up*.21f;
        var socket=pin+p.X*.13f;
        var handle=pin+p.X*.53f+Vector2.up*.27f;
        Spine(l,socket,handle,Vector2.up*.14f,.119f,Pigment.Rock,p.Working);
        for(int i=-2;i<=2;i++)
        {
            if(!Aft(l,p,.57f+.13f*Abs(i),out var tip))tip=foot-p.X*.43f;
            var tail=tip+p.Y*(.119f*i+.13f*Sin(p.Time*13));
            Strand(l,socket,tail,p.Y*i*.087f,.073f,p.Time,.081f,i%2==0?c.Lit:c.Mid,p.Working);
        }
        Gloss(l,socket,.147f,.79f,Pigment.Bronze,p.Working);
    }

    /// <summary>陶釉沿受护者脚边错缝围合。实收的余力越少，釉层越短，露出的土坯暗纹越长。</summary>
    internal static void CrazedGlaze(InkLines l,in InkPose p,in Pigment c)
    {
        float left=Clamp01(p.Extrusion.x/Max(.01f,p.Extrusion.y)),h=p.Scale;
        float a=p.Working;
        float face=p.X.x<0?-1:1;
        for(int i=-1;i<=1;i++)
        {
            float turn=.81f*i+.2f*face;
            var ground=new Vector2(.12f*face+.64f*Sin(turn),-.18f-.28f*Cos(turn))*h;
            var baseAt=p.At+ground;
            l.Part(ground.y);
            var height=Vector2.up*h*(.19f+.24f*Cos(turn));
            var top=baseAt+height;
            var step=Vector2.right*h*.14f;
            var edge=top+step;
            l.Line(top-step,edge,.087f,c.Edge,a);
            l.Line(top-step,Vector2.Lerp(top-step,edge,left),.073f,c.Core,a);
            if(left>.99f)continue;
            var mid=top+step*.41f-height*.49f*(1-left);
            l.Line(top,mid,.081f,c.Edge,a);
            l.Line(mid,top-height*.79f*(1-left),.067f,c.Base,a);
        }
    }

    /// <summary>斥潮按被桥墩、墙壁实际截短的各列攒起水盾。两列之间的断档不连起来。</summary>
    internal static void PushingComb(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null)return;
        float a=1-Window(p.ActionAge,.041f,.16f);
        float r=p.Scale;
        for(int j=1;j<p.Path.Knots;j++)
        {
            var q=p.Path[j];
            var prev=p.Path[j-1];
            if((prev-q).sqrMagnitude>.34f*r*r)continue;
            var lip=OnCurtain(q);
            l.Part(q.y-p.Ground);
            var rise=Vector2.up*(r*(.31f+.19f*Sin(j*2.13f+p.Time*16)))*a;
            l.Line(lip,lip+rise,.099f,c.Lit,a);
            l.Line(OnCurtain(prev)+rise*.71f,lip+rise,.083f,c.Fleck,a);
            if(j%3==1)l.Spot(lip+rise,.121f,c.Core,a);
        }
    }

    /// <summary>醒雷的金针蓄着短促的青芒，先有一声石击，双针才错开。</summary>
    internal static void WakeFork(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var pin=m.Hand;
        var top=pin+Vector2.up*.77f;
        float span=.47f-.39f*m.Open+.27f*m.Out;
        for(int j=-1;j<=1;j+=2)
        {
            var tip=top+Vector2.right*(j*span);
            Needle(l,tip,pin,.137f,Pigment.Bronze,m.Amplitude);
            Gloss(l,tip,.119f,.71f,c,m.Amplitude);
        }
        if(m.Open>.39f)
            Discharge(l,top-Vector2.right*span,top+Vector2.right*span,.107f,m.Angle,.17f,c,m.Amplitude);
    }

    /// <summary>石化从足下撑起错开的石齿。真正定住目标时，石缝才向上爬到膝侧。</summary>
    internal static void LithicSleeve(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?p.Phase:1;
        for(int j=0;j<6;j++)
        {
            var d=Ray(j*PI/3);
            var q=p.At+d*p.Scale*(.91f-.13f*t);
            var tip=q-d*t*.14f+Vector2.up*(t*(.31f+.14f*Sin(7*j)));
            l.Part(q.y-p.Ground);
            Prism(l,q,Vector2.Perpendicular(d)*.21f,d*.117f,tip,.69f,c,a,d.y>0);
        }
    }

    /// <summary>凝岩回执的封缝，裂纹停在受控者身上。</summary>
    internal static void PetrifiedSeam(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var last=p.At;
        for(int j=0;j<5;j++)
        {
            var tip=last+new Vector2((j%2==0?.17f:-.21f),.23f)*Window(t,j*.08f,.17f+j*.081f);
            l.Line(last,tip,.137f,c.Edge,1-t*t);
            l.Line(last,tip,.067f,c.Lit,1-t*t);
            last=tip;
        }
    }

    /// <summary>魅惑如剪下的一双桃花眼，沿飞路转盼。接触真正易主的人才有绯色的尾光。</summary>
    internal static void PeachGlance(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        float open=.21f+.69f*Abs(Sin(8*p.Time));
        Pupil(l,p.At,Vector2.right,.49f,open,Sin(t*5),c,a);
        for(int j=-1;j<=1;j+=2)
        {
            if(!Aft(l,p,j>0?.67f:1.13f,out var q))continue;
            var root=q+p.Y*(.23f*j*Sin(t*PI));
            Leaf(l,root,root-p.X*.43f,.16f,7*p.Time,c,a);
        }
    }
}
