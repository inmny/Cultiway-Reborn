using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>金乌、阳焰与灯阵共用阳火，行迹、时刻和能剥掉的加持分别按原术结算。</summary>
internal static partial class Brushwork
{
    /// <summary>日乌的三足各有收放时差，只有真实的飞行体经过才在其腹下显出足迹。</summary>
    internal static void SunlitCrow(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=p.Scale,a=p.Working;
        var axis=Vector2.Perpendicular(p.X);
        var joint=p.At-Vector2.up*.37f*r;
        for(int j=-1;j<=1;j++)
        {
            float u=.51f+.37f*Sin(t*9+j*.63f);
            var toe=joint+new Vector2(j*.47f,-.49f-.31f*u)*r-p.X*.37f*r;
            BirdFoot(l,joint+axis*j*.17f*r,toe,.47f*r,u,j,c,a,p.Behind);
        }
        FlightInk.Crow(l,p,c);
        if(p.Path==null)return;
        var v=p.Path.Behind(r*1.18f,out float rest);
        if(rest>.01f)return;
        l.Part(v.y-p.Ground);
        Embers(l,InkPose.Project(v),-p.X*r*.89f,.67f,.83f*r,4,t*1.81f,c,a,p.Behind);
    }

    /// <summary>散咒以赤绳解结，绳头朝两个方向先后弹走。</summary>
    internal static void UndoKnot(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        float slip=Window(m.Angle,.26f,.91f);
        for(int j=-1;j<=1;j+=2)
        {
            var q=m.Hand+new Vector2(j*.47f,.19f*j)*slip;
            Strand(l,m.Hand,q+p.Y*j*.39f,Vector2.up*j*.34f,.13f,m.Angle,.122f,"#bc4137",m.Amplitude);
            l.Spot(q,.137f,c.Core,m.Amplitude);
        }
        Knot(l,m.Hand,.31f,1-slip,c,m.Amplitude);
    }

    /// <summary>曙线先启横窗，缝隙亮起后迎着方向拉开。</summary>
    internal static void SunriseShutter(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.23f);
        var q=m.Hand;
        for(int i=-1;i<=1;i+=2)
        {
            var edge=q+Vector2.up*(.079f+.21f*m.Open)*i;
            Plane(l,edge-Vector2.right*.71f,edge+Vector2.right*.71f,Vector2.up*.16f*i,c.Base,m.Amplitude);
            l.Line(edge-Vector2.right*.61f,edge+Vector2.right*.61f,.081f,c.Lit,m.Amplitude);
        }
        l.Spot(q,.47f*m.Open,c.Core,m.Amplitude,false,.67f);
    }

    /// <summary>涤毒扬起三根药须，墨色从药根沿须尖褪去。</summary>
    internal static void PurgingTuft(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=-1;j<=1;j++)
        {
            var end=m.Hand+Turn(Vector2.up,j*.49f+.31f*Sin(4*m.Angle))*.91f;
            var q=Vector2.Lerp(m.Hand,end,m.Open);
            Spine(l,m.Hand,end,m.Y*j*.19f,.14f,Pigment.Rock,m.Amplitude);
            Spine(l,m.Hand,q,m.Y*j*.19f,.109f,c,m.Amplitude);
            l.Spot(end,.17f,c.Lit,m.Amplitude);
        }
    }

    /// <summary>洗蚀以赭金法刷抹去黑斑，毛梢先弯，手腕再向前抬。</summary>
    internal static void CorrosionBrush(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.34f);
        var grip=m.Hand+m.Y*(m.Open-.51f);
        var head=grip+m.X*.47f;
        l.Line(grip,head,.17f,Pigment.Rock.Mid,m.Amplitude);
        for(int i=-2;i<=2;i++)
        {
            var end=head+m.X*.37f+m.Y*(.17f*i-.31f*m.Open);
            Spine(l,head+m.Y*.079f*i,end,m.Y*.15f,.098f,c,m.Amplitude);
        }
    }

    /// <summary>护身罡两片日轮扣住前臂，冲击时传来的力由实挡回执投出。</summary>
    internal static void YangCasings(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.17f);
        for(int j=-1;j<=1;j+=2)
        {
            var q=m.Root+m.Y*j*(.93f-.47f*m.Open)+m.X*.43f+Vector2.up*.34f;
            SunDisc(l,q,.31f*m.Size,m.Angle*j,5,c,m.Amplitude);
            Lamina(l,q,Vector2.down,.23f*m.Size,m.Angle*3,c,m.Amplitude);
        }
    }

    /// <summary>返镜的背面有金铆与短芒。保留原反射面的正反方向。</summary>
    internal static void BrassBack(InkLines l,in InkPose p,in Pigment c)
    {
        InkPatterns.HandMirror(l,p,c);
        if(p.Y.sqrMagnitude<.01f)return;
        var gold=Pigment.Bronze;
        float r=p.Scale,a=p.Phase;
        var n=p.Extrusion.normalized;
        // 侧提看见两面镜背夹住的铜耳和兽钮。镜心始终在挡面上，纹片没有额外偏转。
        var rim=p.Extrusion*.5f;
        var foot=new Vector2(p.At.x,p.Ground);
        l.Part(.09f);
        float root=Clamp(.25f+.14f*r,.26f,1.34f)*a;
        Cap(l,foot+Vector2.up*.16f,root,.55f,.145f,0,gold,a);
        for(int j=-1;j<=1;j+=2)
        {
            Vector2 clasp=p.At+p.X*(j*.79f*a)-p.Y*.65f;
            Vector2 toe=foot+p.X*(.19f*j*a);
            l.Part((clasp.y-p.Ground-p.Section.x*WorldSpellBrush.HeightProjection+p.Y.y*.65f)*.5f);
            Spine(l,toe,clasp,p.X*j*.11f,.133f*Sqrt(r),gold,a,false,.47f);
            Gloss(l,clasp,.129f*r,.83f,gold,a);
        }
        for(int j=0;j<8;j++)
        {
            float u=j*PI*.25f;
            var d=p.X*(Cos(u)*a)+p.Y*Sin(u);
            var q=p.At+d+rim;
            l.Part(p.X.y*Cos(u)*a+rim.y-.031f);
            var bevel=Vector2.Perpendicular(d.normalized)*r*.103f;
            Facet(l,q,q+d*(.153f+.041f*Sin(p.Time*4+j)),bevel,gold,a);
            Gloss(l,q,.081f*r,.87f,gold,a);
        }
        if(Abs(p.X.x)>.13f*r)
        {
            InkPatterns.GlassFace(l,p,.024f);
            l.Line(p.Point(-.31f,-.51f)+rim,p.Point(.27f,.62f)+rim,.089f,gold.Core,a*.69f);
        }
        float knob=Clamp(.113f+.158f*r,.14f,1.12f);
        l.Part(-Abs(rim.y)-.041f);
        var back=p.At-rim;
        Spine(l,back,back-n*.43f*r,Vector2.up*(.13f*r),knob*.61f,gold,a);
        Knot(l,back-n*(.34f*r),knob,.47f,gold,a);
        Gloss(l,back-n*(.43f*r),knob*.51f,.79f,Pigment.Spirit,a);
    }

    /// <summary>四方灯自阵边举起，下一拍灭外焰，回收的光沿脚面照向阵心。</summary>
    internal static void FourLamps(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        for(int j=0;j<4;j++)
        {
            var d=Ray((j+.5f)*PI*.5f);
            var n=Vector2.Perpendicular(d);
            var foot=p.At+r*d*.86f;
            var q=foot+Vector2.up*(.81f+.17f*Sin(t*4+j));
            l.Part(foot.y-p.Ground);
            l.Face(foot,p.At+n*.31f*r,p.At-n*.31f*r,c.Lit,a*(.26f-.18f*p.Phase),true);
            Lantern(l,q,.81f,t+j,c,a);
            if(p.ActionAge>=0)
                Blaze(l,q+Vector2.up*.39f,Vector2.up,.49f*(1-.67f*p.Phase),t+j,c,a);
        }
    }

    /// <summary>焚秽只表现它实际焚掉的浊灵。火落在目标地块，不向原身回输净灵。</summary>
    internal static void BurnDross(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){CuppedFlame(l,p,c);return;}
        var at=p.At+p.Section;
        float r=.57f+Min(.68f,p.Extrusion.x/22);
        l.Part(p.Section.y);
        for(int j=0;j<5;j++)
        {
            var q=at+Oval(j*1.26f)*(.71f*(1-p.Phase));
            l.Spot(q,.26f,Pigment.Rock.Edge,p.Working*(1-p.Phase),true,.53f);
            Blaze(l,q,Vector2.up,r*(.61f+.11f*Sin(p.Time*13+j)),p.Time+j,c,p.Working);
        }
    }

    /// <summary>阳炎。三道日珥沿真实飞行的太阳表层拱起，尾部洒落细小的金屑。</summary>
    internal static void Prominence(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        for(int j=0;j<3;j++)
        {
            var d=Ray(j*2.09f+t*5);
            var n=Vector2.Perpendicular(d);
            var root=p.At+d*r*.59f;
            var w=n*r*.39f;
            Spine(l,root-w,root+w,d*r*(.51f+.41f*Sin(t*11+j)),.17f,c,a,p.Behind);
        }
        SunDisc(l,p.At,r*.61f,t,7,c,a,p.Behind);
        Embers(l,p.At,-p.X*r*1.69f,.43f,.93f,5,t*1.9f,c,a,p.Behind);
    }

    /// <summary>破晓沿起光处在落区内扫过一道金线，光未至时山影仍留暗面。</summary>
    internal static void FirstSunrise(InkLines l,in InkPose p,in Pigment c)
    {
        SkyInk.Dawn(l,p,c);
        if(p.ActionAge<0)return;
        float part=Clamp01(p.Phase);
        float y=part*2-1;
        float w=Sqrt(Max(0,1-y*y))*p.Scale;
        var at=p.At+Vector2.up*y*p.Scale;
        l.Line(at-Vector2.right*w,at+Vector2.right*w,.126f,c.Core,p.Working*.69f,true);
        if(w>.43f)Glint(l,at+Vector2.right*w*.74f,.29f,.47f,c,p.Working,true);
    }

    /// <summary>大日横空。玄羽护日，金乌抬首后三足才向下舒开，晨翼转向发力的正面。</summary>
    internal static void SolarRegent(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.Time;
        var sun=p.At+Vector2.up*r*(1.29f+.57f*a);
        SunDisc(l,sun,r*(.54f+.16f*p.Seed),t*.36f,5+p.Seed,c,a,true);
        if(p.Seed==1)return;
        for(int j=-1;j<=1;j+=2)
        {
            var shoulder=sun+Vector2.right*.47f*j*r;
            Wing(l,shoulder,Vector2.right*j,new Vector2(.23f*j,-.97f),.71f*r,t,.57f+.41f*a,.37f,c,a,true);
        }
        if(p.Seed<3)return;
        l.Picture(T.HaloBeak,sun+Vector2.up*.23f*r,1.57f*r,.11f*Sin(t*4),a,true);
        if(p.Seed==4)
            for(int j=-1;j<=1;j++)
            {
                var hip=sun+Vector2.right*j*.31f*r;
                var toe=sun+new Vector2(j*.79f,-.81f-.49f*a+.21f*Sin(t*4+j))*r;
                BirdFoot(l,hip,toe,.61f*r,.79f-.51f*p.Phase,j,c,a,true);
            }
    }
}
