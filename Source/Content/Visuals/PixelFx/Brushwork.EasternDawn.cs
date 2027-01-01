using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>金乌的羽、喙、胫与反趾取自同一姿态。亮羽向后翻，拢爪和扑落使用不同的拍子。</summary>
internal static partial class Brushwork
{
    /// <summary>日光轮的火舌向外，内层的金瓤只做缓慢自转。</summary>
    private static void SunDisc(InkLines l,Vector2 at,float r,float t,int teeth,in Pigment c,float a,bool back=false)
    {
        if(r<.031f)return;
        l.Spot(at,r*1.23f,c.Mid,a*.28f,back);
        l.Spot(at,r,c.Base,a,back);
        l.Spot(at,r*.86f,c.Lit,a,back);
        l.Spot(at+new Vector2(-.09f,.14f)*r,r*.69f,c.Core,a,back);
        for(int j=0;j<teeth;j++)
        {
            var d=Oval(j*(2*PI/teeth)+t*.67f,1);
            var side=Vector2.Perpendicular(d);
            Facet(l,at+d*.84f*r,at+(d*(1.19f+.19f*Sin(7*t+j))+.21f*side)*r,side*r*.19f,c,a,back);
        }
    }

    /// <summary>从胫骨到趾节逐段收紧，反趾在后，前趾有三枚。钩尖合拢时收在抓握点。</summary>
    private static void BirdFoot(InkLines l,Vector2 hip,Vector2 catchAt,float size,float grip,
        float side,in Pigment c,float a,bool rear=false)
    {
        var shin=Vector2.Lerp(hip,catchAt,.45f)+new Vector2(side*.24f,.13f)*size;
        var heel=catchAt+Vector2.up*(.51f*size);
        l.Line(hip,shin,.24f*size,c.Edge,a,rear);
        l.Line(shin,heel,.17f*size,c.Base,a,rear);
        l.Line(shin+Vector2.left*.043f,heel,.091f*size,c.Lit,a,rear);
        Gloss(l,heel,.168f*size,.84f,c,a,rear);
        var backToe=heel+new Vector2(-.39f*side,.11f)*size;
        Spine(l,backToe,heel-Vector2.right*.16f*size*side,Vector2.up*.11f*size,.092f*size,c,a,rear);
        for(int j=-1;j<=1;j++)
        {
            var knee=heel+new Vector2(j*.41f,-.23f+.09f*Abs(j))*size;
            var tip=catchAt+new Vector2(j*(.53f-.41f*grip),-.17f+.13f*Abs(j)+grip*.11f)*size;
            l.Line(heel,knee,.137f*size,c.Mid,a,rear);
            l.Line(heel,knee,.069f*size,c.Core,a,rear);
            Spine(l,knee,tip,new Vector2(j*.13f,-.039f)*size,.11f*size,c,a,rear);
        }
    }

    /// <summary>轻扇翼时日轮未落，沉翼时三足先后受力。头冠横向随喙倒换，不把世界的上下倒转。</summary>
    private static void SolarBird(InkLines l,Vector2 at,float size,float clock,float spread,int feet,
        float turn,in Pigment c,float a,bool distant=false)
    {
        var wing=new Pigment("#231d31","#392337","#752e36","#e27533","#ffcf66","#ffe88d");
        var body=at+Vector2.up*size*(1.34f+.14f*Sin(clock-.73f));
        var shoulder=body+Vector2.up*size*.21f;
        for(int j=-1;j<=1;j+=2)
        {
            var d=Vector2.right*j;
            Wing(l,shoulder,d,Vector2.down,size*.91f,clock+.13f*j,spread,.91f,wing,a,true);
        }
        for(int j=-1;j<=1;j++)
        {
            var tip=body+Turn(Vector2.down,.37f*j+.078f*Sin(clock-.31f*j))*size*1.47f;
            Feather(l,body,tip,.17f*size,.39f*j,wing,a,true);
        }
        if(feet>0)
        {
            var sun=body-Vector2.up*(size*1.03f);
            SunDisc(l,sun,size*.57f,clock*.17f,8,c,a,distant);
            for(int j=0;j<feet;j++)
            {
                float side=j==0?-1:j==1?1:0;
                var point=sun+new Vector2(side*.52f,side==0?-.09f:.13f)*size;
                BirdFoot(l,body+Vector2.right*.23f*side*size,point,size*.69f,.61f+.33f*Sin(clock-.41f*j),
                    side==0?1:side,c,a,distant);
            }
        }
        Gloss(l,body,size*.51f,1.2f,wing,a,distant);
        var head=body+new Vector2(Sign(turn)*.12f,.47f+.09f*Sin(clock))*size;
        l.Picture(T.SunMask,head,-Sign(turn)*1.23f*size,.13f*Sin(clock-.41f),a,distant);
    }

    /// <summary>出喙时见乌首，飞离后焰核的翅状流苏卷到身后。</summary>
    internal static void MorningPyre(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var at=p.At;
        var forward=p.X;
        if(p.ActionAge<0)
            l.Picture(T.SunMask,at-forward*r*.51f+Vector2.up*.36f,-Sign(forward.x)*1.49f*r,.16f*forward.y,a,p.Behind);
        Trail(l,p,3.19f*r,.31f*r,c,a*.87f,.17f);
        for(int j=-1;j<=1;j+=2)
        {
            var q=at-forward*r*(.71f+.26f*Cos(p.Time*9))+.67f*p.Y*j;
            Feather(l,at,q,.29f*r,j*.77f,c,a,p.Behind);
        }
        SunDisc(l,at,r*.44f,p.Time,5,c,a,p.Behind);
    }

    /// <summary>虹带沿跳跃的真实抛物线架起，离地和落地都不提前贯通。</summary>
    internal static void RibbonsOfDawn(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        if(p.Path!=null)
        {
            var prev=p.At;
            for(int j=1;j<=13;j++)
            {
                var foot=p.Path.Behind(j*.397f,out float rest);
                if(rest>0)break;
                var q=InkPose.Project(foot);
                l.Part(foot.y-p.Ground);
                for(int k=-2;k<=2;k++)
                {
                    var rise=Vector2.up*(.127f*k);
                    string color=k switch{-2=>"#53368e",-1=>"#cf4370",0=>"#f97a24",1=>"#ffcb4d",_=>"#fff9c4"};
                    l.Line(prev+rise,q+rise,.143f,color,a*(1-.067f*j),true);
                }
                prev=q;
            }
        }
        l.Part(0);
        Feather(l,p.At-.61f*p.X,p.At+p.X,.19f,.39f,c,a);
    }

    /// <summary>焚去覆羽，羽尖先燃，露出暗红羽轴。血气的实际消耗另在扣费点升火。</summary>
    internal static void BurningMantle(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.ActionAge<0?0:p.Phase;
        var q=p.At+Vector2.up*.93f;
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<5;i++)
        {
            float billow=.91f+.11f*Sin(7*p.Time-.51f*i),burn=Clamp01(t*1.67f-i*.15f);
            var end=q+Turn(Vector2.up,-j*(.43f+.41f*i))*r*(1.39f-.087f*i)*billow;
            var ash=Vector2.Lerp(end,q,burn*.89f);
            Feather(l,q,ash,.167f*r,j*.41f,c,a,true);
            if(burn>0)
                Blaze(l,ash,Vector2.up,.39f*r*Sin(burn*PI),p.Time+i*.11f,Pigment.Flame,a);
        }
    }

    /// <summary>吞日从天光中抽出细缕，渐收至胸前，最后一线光消失才显回气。</summary>
    internal static void SwallowDay(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working,r=p.Scale;
        var mouth=p.At+Vector2.up*1.14f;
        var sun=mouth+new Vector2(.41f,1.67f)*(1-t)*r;
        SunDisc(l,sun,r*(.73f-.71f*t),p.Time,9,c,a);
        for(int j=-1;j<=1;j++)
        {
            var q=sun+Vector2.right*j*r*.34f*(1-t);
            var waist=Vector2.Lerp(q,mouth,.46f)+Vector2.right*j*r*.43f*Sin(p.Time*7);
            l.Line(q,waist,.107f,c.Lit,a);
            l.Line(waist,mouth,.089f,c.Core,a);
        }
    }

    /// <summary>日出时暗色地平线沿地面扫开，先见半轮，再见日芒。</summary>
    internal static void DawnHorizon(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0),half=Acos(Clamp(p.Section.x,-1,1));
        var q=p.At+Vector2.up*(1.23f+1.31f*t);
        SunDisc(l,q,.61f+.22f*Sin(PI*t),p.Time,7,c,a,true);
        if(p.ActionAge<0)l.Picture(T.SunMask,q,.96f,.11f,a);
        if(r<.33f)return;
        Arc(l,p.At,p.X*r,p.Y*r,-half,half*2,.34f,c,a*.83f,true,true);
        int n=l.Detail>.41f?17:9;
        for(int j=0;j<n;j++)
        {
            var d=Turn(p.X,half*(2f*(j+.5f)/n-1));
            var root=p.At+d*r;
            float h=(.61f+.33f*Sin(8*t+j*2.7f));
            l.Part(root.y-p.Ground);
            Facet(l,root-d*.29f,root+d*.27f+Vector2.up*h,Vector2.Perpendicular(d)*.17f,c,a*.81f);
        }
    }

    /// <summary>破隐者脚边竖起一道日芒。</summary>
    internal static void NoonRay(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        Facet(l,p.At,p.At+Vector2.up*(1+1.71f*t),Vector2.right*.19f,c,1-t);
        Glint(l,p.At+Vector2.up*1.36f,.57f*(1-t),t*2,c,1-t);
    }

    /// <summary>阳羽是细长穿空的单翎，羽片绕轴摆动，尖端始终顺着受击轴。</summary>
    internal static void SunQuill(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At-.93f*p.X*r;
        Trail(l,p,3.13f*r,.113f*r,c,a,.03f);
        Feather(l,q,p.At+.71f*p.X*r,r*(.19f+.13f*Abs(Sin(p.Time*14))),.49f,c,a,p.Behind);
        Needle(l,p.At+p.X*r,p.At+.31f*p.X*r,.13f*r,c,a,p.Behind);
    }

    /// <summary>第三足从实锁目标头顶探下，抓到实体才落下爪痕。</summary>
    internal static void CatchingClaw(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var grip=p.At+Vector2.up*1.39f;
        if(p.Section.sqrMagnitude<.001f)
        {
            Feather(l,grip,grip+Vector2.up*1.07f,.29f,.41f,c,a);
            return;
        }
        var goal=p.At+p.Section;
        var toe=goal+Vector2.up*(.57f+.86f*(1-Sin(t*PI)));
        var hip=goal+Vector2.up*2.61f+.39f*p.X;
        l.Part(goal.y-p.At.y);
        BirdFoot(l,hip,toe,1.31f,Sin(t*PI),Sign(p.X.x),c,a);
        for(int j=-1;j<=1;j+=2)
            Feather(l,hip,hip+new Vector2(j*.39f,.73f),.21f,j*.31f,c,a);
    }

    /// <summary>扶桑下的影足踩在地上，每拍落羽由双翼循序抛下。</summary>
    internal static void DawnCrown(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Time,r=p.Scale;
        Shade(l,p.At,r,a);
        SolarBird(l,p.At,Min(1.69f,.48f*r),t*5.73f,.69f+.31f*p.Phase,3,p.X.x,c,a);
        if(p.ActionAge<0)return;
        for(int j=0;j<7;j++)
        {
            var d=Turn(p.X,j*.8976f+t*.31f);
            float fall=Repeat(p.Phase+j*.141f,1);
            var q=p.At+d*r*(.43f+.47f*fall);
            l.Part(q.y-p.At.y);
            var tip=q+Vector2.up*(1-fall)*1.61f;
            Feather(l,tip,tip-d*.21f+Vector2.up*.47f,.137f,j*.13f,c,a);
            if(fall>.71f)Blaze(l,q,Vector2.up,.43f,t+j,c,a);
        }
    }

    /// <summary>单轮、重日、初成真影、三足执日。重日分在真实来路的两旁。</summary>
    internal static void ThreeLeggedSun(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var q=p.At+Vector2.up*r*.83f;
        if(p.Seed>=3)SolarBird(l,q,r*1.26f,t*5.19f,.81f+.17f*p.Phase,p.Seed>=4?3:0,p.X.x,c,a,true);
        if(p.Seed>=4)return;
        int n=p.Seed==2?2:1;
        for(int i=0;i<n;i++)
        {
            var at=q+Vector2.up*r*(.57f+.41f*Sin(t*3+i))+Vector2.right*(i*2+1-n)*r;
            SunDisc(l,at,r*(n==2?.57f:.81f),t,9,c,a,true);
        }
    }
}
