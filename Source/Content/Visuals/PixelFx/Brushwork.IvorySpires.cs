using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>魔法构筑用冰脊、弧槽、钟梁和翻动的门楣。围在实有法体上的构件不取得第二份触点。</summary>
internal static partial class Brushwork
{
    /// <summary>冰枪凝峰。寒晶长在枪肩，外侧三棱先凝，枪尖仍然独立可辨。</summary>
    internal static void VariantGlacialPeak(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=-1;j<=1;j++)
        {
            var shoulder=s.Point(-.49f,.23f*j);
            var tip=shoulder+Turn(s.X,.49f*j)*(.88f-.19f*Abs(j))*s.R;
            Prism(l,shoulder,s.Y*.17f,-Vector2.up*.13f,tip,.69f,c,s.A,j>0);
        }
        Rime(l,s.Point(-.49f,0),.36f,s.Time,.19f,.67f,c,s.A,s.Behind);
    }

    /// <summary>坠岩引岚。陨石滚动一圈，背风面的岩楞把短岚分成两绺。</summary>
    internal static void VariantUpdraftRock(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=-1;j<=1;j+=2)
        {
            var root=s.Point(-.11f,.41f*j);
            Crag(l,root,.23f*s.R,p.Time*7+j,c,s.A,s.Behind);
            var end=s.Point(-1.27f,.67f*j,.37f);
            Selvedge(l,root,end,s.Y*.27f*j,5.39f,9*p.Time,.11f,Pigment.Glass,s.A*.83f,true);
        }
    }

    /// <summary>真空盘引。三个偏转的弧铲沿向心波逐步扣合。</summary>
    internal static void VariantEmptyHub(InkLines l,in InkPose p,in Pigment c)
    {
        var w=new FrontArc(p);
        for(int i=0;i<3;i++)
        {
            float t=.17f+i*.33f;
            var q=w.Point(t,0,.63f);
            var d=Turn(w.Normal(t),1.19f);
            Crescent(l,q,d*.57f,Vector2.Perpendicular(d)*.51f,.61f,3.77f,.17f,c,p.Working);
            WaveTooth(l,w,t,.29f,.14f,1.31f,c,p.Working);
        }
    }

    /// <summary>星爆开渠。弧上两束星芒向外分离，中央空下的路留给后招。</summary>
    internal static void VariantSplitRapids(InkLines l,in InkPose p,in Pigment c)
    {
        var w=new FrontArc(p);
        float spread=.13f+.19f*p.Phase;
        for(int i=-1;i<=1;i+=2)
        {
            float u=.5f+i*spread;
            var q=w.Point(u,.07f,.81f);
            var root=w.Point(.5f+i*spread*.43f,-.16f,.36f);
            Facet(l,q,root,w.Normal(u)*.21f,c,p.Working);
            StarCore(l,q,.37f,p.Time+i,Pigment.Glass,p.Working);
        }
    }

    /// <summary>钟鸣回廊。回廊的拱梁随音面折返，梁腹和梁顶各随自身脚点排序。</summary>
    internal static void VariantCloisterBell(InkLines l,in InkPose p,in Pigment c)
    {
        var w=new FrontArc(p);
        for(int j=0;j<3;j++)
        {
            var a=w.Point(.16f+.217f*j);
            var b=w.Point(.377f+.217f*j);
            l.Part((a.y+b.y)*.5f-p.Ground);
            float h=.31f+.39f*Sin(p.Phase*PI);
            Spine(l,a,b,Vector2.up*h,.133f,c,p.Working,true);
            l.Line(a,a-Vector2.up*.29f,.117f,c.Lit,p.Working,true);
            l.Spot(a,.11f,Pigment.Bronze.Core,p.Working);
        }
    }

    /// <summary>敲关立城。门环绕铰点转下，拳峰打实以后才可接出城廓。</summary>
    internal static void VariantWicketKnocker(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var q=s.Palm(p,.63f);
        var pivot=q+Vector2.up*.37f;
        var ring=pivot+Vector2.down*(.31f+.09f*Sin(p.Phase*PI));
        l.Picture(T.SteleLion,pivot,.51f,p.Time*.19f,s.A);
        Arc(l,ring,Vector2.right*s.R*.27f,Vector2.up*.31f,0,6.283f,.131f,Pigment.Bronze,s.A);
        Gloss(l,pivot,.13f,.89f,c,s.A);
    }

    /// <summary>千灯问渡。每一盏灯仅在自己的飞路上托着细小纸舟。</summary>
    internal static void VariantLanternFerries(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var hull=s.Point(-.21f,0,-.47f+.077f*Sin(7*p.Time+p.Seed));
        var prow=Turn(s.X,Cos(p.Time*3+p.Seed)*.19f);
        l.Picture(T.InkDinghy,hull,1.13f*s.R,Atan2(prow.y,prow.x)*.13f,s.A,s.Behind);
        var wick=hull+Vector2.up*.39f;
        l.Line(hull,wick,.069f,c.Base,s.A);
        l.Picture(T.TempleLight,wick,.37f*s.R,.19f*Sin(9*p.Time),s.A);
    }

    /// <summary>寻路叩界。灵火携一把由三个缺齿组成的钥匙，末端在光内旋入。</summary>
    internal static void VariantFarGate(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var root=s.Point(-.79f,0);
        Arc(l,root,s.X*.21f,s.Y*.23f,.13f,5.81f,.091f,c,s.A);
        l.Line(root,p.At,.13f,Pigment.Bronze.Lit,s.A);
        for(int j=0;j<3;j++)
        {
            var tooth=Vector2.Lerp(root,p.At,.43f+.19f*j);
            l.Line(tooth,tooth+s.Y*Cos(11*p.Time)*(.19f+.071f*j),.091f,c.Core,s.A,s.Behind);
        }
    }

    /// <summary>蚀骨回风。骨刺只长在当拍露出的病土外缘，连片以后中间的刺收回去。</summary>
    internal static void VariantGraveBreath(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0)
        {
            Bone(l,p.At+Vector2.up*.49f,p.At+Vector2.up*.93f,.137f,c,p.Working);
            return;
        }
        int edge=p.Contents&15;
        if(edge==0||l.Detail<.29f&&(p.Seed&1)!=0)return;
        var side=(edge&1)!=0?Vector2.left:(edge&2)!=0?Vector2.right:(edge&4)!=0?Vector2.down:Vector2.up;
        var baseAt=p.At+side*.23f;
        var tip=baseAt+new Vector2(.087f*Sin(p.Time*8+p.Seed),.29f+.14f*Sin(PI*p.Phase));
        Bone(l,baseAt,tip,.076f,Pigment.Rock,p.Working);
        l.Spot(tip,.097f,c.Fleck,p.Working);
    }

    /// <summary>汲命开冢。骸锁相对转开，收取从真正连到的线头回渡。</summary>
    internal static void VariantOpenBarrow(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var end=s.At(.87f);
        for(int j=-1;j<=1;j+=2)
        {
            var talon=end+s.Y*j*(.17f+.31f*Sin(PI*s.T));
            l.Picture(T.BoneRune,talon,.47f,-.93f*j*s.T,s.A);
            Bone(l,talon,end-s.X*.39f,.087f,c,s.A,j>0);
        }
        if(p.Extrusion.y>0)Gloss(l,s.At(1-s.T,.31f),.21f,.61f,Blood,s.A);
    }

    /// <summary>飞芥入微。两道镂空叶片随收拢的前沿越变越薄。</summary>
    internal static void VariantSmallEnough(InkLines l,in InkPose p,in Pigment c)
    {
        var w=new FrontArc(p);
        float size=.13f+.47f*Clamp01(w.Radius/Max(p.Scale,.1f));
        for(int j=-1;j<=1;j+=2)
        {
            float v=.5f+.21f*j;
            var at=w.Point(v);
            var tip=at+Turn(w.Normal(v),1.71f*j)*size;
            Leaf(l,at,tip,.39f*size,p.Time*7+j,c,p.Working);
            Needle(l,tip,at,.073f,Pigment.Glass,p.Working);
        }
    }

    /// <summary>裂铠成林。斜出的断甲沿真实直线翻身，露出枝状的背脊。</summary>
    internal static void VariantShardForest(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int n=Clamp(CeilToInt(.79f*p.Section.magnitude),1,7);
        for(int i=0;i<n;i++)
        {
            float t=(i+.51f)/n;
            var q=s.At(t)-Vector2.up*.39f;
            var top=q+Vector2.up*(.37f+.49f*Window(s.T,t*.41f,t*.41f+.17f));
            l.Part(q.y-p.At.y);
            Lamina(l,q,Turn(Vector2.up,.37f*Cos(i*3)),.69f,s.T*3+i,c,s.A);
            Horn(l,q,top,s.Y*.19f,.129f,Pigment.Steel,s.A);
        }
    }

    /// <summary>悬钟垂梦。吊索先随视线绷紧，钟摆晚半拍沉到下方。</summary>
    internal static void VariantDreamPendulum(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var hook=s.At(.69f,.81f);
        var pendulum=hook+new Vector2(.41f*Sin(7*s.Time),-.87f);
        l.Line(hook,pendulum,.077f,c.Lit,s.A);
        Bell(l,pendulum,.39f,.39f*Sin(s.Time*7-.4f),Pigment.Bronze,s.A);
        l.Spot(Vector2.Lerp(hook,pendulum,.43f+.37f*Sin(s.Time*5)),.089f,c.Core,s.A);
    }

    /// <summary>缄口入魇。两片扣舌在引线中点合拢，扣合与对手实际受禁分开。</summary>
    internal static void VariantDreamLock(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var center=s.At(.51f,.29f);
        var open=1-Window(s.T,.17f,.63f);
        Padlock(l,center,.41f,open,c,s.A);
        for(int j=-1;j<=1;j+=2)
        {
            var pin=center+s.Y*j*(.33f+.31f*open);
            Needle(l,pin,pin+s.X*.47f,.11f,Pigment.Moon,s.A);
        }
    }

    /// <summary>侧锋断流。切口在两段平行的短弦之间往返，实际长度服从拦截位置。</summary>
    internal static void VariantBrokenChannel(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float a=.37f+.19f*Sin(8*s.Time);
        for(int i=-1;i<=1;i+=2)
        {
            var q=s.At(a+.13f*i);
            var start=s.At(.49f+i*.39f)+s.Y*.27f*i;
            Spine(l,start,q,s.Y*.19f*i,.109f,c,s.A);
            Needle(l,q,q+Turn(s.Y,.71f)*.63f*i,.119f,Pigment.Glass,s.A);
        }
    }

    /// <summary>禁章筑城。封皮上两叠书角依次竖起，前行时折成短翅。</summary>
    internal static void VariantCitadelPage(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        for(int j=-1;j<=1;j+=2)
        {
            var pin=s.Point(-.37f,.13f*j);
            for(int i=0;i<3;i++)
            {
                var root=pin+s.X*i*.23f;
                var point=root+s.Y*j*.49f+Vector2.up*(.39f+.23f*Sin(7*s.Time+i));
                Fold(l,root,point,s.X*.137f,.31f*j,c,s.A,j>0);
            }
        }
        Wax(l,p.At,.16f,s.T,Pigment.Bronze,s.A);
    }

    /// <summary>狮吼回锋。每一拍有一对金须从鬃脊挑起，回锋时反折。</summary>
    internal static void VariantLionRidge(InkLines l,in InkPose p,in Pigment c)
    {
        var w=new FrontArc(p);
        for(int i=-1;i<=1;i+=2)
        {
            var q=w.Point(.5f+i*.17f);
            var lip=w.Point(.5f+i*.31f,0,.81f);
            Strand(l,q,lip,w.Axis*Cos(p.Phase*PI)*.47f,.091f,p.Time*13,.117f,Pigment.Bronze.Lit,p.Working);
            WaveTooth(l,w,.5f+i*.21f,.49f,.33f,.71f*i,c,p.Working);
        }
    }

    /// <summary>祖灵崩拳。两只手的旧甲交替露出祖徽，拳未落定时不显战魂。</summary>
    internal static void VariantAncestorKnuckles(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var point=s.Palm(p);
        var sign=(s.Beat&1)==0?1:-1;
        var wrist=point-s.X*.47f;
        l.Picture(T.OathPlate,wrist,.71f,-sign*.39f,s.A);
        for(int i=0;i<3;i++)
        {
            var q=Vector2.Lerp(wrist,point,i*.31f)+s.Y*(.17f*sign);
            l.Picture(T.Knob,q,.26f,sign*Sin(5*s.Time),s.A);
        }
    }

    /// <summary>鼓震横野。军鼓两肩的悬带逐拍外张，短槌沿波面应声落下。</summary>
    internal static void VariantDrumFields(InkLines l,in InkPose p,in Pigment c)
    {
        var f=new FrontArc(p);
        for(int j=-1;j<=1;j+=2)
        {
            var q=f.Point(.5f+.23f*j);
            l.Picture(T.WarDrum,q,.67f,j*.14f,p.Working);
            var mallet=q+Vector2.up*(.29f+.33f*Abs(Sin(p.Time*13)));
            l.Line(mallet,mallet+f.Axis*.37f,.097f,c.Lit,p.Working);
            l.Spot(mallet,.13f,Pigment.Bronze.Lit,p.Working);
        }
    }

    /// <summary>呼阵集锋。令箭由两端指向同一处，军阵援手仍须真的同伴应令。</summary>
    internal static void VariantMusterPoint(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var point=s.At(.49f,.27f);
        for(int j=-1;j<=1;j+=2)
        {
            var shaft=point+s.Y*j*(.31f+.47f*(1-s.T))-s.X*.47f;
            l.Between(T.LancerTip,shaft,point,.19f*s.R,s.A);
            Selvedge(l,shaft,shaft-s.X*.61f,Vector2.down*.19f,4.61f,p.Time*13,.13f,j>0?Blood:c,s.A,j>0);
        }
    }
}
