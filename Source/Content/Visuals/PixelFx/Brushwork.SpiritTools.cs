using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>神识一脉。钟舌、掌指与瞳孔可以独立取样，实质牵引用两端与回执。</summary>
internal static partial class Brushwork
{
    /// <summary>有眼角和眼睑的瞳孔。眼睑先分开，露出瞳仁后才追随方向。</summary>
    private static void Pupil(InkLines l,Vector2 at,Vector2 axis,float r,float open,
        float look,in Pigment c,float a,bool rear=false)
    {
        if(r<=.01f||a<.03f)return;
        var x=axis*r;var y=Vector2.Perpendicular(x);
        open=Clamp01(open);
        var lip=y*(.13f+.42f*open);
        l.Face(at-x,at+x,at-lip,c.Edge,a,rear);
        l.Face(at-x,at+x,at+lip*1.27f,c.Base,a,rear);
        l.Face(at-x,at+x,at-lip*.71f,c.Lit,a,rear);
        l.Face(at-x,at+x,at+lip,c.Core,a,rear);
        if(open>.24f)
        {
            Vector2 dot=at+x*(look*.35f*open);
            l.Spot(dot,r*.39f,c.Mid,a,rear,open);
            l.Line(dot-lip*.46f,dot+lip*.52f,.23f*r,c.Edge,a,rear);
            l.Spot(dot+y*.13f-x*.1f,r*.118f,c.Core,a,rear);
        }
        l.Line(at-x*1.17f,at+lip,r*.12f,c.Edge,a,rear);
        l.Line(at+lip,at+x*1.18f,r*.12f,c.Edge,a,rear);
    }

    /// <summary>掌根、掌缘和可逐指屈伸的两节手指。定向向上，左右手用同一根掌骨翻面。</summary>
    private static void Palm(InkLines l,Vector2 at,Vector2 axis,float r,float curl,int side,in Pigment c,float a)
    {
        var h=axis*r;var w=Vector2.Perpendicular(h)*side;
        var wrist=at-h*.62f;
        var edge=at+w*.43f;var thumb=at-w*.46f;
        l.Face(wrist,thumb,edge,c.Base,a);
        l.Face(thumb,edge,at+h*.64f,c.Mid,a);
        l.Line(wrist-w*.16f,wrist+w*.18f,.22f*r,Pigment.Bronze.Lit,a);
        int n=l.Detail<.2f?3:4;
        for(int j=-1;j<n;j++)
        {
            float offset=j<0?-.39f:Lerp(-.31f,.33f,j/(float)(n-1));
            float lift=j<0?-.09f:.26f-.051f*Abs(j-1);
            float spread=offset*(1-.78f*curl);
            float len=j<0?.26f:.39f-.051f*Abs(j-1);
            float fold=Clamp01(curl*(j<0?.72f:1.16f-j*.08f));
            var baseJoint=at+w*offset+h*lift;
            var knuckle=baseJoint+h*len*(1-.25f*fold)+w*spread*(j<0?.98f:.31f);
            var fingertip=knuckle+h*len*(.91f-1.64f*fold)-w*offset*(fold*.62f);
            l.Line(baseJoint,knuckle,.224f*r,c.Edge,a);
            l.Line(baseJoint,knuckle,.159f*r,c.Lit,a);
            l.Line(knuckle,fingertip,.172f*r,c.Mid,a);
            l.Spot(fingertip,.09f*r,c.Core,a);
        }
        l.Line(wrist,edge,.09f*r,c.Lit,a);
        l.Line(thumb,at+h*.42f,.1f*r,c.Base,a);
    }

    /// <summary>悬钟的弧顶、暗内口、兽钮和钟舌，摆角只传给内件。</summary>
    private static void Bell(InkLines l,Vector2 foot,float r,float swing,in Pigment c,float a)
    {
        var up=Vector2.up*r;
        var n=Vector2.right*r;
        var top=foot+up*1.14f;
        Gloss(l,top+up*.09f,.19f*r,1.14f,c,a);
        l.Spot(top-up*.33f,.51f*r,c.Base,a,false,.81f);
        for(int j=-2;j<2;j++)
        {
            var a0=foot+n*(j*.34f);var a1=a0+n*.34f;
            var k0=top-up*.26f+n*(j*.22f);var k1=k0+n*.22f;
            string tone=j==-1?c.Lit:j==-2?c.Mid:j==0?c.Base:c.Edge;
            l.Face(a0,k0,k1,tone,a);l.Face(k1,a1,a0,tone,a);
            if(l.Detail>.39f)l.Spot(Vector2.Lerp(k0,a0,.33f),r*.056f,c.Core,a);
        }
        l.Spot(foot,r*.78f,c.Lit,a,false,.33f);
        l.Spot(foot-up*.058f,r*.66f,c.Edge,a,false,.25f);
        var tongue=foot-up*.27f+n*(swing*.48f);
        l.Line(foot,tongue,.11f*r,c.Mid,a);
        Gloss(l,tongue,.14f*r,.93f,c,a);
    }

    /// <summary>垂落又绷直的双端牵引。末端来自接触时留下的脚点，空挥只见散丝。</summary>
    private static void LineTension(InkLines l,in InkPose p,in Pigment c,bool iron)
    {
        float t=p.Phase;
        var at=p.At+Vector2.up*.73f+p.X*.29f;
        float wind=p.ActionAge<0?p.Phase:1f;
        bool locked=p.ActionAge>=0&&p.Section.sqrMagnitude>.0001f&&p.Extrusion.y>0;
        float close=p.ActionAge<0?0:Window(t,.53f,.96f);
        float into=p.ActionAge<0?0:Window(t,0,.287f);
        Vector2 delta=p.Section.sqrMagnitude>.0001f?p.Section:p.X*p.Scale*.27f;
        Vector2 to=at+(delta-p.X*.29f)*into*(locked?1-close*.04f:1-close);
        float a=p.Working*(1-.64f*close);
        float slack=1-into+.08f+close*.83f;
        var prior=at;
        for(int i=1;i<=12;i++)
        {
            float u=i/12f;
            var next=Vector2.Lerp(at,to,u)+Sin(PI*u)*(
                p.Y*(.14f*Sin(u*11-p.Time*19)+slack*.35f)-Vector2.up*(slack*.63f));
            l.Part((next.y+prior.y)*.5f-.73f-p.Ground);
            l.Line(prior,next,iron?.112f:.077f,i%2==1&&iron?c.Lit:c.Base,a);
            if(!iron)l.Line(prior+Vector2.up*.052f,next+Vector2.up*.052f,.05f,c.Core,a);
            if(iron&&i%2==0)Gloss(l,next,.115f,.81f,c,a);
            prior=next;
        }
        if(iron)
        {
            var d=Turn(p.X,.79f*(wind-1)-close*.6f);
            Spine(l,to-d*.54f,to+d*.26f,p.Y*.22f,.163f,c,a);
            Spine(l,to+d*.26f,to-p.Y*.31f-d*.29f,-p.Y*.19f,.13f,c,a);
        }
        else
        {
            var knot=locked?to:at;
            Arc(l,knot,Vector2.right*(.28f+slack*.2f),Vector2.up*.23f,p.Time*7,4.9f,.085f,c,a);
            if(locked)Glint(l,to,.26f*(1-close),.73f,c,a);
        }
    }

    /// <summary>针从眼角偏出，后半段只剩一根发亮的针芒。</summary>
    internal static void NeedleEye(InkLines l,in InkPose p,in Pigment c)
    {
        var d=p.X;var n=Vector2.Perpendicular(d);float r=p.Scale;
        float k=p.ActionAge<0?p.Phase:1-Window(p.Phase,.06f,.54f);
        Trail(l,p,r*3.36f,.077f,c,p.Working,.16f);
        var front=p.At+d*r*(1.71f-k);
        Facet(l,p.At-d*r,front,n*(r*.18f),c,p.Working,p.Behind,.24f);
        Pupil(l,p.At-d*r*.43f,d,r*(.33f+k*.54f),k,.73f,c,p.Working,p.Behind);
    }
    /// <summary>柔丝叩住眉心。</summary>
    internal static void Tighten(InkLines l,in InkPose p,in Pigment c)=>LineTension(l,p,c,false);
    /// <summary>摄魂索由钩尖反扣，索节跟进。</summary>
    internal static void Snatch(InkLines l,in InkPose p,in Pigment c)=>LineTension(l,p,c,true);

    /// <summary>拂尘的铜柄先翻转，丝梢沿实际受益者身侧滞后一拍。</summary>
    internal static void Duster(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var at=p.At+p.Section+Vector2.up*.92f;
        float swing=p.ActionAge<0?-1.3f:t*2.63f-1.3f;
        var root=at+Turn(Vector2.up,swing)*.87f;
        var tip=root+Turn(Vector2.down,swing+.64f)*.7f;
        l.Line(root,tip,.19f,c.Edge,a);
        l.Line(root,tip,.094f,Pigment.Bronze.Lit,a);
        for(int i=-2;i<=2;i++)
        {
            var d=Turn(Vector2.down,swing*.62f+i*.16f);
            Strand(l,tip,tip+d*(1.08f-.07f*Abs(i)),Vector2.right*(i*.13f-.41f),.04f,p.Time*12+i,.092f,
                i%2==0?c.Core:c.Lit,a);
        }
    }

    /// <summary>三叩钟舌。收拢的光沿实际生效半径退去。</summary>
    internal static void Peal(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=p.Working;
        var spot=p.At+Vector2.up*(.71f+.13f*Cos(t*PI*2));
        Shade(l,p.At,.89f,a);
        if(p.ActionAge>=0)
            Arc(l,p.At,Vector2.right*r,Vector2.up*r,0,PI*2,.16f,c,a*(1-t),true);
        Bell(l,spot,.88f,Sin(t*PI*2+.72f),c,a);
    }

    /// <summary>三探藏气，地面短纹与远侧升起的气柱相互指向。</summary>
    internal static void VapourGauge(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase,r=p.Scale;
        for(int i=0;i<3;i++)
        {
            var d=Ray(i*2.094f+.37f);var foot=p.At+d*(r*.78f);
            float h=p.Extrusion.x==i+1?.71f+Sin(t*PI)*1.86f:.42f;
            l.Part(foot.y-p.Ground);
            l.Line(p.At,foot,.079f,c.Mid,a*.66f,true);
            Gloss(l,foot,.23f,.51f,c,a,true);
            Spine(l,foot,foot+Vector2.up*h,d*(Sin(p.Time*9+i)*.23f),.129f,c,a);
        }
    }

    /// <summary>玉夹先离手再收拢。材料空缺时只有两枚空指。</summary>
    internal static void JadeTongs(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:SmoothStep(0,1,p.Phase);
        var floor=p.At+p.Section*t;
        var at=floor+Vector2.up*(.48f+Sin(t*PI)*.91f);
        l.Part(floor.y-p.Ground);
        Shade(l,floor,.55f,p.Working,at.y-floor.y);
        if(p.ActionAge>=0)Facet(l,at-Vector2.up*.37f,at+Vector2.up*.4f,Vector2.right*.33f,Pigment.Rock,p.Working);
        for(int i=-1;i<=1;i+=2)
            Spine(l,at-p.X*.59f,at+p.X*.34f,p.Y*(i*(.5f+.14f*Cos(t*PI*2))),.105f,c,p.Working);
        if(t>.46f)Glint(l,at+Vector2.up*.31f,.28f,p.Time,c,p.Working);
    }
}
