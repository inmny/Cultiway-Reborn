using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>春藤、契兽、茶烟与酒盏随这一次用力落在实有的枝、爪、翼和器口。</summary>
internal static partial class Brushwork
{
    /// <summary>绕指青藤。藤梢沿绷紧之处反卷，叶芽在结节上交替翻面。</summary>
    internal static void VariantTwiningShoot(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int n=Clamp(1+(int)(p.Section.magnitude*1.14f),1,8);
        var last=s.At(.02f);
        for(int i=1;i<=n;i++)
        {
            float t=i/(n+1f);
            float turn=t*PI*3+6*p.Time;
            var bud=s.At(t,.07f)+s.Y*.29f*Cos(turn)+Vector2.up*(.23f*Sin(turn));
            Spine(l,last,bud,s.X*.17f,.087f,c,s.A,Sin(turn)>0);
            Leaf(l,bud,bud+Turn(s.Y,turn)*.47f,.13f,turn,c,s.A,Sin(turn)>0);
            last=bud;
        }
    }

    /// <summary>万紫争春。花苞沿开合的花萼逐个转到向阳面。催树另认原术的接续结果。</summary>
    internal static void VariantGardenOfBuds(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<4;j++)
        {
            float angle=j*1.57f+p.Time*4;
            var branch=Whorl(s,angle,.76f,.67f)-s.X*.23f;
            l.Line(branch,p.At,.067f,c.Mid,s.A,Cos(angle)>0);
            Blossom(l,branch,.39f*s.R,Window(s.T,.03f*j,.29f+.11f*j),angle,s.A,Cos(angle)>0);
        }
    }

    /// <summary>虎借风势。借力时显双侧鬃毛，风从肩侧退到颌下，未牵动真兽时不另显兽身。</summary>
    internal static void VariantBorrowingWind(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var cheek=s.At(.19f,.13f);
        for(int j=-1;j<=1;j+=2)
        {
            var tip=cheek-s.X*.67f+Vector2.up*.27f+s.Y*.67f*j;
            Ear(l,cheek,tip,.19f,.81f,p.Time+j,Pigment.Bronze,s.A,j>0);
            for(int i=0;i<3;i++)
                Feather(l,cheek-s.X*.19f*i,tip+Vector2.down*(.11f+.19f*i),.109f,.47f*j,c,s.A,j>0);
        }
    }

    /// <summary>百里闻踪。两片耳廓略向前倾，镜面随行进方向转动，踪影在镜脚下浮出。</summary>
    internal static void VariantTrailMirror(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var rim=s.Point(-.31f,0);
        for(int i=-1;i<=1;i+=2)
        {
            var start=rim+s.Y*.21f*i;
            var tip=start+Turn(s.X,i*(.52f+.21f*Sin(p.Time*6)))*.49f+Vector2.up*.37f;
            Ear(l,start,tip,.19f,.81f,p.Time,c,s.A,i>0);
        }
        l.Picture(T.PawBack,rim,s.R*.48f,Atan2(s.X.y,s.X.x),s.A);
    }

    /// <summary>巡香入雾。两瓣香苞顺风分离，前探的小蜂拖着近身花粉。</summary>
    internal static void VariantScentedPollen(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int i=0;i<5;i++)
        {
            float t=Repeat(s.Time*1.75f+i*.217f,1);
            var q=s.Point(-t*1.13f,.31f*Sin(t*6+i),.33f*Sin(PI*t));
            l.Spot(q,.13f+.15f*t,c.Fleck,s.A*(1-t)*.69f,true,.67f);
            if(i<2)Leaf(l,p.At,q,.14f,s.Time*8,Pigment.Bronze,s.A,i>0);
        }
    }

    /// <summary>破茧重围。裂缝从尖端向尾端缓慢分开，挂在壳上的丝比外壳晚一拍断。</summary>
    internal static void VariantCocoonBreach(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float open=s.Inside?.03f:Window(s.T,0,.57f);
        for(int i=-1;i<=1;i+=2)
        {
            var tail=s.Point(-.81f,.13f*i);
            var tip=s.Point(.33f,(.13f+.47f*open)*i);
            Spine(l,tail,tip,s.Y*i*.43f,.19f,c,s.A,i>0);
            if(open<.9f)Strand(l,tip,p.At,s.X*.17f,.043f,p.Time*8,.069f,c.Core,s.A*(1-open));
            l.Picture(T.WingCase,tail,.41f,.43f*i*open,s.A,i>0);
        }
    }

    /// <summary>拨云见月。两层轻纱沿原波分开，露出的月钩跟着真正到达的声锋走。</summary>
    internal static void VariantVeilOfClouds(InkLines l,in InkPose p,in Pigment c)
    {
        var wave=new FrontArc(p);
        float gap=.07f+.19f*Sin(PI*p.Phase);
        for(int i=-1;i<=1;i+=2)
        {
            var start=wave.Point(.5f+gap*i);
            var end=wave.Point(.5f+.37f*i);
            Selvedge(l,start,end,Vector2.up*.49f,4,p.Time*6,.17f,c,p.Working*.69f,true);
        }
        Crescent(l,wave.Point(.5f,0,.76f),.47f,.39f,.63f+gap,Pigment.Moon,p.Working);
    }

    /// <summary>烹雪听泉。杯沿有一簇未尽的雪，化水随杯身翻动曳成弯泉。</summary>
    internal static void VariantSnowAndSpring(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var toe=s.Point(-.29f,0,-.21f);
        float turn=Cos(6*p.Time)*.31f;
        l.Picture(T.TeaCup,toe,.79f*s.R,turn,s.A);
        var neck=toe+Vector2.up*.21f-s.X*.27f;
        var end=neck-s.X*.79f+Vector2.down*.37f;
        Strand(l,neck,end,Vector2.up*.19f,.029f,p.Time*7,.11f,Pigment.Glass.Lit,s.A);
        for(int j=0;j<3;j++)
            l.Spot(neck+s.Y*.11f*j+Vector2.up*(.14f+.043f*j),.11f,c.Core,s.A*(1-.67f*s.T));
    }

    /// <summary>灶星初升。火门沿身后打开，余炭随一口火势明灭。</summary>
    internal static void VariantDawnStove(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Point(-.64f,0);
        l.Picture(T.FurnaceMouth,q,1.09f*s.R,Atan2(s.X.y,s.X.x),s.A,s.Behind);
        for(int j=0;j<3;j++)
        {
            var d=Turn(-s.X,.29f*(j-1));
            Blaze(l,q,d*(.67f+.11f*j),.41f,s.Time+j,Pigment.Flame,s.A,true);
        }
        Glint(l,p.At,.23f*s.R,s.Time*8,Pigment.Bronze,s.A);
    }

    /// <summary>银针试百味。纤细银针沿针尖合拢，近柄的三圈味痕每圈错开半拍。</summary>
    internal static void VariantTastingPin(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<3;j++)
        {
            float angle=p.Time*7+j*2.094f;
            var toe=Whorl(s,angle,.41f,.31f)-s.X*.71f;
            Needle(l,s.Point(.47f,0),toe,.093f,Pigment.Steel,s.A,Sin(angle)>0);
            Gloss(l,toe,.14f,.79f,j==0?Pigment.WildBough:j==1?Pigment.Bronze:Blood,s.A,Sin(angle)>0);
        }
    }

    /// <summary>三碗惊风。三盏依真实拳路递次倾倒，倒出的酒线在腕侧汇到一起。</summary>
    internal static void VariantThreeBowls(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var fist=s.Palm(p);
        for(int j=0;j<3;j++)
        {
            float tilt=s.T*4.17f+j*2.0944f;
            var q=Vector2.Lerp(p.At+Vector2.up*.67f,fist,.31f*j)+Oval(tilt,.73f)*.47f;
            l.Picture(T.TeaCup,q,.47f,.39f*Sin(tilt),s.A,Sin(tilt)>0);
            Strand(l,q,fist,s.Y*Sin(tilt)*.39f,.041f,p.Time*6,.073f,c.Lit,s.A,true);
        }
    }

    /// <summary>灯下烧刀。一道薄刃斜挑起灯捻，火苗往飞行反方向弯。</summary>
    internal static void VariantLampSabre(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var hilt=s.Point(-.67f,.13f);
        Dao(l,hilt,s.Point(.71f,0),.13f,-.49f,s.A,Pigment.Bronze,s.Behind);
        var wick=hilt+Vector2.up*.29f;
        l.Line(hilt,wick,.07f,c.Edge,s.A);
        Blaze(l,wick,Turn(-s.X,.19f*Sin(p.Time*11)),.41f,s.Time,Pigment.Flame,s.A);
        Gloss(l,hilt,.19f,.67f,c,s.A);
    }
}
