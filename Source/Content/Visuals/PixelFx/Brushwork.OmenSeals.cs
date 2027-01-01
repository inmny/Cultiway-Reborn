using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>煞刃沿旧裂合口，心魔从种皮后转脸，劫钱和门神则各自随自己的来向立起。</summary>
internal static partial class Brushwork
{
    /// <summary>百战凝锋。每道豁口各夹一枚破刃，兵锋出手才拼回脊线。</summary>
    internal static void NickedEdge(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float gap=s.Inside?.36f*(1-s.T):.041f*Sin(21*s.Time);
        for(int j=0;j<4;j++)
        {
            int side=(j&1)==0?1:-1;
            var q=s.Point(.67f-.41f*j,side*(gap+.21f));
            var toe=q-s.X*.37f+s.Y*side*.17f;
            Facet(l,q,toe,s.Y*(.13f*s.R),Pigment.Steel,s.A,s.Behind);
            l.Line(q,toe,.059f,Blood.Lit,s.A,s.Behind);
        }
    }

    /// <summary>冲锋鸣鼓。两路军锋各带一面革鼓，前阵鼓槌先落，后阵随势扬起。</summary>
    internal static void DrumRiders(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float sign=(p.Seed&1)==0?1:-1;
        var q=s.Point(-.28f,sign*.63f,.23f);
        float strike=Abs(Sin(p.Time*14+p.Seed*1.57f));
        l.Picture(T.WarDrum,q,.87f*s.R,sign*.13f,s.A,s.Behind);
        var stick=q+s.X*(.21f*strike)+Vector2.up*(.21f+strike*.47f);
        l.Line(stick,stick-s.X*.67f,.091f,c.Lit,s.A);
        Gloss(l,stick,.16f,.89f,Pigment.Bronze,s.A);
    }

    /// <summary>移念入海。念珠带起一枚朝下的潮眼，离体时睁眼，俯冲后没入短潮。</summary>
    internal static void ThoughtSurf(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var seat=s.Point(-.21f,0,-.29f);
        Wavelet(l,seat,s.X,s.R*.72f,.29f+.12f*Sin(p.Time*13),p.Time,Pigment.Moon,s.A,s.Behind);
        Pupil(l,seat+Vector2.up*.18f,s.X,.37f*s.R,Clamp01((1-s.T)*2.1f),-.7f,c,s.A);
    }

    /// <summary>一念心魔。念种前后有两副脸，一副正转明，一副藏在背阴。</summary>
    internal static void TwoFacesOfDesire(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<2;j++)
        {
            float q=s.Time*6.1f+PI*j;
            var at=p.At+Oval(q,.49f)*s.R*.67f;
            bool rear=Sin(q)>0;
            l.Part(at.y-p.At.y);
            Mask(l,at,.51f*s.R,Cos(q),Abs(Sin(p.Time*6+j)),rear?Pigment.Moon:Blood,
                s.A*(rear?.47f:.93f));
        }
    }

    /// <summary>悬钱问路。钱绳向前逐段试探，铜钱停在实际引线内，不借未到手的运数。</summary>
    internal static void WayCoin(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var neck=s.At(.74f,.71f);
        var point=neck+new Vector2(.29f*Sin(6*p.Time),-.84f);
        Strand(l,neck,point,s.X*.19f,.027f,p.Time*9,.071f,c.Lit,s.A);
        Cash(l,point,.49f,p.Time*6.7f,Pigment.Bronze,s.A);
        l.Spot(neck,.13f,c.Core,s.A);
    }

    /// <summary>祸引天灾。两片倒悬的签文随牵线绷紧。没有实效不提前画出灾雷。</summary>
    internal static void TatteredLot(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=-1;j<=1;j+=2)
        {
            var knot=s.At(.53f+.21f*j,.39f);
            var high=knot+Vector2.up*(.68f+.17f*Sin(s.Time*12+j));
            l.Between(T.Writ,knot,high,.39f,s.A,0,j>0);
            Selvedge(l,knot,knot+s.Y*.46f*j-s.X*.21f,Vector2.up*.33f,4.61f,s.Time*9,.13f,Blood,s.A);
        }
    }

    /// <summary>百丈梵音。珠子沿真实波弧错拍滑行，在回澜处聚成金刚结。</summary>
    internal static void PrayerBraid(InkLines l,in InkPose p,in Pigment c)
    {
        var f=new FrontArc(p);
        float returnAt=BeatShape.Wave(p.Phase,true);
        float joint=.5f+.037f*Sin(p.Time*7);
        for(int i=-4;i<=4;i++)
        {
            var q=f.Point(joint+i*(.026f+.063f*returnAt),0,.83f+.14f*Sin(i-p.Time*7));
            if(i==0)Knot(l,q,.29f,.47f,c,p.Working);
            else Gloss(l,q,.14f,.8f,i%2==0?Pigment.Bronze:c,p.Working);
        }
    }

    /// <summary>降魔伏海。降魔杵中部开四刃，锋尾系着从掌前卷起的海沫。</summary>
    internal static void SealBreaker(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.At(.71f,.24f);
        for(int j=-1;j<=1;j+=2)
        {
            var root=q-s.X*.64f;
            var toe=q+s.X*.47f;
            Spine(l,root,toe,s.Y*j*(.33f+.14f*Sin(p.Time*13)),.149f,c,s.A,j>0);
            Wavelet(l,root,s.Y*j,.49f,.24f,p.Time+j,Pigment.Glass,s.A,j>0);
        }
    }

    /// <summary>守土有灵。门神分持两块木牌，左右合缝成一面兽额。</summary>
    internal static void HouseholdSeal(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float split=s.Inside?1-s.T:0;
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+new Vector2(j*(.29f+.38f*split),.07f)*s.R;
            l.Picture(T.SteleLion,q,.73f*s.R,j*split*.51f,s.A,s.Behind);
            l.Line(q-Vector2.up*.33f,q+Vector2.up*.33f,.078f,c.Lit,s.A,s.Behind);
        }
        if(!s.Inside)Wax(l,p.At,.23f*s.R,.17f,Blood,s.A);
    }

    /// <summary>灯照万户。光路抵达哪里，檐角的小灯才悬到哪里。</summary>
    internal static void LightsAtDoors(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int length=Clamp(CeilToInt(p.Section.magnitude/1.66f),1,5);
        for(int j=1;j<=length;j++)
        {
            var q=s.At(j/(float)(length+1),.27f);
            var hook=q+new Vector2(Sin(p.Time*5+j)*.087f,.69f);
            l.Line(hook-s.Y*.17f,hook+s.Y*.17f,.099f,c.Base,s.A);
            l.Line(hook,q,.061f,c.Mid,s.A);
            l.Picture(T.TempleLight,q,.54f,Sin(6*p.Time+j)*.13f,s.A);
        }
    }

    /// <summary>奇兵出隘。两扇斜门沿军锋的真实出口向外翻，门内露出枪簇。</summary>
    internal static void GatesOpen(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var pivot=s.At(.19f,.17f);
        float open=s.Inside?.2f:Window(s.T,0,.32f);
        for(int j=-1;j<=1;j+=2)
        {
            var foot=pivot+s.Y*j*.63f;
            var inner=foot-s.Y*j*.51f*(1-open)-s.X*open*.73f;
            l.Part(foot.y-s.Root.y);
            Plane(l,foot,inner,Vector2.up*.88f,c.Base,s.A*.84f,true);
            for(int i=0;i<3;i++)
            {
                var q=Vector2.Lerp(foot,inner,i*.39f);
                l.Line(q,q+Vector2.up*.98f,.087f,Pigment.Bronze.Lit,s.A,true);
            }
        }
        if(!s.Inside&&p.Section.sqrMagnitude>2.4f)
            l.Between(T.LancerTip,s.At(.28f),s.At(.49f),.21f,s.A);
    }

    /// <summary>孤城落旌。两面残旗各在自身的飞路上受风，旗尾绕过折断的城齿。</summary>
    internal static void FallenBanner(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Point(0,0,.67f);
        for(int j=-1;j<=1;j++)
        {
            var toe=q-s.X*((j+1)*.28f)-Vector2.up*.43f;
            Plinth(l,toe,.147f,.18f+.07f*j,Pigment.Rock,s.A);
        }
        Selvedge(l,q,q-s.X*(1.27f*s.R)+Vector2.up*.39f,s.Y*Sin(6*s.Time)*.21f,7,p.Time*11,.23f,Blood,s.A,s.Behind);
    }

    /// <summary>星火燎原。两颗荧惑各带一束烧卷的赤尾，近时收紧，远时散开。</summary>
    internal static void CinderOrbit(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<3;j++)
        {
            float skew=.41f*(j-1)+.23f*Sin(11*p.Time+p.Seed);
            var end=s.Root-Turn(s.X,skew)*(s.R*(1.17f-.21f*Abs(j-1)));
            Feather(l,p.At,end,.17f*s.R,skew,Pigment.Flame,s.A,s.Behind);
            Glint(l,end,.103f,p.Time*8+j,c,s.A,s.Behind);
        }
    }

    /// <summary>二曜沉潭。两颗卫星绕一枚实芯沉降，前后交越时有一颗被挡住。</summary>
    internal static void DivingLights(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<2;j++)
        {
            float q=p.Time*6+j*PI;
            var near=Whorl(s,q,.81f,.43f);
            var prev=Whorl(s,q-.79f,.81f,.43f);
            bool back=Cos(q)>0;
            l.Part(back?.61f:-.33f);
            Facet(l,prev,near,s.X*.13f,c,s.A,back);
            Gloss(l,near,.21f*s.R,.88f,j==0?Pigment.Flame:Pigment.Glass,s.A,back);
        }
    }
}
