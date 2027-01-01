using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>前尘、因果和笔下山水从本相取笔。纸鸢用两处折痕，长撇则沿既有波刃蓄墨。</summary>
internal static partial class Brushwork
{
    /// <summary>春睡迟迟。合眼的睫毛垂在原来的砂浪上，眉梢随呼吸起伏。</summary>
    internal static void VariantSpringSleep(InkLines l,in InkPose p,in Pigment c)
    {
        var wave=new FrontArc(p);
        for(int j=1;j<=3;j++)
        {
            var q=wave.Point(j*.25f,0,.66f);
            float open=.25f+.23f*Cos(p.Time*7+j);
            Pupil(l,q,Vector2.right,.37f,open,-.21f,c,p.Working);
            Strand(l,q-Vector2.right*.37f,q+Vector2.right*.37f,Vector2.down*.21f,
                .037f,p.Time*9,.061f,c.Fleck,p.Working);
        }
    }

    /// <summary>夜渡忘机。回船的小灯压在水线上，旗幡与水线各有自己的延迟。</summary>
    internal static void VariantNightCrossing(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Point(-.31f,0,-.61f);
        Ferry(l,q,s.X,.64f,p.Time,c,s.A,false);
        var hook=q-s.X*.49f+Vector2.up*.43f;
        l.Line(q-s.X*.49f,hook,.091f,c.Mid,s.A);
        Lantern(l,hook,.26f,p.Time,Pigment.Bronze,s.A,true);
    }

    /// <summary>金钉镇心。钉帽在前，三枝铜箍由根部依次收紧。</summary>
    internal static void VariantBridleNail(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Point(-.49f,0);
        for(int j=0;j<3;j++)
        {
            float u=Clamp01(.19f*j+.31f+.47f*s.T);
            var lip=Vector2.Lerp(q,p.At,u);
            var r=s.R*(.19f+.21f*(1-s.T));
            Arc(l,lip,s.Y*r,s.X*.091f,p.Time*3+j,5.77f,.093f,Pigment.Bronze,s.A,s.Behind);
        }
        Knot(l,q,.32f,s.T,Blood,s.A,s.Behind);
    }

    /// <summary>天道有还。落钉上方拖着一正一反的银钩，两枚钩的开口相向。</summary>
    internal static void VariantKarmicCounterweight(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=-1;j<=1;j+=2)
        {
            var pin=s.Point(-.43f,.31f*j);
            var q=pin+Turn(s.X,j*.23f)*(.47f+.23f*Sin(9*p.Time));
            Horn(l,pin,q,s.Y*j*.37f,.133f,Pigment.Steel,s.A);
            Strand(l,pin,p.At-s.X*1.19f,s.Y*j*.21f,.04f,p.Time*11,.067f,c.Fleck,s.A,true);
        }
    }

    /// <summary>鱼跃黄泉。飞鱼转身，黄泉水从尾鳍的两侧倒垂。</summary>
    internal static void VariantYellowSpray(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var tail=s.Point(-.39f,0);
        for(int j=-1;j<=1;j+=2)
        {
            var q=tail+s.Y*j*.54f*s.R-Vector2.up*(.26f+.14f*Cos(7*p.Time));
            Spine(l,tail,q,-s.X*.41f,.14f,Pigment.Bronze,s.A,s.Behind);
            Globule(l,q,.16f,Sin(PI*s.T),.29f,c,s.A,s.Behind);
            l.Line(q,q-Vector2.up*.17f,.087f,c.Core,s.A);
        }
    }

    /// <summary>轮前洗尘。水轮在波头上滚过，回澜时连同七根轮辐反向转。</summary>
    internal static void VariantBeforeTheWheel(InkLines l,in InkPose p,in Pigment c)
    {
        var f=new FrontArc(p);
        float roll=BeatShape.Wave(p.Phase,true)*6.28f;
        var q=f.Point(.5f,0,.67f);
        for(int j=0;j<7;j++)
        {
            var rib=Oval(roll+j*.8976f,.73f);
            var tip=q+rib*.67f;
            l.Line(q,tip,.08f,c.Lit,p.Working);
            Facet(l,tip,tip+Turn(rib,-1.37f)*.29f,rib*.12f,c,p.Working);
        }
        Gloss(l,q,.17f,.78f,Pigment.Bronze,p.Working);
    }

    /// <summary>回风认故人。斗笠后系旧布带，实在飞路上才留下一小截旧踪。</summary>
    internal static void VariantFamiliarRoad(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var end=s.Point(-1.23f,.23f,.17f);
        Selvedge(l,p.At,end,s.Y*Sin(p.Time*7)*.47f,6,p.Time*11,.13f,Pigment.Rock,s.A,true);
        if(p.Path is {Knots:>1} path)
        {
            var knot=path[0];
            var rear=path[path.Knots-1];
            var q=Vector2.Lerp(InkPose.Project(knot),InkPose.Project(rear),.39f);
            l.Picture(T.Breeze,q,.51f,Atan2(s.X.y,s.X.x),s.A*.71f,true);
        }
    }

    /// <summary>山长路又长。离身的石简上每翻过一道山梁，后面又探出一座小峰。</summary>
    internal static void VariantFurtherPeaks(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<3;j++)
        {
            float t=Repeat(p.Time*.87f+j/3f,1);
            var root=s.Point(-1.27f*t,.19f*Sin(6*t),.16f);
            var high=root+Vector2.up*(.39f+.39f*Sin(PI*t));
            Fold(l,root,high,s.X*.36f,Sin(PI*t),j%2==0?Pigment.WildBough:c,s.A*Sin(PI*t),true);
        }
    }

    /// <summary>斜剪春风。错手分剪时花萼翻上刀背，抽回时从另一侧滑走。</summary>
    internal static void VariantPrunedBuds(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Palm(p);
        var bloom=Clamp01(1.2f-s.T);
        for(int j=-1;j<=1;j+=2)
        {
            var bud=q+s.Y*.47f*j+s.X*.17f*s.T;
            Leaf(l,q,bud,.16f,p.Time*9+j,c,s.A);
            Blossom(l,bud,.23f,bloom,p.Time+j,s.A,j>0);
        }
    }

    /// <summary>断尾逢春。短枝显在原来的断处，截断后再照实际续招生长。</summary>
    internal static void VariantNewShoot(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var joint=s.At(.31f);
        for(int j=0;j<3;j++)
        {
            var q=Vector2.Lerp(joint,s.At(.71f),j*.5f);
            var tip=q+Turn(Vector2.up,j*.43f-.43f)*(.17f+.54f*Window(s.T,.16f,.79f));
            Leaf(l,q,tip,.17f,p.Time*4+j,Pigment.WildBough,s.A);
            Gloss(l,q,.11f,.67f,Pigment.Bronze,s.A);
        }
    }

    /// <summary>长撇分江。三缕分锋沿同一段墨浪向左下倾出，末锋露白。</summary>
    internal static void VariantFallingStroke(InkLines l,in InkPose p,in Pigment c)
    {
        var f=new FrontArc(p);
        var root=f.Point(.59f,-.17f,.96f);
        for(int i=0;i<3;i++)
        {
            var tip=f.Point(.27f+.08f*i,.21f,.23f);
            var d=Vector2.Perpendicular((tip-root).normalized);
            Spine(l,root,tip,d*(.47f-.11f*i),.21f-.043f*i,i==2?Pigment.Glass:c,p.Working);
            l.Spot(tip,.093f,c.Mid,p.Working);
        }
    }

    /// <summary>一字敕群山。石碑从笔势连到的地方起，篆痕比石面慢半拍。</summary>
    internal static void VariantMountainEdict(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var baseAt=s.At(.81f)-Vector2.up*.39f;
        float h=.51f+.47f*Window(s.T,.07f,.48f);
        var high=baseAt+Vector2.up*h;
        Facet(l,baseAt,high,Vector2.right*.39f,Pigment.Rock,s.A);
        Inscribe(l,Vector2.Lerp(baseAt,high,.59f),Vector2.right*.27f,Vector2.up*.43f,s.T,c.Core,s.A,false,2);
        Wax(l,baseAt+new Vector2(.16f,.17f),.17f,h,Blood,s.A);
    }

    /// <summary>青山斜入纸。背面的生宣沿山腰斜折，一角伏在坡下。</summary>
    internal static void VariantAngledScroll(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var end=s.Point(-1.37f,.27f);
        var wide=s.Y*.33f*s.R;
        Fold(l,p.At,end,wide,.33f*Sin(p.Time*9),Pigment.Bronze,s.A,true);
        var high=end+Vector2.up*(.29f+.39f*Sin(p.Time*5));
        l.Between(T.InkBluff,end,high,.37f,s.A,0,true);
        l.Line(end-wide,end+wide,.083f,c.Fleck,s.A);
    }

    /// <summary>一朱醒群峰。笔头点下醒目的朱痕，点眼只落在已经走到的地方。</summary>
    internal static void VariantVermilionEye(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float t=Window(s.T,.09f,.63f);
        var q=s.At(t,.43f);
        var dip=q+new Vector2(-.23f,.51f*(1-t));
        l.Between(T.HookNail,dip+Vector2.up*.39f,q,.11f,s.A);
        Gloss(l,q,.14f+.15f*t,.74f,Blood,s.A);
        if(p.Section.sqrMagnitude>.71f)Pupil(l,s.At(.93f),s.X,.29f,t,.23f,Blood,s.A);
    }

    /// <summary>回环缚令。双符沿引线交错，一正一反，露出纸边和绳结。</summary>
    internal static void VariantWritReturn(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=-1;j<=1;j+=2)
        {
            float phase=s.Time*7.8f+j*PI*.5f;
            var q=s.At(.47f+.29f*Sin(phase),.39f)+s.Y*.27f*Cos(phase);
            l.Picture(T.Writ,q,.64f*s.R,Cos(phase)*.47f,s.A,j>0);
            Strand(l,q,s.At(.37f),s.Y*j*.31f,.047f,s.Time*7,.061f,c.Lit,s.A,j>0);
        }
    }

    /// <summary>火下符生。纸灰向上折回，残字只浮在火锋里。</summary>
    internal static void VariantCinderLeaves(InkLines l,in InkPose p,in Pigment c)
    {
        var w=new FrontArc(p);
        for(int i=0;i<4;i++)
        {
            float t=Repeat(p.Time*1.17f+i*.29f,1);
            var q=w.Point(.17f+.21f*i,-.19f,.27f+.69f*t);
            l.Picture(T.Writ,q,.51f,-.39f+1.7f*t,p.Working*(1-t*.79f));
            Blaze(l,q,Vector2.up,.31f,p.Time+i,Pigment.Flame,p.Working);
        }
    }

    /// <summary>青鹤引路。颈前长翎始终引着纸鹤的行向，收翼时翎尖也俯下。</summary>
    internal static void VariantCraneCompass(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var toe=s.Point(.21f,0,.29f);
        float sweep=.37f*Sin(12*p.Time);
        for(int j=-1;j<=1;j+=2)
        {
            var pin=toe-s.X*(.37f+.21f*j)+Vector2.up*(.47f+sweep*.47f);
            Feather(l,toe,pin+s.Y*.27f*j,.163f,sweep,c,s.A,j>0);
        }
        Needle(l,s.Point(1.13f,.01f,.19f),toe,.093f,Pigment.Bronze,s.A);
    }

    /// <summary>天书镇海。斜轴卷过真线，符角系着两枚压浪的小坠。</summary>
    internal static void VariantSuspendedBook(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var f=s.At(.83f,.21f);
        var w=s.Y*.71f;
        l.Line(f-w,f+w,.15f,Pigment.Bronze.Lit,s.A);
        for(int j=-1;j<=1;j+=2)
        {
            var pin=f+w*j;
            var bob=pin+Vector2.down*(.43f+.17f*Sin(8*p.Time+j));
            Strand(l,pin,bob,s.X*.19f,.047f,p.Time*11,.077f,c.Lit,s.A);
            l.Picture(T.JadeClasp,bob,.41f,.47f*j,s.A);
        }
    }
}
