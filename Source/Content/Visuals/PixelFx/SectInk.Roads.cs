using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>象牙金珠随腕离手，念珠的线沿实际行迹逐节拉直。</summary>
    internal static void Bead(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At;
        for(int j=0;j<=6;j++)
        {
            float f=j/6f;
            float radius=p.Scale*(.25f-.085f*f);
            float a=2*PI*f+p.Time*3;
            var pos=p.Phase<.1f || p.Path==null ? Rim(p,a,.54f) :
                InkPose.Project(p.Path.Behind(p.Scale*f*2.15f,out _))+p.Y*.19f*Sin(5*p.Time-j*.84f);
            if(j>0)l.Line(at,pos,p.Scale*.071f,Pigment.Bronze.Edge,p.Working,p.Behind);
            l.Spot(pos,radius,Pigment.Bronze.Mid,p.Working,p.Behind);
            l.Spot(pos+new Vector2(-.27f,.3f)*radius,radius*.57f,Pigment.Bronze.Core,p.Working,p.Behind);
            at=pos;
        }
    }

    /// <summary>钟口纵深与音波前缘分画。</summary>
    internal static void Chime(InkLines l,in InkPose p,in Pigment c)
    {
        WaveBlade(l,p,c);
        var bell=p.At-p.X*.31f*p.Scale;
        l.Picture(T.OilCup,bell,.85f*p.Scale,PI+.18f*Cos(p.Time*12),p.Working,p.Behind);
    }

    /// <summary>金杵有厚柄，短穗在旋转后垂下。</summary>
    internal static void Scepter(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        Wake(l,p,Pigment.Bronze,2.44f,.18f,2);
        l.Between(T.Sundial,p.At-p.X*r,p.At+p.X*r,r*.79f,p.Working,rear:p.Behind);
        var head=p.At+p.X*r*.75f;
        l.Picture(T.GoldCore,head,r*.81f,p.Time*5,p.Working,p.Behind);
        l.Between(T.Cord,p.At-p.X*r*.92f,p.At-p.X*r*1.63f+p.Y*.26f*Sin(8*p.Time),.28f*r,p.Working,rear:p.Behind);
    }

    /// <summary>每一步有前后掌和渐隐的金痕。</summary>
    internal static readonly InkPattern GoldSteps=ThreadInk.Flight(T.GoldCore,3,1.77f,true);

    /// <summary>金身踞后，施印的肩、肘、掌各自转动。掌影压下的时点读取已发出的掌数。</summary>
    internal static void Buddha(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,h=Min(3.9f,r),t=p.Time,a=p.Working;
        var dye=Pigment.Bronze;
        var basePoint=Rim(p,PI*.5f,.29f);
        var head=basePoint+Vector2.up*(h*(.78f+.04f*Sin(t*3.5f))*SmoothStep(.03f,1,t*4));
        l.Spot(p.At,r*.94f,dye.Base,.26f*a,true,.71f);
        for(int j=0;j<14;j++)
        {
            float f=j*PI/7+t*.37f;
            var pt=head+new Vector2(Cos(f),Sin(f))*h*.62f;
            l.Spot(pt,h*.052f,dye.Lit,a,true);
            l.Line(pt,Vector2.Lerp(pt,head,.23f),h*.023f,dye.Core,a*.69f,true);
        }
        l.Picture(T.Enlightened,head,.88f*h,0,a,true,basePoint.y-head.y);
        for(int j=-1;j<=1;j+=2)
        {
            float stroke=p.ActionAge<0?0:Pow(1-Clamp01(p.Phase+(j==1?0:.19f)),2);
            var shoulder=basePoint+new Vector2(j*.35f,.29f)*h;
            var elbow=shoulder+new Vector2(.42f*j,-.29f+.21f*Sin(4*t+j))*h;
            var hand=Vector2.Lerp(elbow+Vector2.up*.62f*h,p.At+Vector2.right*j*.16f*r,stroke);
            l.Between(T.CloudCuff,shoulder,elbow,h*.49f*j,a,rear:true);
            l.Between(T.CloudCuff,elbow,hand,h*.34f*j,a,rear:true);
            l.Picture(T.Gauntlet,hand,h*(.34f+.22f*stroke),j*.27f,a,true,basePoint.y-hand.y);
            for(int n=-2;n<=2;n++)
            {
                var from=hand+Vector2.right*(n*.056f*h);
                var tip=from+new Vector2(j*.08f+n*.025f,.33f-.04f*Abs(n)-.23f*stroke)*h;
                l.Line(from,tip,h*.049f,dye.Lit,a,true);
            }
        }
        Ring(l,p,dye,.35f+.52f*p.Phase,1-p.Phase);
    }

    /// <summary>纸灯摇摆，流苏低于灯壳，香烟从来路升起。</summary>
    internal static void Votive(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Flame,1.82f,.18f);
        float angle=.22f*Sin(p.Time*8.1f+p.Seed);
        l.Picture(T.TempleLight,p.At,p.Scale*.94f,angle,p.Working,p.Behind);
        l.Spot(p.At,p.Scale*.19f,Pigment.Flame.Core,p.Working*(.67f+.28f*Sin(17*p.Time)),p.Behind);
    }

    /// <summary>护宅牒正背翻转，触及前回正。</summary>
    internal static void WardTablet(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,1.67f,.26f,2);
        var axis=Vector2.up*p.Scale*.88f;
        l.Between(T.Writ,p.At-axis,p.At+axis,(.26f+.67f*Abs(Cos(p.Time*8)))*p.Scale,p.Working,rear:p.Behind);
    }

    /// <summary>角楼的柱脚、檐口和廊下灯分别挂到同一地面。</summary>
    private static void House(InkLines l,Vector2 root,float h,float t,float a,bool rear)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var foot=root+Vector2.right*(j*.33f*h);
            l.Between(T.Pillar,foot,foot+Vector2.up*.64f*h,h*.17f,a,-h*.3f,rear);
        }
        l.Picture(T.Eave,root+Vector2.up*h*.66f,h*1.24f,0,a,rear,-h*.66f);
        l.Picture(T.TempleLight,root+Vector2.up*h*.35f,h*.38f,.16f*Sin(t*6),a,rear,-h*.36f);
    }

    internal static void LampHouse(InkLines l,in InkPose p,in Pigment c) =>
        House(l,p.At,p.Scale,p.Time,p.Working,true);

    /// <summary>沿真实神域边界点灯。楼角起于后排，前景保留人物出路。</summary>
    internal static void CityLamps(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        Ring(l,p,Pigment.Bronze,.95f,.65f);
        for(int j=0;j<12;j++)
        {
            float b=j*PI/6;
            var q=Rim(p,b,.83f);
            bool rear=Sin(b)>0;
            float rise=SmoothStep(0,1,t*5-j%4*.33f);
            float size=Min(r,4.7f)*(.42f+.11f*Sin(b))*rise;
            if(j%2==1 && rear)House(l,q,size,t+j,a,true);
            else
            {
                var top=q+Vector2.up*size*(.38f+.11f*Sin(5*t+b));
                l.Picture(T.OilCup,top,size*.43f,0,a,rear,q.y-top.y);
                l.Spot(top,size*.13f,c.Core,a*.73f,rear);
            }
            if(j%3==(int)p.Extrusion.x%3)
                l.Line(q,Vector2.Lerp(q,p.At,p.Phase),.029f*r,c.Lit,a*(1-p.Phase),true);
        }
    }

    /// <summary>翅根绕胸口交替开合，复翅落后一拍。</summary>
    internal static void MoonMoth(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,2.57f,.16f,2);
        for(int j=-1;j<=1;j+=2)
        for(int k=0;k<2;k++)
        {
            float t=11*p.Time+.45f*p.Seed-.67f*k;
            var tip=p.At+p.Y*j*(.78f+.48f*Sin(t))*(1-k*.35f)+p.X*(.36f-.85f*k)*p.Scale;
            l.Between(k==0?T.GlassWing:T.DreamPetal,p.At,tip,.69f*j*p.Scale,p.Working,p.At.y-tip.y,p.Behind);
        }
        l.Picture(T.SilkEye,p.At,p.Scale*.7f,.04f,p.Working,p.Behind);
    }

    /// <summary>夜砂沉降，阴河与忘川有各自的流向。</summary>
    internal static readonly InkPattern SleepDust=ThreadInk.Flight(T.TimeSand,5,1.72f);
    internal static readonly InkPattern SpiritFord=ThreadInk.Eddy(T.Koi,2,-2.41f,.17f);
    internal static readonly InkPattern ForgetWave=ThreadInk.Flight(T.Koi,3,2.23f,true);

    /// <summary>船篷、船舷与水面倒影分别取当前摆渡点。夜渡时两岸花影向内收拢。</summary>
    internal static void NightFerry(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        l.Spot(p.At,r*.88f,c.Base,a*.45f,true,.64f);
        for(int i=0;i<9;i++)
        {
            float f=i*PI*2/9-t*.88f;
            var q=Rim(p,f,.78f);
            var h=Vector2.up*r*(.36f+.17f*Cos(4*t+f));
            l.Between(T.DreamPetal,q,q+h,r*.26f,a,-h.y*.5f,Sin(f)>0);
        }
        var keel=Rim(p,t*1.57f,.58f);
        float w=Min(2.17f,.69f*r);
        bool rear=keel.y>p.At.y;
        l.Spot(keel,w*.64f,c.Lit,a*.58f,true,.21f);
        l.Picture(T.Skiff,keel+Vector2.up*(.18f*w),w,.12f*Sin(t*5),a,rear,-w*.18f);
        l.Picture(T.Shade,keel+Vector2.up*(.44f*w),.5f*w,0,a,rear,-w*.42f);
        l.Picture(T.OilCup,keel+new Vector2(.33f,.38f)*w,w*.23f,.14f*Cos(8*t),a,rear,-w*.38f);
    }

    /// <summary>牵线依附实际轨迹，在折点外侧再摆一次。</summary>
    internal static void RedKnot(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Flame,2.51f,.18f,2);
        l.Picture(T.Cord,p.At,p.Scale*1.33f,.21f*Sin(10*p.Time),p.Working,p.Behind);
    }
    /// <summary>钉柄红缨沿真实来路垂下。</summary>
    internal static void DebtSpike(InkLines l,in InkPose p,in Pigment c)
    {
        RedKnot(l,p,c);
        l.Between(T.Needle,p.At-p.X*p.Scale*.72f,p.At+p.X*p.Scale*1.37f,p.Scale*.62f,p.Working,rear:p.Behind);
    }
    internal static readonly InkPattern Twist=ThreadInk.Court(T.Cord,4,.41f,-2.37f,true);

    /// <summary>六个结眼架起经纬，逐段连接被压制的地面。</summary>
    internal static void FateLoom(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<6;j++)
        {
            float b=j*PI/3;
            var node=Rim(p,b,.87f);
            float r=p.Scale;
            bool rear=Sin(b)>0;
            for(int k=1;k<=2;k++)
            {
                var end=Rim(p,b+PI*k/3,.87f);
                var last=node;
                for(int m=1;m<=6;m++)
                {
                    float f=m/6f;
                    var q=Vector2.Lerp(node,end,f)+Vector2.up*r*(.23f*Sin(PI*f)*Sin(6*p.Time+f+j));
                    l.Line(last,q,.048f*r,"#6b1839",p.Working,true);
                    l.Line(last+Vector2.up*.04f,q+Vector2.up*.04f,.019f*r,"#ff9663",p.Working,true);
                    last=q;
                }
            }
            l.Picture(T.Cord,node,r*.29f,.19f*Sin(4*p.Time+j),p.Working,rear);
            l.Spot(Vector2.Lerp(node,p.At,p.Phase),r*.063f,c.Core,p.Working,true);
        }
    }

    /// <summary>残生灯芯脱离灯盏后，灯下的冷焰顺实轨回抽。</summary>
    internal static void SoulFlame(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Spirit,2.68f,.22f,2);
        l.Picture(T.OilCup,p.At,p.Scale*.88f,.14f*Sin(7*p.Time),p.Working,p.Behind);
        l.Spot(p.At+Vector2.up*p.Scale*.34f,p.Scale*.25f,Pigment.Spirit.Lit,p.Working,p.Behind,1.41f);
    }
    internal static void HaloBlade(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,c,1.78f,.18f);
        for(int j=0;j<2;j++)
        {
            float turn=p.Time*7+j*PI;
            l.Picture(T.Koi,Rim(p,turn,.39f),p.Scale,turn,p.Working,p.Behind);
        }
    }
    /// <summary>六路灯下依次开门。外围水脉与内圈双鱼逆向转动。</summary>
    internal static void Afterlife(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        Ring(l,p,Pigment.Spirit,.89f,.68f);
        l.Spot(p.At,r*.54f,c.Edge,.47f*a,true,.73f);
        for(int j=0;j<6;j++)
        {
            float b=j*PI/3+t*.36f;
            bool rear=Sin(b)>0;
            var root=Rim(p,b,.81f);
            float light=Repeat(6+p.Extrusion.x-p.Phase-j,6);
            float height=Min(2,r*(.42f+.24f*Clamp01(1-light)));
            l.Between(T.Pillar,root,root+Vector2.up*height,r*.14f,a,-.5f*height,rear);
            l.Picture(T.OilCup,root+Vector2.up*height,r*.23f,0,a,rear,-height);
            if(light<1)l.Line(root,p.At,r*.061f,c.Core,a*(1-light),true);
        }
        for(int j=0;j<2;j++)
        {
            float turn=-3*t+PI*j;
            l.Picture(T.Koi,Rim(p,turn,.27f),r*.42f,turn-PI*.5f,a,true);
        }
    }
}
