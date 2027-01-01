using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>手势随真实的收掌与松手运动。甲叶、卷轴、链节和匣扣都能独立装配。</summary>
internal static partial class Brushwork
{
    /// <summary>收掌、翻腕、放手三势。收势只由起效时留下的方向驱动，不随随后转身而转。</summary>
    private readonly struct Mudra
    {
        internal readonly Vector2 Root,Hand,X,Y;
        internal readonly float Open,Out,Amplitude,Size,Angle;
        internal Mudra(in InkPose p,float side=0,float high=0,float lead=.48f)
        {
            Size=p.Scale;
            X=p.X;
            Y=p.Y;
            bool sent=p.ActionAge>=0;
            Out=sent?Clamp01(p.Phase):0;
            Open=sent?1:SmoothStep(0,1,p.Phase);
            Angle=Open*.5f+Out*.66f;
            Amplitude=p.Working*(1-Out*Out);
            Root=p.At+Vector2.up*(.53f+high);
            float stretch=Open*(lead+.12f*Sin(PI*Open))-.23f*Sin(Out*PI*1.28f);
            Hand=Root+X*(.26f+stretch)+Y*(side+.22f*Sin(2*PI*Angle))+
                Vector2.up*(.37f*Open+.13f*Sin(Open*PI)-Out*.28f);
        }
    }

    /// <summary>翻卷的甲叶。吊孔和搭边始终在厚面之上，侧转时只见金属薄刃。</summary>
    private static void Lamina(InkLines l,Vector2 pin,Vector2 d,float r,float roll,
        in Pigment c,float a,bool rear=false)
    {
        Vector2 w=Vector2.Perpendicular(d)*(.33f+.67f*Abs(Cos(roll)))*r;
        Vector2 h=d*r;
        Vector2 baseAt=pin+h*.78f;
        var lead=baseAt-w*.77f;var tail=baseAt+w*.77f;
        var tip=pin+h*1.5f;
        Plane(l,pin-w*.77f,pin+w*.77f,h*.78f,c.Base,a,rear);
        l.Face(lead,tail,tip,c.Mid,a,rear);
        l.Face(pin-w*.74f,lead,tip,c.Lit,a,rear);
        l.Face(pin,tail,tip,c.Base,a*.54f,rear);
        l.Line(pin-w*.76f,pin+w*.76f,.061f,c.Edge,a,rear);
        l.Line(tail,tip,.074f,c.Edge,a,rear);
        l.Line(pin-w*.55f,lead,.061f,c.Core,a,rear);
        l.Spot(pin+h*.27f,.11f*r,c.Core,a,rear);
    }

    /// <summary>缠针线轴只送出本次领针。其余针身仍用分开的真实飞行体。</summary>
    internal static void NeedleReel(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.24f);float u=m.Open-m.Out,r=.43f*m.Size,a=m.Amplitude;
        var at=m.Hand-m.Y*.31f;
        var x=Turn(m.X,1-u*1.54f)*r;
        var y=Vector2.Perpendicular(x)*.64f;
        Plane(l,at-x,at+x,y*.86f,c.Base,a);
        for(int j=-1;j<=1;j+=2)
        {
            var h=at+x*j+y*.41f;
            l.Line(h-y,h+y,.121f,c.Edge,a);
            l.Line(h-y,h+y,.076f,c.Lit,a);
        }
        for(int i=-2;i<=2;i++)
        {
            var q=at+x*.28f*i;
            l.Line(q,q+y*.84f,.074f,i%2==0?c.Lit:c.Mid,a);
        }
        var first=at+x*.64f;
        var tip=m.Hand+m.X*(.17f+.34f*m.Open+1.09f*m.Out);
        Spine(l,first,tip,m.Y*(.51f*(1-u)),.057f,c,a);
        Glint(l,tip,.154f,m.Angle*PI,c,a);
    }

    /// <summary>回甲先翻掌露内衬，弹回时第二层反向合拢。</summary>
    internal static void InsetMail(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.21f);
        float n=m.Open-m.Out;
        for(int j=-1;j<=1;j++)
        {
            var d=Turn(m.X,j*(.48f+.69f*n)-.87f+.97f*n);
            var pin=m.Hand+d*(.17f+.27f*n);
            Lamina(l,pin,d,.34f*m.Size,j+n*PI,c,m.Amplitude);
        }
    }

    /// <summary>钩尾逐环脱手。发力后卷轴从松到绷，接触后的牵引另外表现。</summary>
    internal static void ChainRelease(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.24f);
        for(int j=0;j<5;j++)
        {
            float f=j*.25f;
            var q=m.Hand+m.X*(f*(.43f*m.Open+1.21f*m.Out)-.53f)+
                Vector2.down*(.36f*Sin(f*PI)*(1-m.Out)+.13f*Cos(f*4+m.Open*5));
            Arc(l,q,new(.153f,0),new(0,(j&1)!=0?.05f:.117f),0,PI*2,.071f,c,m.Amplitude);
        }
    }

    /// <summary>铁锈沿接缝剥离。逆向锻接时从四角归齐，合缝才有亮线。</summary>
    private static void Seam(InkLines l,in InkPose p,in Pigment c,bool weld)
    {
        var m=new Mudra(p,.09f,.24f);
        for(int i=0;i<4;i++)
        {
            float t=Window(m.Open,.11f*i,.67f+.11f*i);
            float gap=weld?1-t:t;
            var v=Turn(m.X,(i-1.5f)*1.39f);
            var at=m.Hand+v*(.19f+.52f*gap+m.Out*.33f);
            Lamina(l,at,Turn(-v,gap*1.07f),.23f*m.Size,gap*1.3f+i,c,m.Amplitude);
            if(weld)l.Line(at,m.Hand,.065f,c.Core,m.Amplitude*t);
            else l.Spot(at+Vector2.down*gap*.51f,.103f,c.Mid,m.Amplitude*t);
        }
    }

    /// <summary>以锈蚀开缝。</summary>
    internal static void RustCast(InkLines l,in InkPose p,in Pigment c)=>Seam(l,p,c,false);
    /// <summary>冷锻熔合。</summary>
    internal static void ColdForge(InkLines l,in InkPose p,in Pigment c)=>Seam(l,p,c,true);

    /// <summary>以指背挑轮，弧刃在脱手前由侧立转向平掷。</summary>
    internal static void DiscFlick(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.27f);
        float bank=.68f-.41f*m.Open+.23f*m.Out;
        for(int j=0;j<3;j++)
        {
            float angle=m.Angle*6.1f+j*PI*2/3;
            float r=m.Size*(.49f+.28f*m.Open+.4f*m.Out);
            Arc(l,m.Hand,new(r,0),new(0,r*bank),angle,1.23f,.119f,c,m.Amplitude,false,true);
        }
    }

    /// <summary>举锤先垂坠，落腕后锤绦依惯性朝上甩起。</summary>
    internal static void LeadTassel(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.17f,.32f,.23f);
        var end=m.Hand-m.X*.54f*m.Open+Vector2.up*(1.45f*m.Out-.76f+.14f*m.Open);
        Spine(l,m.Hand,end,m.Y*(-.36f+.41f*m.Out),.114f,c,m.Amplitude);
        Knot(l,end,.19f,.88f,Pigment.Bronze,m.Amplitude);
        for(int j=-1;j<=1;j+=2)
            l.Line(end,end+new Vector2(j*.13f,.91f*m.Out-.42f),.082f,"#e74e36",m.Amplitude);
    }

    /// <summary>沉钉先锁定钉眼，随下压而收成针孔。</summary>
    internal static void NailEye(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.31f);
        var q=m.Hand+Vector2.up*(.35f-.71f*m.Out);
        float r=(.63f-.31f*m.Open)*m.Size;
        for(int i=0;i<4;i++)
        {
            float f=i*PI*.5f+m.Open*.74f;
            var d=Ray(f)*r;
            Facet(l,q+d*1.47f,q+d*.3f,Vector2.Perpendicular(d)*.35f,c,m.Amplitude);
        }
        l.Spot(q,.088f,c.Core,m.Amplitude);
    }

    /// <summary>从真正交出的原料处拉起含矿磁屑，靠近掌心后压成一块。</summary>
    internal static void Filings(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        if(p.ActionAge<0){NailEye(l,p,c);return;}
        for(int i=0;i<5;i++)
        {
            float t=Window(p.Phase,.044f*i,.61f+.066f*i);
            var foot=p.At+p.Section*t;
            var q=foot+Vector2.up*(.34f+.67f*t+3.6f*t*(1-t))+p.Y*((i-2)*.21f*Sin(PI*t));
            l.Part(foot.y-p.Ground);
            Slab(l,q,new(.16f,.037f),new(-.08f,.096f),Vector2.up*(.14f+.08f*t),c,a);
            if(i<3)Glint(l,q,.14f,t*PI,c,a*t);
        }
    }

    /// <summary>背甲从脊骨折向胸前，左右两侧相隔半拍。</summary>
    internal static void GoldenHarness(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var at=p.At+(p.ActionAge<0?Vector2.zero:p.Section);
        if(p.ActionAge<0){InsetMail(l,p,c);return;}
        for(int side=-1;side<=1;side+=2)
        for(int j=0;j<3;j++)
        {
            float fold=Window(t,j*.078f+(side+1)*.048f,.44f+j*.109f);
            float angle=PI*(.73f-.96f*fold);
            var baseAt=at+new Vector2(side*(.28f+.68f*Cos(angle)),Sin(angle)*.56f);
            var pin=baseAt+Vector2.up*(1.46f-.31f*j);
            l.Part(baseAt.y-p.Ground);
            Lamina(l,pin,new Vector2(-side*.24f,-.97f),.37f*p.Scale,angle,c,p.Working);
            if(fold>.95f)l.Spot(pin,.077f,c.Core,p.Working);
        }
    }

    /// <summary>庚金剑阵的开匣。剑从背后排开的匣槽出锋，出空一槽才收一枚扣。</summary>
    internal static void SwordVault(InkLines l,in InkPose p,in Pigment c)
    {
        var ranks=new RankLine(p,8);
        int slots=ranks.Slots;
        float u=p.Extrusion.x,a=p.Working,r=p.Scale;
        var shoulder=p.At+Vector2.up*(1.29f+.39f*u);
        for(int j=0;j<slots;j++)
        {
            if(!ranks.Present(j))continue;
            float step=(j+.5f)/slots-.5f;
            var shaft=Turn(Vector2.up,step*(1.16f+1.83f*a*u)+p.X.x*.21f);
            var normal=Vector2.Perpendicular(shaft);
            var q=shoulder+normal*(-step*.51f*r);
            var tip=q+shaft*r*(.61f+.95f*u+.33f*Cos(step*4)+.09f*Sin(p.Time*4+j));
            l.Line(q,tip,.32f*r,c.Edge,a*.78f,true);
            l.Line(q+normal*.08f*r,tip+normal*.08f*r,.08f*r,c.Lit,a,true);
            var end=tip-shaft*.18f;
            l.Line(end-normal*.16f,end+normal*.16f,.118f,c.Mid,a,true);
            if(ranks.Waiting(j))
                Facet(l,tip,tip+shaft*(.23f+.42f*a),normal*.16f,c,a,true);
            else Glint(l,tip,.13f+.16f*u,.52f,c,a*(1-p.Phase),true);
        }
        if(p.Seed>=3)
            Arc(l,shoulder,new(r*1.24f,0),new(0,r*.61f),.24f,PI-.48f,.117f,Pigment.Bronze,a,true);
    }
}
