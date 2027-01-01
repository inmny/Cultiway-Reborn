using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>妖躯六部的旁支不另外造一具身体。利爪、尾桩与角叉由实际关节牵引，收势时沿原方向归位。</summary>
internal static partial class Brushwork
{
    /// <summary>裂帛横空。爪下短帛被三齿分开，裂口背阴，断帛仍系在爪根。</summary>
    internal static void VariantSplitSatin(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var toe=s.Palm(p,.69f);
        for(int j=-1;j<=1;j++)
        {
            var pin=toe+s.Y*j*.23f;
            var tail=pin-s.X*(.67f+.13f*j)+s.Y*j*.19f;
            Selvedge(l,pin,tail,Vector2.down*(.21f+.19f*Sin(7*p.Time+j)),
                j*4.31f,9*p.Time,.11f,c,s.A*.84f,j>0);
        }
    }

    /// <summary>鬼爪探云。腕骨向上翻，三颗爪钩在回程时向内合。</summary>
    internal static void VariantCloudGrab(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Palm(p);
        var root=Vector2.Lerp(s.Point(.17f,0,.53f),q,.47f);
        Bone(l,root,q,.13f,Pigment.Moon,s.A);
        for(int i=-1;i<=1;i++)
        {
            var top=q+s.Y*(i*.29f)+Vector2.up*.23f;
            var tip=top+s.X*(.29f-.53f*Window(s.T,.41f,.73f));
            Horn(l,q,tip,Vector2.up*.36f+s.Y*.13f*i,.13f,c,s.A);
        }
    }

    /// <summary>噤声入喉。齿尖合拢时横向的气丝由弧形压成一线。</summary>
    internal static void VariantSilencedMaw(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var jaw=s.Palm(p,.78f);
        float spread=.091f+.33f*Abs(Cos(PI*s.T));
        for(int j=-1;j<=1;j+=2)
        {
            var a=jaw-s.Y*.49f;
            var b=jaw+s.Y*.49f;
            Strand(l,a,b,Vector2.up*(spread*j),spread*.14f,p.Time*13,.083f,c.Fleck,s.A,j<0);
            l.Picture(T.Ivory,jaw+Vector2.up*spread*j,.31f,j*.81f,s.A);
        }
    }

    /// <summary>嚼铁吞金。铜锭从齿侧翻出两片亮面，咬合后斜着挤到齿缝。</summary>
    internal static void VariantGoldReaver(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var jaw=s.Palm(p,.69f);
        float close=Window(s.T,.21f,.47f)*(1-Window(s.T,.57f,.81f));
        for(int j=-1;j<=1;j+=2)
        {
            var q=jaw+Vector2.up*j*(.39f-.31f*close);
            Lamina(l,q,Turn(s.X,j*.33f),.49f,close*2.97f,Pigment.Bronze,s.A,j>0);
            Needle(l,q,jaw-s.X*.36f,.093f,c,s.A);
        }
    }

    /// <summary>排云剪。两列栉羽从线端剪回，最远一翎只碰到真端点。</summary>
    internal static void VariantCloudShears(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int count=Clamp((int)(p.Section.magnitude*.83f),1,5);
        for(int i=0;i<count;i++)
        {
            float t=(i+.61f)/count;
            var baseAt=s.At(t,.21f);
            for(int j=-1;j<=1;j+=2)
            {
                float sweep=(.31f+.27f*Sin(s.T*PI+t))*(1-.37f*t);
                var q=baseAt+s.Y*j*sweep-s.X*.41f;
                Feather(l,baseAt,q,.127f,j*.27f,c,s.A,j>0);
            }
        }
    }

    /// <summary>苍鹰搏兔。迎面一对垂羽由横张转到高举，爪尖仍只到原本的落点。</summary>
    internal static void VariantHawkDescent(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var at=s.Palm(p,.43f);
        float beat=Sin(s.T*PI);
        for(int i=-1;i<=1;i+=2)
        {
            var wrist=at-s.X*.43f+s.Y*i*.23f;
            for(int j=0;j<3;j++)
            {
                var end=wrist-s.X*(.53f+.19f*j)+s.Y*i*(.61f-.16f*j)*(1-.69f*beat)
                    +Vector2.up*(.41f+.39f*beat);
                Feather(l,wrist,end,.16f,j*.21f,c,s.A,true);
            }
        }
    }

    /// <summary>攒鳞飞刺。刺根鳞片先伏后竖，亮边依次传到尖端。</summary>
    internal static void VariantQuillCluster(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var tip=s.Palm(p);
        for(int i=0;i<4;i++)
        {
            float u=Window(s.T,i*.061f,i*.061f+.26f);
            var q=Vector2.Lerp(s.Point(.21f,0,.67f),tip,.19f+i*.21f);
            PlateScale(l,q,s.X*.24f,s.Y*(.09f+.27f*u),u*.93f,c,s.A,i%2==0);
            Needle(l,q+s.X*.41f+Vector2.up*(.33f*u),q,.083f,Pigment.Steel,s.A);
        }
    }

    /// <summary>触逆者死。群鳞向一侧伏下，独有一枚逆着鳞路翻亮。</summary>
    internal static void VariantForbiddenScale(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Palm(p,.83f);
        float roll=PI*Window(s.T,.09f,.53f);
        for(int i=-1;i<=1;i++)
        {
            var pin=q+s.Y*i*.39f;
            float angle=i==0?roll:-roll*.37f;
            Lamina(l,pin,Turn(s.X,angle),i==0?.63f:.39f,angle,i==0?Blood:c,s.A,i!=0);
        }
    }

    /// <summary>九折锁山。九枚尾环各以自己的节奏收口，最后一节仍要跟着真正的尾尖走。</summary>
    internal static void VariantNineTurns(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var tip=s.Palm(p,.51f);
        var root=s.Point(0,-.14f,.51f);
        for(int i=0;i<9;i++)
        {
            float t=(i+.39f)/9;
            var knot=Vector2.Lerp(root,tip,t)+s.Y*Sin(t*PI)*(.13f+.31f*Cos(p.Time*9-t*5));
            var width=.21f-.081f*t;
            Arc(l,knot,s.Y*width,s.X*.119f,p.Time*5-i,5.31f,.067f,
                i%3==0?Pigment.Bronze:c,s.A,Sin(t*6)>0);
        }
    }

    /// <summary>刀钩形毒桩从尾腹下翻出。毒珠在钩内摆动，是否中毒由命中本身决定。</summary>
    internal static void VariantScorpion(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var pin=s.Palm(p,.74f);
        var tip=pin+s.X*.23f+Vector2.down*(.14f+.31f*Sin(s.T*PI));
        Horn(l,pin-s.X*.37f,tip,Vector2.up*.43f,.23f,c,s.A);
        Globule(l,Vector2.Lerp(pin,tip,.79f),.149f,Sin(s.T*PI),.37f,Pigment.WildBough,s.A);
    }

    /// <summary>金角挑月。窄月在角尖略作停顿，回头时收成短钩。</summary>
    internal static void VariantLiftingMoon(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Palm(p,.78f)+Vector2.up*.31f;
        var thin=.33f*Sin(PI*s.T);
        Crescent(l,q,.31f+thin,.37f,-.39f+s.T*.81f,Pigment.Bronze,s.A);
        Glint(l,q+s.X*.27f,.13f+thin*.37f,s.T*4,c,s.A);
    }

    /// <summary>犀牛望月。额骨先仰，角背沿真实挑起的路径结出数道月纹。</summary>
    internal static void VariantRhinoMoon(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var brow=s.Point(.23f,0,.73f);
        var tip=s.Palm(p,1.04f);
        float up=Sin(s.T*PI);
        l.Picture(T.MineralBrow,brow,.69f,-.27f*up,s.A,true);
        for(int j=0;j<3;j++)
        {
            var q=Vector2.Lerp(brow,tip,.39f+.19f*j);
            Arc(l,q,s.Y*(.34f-.041f*j),Vector2.up*.19f,.17f,3.31f,.083f,Pigment.Moon,s.A,false,true);
        }
    }

    /// <summary>江天长啸。浪冠托着一排须鬣，回澜时须尖先倒伏。</summary>
    internal static void VariantRiverRoar(InkLines l,in InkPose p,in Pigment c)
    {
        var f=new FrontArc(p);
        float bend=Cos(PI*p.Phase);
        for(int j=-2;j<=2;j++)
        {
            float u=.51f+.137f*j;
            var q=f.Point(u,0,.61f);
            var whisker=q+Turn(f.Normal(u),1.33f)*(.43f+.29f*bend)+Vector2.up*.29f;
            Strand(l,q,whisker,Vector2.up*.29f,.063f,p.Time*13,.073f,c.Core,p.Working);
            WaveTooth(l,f,u,.37f,.33f,-.47f*bend,c,p.Working);
        }
    }

    /// <summary>沧海珠还。两层海蚌一开一闭，珠体露在上壳的转轴里。</summary>
    internal static void VariantReturningPearl(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=-1;j<=1;j+=2)
        {
            float a=Sin(PI*s.T)*.41f;
            var q=s.Point(-.31f,.17f*j);
            var d=Turn(s.X,j*(.33f+a));
            Leaf(l,q,q+d*.83f,.31f,j*(.37f+s.Time*4),c,s.A,j>0);
        }
        Gloss(l,p.At,.31f*s.R,.87f,Pigment.Glass,s.A);
    }

    /// <summary>割月飞霜。霜痕贴在月刃背面，短钩沿波锋折返。</summary>
    internal static void VariantMoonSickle(InkLines l,in InkPose p,in Pigment c)
    {
        var w=new FrontArc(p);
        for(int j=-1;j<=1;j+=2)
        {
            var point=w.Point(.5f+j*.23f);
            var axis=w.Normal(.5f+j*.23f);
            Crescent(l,point,axis*.43f,Vector2.Perpendicular(axis)*.61f,j*.31f,
                j*3.87f,.13f,Pigment.Moon,p.Working);
            l.Picture(T.ShardViolet,point,.39f,j*p.Time*3,p.Working);
        }
    }

    /// <summary>狐梦还魂。淡色狐面一开一合，耳尖顺着雾锋散去，九尾另候实效。</summary>
    internal static void VariantReturningDream(InkLines l,in InkPose p,in Pigment c)
    {
        var w=new FrontArc(p);
        var point=w.Point(.5f,0,.73f);
        float peek=.43f+.31f*Sin(7*p.Time);
        l.Picture(T.MoonMask,point,.81f+.27f*peek,.17f*Sin(p.Time*9),p.Working);
        for(int j=-1;j<=1;j+=2)
        {
            var tip=point+new Vector2(j*(.37f+.21f*peek),.61f);
            Ear(l,point,tip,.17f,.69f,p.Time,c,p.Working,true);
        }
    }

    /// <summary>曦箭凌空。火羽擦过箭杆，暗身的羽管与近侧金翎一起倒伏。</summary>
    internal static void VariantSolarArrows(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=0;j<5;j++)
        {
            var heel=s.Point(-.17f*j,0);
            var tip=heel-s.X*.61f+s.Y*((j%2==0?1:-1)*(.23f+.11f*Sin(11*p.Time+j)));
            l.Between(T.FireQuill,heel,tip,.21f,s.A,0,j%2==0);
            l.Line(heel,tip,.051f,c.Fleck,s.A,s.Behind);
        }
    }

    /// <summary>金钩裂日。成对的弯钩由一线探出，尖端的余焰随回牵卷向掌中。</summary>
    internal static void VariantTornSun(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var pin=s.At(.79f,.31f);
        for(int j=-1;j<=1;j+=2)
        {
            var root=pin+s.Y*j*.39f;
            Horn(l,root,pin-s.X*.21f,s.X*.51f,.163f,Pigment.Bronze,s.A);
            Blaze(l,root,-s.X,.36f,s.Time+j,Pigment.Flame,s.A,j>0);
        }
    }
}
