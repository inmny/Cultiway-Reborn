using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>藏鞘、绕指、灯蛾和魂契，分别在手、绳、飞蛾与符面的实位落笔。</summary>
internal static partial class Brushwork
{
    /// <summary>弧光藏鞘。鞘口留在腰侧，两手交替拔刃。刃弧贴着已经抡出的刀尖。</summary>
    internal static void SheathMoon(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int side=(s.Beat&1)==0?1:-1;
        var mouth=s.Root+s.Y*.39f*side+Vector2.up*.67f;
        var end=mouth-Turn(s.X,.27f*side)*1.39f;
        var tip=s.Palm(p);
        l.Between(T.Lacquer,end,mouth,.31f,s.A,0,side>0);
        l.Between(T.JadeClasp,mouth-s.X*.19f,mouth+s.X*.17f,.24f,s.A,0,side>0);
        var d=tip-mouth;
        if(!s.Inside)Crescent(l,mouth,d,Vector2.Perpendicular(d),0,side*.61f,.14f,c,s.A);
        Gloss(l,mouth,.16f+.13f*(1-s.T),.67f,Pigment.Bronze,s.A);
    }

    /// <summary>刀过江分。两列短浪从前锋的中央向两边退让，返来时复又相向。</summary>
    internal static void OpeningTwoBanks(InkLines l,in InkPose p,in Pigment c)
    {
        var f=new FrontArc(p);
        float width=BeatShape.Wave(p.Phase,true);
        for(int i=-1;i<=1;i+=2)
        {
            var q=f.Point(.5f+.21f*i*width,-.16f);
            var start=f.Point(.5f+.13f*i*width,-.49f);
            var fin=f.Point(.5f+.31f*i*width,.21f,.87f);
            Selvedge(l,start,fin,Vector2.up*.37f,3.37f*i,p.Time*8,.21f,c,p.Working);
            Needle(l,q,start,.16f,c,p.Working);
        }
    }

    /// <summary>绕指缚心。引出一圈套一圈的细绳，回腕时向指节压缩。</summary>
    internal static void FingerNoose(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float span=Min(1,(s.T+.15f)*1.79f);
        for(int j=0;j<3;j++)
        {
            float t=Repeat(s.T*1.6f+j/3f,1);
            var q=s.At((.07f+.81f*t)*span,.11f);
            var r=.19f+.23f*Sin(PI*t);
            var side=Turn(s.Y,.36f*Sin(p.Time*7+j));
            Arc(l,q,s.X*r*.39f,side*r,p.Time*9+j,5.79f,.083f,c,s.A,false,true);
            l.Spot(q+side*r,.11f,c.Core,s.A);
        }
    }

    /// <summary>一针鸣钟。小铜钟不越过线端，针影到了钟边才微倾。真正的钟鸣另由后招发出。</summary>
    internal static void ChimeNeedle(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.At(.91f);
        float bend=Sin(19*p.Time)*Window(s.T,.29f,.43f);
        Bell(l,q,.46f,.21f*bend,Pigment.Bronze,s.A);
        if(!s.Inside&&p.Section.sqrMagnitude>.36f)
            Needle(l,s.At(Clamp01(s.T*2.43f),.13f),s.At(Max(0,s.T*2.43f-.17f),.13f),.115f,c,s.A);
    }

    /// <summary>蝶绕春灯。一点暖光为灯，折动的扑翅在灯上轮流经过前后两层。</summary>
    internal static void MothFlame(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float q=p.Time*11+p.Seed*2;
        Lantern(l,s.Root-Vector2.up*.33f,.44f,p.Time,Pigment.Bronze,s.A,true);
        Moth(l,Whorl(s,q,.89f,.51f),Turn(s.X,.47f*Cos(q)),s.R*.39f,p.Time,
            Pigment.WildBough,s.A,Cos(q)>0);
    }

    /// <summary>一梦五更。五片梦瓣不另占阵位，按本支离手次第翻面。</summary>
    internal static void FiveWatches(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<5;j++)
        {
            float t=1.2566f*j+p.Time*4+p.Seed;
            var end=Whorl(s,t,.71f,.63f)-s.X*(.31f+.17f*Sin(3*t));
            var width=Vector2.Perpendicular((end-p.At).normalized)*(.11f+.071f*Cos(t));
            Fold(l,p.At,end,width,Cos(t),c,s.A,s.Behind||Sin(t)>0);
        }
    }

    /// <summary>回风摄魄。腕前飘起宽袖，爪返时内衬外翻，收空不显魂形。</summary>
    internal static void GhostCuff(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float strength=.24f+.29f*Sin(PI*s.T);
        var root=s.At(.13f);
        var sleeve=s.At(.69f,.27f);
        Selvedge(l,root,sleeve,s.Y*strength,5.7f,p.Time*7,.28f,c,s.A,true);
        for(int j=-1;j<=1;j+=2)
            Horn(l,sleeve,s.At(.78f)+s.Y*j*strength,s.X*.34f,.13f,c,s.A);
    }

    /// <summary>牵魂点灯。锁下两盏熄灯按线长拉开，前一盏和后一盏所受的风不同。</summary>
    internal static void SuspendedLight(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int count=p.Section.sqrMagnitude>=2?2:1;
        for(int j=0;j<count;j++)
        {
            var q=s.At(.31f+.36f*j,.49f);
            var lamp=q+new Vector2(.19f*Sin(p.Time*7+j),-.52f);
            l.Line(q,lamp,.059f,c.Fleck,s.A);
            l.Picture(T.TempleLight,lamp,.59f,-.17f*Cos(9*p.Time+j),s.A);
            Knot(l,q,.099f,.29f,c,s.A);
        }
    }

    /// <summary>悬符令尸。朱索挂小骨印，骨朝后摆，纸符的下沿轻拍骨背。</summary>
    internal static void PaperMandate(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var top=s.Point(-.24f,0,.61f);
        for(int j=-1;j<=1;j+=2)
        {
            var q=s.Point(-.53f-.23f*s.T,j*.49f,-.47f+.19f*Sin(8*s.Time+j));
            Strand(l,top,q,-s.X*.27f,.03f,p.Time*11,.081f,"#ae3933",s.A,j>0);
            Bone(l,q-s.X*.39f,q+s.X*.19f,.096f,c,s.A,j>0);
            Wax(l,q,.149f,.29f,Blood,s.A,j,j>0);
        }
    }

    /// <summary>尸掌开瘴。骨腕的排孔随挥掌方向转动，指根吐一线尸烟。</summary>
    internal static void OssuaryBellows(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Palm(p);
        for(int i=-1;i<=1;i++)
        {
            var toe=q+s.Y*i*.26f-s.X*.36f;
            var fin=toe-s.X*.57f+Vector2.up*(.17f+.23f*Sin(PI*s.T));
            Bone(l,toe,fin,.087f,c,s.A);
            var billow=fin+Vector2.up*Repeat(p.Time*1.7f+i*.18f,1);
            l.Spot(billow,.21f,"#719954",s.A*.51f,true,.69f);
            l.Spot(toe,.103f,c.Edge,s.A);
        }
    }

    /// <summary>噬灵潜行。伏行时合壳，微抬头部才探出两根有节的触角。</summary>
    internal static void MuffledShell(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float breathe=.17f+.39f*Abs(Sin(s.Time*9));
        for(int i=-1;i<=1;i+=2)
        {
            var q=s.Point(-.33f,breathe*i);
            PlateScale(l,q,s.X*.63f,Vector2.down*.29f,i*breathe,c,s.A,s.Behind);
            var feeler=s.Point(.69f,breathe*i,.17f);
            Spine(l,p.At,feeler,-s.Y*.19f*i,.078f,c,s.A);
            Gloss(l,feeler,.092f,.61f,c,s.A);
        }
    }

    /// <summary>蝶引归巢。巢丝只牵本体留下的近尾。收翅时露出一小段蜂房。</summary>
    internal static void NestThread(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var back=s.Point(-.79f,0,.13f);
        for(int i=-1;i<=1;i+=2)
        {
            var toe=s.Point(-.18f,.69f*i,.26f);
            Strand(l,toe,back,s.Y*i*.29f,.03f,p.Time*9,.067f,c.Lit,s.A,true);
            Arc(l,back+s.Y*i*.17f,s.X*.27f,s.Y*.23f,.17f,6.21f,.081f,Pigment.Bronze,s.A,true);
        }
    }
}
