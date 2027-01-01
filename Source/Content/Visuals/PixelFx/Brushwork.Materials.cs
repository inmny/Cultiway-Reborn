using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>形体按动作分件。只消费在场快照，不读取人物和地图。</summary>
internal static partial class Brushwork
{
    /// <summary>抢先很快到位，蓄息先藏后发。仅调整准备段，绝不抢跑触点。</summary>
    internal static float Wind(float t,int tension) => tension<0?1-(1-t)*(1-t):tension>0?t*t:t;

    /// <summary>平面单位方向。</summary>
    private static Vector2 Ray(float angle) => new(Cos(angle),Sin(angle));
    /// <summary>局部转向。</summary>
    private static Vector2 Turn(Vector2 x,float angle) => x*Cos(angle)+Vector2.Perpendicular(x)*Sin(angle);
    /// <summary>将当前阶段压到动作的一个时间窗。</summary>
    private static float Window(float t,float begin,float end) => SmoothStep(0,1,InverseLerp(begin,end,t));
    /// <summary>带厚度的斜面，左右边在地面的落点各自固定。</summary>
    private static void Plane(InkLines l,Vector2 a,Vector2 b,Vector2 lift,string tone,float opacity,bool rear=false)
    {
        l.Face(a,b,b+lift,tone,opacity,rear);
        l.Face(a,b+lift,a+lift,tone,opacity,rear);
    }

    /// <summary>黑白玉璧。俯仰改变顶面，腰线厚度和短光斑独立保留。</summary>
    private static void Jade(InkLines l,Vector2 at,float r,bool white,float pitch,float a,bool rear=false)
    {
        float flat=.13f+.63f*Abs(Cos(pitch));
        Vector2 top=at+Vector2.up*r*(.27f+.12f*Sin(pitch));
        l.Spot(at,r,"#21162a",a,rear,flat+.14f);
        l.Spot(at+Vector2.up*.12f*r,.97f*r,white?"#82779b":"#342849",a,rear,flat+.08f);
        l.Spot(top,r,"#241d36",a,rear,flat+.08f);
        l.Spot(top,.91f*r,white?"#c6cdca":"#433d59",a,rear,flat);
        l.Spot(top+new Vector2(-.07f,.11f*flat)*r,.77f*r,white?"#fff5dc":"#1a1e35",a,rear,flat);
        l.Spot(top+new Vector2(-.34f,.38f*flat)*r,.27f*r,white?"#ffffff":"#9aa9c8",a,rear,flat*.62f);
    }

    /// <summary>从受力点飞散的棱片，上扬后落回各自影子。</summary>
    internal static void Chips(InkLines l,in InkPose p,in Pigment c) =>
        Fracture(l,p.At,p.Scale,p.Phase,c,1,p.Seed);

    /// <summary>碎裂与汇聚共用同一路径，可反向采样。</summary>
    private static void Fracture(InkLines l,Vector2 at,float r,float t,in Pigment c,float a,int seed=0)
    {
        for(int i=0;i<7;i++)
        {
            var n=Ray(2.4f*i+seed);
            var x=at+n*r*t*(1.1f+.23f*(i%4));
            var tip=x+Vector2.up*r*(4*t*(1-t))*(.41f+.16f*(i%3));
            var d=Turn(n,t*5)*r*(.1f+.07f*(i%2));
            l.Spot(x,d.magnitude,c.Edge,a*(1-t)*.5f,true,.36f);
            l.Face(tip-d,tip+d,tip+Vector2.Perpendicular(d),i%2==0?c.Lit:c.Base,a*(1-t));
            l.Line(tip-d,tip,.067f,c.Core,a*(1-t));
        }
    }

    /// <summary>弯曲的弦、脉或丝。两端固定，张力逐段传递。</summary>
    private static void Strand(InkLines l,Vector2 from,Vector2 end,Vector2 bow,float vibration,float time,
        float width,string tint,float a,bool rear=false)
    {
        var last=from;
        var side=Vector2.Perpendicular((end-from).normalized);
        int n=l.Detail<.45f?7:13;
        for(int i=1;i<=n;i++)
        {
            float u=i/(float)n;
            var pt=Vector2.Lerp(from,end,u)+(bow+side*(vibration*Sin(4*PI*u-time)))*Sin(PI*u);
            l.Line(last,pt,width,tint,a,rear);
            last=pt;
        }
    }
}
