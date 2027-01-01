using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>卦、砂盘、星图用实有的缝隙和来向，镖、契与铜钱从不同的笔势承接收束。</summary>
internal static partial class Brushwork
{
    /// <summary>白龟照隙。龟甲向光轻转，卦缝只沿已经伸出的主纹结霜。</summary>
    internal static void VariantPaleTortoise(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var top=s.At(.31f,.36f);
        var ivory=new Pigment("#28333d","#55665b","#879c87","#dbddae","#fcffee","#efbd72");
        Carapace(l,top,.61f,Window(s.T,.07f,.46f),ivory,s.A);
        if(p.Section.sqrMagnitude>.71f)
            Needle(l,s.At(.69f,.27f),top,.097f,ivory,s.A);
    }

    /// <summary>离火解厄。离中虚，卦爻随实在绷起的卦线张开。</summary>
    internal static void VariantLiFire(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var o=s.At(.61f,.19f);
        for(int row=-1;row<=1;row++)
        {
            var centre=o+Vector2.up*.26f*row;
            float gap=row==0?.19f:0;
            for(int side=-1;side<=1;side+=2)
            {
                var lip=centre+Vector2.right*(side*(.33f+.19f*Sin(PI*s.T)));
                l.Line(centre+Vector2.right*side*gap,lip,.133f,Pigment.Bronze.Mid,s.A);
                l.Line(centre+Vector2.right*side*gap,lip,.061f,Pigment.Flame.Core,s.A);
            }
        }
        Glint(l,o,.17f,s.Time*9,c,s.A);
    }

    /// <summary>截江断流。分水桩抵着灵砾的切向前行，桩侧的水纹自行后分。</summary>
    internal static void VariantEarthSpur(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var bow=s.Point(.47f,0);
        for(int i=-1;i<=1;i+=2)
        {
            var heel=s.Point(-.39f,.51f*i);
            Facet(l,heel,bow,s.X*.21f,Pigment.Rock,s.A,s.Behind);
            Wavelet(l,heel,-s.X,s.R*.51f,.14f,p.Time+i,Pigment.Glass,s.A,s.Behind);
        }
        l.Line(p.At,bow,.097f,c.Core,s.A);
    }

    /// <summary>千峰拱穴。山形收成一处穴心，旋而渐止，背光的岩层先下沉。</summary>
    internal static void VariantDragonsNest(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<5;j++)
        {
            float t=p.Time*(1.4f-s.T)+j*1.2566f;
            var q=p.At+Oval(t,.61f)*s.R*(.89f-.37f*s.T);
            var top=q+Vector2.up*(.31f+.17f*Sin(2*t));
            l.Part(q.y-p.At.y);
            Fold(l,q,top,Vector2.right*(.23f*s.R),Sin(t),Pigment.Rock,s.A,Sin(t)>0);
            l.Line(q,p.At,.073f,c.Lit,s.A,true);
        }
        Gloss(l,p.At,.17f,.47f,Pigment.Bronze,s.A);
    }

    /// <summary>南斗注名。六粒星结逐一踏在已经伸出的图线上，星斗转过时才亮出星髓。</summary>
    internal static void VariantSixStars(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var last=s.At(.11f);
        int n=p.Section.sqrMagnitude>.09f?6:1;
        for(int j=0;j<n;j++)
        {
            float bend=j<2?-.21f:j<4?.21f:-.17f;
            var q=s.At(.17f+.13f*j,.29f)+s.Y*bend;
            l.Line(last,q,.063f,c.Lit,s.A);
            Glint(l,q,.13f+.17f*Max(0,Cos(7*p.Time-j)),p.Time+j,c,s.A);
            last=q;
        }
    }

    /// <summary>长庚陨野。锥形星尾落后于主星，金白两焰随坠速向中线收拢。</summary>
    internal static void VariantEveningStar(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float wind=Clamp01(p.Extrusion.x/21);
        for(int j=-1;j<=1;j+=2)
        {
            var tip=s.Point(-.93f-.69f*wind,j*(.47f-.27f*wind),.19f);
            Selvedge(l,p.At,tip,s.Y*.23f*j,4.31f,p.Time*13,.19f,
                j<0?Pigment.Bronze:c,s.A,s.Behind);
        }
        l.Picture(T.SunMask,p.At,.61f*s.R,.27f*Sin(p.Time*6),s.A,s.Behind);
    }

    /// <summary>散金缠玉。玉环垂在钱索最低处，收绳时上提，金线在孔眼处穿过。</summary>
    internal static void VariantCoinsAndJade(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float sag=.43f-.31f*Clamp01(p.Section.magnitude*.14f);
        var bead=s.At(.47f,-sag);
        Arc(l,bead,Vector2.right*.36f,Vector2.up*.27f,0,PI*2,.133f,Pigment.Jade,s.A);
        Strand(l,s.At(.17f),bead,Vector2.down*sag,.063f,p.Time*8,.067f,Pigment.Bronze.Lit,s.A);
        Cash(l,s.At(.69f,.23f),.19f,p.Time*6,Pigment.Bronze,s.A);
    }

    /// <summary>抵尽千山。秤下压着一叠铜山，越落越稳，秤纽仍摆半拍。</summary>
    internal static void VariantMortgagedHills(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float sway=Sin(11*s.Time)*(1-s.T)*.21f;
        var toe=s.Root+new Vector2(sway,-.53f)*s.R;
        for(int i=0;i<3;i++)
        {
            var pin=toe+Vector2.up*(i*.18f);
            Plinth(l,pin,(.47f-.113f*i)*s.R,.14f,Pigment.Bronze,s.A);
        }
        Knot(l,toe+Vector2.up*.54f*s.R,.16f,.17f,c,s.A);
    }

    /// <summary>千里缉影。短翎依次随缉影梭的来向开合，梢端落后半拍。</summary>
    internal static void VariantTracerPlume(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int i=-1;i<=1;i+=2)
        {
            var toe=s.Point(-.17f,.13f*i);
            var tip=s.Point(-1.14f,.47f*i,.13f*Sin(s.Time*13+i));
            Feather(l,toe,tip,.19f*s.R,i*.49f,c,s.A,s.Behind);
            l.Line(toe,tip,.049f,Pigment.Bronze.Core,s.A,s.Behind);
        }
        l.Picture(T.WarFlag,s.Point(-.39f,0,.31f),.39f*s.R,.27f*Sin(p.Time*10),s.A);
    }

    /// <summary>铁马回关。蹄形的护手随换边翻转，后掠时拖出一小段马鬃。</summary>
    internal static void VariantReturningCavalry(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var edge=s.Palm(p);
        var hilt=Vector2.Lerp(s.Point(0,0,.69f),edge,.47f);
        var d=(edge-hilt).normalized;
        Arc(l,hilt,d*.43f,Vector2.Perpendicular(d)*.37f,.63f,5.02f,.127f,Pigment.Steel,s.A);
        for(int j=-1;j<=1;j+=2)
            Feather(l,hilt,hilt-d*.71f+s.Y*.31f*j,.127f,.19f*j,c,s.A);
    }

    /// <summary>追命契矢。半契刻在箭尾，用红印封口，另一半随来风抖开。</summary>
    internal static void VariantPursuingIndenture(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var heel=s.Point(-.63f,0);
        var flap=heel-s.X*.47f+s.Y*.21f*Sin(9*p.Time);
        l.Between(T.Writ,heel,flap,.37f,s.A,0,s.Behind);
        Wax(l,heel,.16f,.53f,Blood,s.A,1,s.Behind);
        Strand(l,flap,flap-s.X*.71f,s.Y*.19f,.087f,p.Time*11,.073f,c.Lit,s.A,s.Behind);
    }

    /// <summary>画地成牢。判笔循线压下，朱砂两折只画在实线侧边，真正的禁足由后招落下。</summary>
    internal static void VariantSealedBoundary(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        if(s.Inside||p.Section.sqrMagnitude<.09f)
        {
            l.Picture(T.Writ,s.At(.13f),.61f,.13f,s.A);
            return;
        }
        var at=s.At(.74f)-Vector2.up*.37f;
        for(int j=-1;j<=1;j+=2)
        {
            var toe=at+s.Y*.61f*j;
            var pole=toe-s.X*.69f;
            l.Line(at,toe,.11f,Blood.Mid,s.A,true);
            l.Line(toe,pole,.097f,c.Lit,s.A,true);
            Wax(l,pole,.17f,Window(s.T,.19f,.61f),Blood,s.A,j,true);
        }
    }
}
