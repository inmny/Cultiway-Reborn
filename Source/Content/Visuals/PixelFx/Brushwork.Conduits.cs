using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>牵丝、借雷、酒甲和先机的交割反馈。实际触点和实付结果由技能框架提供。</summary>
internal static partial class Brushwork
{
    /// <summary>铜轮落榫。布阵人手上的牵丝先松后绷，销钉穿进真实傀儡所在的阵口。</summary>
    internal static void MarionetteJoint(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,drop=Window(t,0,.4f);
        float a=1-Window(t,.57f,1);
        float impact=t<.39f?0:Sin((t-.4f)*23)*Exp(-8*(t-.4f));
        var hub=p.At+Vector2.up*r*(.72f+.21f*impact);
        var hand=CurrentPoint(l,p,1,0);
        var bronze=Pigment.Bronze;
        for(int j=-1;j<=1;j+=2)
        {
            var bolt=hub+Vector2.right*j*r*(.35f+.49f*(1-drop));
            var end=bolt+Vector2.up*.19f;
            Strand(l,hand+Vector2.right*j*.19f,end,Vector2.down*.55f*(1-drop),impact*.064f,t,
                .064f,c.Lit,a,true);
            l.Part(-.13f);
            Facet(l,bolt+Vector2.right*j*(.32f*r),hub,Vector2.up*(r*.172f),c,a);
            Gloss(l,bolt,.155f*r,.83f,bronze,a);
        }
        Cap(l,hub,.29f*r,.43f,.17f*r,t*1.73f,bronze,a);
        var pin=hub+Vector2.up*r*(1.24f-.95f*drop);
        l.Line(hub,pin,.117f*r,c.Base,a);
        Cap(l,pin,.144f*r,.55f,.18f*r,t*2.9f,c,a);
    }

    /// <summary>雷火从被击处反钻兵器。铜环由暗转白，收成亮在鞘口的一粒雷珠。</summary>
    internal static void BottleThunder(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-Window(t,.74f,1),r=p.Scale;
        float advance=Window(t,0,.52f);
        var root=CurrentPoint(l,p,1,0);
        var d=Turn(Vector2.up,.53f-.28f*Sin(t*3.5f));
        var side=Vector2.Perpendicular(d);
        var blade=root+d*r;
        Facet(l,root-d*.16f,blade,side*(.174f*r),Tempered,a);
        for(int j=0;j<3;j++)
        {
            float fraction=Window(t,j*.131f,.41f+j*.12f);
            var clasp=root+d*r*(.23f+j*.29f);
            Arc(l,clasp,side*.33f*r,d*.126f*r,.12f,PI*1.83f,.087f,
                fraction>.7f?c:Pigment.Bronze,a);
        }
        if(advance<1)
        {
            var from=CurrentPoint(l,p,Max(0,advance-.49f),.33f);
            for(int k=1;k<=5;k++)
            {
                var point=CurrentPoint(l,p,Max(0,advance-.49f+.098f*k),.33f);
                Discharge(l,from,point,.095f,t,.144f,c,a);
                from=point;
            }
        }
        l.Part(p.Stroke.x-.11f);
        var bead=Vector2.Lerp(blade,root,Window(t,.39f,.73f));
        if(t>.27f)
        {
            Discharge(l,blade,bead,.076f,t,.14f,c,a);
            Gloss(l,bead,.184f*r,.81f,c,a);
        }
    }

    /// <summary>器中存雷须等下次击实才放出。从一个点分成三道短弧，最亮的白弧只在前两拍出现。</summary>
    internal static void LooseCharge(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-Window(t,.41f,.94f);
        var root=p.At+Vector2.up*.29f;
        for(int i=0;i<3;i++)
        {
            var d=Turn(p.X,PI+(i-1)*.92f);
            var tip=root+d*p.Scale*(.33f+.73f*Sqrt(t));
            Discharge(l,root,tip,.13f*(1-.42f*t),t+i*.22f,.21f,c,a);
            if(i==1)Glint(l,root,.73f*(1-t),2.37f*t,c,a);
        }
    }

    /// <summary>酒气不再只是步后扬尘。酒浆被振成两排金鳞，循肋骨合到胸前。</summary>
    internal static void WineCoat(InkLines l,in InkPose p,in Pigment c)
    {
        float r=Min(p.Scale,1.37f),t=p.Phase,a=1-Window(t,.78f,.98f);
        for(int j=0;j<4;j++)
        {
            float u=Window(t,j*.079f,.39f+j*.061f);
            for(int i=-1;i<=1;i+=2)
            {
                var start=p.At+new Vector2(i*(1.06f-.13f*j),.23f)*r;
                var end=p.At+new Vector2(i*(.17f+.08f*j),.31f+.21f*j)*r;
                var at=Vector2.Lerp(start,end,u)+Vector2.up*r*(.33f*Sin(u*PI));
                l.Part(-.16f+.039f*j);
                if(u<.41f)Gloss(l,at,.12f*r,.67f,c,a);
                else
                {
                    var d=Turn(Vector2.down,i*(.16f+.83f*(1-u)));
                    Lamina(l,at+Vector2.up*.23f*r,d,.32f*r,.71f*u,c,a);
                    l.Spot(at,.047f*r,c.Core,a);
                }
            }
        }
        var neck=p.At+Vector2.up*1.17f*r;
        if(t>.39f)Arc(l,neck,Vector2.right*r*.59f,Vector2.up*.21f*r,PI,PI,.085f*r,c,a);
    }

    /// <summary>先机只在确有预兆时降下。墨线圈定提前可用的落点数，棋影翻面留在卦纹中心。</summary>
    internal static void ForecastPins(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-Window(t,.71f,1);
        int n=Clamp(p.Contents,1,2);
        for(int i=0;i<n;i++)
        {
            float arrival=Window(t,i*.17f,.44f+i*.17f);
            var heel=p.At+new Vector2(n==1?0:(i==0?-.51f:.51f),.09f)*p.Scale;
            var x=Vector2.right*p.Scale*.38f;
            var up=Vector2.up*p.Scale*.11f;
            l.Part(heel.y-p.Ground);
            for(int j=0;j<3;j++)
            {
                var q=heel+up*(j-1);
                if(j==n%3)l.Line(q-x,q+x,.08f,c.Core,a,true);
                else
                {
                    l.Line(q-x,q-x*.24f,.079f,c.Lit,a,true);
                    l.Line(q+x,q+x*.24f,.079f,c.Lit,a,true);
                }
            }
            var height=p.Scale*(1.62f-.79f*arrival+.17f*Sin(PI*arrival));
            var stone=heel+Vector2.up*height;
            Jade(l,stone,.26f*p.Scale,i==1,PI*arrival,a);
            Strand(l,heel,stone,Vector2.right*.11f,.064f,t,.064f,c.Lit,a*.72f);
        }
    }
}
