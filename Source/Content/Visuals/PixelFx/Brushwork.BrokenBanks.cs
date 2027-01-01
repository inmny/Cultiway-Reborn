using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>岩脊和砂铰从正在运动的每一块取样，压碎、单侧受阻与实际落地分开表现。</summary>
internal static partial class Brushwork
{
    /// <summary>层理沿两面折过去。缺口和高光跟着被凿去的岩角，转向时仍在同一块石上。</summary>
    private static void Quarry(InkLines l,Vector2 at,Vector2 x,Vector2 y,Vector2 rise,
        float split,in Pigment stone,float alpha)
    {
        if(x.y<0)x=-x;
        if(y.y<0)y=-y;
        Slab(l,at,x,y,rise,stone,alpha);
        var root=at-x-y;
        var edge=root+rise;
        l.Face(edge,edge+x*.74f,edge+y*.52f,stone.Mid,alpha);
        l.Line(edge+rise*-.19f,edge+y*.47f,.077f,stone.Edge,alpha);
        if(l.Detail<.27f)return;
        var fissure=root+rise*split;
        l.Line(fissure,fissure+x*1.97f+rise*.094f,.059f,stone.Edge,alpha*.76f);
        l.Line(fissure,fissure+y*1.69f-rise*.056f,.058f,stone.Edge,alpha*.7f);
        var notch=Vector2.Lerp(at+rise,edge+x,split);
        l.Face(edge+y*1.06f,edge+y*1.35f,notch,stone.Base,alpha);
        l.Line(notch,notch-x*.34f,.068f,stone.Fleck,alpha);
    }

    /// <summary>两列砂岩先从砂地拱起，铰耳锁紧才向槽口咬合。外缘先崩落，砂砾按各段的实际停车时刻抛出。</summary>
    internal static void RockHinge(InkLines l,in InkPose p,in Pigment c)
    {
        float stop=p.Extrusion.y;
        float clock=stop<0?p.Time:Min(p.Time,stop);
        float t=InverseLerp(p.Section.x,p.Section.x+Max(.01f,p.Stroke.x),clock);
        float broken=stop<0?0:Clamp01((p.Time-stop)/Max(.02f,p.Section.y));
        float r=p.Scale, grand=InverseLerp(1,4,p.Working);
        int half=Clamp(RoundToInt(r*1.29f+grand),2,5);
        var x=p.X;var y=p.Y;
        float step=1.58f*r/(2*half+1);
        for(int i=-half;i<=half;i++)
        {
            int j=y.y>=0?-i:i;
            float u=j*step;
            float cut=Abs(j)/(float)half;
            float edge=.5f+.5f*Sin(j*5.4f+p.Contents*1.7f+p.Seed%13);
            float rise=Window(clock,.039f*cut,p.Section.x+.022f*edge);
            float slump=Window(broken,.28f*(1-cut),.94f-.14f*cut);
            float weight=rise*(1-.87f*slump);
            float a=(1-Window(broken,.67f,1))*rise;
            if(a<=.025f)continue;
            var foot=p.At+y*u+x*(edge*.07f-.127f*cut);
            l.Part(foot.y-p.Ground);
            var retreat=-x*(.17f+.26f*(1-t)+.28f*slump);
            var baseAt=foot+retreat;
            var slope=Vector2.up*((.33f+.34f*edge+grand*(.39f+.57f*edge))*weight)-x*(.18f*weight);
            Shade(l,foot,Max(step,.5f),a);
            var width=y*(step*.483f);
            var rock=edge<.39f?Pigment.Rock:c;
            Quarry(l,foot-x*.088f,x*(.23f+edge*.077f),width,slope,.31f+edge*.34f,rock,a);
            if(l.Detail>.31f)
            {
                var chipped=foot+slope-x*.11f+y*step*(edge-.5f);
                Facet(l,chipped-x*.15f,chipped+Vector2.up*(.147f+.23f*edge)*weight,
                    y*(.205f*step)+x*.085f,rock,a);
                l.Line(chipped-y*(.19f*step),chipped+y*(.23f*step),.081f,c.Base,a);
            }
            // 暗托下面留一线能透过草色的缝。尖齿的根随执铰后仰，最内沿仍停在碰撞唇。
            var lip=foot+x*(p.Extrusion.x*(1-.19f*cut));
            var tip=lip+Vector2.up*((.12f+.063f*edge)*weight);
            var rear=foot+slope*.69f-x*.045f;
            Facet(l,rear,tip,width*.72f,c,a);
            l.Line(rear-width*.56f,tip,.067f,c.Core,a);
            if(Abs(j)==half)
            {
                l.Part(foot.y-p.Ground-.025f);
                Cap(l,foot+slope,Min(.183f,step*.38f),.49f,.108f*weight,t*2.4f,Pigment.Bronze,a);
            }
            if(l.Detail<.32f)continue;
            float spray=Max(Sin(PI*t)*.56f,Sin(PI*broken));
            for(int k=0;k<3;k++)
            {
                float v=Repeat(edge*3+k*.47f+u*.41f,1);
                var grain=baseAt-x*(v*.81f*(t+broken))+y*(step*(v-.5f)+.18f*j*broken);
                l.Part(grain.y-p.Ground);
                grain+=Vector2.up*(spray*(.17f+.61f*v));
                l.Spot(grain,.057f+.065f*v,k==1?c.Mid:c.Fleck,a,false,.67f);
            }
        }
    }

    /// <summary>单节石脊。断面从塘底斜出。新一段压到旧一段的尾端时，碎石才从脊线上滑下来。</summary>
    internal static void UpturnedSeam(InkLines l,in InkPose p,in Pigment c)
    {
        var v=p.Section;
        if(v.sqrMagnitude<.003f)return;
        float a=p.Working,r=p.Scale,beat=p.Contents%2==0?1:-1;
        float t=Window(p.ActionAge,0,Min(.11f,p.Extrusion.x*.79f));
        var near=p.At+v*.06f;
        var crack=p.At+v*.51f+p.Y*(r*beat*.13f);
        var tip=p.At+v;
        float strength=Min(r,v.magnitude*.73f);
        float wave=t*a;
        var y=p.Y*r;
        var uplift=Vector2.up*(strength*wave);
        for(int side=-1;side<=1;side+=2)
        {
            var edge=y*(side*.68f);
            ChippedLip(l,p.At,crack,edge*.59f,edge,c,a,beat*side,a);
            ChippedLip(l,crack,tip,edge,edge*.77f,c,a,-beat*side,a);
        }
        // 脊线向下一段偏折。两侧的断层错时顶起，小石从亮面向两肩翻下。
        for(int j=0;j<2;j++)
        {
            float hand=j==0?beat:-beat;
            var start=j==0?near:crack;
            var end=j==0?crack:tip;
            var mid=Vector2.Lerp(start,end,.52f);
            l.Part(mid.y-p.Ground);
            float high=strength*(.32f+.62f*Window(t,.09f*j,.83f+.12f*j))*a;
            var z=y*hand;
            var lip=mid+z*.73f;
            var baseAt=start-z*.42f;
            var head=end-z*.17f;
            var rim=mid-z*.57f;
            if(hand<0)TiltedBed(l,baseAt,lip,head,rim,high,.63f,.29f,c,a);
            else TiltedBed(l,rim,head,lip,baseAt,high,.41f,.68f,c,a);
            var crown=mid+uplift*(.71f+.16f*hand);
            l.Line(crown,start+uplift*.51f,.081f,c.Fleck,a);
            if(l.Detail<.31f)continue;
            float roll=Window(p.Phase,.11f*j,.89f);
            var seat=Vector2.Lerp(mid,lip,roll);
            var stone=seat+uplift*(.84f*(1-roll)+.42f*Sin(PI*roll));
            Shade(l,seat,.22f*r,a);
            Crag(l,stone,Min(.45f,strength*(.29f+.079f*j)),roll*3+j+p.Contents,c,a);
        }
    }

    /// <summary>火裂用两块相背的燧石，一明一暗。地表火纹必须等到确实点燃。</summary>
    internal static void FlintStrike(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.47f);
        var q=m.Hand;
        for(int i=-1;i<=1;i+=2)
        {
            var d=m.Y*i*(.71f-.44f*m.Open);
            var foot=q+d+p.X*(i*.27f*(1-m.Open));
            Prism(l,foot,p.X*.21f,p.Y*.11f,foot-d+Vector2.up*.41f,.44f,Pigment.Rock,m.Amplitude);
        }
        if(m.Open>.61f)Embers(l,q,p.X*1.17f,.63f,1.13f,4,m.Angle,c,m.Amplitude);
    }

    /// <summary>起砾以掌背托四块边角不同的石片，腕抬石起，放手后碎片回落。</summary>
    internal static void GravelLift(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.31f);
        for(int i=-2;i<=1;i++)
        {
            float q=Window(m.Open,.13f*(i+2),.56f+.13f*(i+2));
            var toe=p.At+m.X*.71f+new Vector2(.37f*i,.079f*Cos(i));
            var offset=Vector2.up*(q*(.69f+.19f*Sin(i*3.71f))-.34f*m.Out);
            Shade(l,toe,.21f,m.Amplitude);
            var at=toe+offset;
            Slab(l,at,new(.159f,.037f),new(-.059f,.11f),Vector2.up*.19f,c,m.Amplitude);
        }
    }

    /// <summary>环潮搅动两只船桨，拍浪仍跟随岸边可通行处。</summary>
    internal static void Oars(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int i=-1;i<=1;i+=2)
        {
            var d=Turn(p.X,(1.83f-1.24f*m.Open+.69f*m.Out)*i);
            var tip=m.Hand+d*(.93f+.17f*m.Open);
            l.Line(m.Hand,tip,.101f,Pigment.Rock.Base,m.Amplitude);
            Facet(l,tip-d*.33f,tip+d*.41f,Vector2.Perpendicular(d)*.183f,c,m.Amplitude);
        }
    }

    /// <summary>落铎的金绦始终悬在实铎上缘，铎落时绦先扬再垂。</summary>
    internal static void BellRibbon(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.23f*p.Scale;
        float wave=Sin(9*p.Time+1.31f);
        var n=p.Y*.34f*wave;
        var end=q+Vector2.up*(.59f+.53f*p.Phase)+n;
        Knot(l,q,.167f,.71f,c,p.Working);
        Strand(l,q,end,p.X*.34f,.093f,p.Time,.113f,"#c13932",p.Working);
        l.Spot(end,.124f,c.Lit,p.Working);
    }

    /// <summary>洗梁先拧紧浸水的棉帕，水滴顺缝滑出。</summary>
    internal static void DrenchedCloth(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.13f);
        for(int j=-1;j<=1;j+=2)
        {
            var end=m.Hand+m.X*j*.67f;
            Strand(l,m.Hand,end,m.Y*j*(.31f-.23f*m.Open),.083f,m.Angle,.27f,
                j<0?c.Lit:c.Mid,m.Amplitude);
            Drop(l,m.Hand,end-Vector2.up*.63f,Vector2.down*.13f,m.Open,.139f,c,m.Amplitude);
        }
    }

    /// <summary>磨砂双粒交错擦过地面，细砂从法体走过的凹槽向外射散。</summary>
    internal static void GrindingDust(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time;
        for(int i=-1;i<=1;i+=2)
        {
            var q=p.At+p.Y*i*.26f;
            Arc(l,q,new(.26f,0),new(0,.13f),t*i*14,5.1f,.091f,c,p.Working);
            Embers(l,q,-p.X*.83f,.52f,.47f,3,t*2+i*.13f,c,p.Working,true);
        }
    }

    /// <summary>挑焰从拇指向上撩，火尖回弹的方向略晚半拍。</summary>
    internal static void EmberFlick(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.21f);
        float yaw=m.Open*1.51f-.41f;
        var d=Turn(Vector2.right*Sign(p.X.x),yaw*Sign(p.X.x));
        var q=m.Hand+d*.51f;
        Needle(l,q,m.Hand,.141f,Pigment.Bronze,m.Amplitude);
        Blaze(l,q,Turn(d,-.41f*Sign(p.X.x)),.59f,m.Angle,c,m.Amplitude);
    }

    /// <summary>木鳞两缘生出薄叶脉，迎箭折断仍以真挡面为准。</summary>
    internal static void BarkVeins(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        if(p.ActionAge<0)return;
        float open=Window(p.Time,0,.34f);
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Y*(r*j*.74f);
            var s=q-Vector2.up*p.Section.y;
            l.Part(q.y-p.Ground);
            Cane(l,s,q+Vector2.up*(.63f*p.Section.y),.47f*r,open,p.Time+j,false,c,a);
        }
    }

    /// <summary>扇焰以七道短火骨逐扇撑开，外侧火舌晚于扇面变向。</summary>
    internal static void BrazierFan(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int i=-3;i<=3;i++)
        {
            var d=Turn(m.X,i*(.07f+.29f*m.Open)-.51f*m.Out);
            var edge=m.Hand+d*(.71f+.11f*Cos(i));
            l.Line(m.Hand,edge,.099f,Pigment.Bronze.Base,m.Amplitude);
            Blaze(l,edge,Turn(d,.31f*m.Out),.31f,m.Angle+i*.083f,c,m.Amplitude);
        }
    }

    /// <summary>折枝剪口先倾向被选中的老树，前枝被拉低，余枝才颤回。</summary>
    internal static void SnappedTwig(InkLines l,in InkPose p,in Pigment c)
    {
        float f=Window(p.Phase,0,.53f);
        var q=p.At+Vector2.up*.47f;
        var bend=Turn(p.X,.51f*Sin(p.Time*11));
        Twig(l,q,q+bend*.81f,.139f,.89f,p.Time,c,p.Working);
        var cut=q+bend*.51f;
        Facet(l,cut,cut-p.Y*.23f*f,p.X*.13f,Pigment.Rock,p.Working);
    }

    /// <summary>砂铰咬住脚点才有齿印，障碍物带来的单侧停顿没有这圈实伤。</summary>
    internal static void ClaspedGravel(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-t;
        for(int j=-1;j<=1;j+=2)
        for(int i=-1;i<=1;i++)
        {
            var toe=p.At+p.Y*(.31f*i)+p.X*(j*(.27f+.47f*t));
            var tip=toe+Vector2.up*(.27f+.63f*Sin(PI*t));
            l.Part(toe.y-p.Ground);
            Facet(l,toe,tip,p.Y*.143f,c,a);
        }
    }
}
