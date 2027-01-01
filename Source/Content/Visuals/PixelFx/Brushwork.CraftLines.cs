using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>同一炉火借鼎或借砧，药性与受力另依各自原术的真实回执。</summary>
internal static partial class Brushwork
{
    /// <summary>藤引山风。两串叶脉依附实有药藤，按拉力逐片转到背面。</summary>
    internal static void VariantFlyingVine(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int leaves=Clamp(CeilToInt(p.Section.magnitude),1,8);
        for(int i=0;i<leaves;i++)
        {
            var q=s.At((i+.47f)/leaves,.17f);
            var dir=Turn(s.X,(i%2==0?1:-1)*(1.03f+.23f*Cos(11*p.Time-i)));
            Leaf(l,q,q+dir*.77f,.23f,p.Time*5+i,Pigment.WildBough,s.A,i%2==0);
        }
    }

    /// <summary>落丹焚鼎。丹丸上方露出翻倒的鼎口，鼎耳和余火随俯冲方向倾倒。</summary>
    internal static void VariantReleasedCinnabar(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var root=s.Point(-.31f,0,.13f);
        var drape=s.Y*(s.R*.41f);
        Arc(l,root,drape,s.X*.21f,.13f,6.28f,.15f,Pigment.Bronze,s.A,s.Behind);
        Arc(l,root+s.X*.07f,drape*.87f,s.X*.17f,0,3.14f,.083f,c,s.A,s.Behind,true);
        Facet(l,root-s.X*.49f,root,drape*.86f,Pigment.Bronze,s.A,true);
        for(int i=-1;i<=1;i+=2)
        {
            var lip=root+drape*i;
            Arc(l,lip,s.X*.17f,s.Y*.14f,.31f,5.61f,.078f,Pigment.Bronze,s.A,s.Behind);
            Blaze(l,lip,-s.X,.37f*s.R,s.Time+i,Pigment.Flame,s.A,true);
        }
    }

    /// <summary>环指落针。金线缠绕银锋，末端出线的一瞬垂下细小的药珠。</summary>
    internal static void VariantGoldenFinger(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<3;j++)
        {
            float turn=10*p.Time+j*.99f;
            var q=s.Point(j*.27f-.47f,0);
            var wide=Turn(s.Y,Sin(turn)*.31f);
            Arc(l,q,s.X*.13f,wide*.33f,turn,4.79f,.069f,Pigment.Bronze,s.A,Sin(turn)>0,true);
        }
        Globule(l,s.Point(.39f,0,-.19f),.11f,s.T,.29f,c,s.A);
    }

    /// <summary>闭脉开生门。三处脉门依次收住，不在预定目标身上预画疗伤。</summary>
    internal static void VariantNewPulse(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        if(p.Section.sqrMagnitude<.09f)
        {
            TwinJade(l,s.At(.17f),.27f,p.Time,.31f,.11f,c,s.A);
            return;
        }
        for(int j=0;j<3;j++)
        {
            float t=(j+1)*.24f;
            var q=s.At(t,.19f);
            float lift=.47f*(1-Window(s.T,t*.43f,t*.43f+.29f));
            Needle(l,q,q+Vector2.up*(.53f+lift)-s.X*.19f,.081f,Pigment.Steel,s.A);
            Arc(l,q,s.Y*.27f,s.X*.19f,.11f,5.9f-3*lift,.073f,c,s.A);
        }
    }

    /// <summary>剔骨寻毒。两片半透明的细匙沿牵线相向合拢，中间留出毒骨的位置。</summary>
    internal static void VariantMarrowProbe(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var span=s.At(.72f,.23f);
        for(int j=-1;j<=1;j+=2)
        {
            var q=s.At(.31f,.17f);
            var end=span+s.Y*j*(.23f-.17f*Sin(PI*s.T));
            Spine(l,q,end,s.Y*j*.39f,.117f,Pigment.Steel,s.A);
            Leaf(l,end,end+s.X*.33f,.14f,p.Time+j,c,s.A);
        }
    }

    /// <summary>销金融骨。金箔沿药滴逐片翻卷，尚在路上时不画对手的骨肉。</summary>
    internal static void VariantMeltingMetal(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int i=0;i<4;i++)
        {
            float t=p.Time*7+i*1.57f;
            var q=Whorl(s,t,.53f,.63f);
            var pole=q-s.X*(.29f+.47f*s.T);
            Fold(l,q,pole,s.Y*.18f,Sin(t),Pigment.Bronze,s.A,Cos(t)>0);
            Globule(l,pole,.13f,s.T,.23f,c,s.A,Cos(t)>0);
        }
    }

    /// <summary>天锤落砧。砧随波走，落锤在前，回澜时锤身先收。</summary>
    internal static void VariantHeavenlyAnvil(InkLines l,in InkPose p,in Pigment c)
    {
        var wave=new FrontArc(p);
        var q=wave.Point(.5f,0,.23f);
        float lift=1-BeatShape.Wave(p.Phase,true);
        Anvil(l,q,.61f,c,p.Working);
        var grip=q+new Vector2(-.61f,.69f+.33f*lift);
        var head=q+Vector2.up*(.63f+.79f*lift);
        Mallet(l,grip,head,.49f,Pigment.Bronze,p.Working);
    }

    /// <summary>开炉试剑。剑脊带一串将红未红的炉火，侧飞时火纹绕背。</summary>
    internal static void VariantTestTempering(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var root=s.Point(-.67f,0);
        for(int j=-1;j<=1;j+=2)
        {
            var q=root+s.Y*j*.23f;
            Spine(l,q,s.Point(.47f,0),s.Y*j*.17f,.13f,c,s.A,j<0);
            Blaze(l,q,Turn(-s.X,.17f*j),.49f,s.Time+j,Pigment.Flame,s.A,j<0);
        }
    }

    /// <summary>解甲横流。错腕时两列断片朝相反方向翻出，亮面贴着本招的锋端。</summary>
    internal static void VariantSweptMail(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var edge=s.Palm(p);
        for(int j=-2;j<=2;j++)
        {
            var q=edge+s.Y*j*.31f-s.X*.13f*Abs(j);
            Lamina(l,q,Turn(s.X,.37f*j),.43f,s.T*4.9f+j,c,s.A,j<0);
        }
    }

    /// <summary>一砧动万器。分悬的青铜小磬按波面到达的时点相继摆动。</summary>
    internal static void VariantTenThousandNotes(InkLines l,in InkPose p,in Pigment c)
    {
        var wave=new FrontArc(p);
        for(int i=0;i<4;i++)
        {
            var toe=wave.Point(.19f+.21f*i,0,.51f);
            var pivot=toe+Vector2.up*.43f;
            l.Line(toe,pivot,.073f,c.Fleck,p.Working);
            Bell(l,toe,.37f,.43f*Sin(12*p.Time-i),i%2==0?Pigment.Bronze:c,p.Working);
        }
    }

    /// <summary>破地钉。露出尾帽的铁楔沿破阵方向逐个压低。真阻挡之外无钉。</summary>
    internal static void VariantBrokenEarth(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int n=Clamp(CeilToInt(p.Section.magnitude*.68f),1,6);
        for(int j=0;j<n;j++)
        {
            float t=(j+.5f)/n;
            var foot=s.At(t)-Vector2.up*.41f;
            var head=foot+Vector2.up*(.44f+.49f*(1-Window(s.T,t*.39f,t*.39f+.21f)))-s.X*.19f;
            l.Part(foot.y-p.Ground);
            Needle(l,foot,head,.13f,Pigment.Steel,s.A);
            Plinth(l,head,.179f,.13f,c,s.A);
        }
    }

    /// <summary>翻阵为牢。三片副翼从行进的旗轴上反扣，终阵仍须等到实际接续。</summary>
    internal static void VariantFoldingCage(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<3;j++)
        {
            float turn=5*p.Time+j*2.0944f;
            var heel=Whorl(s,turn,.69f,.47f)-s.X*.21f;
            var lip=heel+s.X*.79f;
            Facet(l,heel,lip,s.Y*.13f,c,s.A,Cos(turn)>0);
            l.Line(lip,Vector2.Lerp(lip,p.At,.39f),.071f,c.Fleck,s.A,Cos(turn)>0);
        }
    }

    /// <summary>一心三转。分神每路各得一件轴承，实有三路的角度互相错开。</summary>
    internal static void VariantTripleBearing(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float t=s.Time*6.7f+p.Seed*2.0944f;
        var q=s.Point(-.31f,0);
        RingGear(l,q,.39f*s.R,.63f,t,Pigment.Bronze,s.A,s.Behind);
        var pin=q+Oval(t,.63f)*(.37f*s.R);
        l.Line(pin,p.At,.09f,c.Core,s.A,s.Behind);
        Gloss(l,pin,.14f,.83f,c,s.A);
    }

    /// <summary>机臂镇山。臂骨以实有丝线中段折肘，张口的擒爪停在线头。</summary>
    internal static void VariantChainedWrist(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var start=s.At(.07f);
        var elbow=s.At(.43f,.61f);
        var end=s.At(.88f);
        l.Line(start,elbow,.18f,c.Base,s.A,true);
        l.Line(elbow,end,.14f,c.Lit,s.A,true);
        l.Picture(T.BrassJoint,elbow,.44f,p.Time*5,s.A);
        Pincers(l,end,s.X,.41f,1-Window(s.T,.07f,.53f),Pigment.Bronze,s.A);
    }

    /// <summary>穿云梭。过梭处留下两绞细丝，梭尖翻到背面时金线也随之隐藏。</summary>
    internal static void VariantCloudNeedle(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=-1;j<=1;j+=2)
        {
            var tail=s.Point(-1.6f,.27f*j,.23f*Cos(8*s.Time));
            Strand(l,p.At,tail,s.Y*j*.41f,.071f,12*p.Time+j,.071f,
                j>0?Pigment.Bronze.Lit:c.Core,s.A,s.Behind||j>0);
            l.Picture(T.JadeClasp,tail,.34f*s.R,Sin(9*p.Time+j),s.A,s.Behind);
        }
    }

    /// <summary>纬绝经张。错锋只抬起正在经过的经线，过刀后两头分别退开。</summary>
    internal static void VariantSeveredWarp(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var tip=s.Palm(p);
        for(int j=-2;j<=2;j++)
        {
            var q=tip+s.Y*j*.23f;
            float opening=Window(s.T,.27f+j*.047f,.43f+j*.047f);
            for(int side=-1;side<=1;side+=2)
            {
                var end=q+Vector2.up*side*.56f;
                var left=q+Vector2.up*side*opening*.27f+s.X*opening*.13f;
                Strand(l,end,left,-s.X*.17f,.029f,p.Time*13,.061f,side>0?c.Core:c.Lit,s.A,side>0);
            }
        }
    }
}
