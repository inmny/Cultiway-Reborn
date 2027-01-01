using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>补益与解厄都从身上真正受力的部位展开。清水、碎环与松开的丝带各自保留惯性。</summary>
internal static partial class Brushwork
{
    /// <summary>水珠落下时拉长，融进水面时沿地面摊开。</summary>
    private static void Globule(InkLines l,Vector2 q,float r,float fall,float spread,
        in Pigment c,float a,bool back=false)
    {
        float length=Clamp01(fall)*(1-spread);
        if(length>.1f)
            Spine(l,q,q+Vector2.up*(length*r*2.47f),Vector2.zero,r*.81f,c,a,back);
        Gloss(l,q,r*(1+.81f*spread),1-.64f*spread,c,a,back);
    }

    /// <summary>饮泉以泉眼托起一颗圆露。回得体力才有逆流归身，水纹一圈圈缩回。</summary>
    internal static void RisingRill(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float r=p.Scale,a=u.Fade;
        float height=.17f+.46f*u.Travel+.97f*Window(u.Turn,0,.64f);
        float collect=1-Window(u.Turn,.18f,.91f);
        Vector2 foot=new(p.At.x,p.Ground);
        float width=r*(.44f+.47f*u.Cock)*(.37f+.63f*collect);
        Shade(l,foot,width*1.4f,a);
        int n=u.Force>.25f?8:5;
        l.Spot(foot,width,c.Base,a*.47f,true,.49f);
        for(int j=0;j<n;j++)
        {
            float angle=j*PI*2/n+p.Time*1.72f;
            var outer=Oval(angle,.51f)*width;
            var edge=foot+outer*.83f;
            var peak=foot+outer*.37f+Vector2.up*(height*(.69f+.29f*Sin(angle)))*Sqrt(r);
            l.Part(outer.y);
            bool back=outer.y>0;
            if((j&1)==0)
                Arc(l,foot,Vector2.right*width,Vector2.up*(width*.48f),angle,PI*1.62f/n,
                    .097f,c,a,true,true);
            if(u.Travel<=.02f&&p.Contents==0)continue;
            Spine(l,edge,peak,outer*.29f,.108f*r,c,a,back);
            Globule(l,peak,.091f*r,0,.26f*collect,c,a,back);
            if(p.Contents>0)
            {
                float t=Clamp01(u.Turn*1.36f-j*.043f);
                var dew=Vector2.Lerp(peak,foot+Vector2.up*.94f,t)+Vector2.up*(Sin(PI*t)*r*.63f);
                Globule(l,dew,.097f*r,Sin(t*2*PI),0,c,a*(1-t),back);
            }
        }
        l.Part(0);
        Globule(l,foot+Vector2.up*height,.192f*r,0,.79f*collect,c,a);
    }

    /// <summary>凉泉从一勺水翻覆成雨帘。火熄处留一小缕逆向白汽，水珠分批砸落。</summary>
    internal static void RainLadle(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float r=p.Scale,a=u.Fade,t=u.Turn;
        var jade=Pigment.Spirit;
        Vector2 foot=new(p.At.x,p.Ground);
        float pour=Window(u.Travel,.49f,1);
        var q=p.At+Vector2.up*(.33f+.53f*pour)*r;
        var shaft=Ray(Atan2(-p.X.y,-p.X.x)+.13f-1.04f*pour)*r*.73f;
        float intact=1-Window(t,0,.29f);
        if(intact>0)
        {
            Bone(l,q,q+shaft,.124f*r,Pigment.Rock,a*intact);
            var w=new Vector2(.41f,-.12f*pour)*r;
            var d=Vector2.up*.23f*r;
            l.Spot(q,.36f*r,c.Base,a*intact,false,.51f);
            Arc(l,q,w,d,PI,PI,.15f*r,jade,a*intact);
            Arc(l,q,w,d,.19f,PI-.29f,.07f*r,c,a*intact);
        }
        int n=u.Force>.28f?11:7;
        for(int j=0;j<n;j++)
        {
            float f=j*2*PI/n;
            float u0=Clamp01(.26f*pour+t*1.61f-j*.034f);
            if(u0<.06f)continue;
            var offset=Oval(f,.47f)*r*(.77f+.19f*Cos(3*f));
            var end=foot+offset;
            var spot=Vector2.Lerp(q,end,u0)+Vector2.up*(.43f*r*Sin(PI*u0));
            l.Part(offset.y);
            bool back=offset.y>0;
            if(u0<.68f)
                Spine(l,q,spot,offset*.23f,.089f*r,c,a,back);
            Globule(l,spot,.137f*r,u0,Window(u0,.89f,1),c,a,back);
            if(t>.26f&&j%2==0)
            {
                float steam=Window(t,.26f,.96f);
                var wisp=end+Vector2.up*(.94f*steam*r);
                Strand(l,end,wisp,Vector2.left*(.19f*r*Cos(f+7*t)),.06f,f+9*t,.136f*r,c.Core,
                    a*.61f,back);
            }
        }
    }

    /// <summary>展劲以相扣腕环替人扛住肩头。虚弱消退时铜环各自弹开，露出破开的销钉。</summary>
    internal static void ShoulderSeal(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float a=u.Fade,r=p.Scale;
        float slip=Window(u.Turn,.13f,.61f);
        for(int j=-1;j<=1;j+=2)
        {
            var k=new Vector2(j,.16f*j);
            Vector2 at=p.At+k*(r*(.18f+.61f*slip))+
                Vector2.up*r*(.32f*Sin(PI*slip)-.68f*u.Turn*u.Turn);
            bool rear=j>0;
            float roll=.74f*u.Travel+1.51f*slip;
            Vector2 x=Ray(roll*j)*(.48f*r);
            var y=new Vector2(-x.y,x.x)*(.28f+.39f*u.Cock);
            l.Part(k.y);
            for(int side=0;side<2;side++)
            {
                var centre=at+y*(side*.38f);
                Arc(l,centre,x,y,side*PI-.33f,PI-.14f,.12f*r,c,a);
                var stud=centre+((side==0)?x:-x);
                Gloss(l,stud,.12f*r,.87f,Pigment.Rock,a,rear);
                if(slip>0)
                    Spine(l,stud,stud+k*(.39f*r*slip),y*.097f,.071f*r,c,a,rear);
            }
            var raised=at+Vector2.up*slip*r*(.78f+u.Force*.42f);
            if(slip>0)Strand(l,at,raised,x*.38f,.036f,u.Turn,.11f,Pigment.Spirit.Core,a,rear);
        }
    }

    /// <summary>疏风从足边抽去四股滞风。交叉的丝带依次翻出，松脱的绦尾随来风上扬。</summary>
    internal static void SilkLoop(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float a=u.Fade,r=p.Scale;
        int straps=u.Force>.32f?6:4;
        for(int j=0;j<straps;j++)
        {
            float f=2*PI*j/straps;
            float unwind=Window(u.Turn,.041f*j,.66f+.041f*j);
            var outward=Oval(f+unwind+u.Travel,.58f);
            var root=p.At+outward*r*(.13f+unwind*.46f);
            var tip=p.At+outward*r*(.47f+unwind*.31f)+
                Vector2.up*r*(.16f+.83f*unwind)+p.X*r*(.72f*unwind-.36f);
            bool back=outward.y>.02f;
            l.Part(root.y-p.Ground);
            var bow=-outward*r*(.63f-.37f*unwind);
            Strand(l,root,tip,bow,.097f,f+7*p.Time,.132f*r,c.Mid,a,back);
            Strand(l,root+Vector2.up*.049f,tip+Vector2.up*.047f,bow,.097f,f+7*p.Time,.071f*r,c.Core,a,back);
            Gloss(l,tip,.085f*r,.91f,Pigment.Bronze,a,back);
        }
        l.Part(0);
        Knot(l,p.At,.198f*r,1-Window(u.Turn,0,.54f),c,a*(1-u.Turn));
    }
}
