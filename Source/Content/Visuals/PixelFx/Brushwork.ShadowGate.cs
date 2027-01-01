using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>影随地走，月随轮转。月相、纸钱、断辉的剪刀与背后法相各自依时取样。</summary>
internal static partial class Brushwork
{
    /// <summary>背光月轮在受光面以外留出真实缺弧，阴影与月光一并跟着出手方向走。</summary>
    private static void Crescent(InkLines l,Vector2 at,float r,float open,float tilt,in Pigment c,float a,bool rear=false)
    {
        if(r<=.04f)return;
        l.Spot(at,r*1.06f,c.Edge,a*.71f,rear);
        l.Spot(at,r,c.Lit,a,rear);
        var high=at+Ray(tilt)*(r*(.11f+open*.87f));
        l.Spot(high,r*.91f,c.Base,a*.94f,rear);
        Arc(l,at,new(r,0),new(0,r),tilt+1.19f,3.81f,.081f,c,a,rear,true);
        Glint(l,at+Ray(tilt+2.67f)*r,.19f*r,tilt,c,a,rear);
    }

    /// <summary>月蚀。保留完整的二十四张月相，背后两层薄云仅在月体经过处交错。</summary>
    internal static void Penumbra(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path!=null)
            for(int i=1;i<=3;i++)
            {
                var point=p.Path.Behind(i*.71f*p.Scale,out float rest);
                if(rest>.031f)break;
                var q=InkPose.Project(point)+p.Y*Sin(p.Time*6-i)*.48f;
                l.Part(point.y-p.Ground);
                Vapour(l,q,p.Scale*.63f,.17f,p.Time-i*.21f,c,p.Working*(.61f-.14f*i),true);
            }
        l.Part(0);
        SkyInk.Moon(l,p,c);
    }

    /// <summary>汲影收拢脚下最后两缕暗色，真正抽取仍由旧法体从对方影中结算。</summary>
    internal static void PinchedShade(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.23f,-.23f);
        for(int i=0;i<3;i++)
        {
            var root=p.At+p.X*(.74f+.37f*i)+p.Y*(i-1)*.41f;
            var q=Vector2.Lerp(root,m.Hand,m.Open);
            l.Spot(root,.31f,c.Edge,m.Amplitude*.69f,true,.43f);
            Spine(l,root,q,Vector2.up*.39f+m.Y*.21f*(i-1),.123f,c,m.Amplitude);
        }
    }

    /// <summary>伏影将剪下的人影贴地放倒。影的头冠先沿地面滑走。</summary>
    internal static void LaidSilhouette(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var foot=p.At+p.X*.39f;
        var d=Vector2.Lerp(Vector2.up,p.X,m.Open);
        var at=foot+d*(.87f+m.Open*.63f+m.Out*.42f);
        l.Spot(at,.34f,c.Edge,m.Amplitude*.77f,true,.51f);
        for(int j=-1;j<=1;j+=2)
            Spine(l,foot+p.Y*j*.17f,at,p.Y*j*.19f,.27f,c,m.Amplitude*.77f,true);
        l.Line(at-p.Y*.17f,at+p.Y*.17f,.071f,c.Lit,m.Amplitude,true);
    }

    /// <summary>五指投出兽首的手影，拇指一屈，足下阴爪应声合拢。</summary>
    internal static void HandShadow(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.12f);
        var thumb=m.Hand+m.X*.25f;
        Shade(l,thumb,.73f,m.Amplitude);
        for(int i=-2;i<=2;i++)
        {
            var root=m.Hand+p.Y*(i*.15f);
            var tip=thumb+Turn(m.X,i*(.39f-.27f*m.Open))*(.79f-.13f*Abs(i));
            Spine(l,root,tip,Vector2.up*(.09f+.17f*m.Open),.139f,c,m.Amplitude);
        }
        Gloss(l,thumb,.14f,.56f,c,m.Amplitude);
    }

    /// <summary>断辉双剪错锋，从掌心剪断残存的一缕灯色。</summary>
    internal static void SnuffShears(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.11f);
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(p.X,j*(.71f-.83f*m.Open));
            var hinge=m.Hand-d*.29f;
            Arc(l,hinge,new(.17f,0),new(0,.14f),0,2*PI,.068f,Pigment.Bronze,m.Amplitude);
            Facet(l,m.Hand,m.Hand+d*.93f,p.Y*.14f,c,m.Amplitude);
        }
        if(m.Open<.87f)l.Line(m.Hand+m.X*.61f-Vector2.up*.61f,m.Hand+m.X*.61f+Vector2.up*.61f,
            .093f,Pigment.Bronze.Lit,m.Amplitude);
    }

    /// <summary>冢间风卷起引魂纸，纸角背光，纸钱只沿已经走过的风隙翻动。</summary>
    internal static void FuneralDraft(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var q=p.At+p.X*.49f*r;
        var n=Vector2.Perpendicular(p.X);
        for(int i=-1;i<=1;i+=2)
        {
            var rear=p.At-p.X*r*1.36f+n*r*i*.46f;
            Strand(l,rear,q,n*r*i*.41f,.13f,p.Time,.23f*r,c.Base,a,p.Behind);
            Strand(l,rear,q,n*r*i*.41f,.13f,p.Time,.089f*r,c.Lit,a,p.Behind);
        }
        if(p.Path!=null)for(int j=1;j<=5;j++)
        {
            var at=p.Path.Behind(.67f*r*j,out float rest);
            if(rest>.02f)break;
            var pos=InkPose.Project(at)+p.Y*Sin(9*p.Time+j);
            l.Part(at.y-p.Ground);
            Cash(l,pos,.26f*r,p.Time*9+j,Pigment.Rock,a*(1-j*.11f));
        }
    }

    /// <summary>寒煞卷过水面，背后的月沿原判定起落。寒气留在逐步缩小的暗面内。</summary>
    internal static void DarkEstuary(InkLines l,in InkPose p,in Pigment c)
    {
        SkyInk.Night(l,p,c);
        for(int j=0;j<5;j++)
        {
            var d=Ray(1.26f*j+p.Time*.39f);
            var foot=p.At+d*p.Scale*.78f;
            float t=Repeat(p.Time*.66f+j*.39f,1);
            var q=Vector2.Lerp(foot,p.At,t)+Vector2.up*.69f*t;
            l.Part(foot.y-p.Ground);
            Spine(l,foot,q,Vector2.Perpendicular(d)*.27f,.13f,c,p.Working*Sin(PI*t),true);
        }
    }

    /// <summary>太阴幽界。朔月绕楼，玉兔捣药，最上一层檐角对着月色展开。</summary>
    internal static void LunarLodge(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var toe=p.At+Vector2.up*r*1.24f;
        var high=toe+Vector2.up*r*(.69f+.24f*p.Seed);
        Crescent(l,high,r*(.57f+.22f*p.Seed),.67f+.27f*Sin(1.61f*t),.47f+t*.27f,c,a,true);
        if(p.Seed>=2)
        {
            int n=p.Seed==4?3:1;
            for(int i=0;i<n;i++)
            {
                var q=toe+new Vector2((i-(n-1)*.5f)*1.41f,i==1?.21f:-.19f)*r;
                Slab(l,q,new(.59f*r,.043f),new(-.14f,.23f*r),Vector2.up*.67f*r,c,a,true);
                l.Picture(T.MoonEave,q+Vector2.up*.79f*r,1.83f*r,.014f*Sin(t),a,true);
            }
        }
        if(p.Seed>=3)
        {
            float beat=.5f+.5f*Sin(7.71f*t);
            var rabbit=toe+new Vector2(-1.39f,.09f+.11f*beat)*r;
            l.Picture(T.MoonHare,rabbit,.94f*r,.13f*beat,a,true);
            var bowl=rabbit+new Vector2(.52f,-.27f)*r;
            l.Spot(bowl,.29f*r,Pigment.Bronze.Mid,a,true,.61f);
            l.Line(bowl+Vector2.up*beat*.39f*r,bowl+new Vector2(-.19f,.71f+.39f*beat)*r,
                .116f*r,Pigment.Bronze.Lit,a,true);
        }
    }
}
