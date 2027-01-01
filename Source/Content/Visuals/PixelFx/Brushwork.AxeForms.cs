using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>斧背、钩刃、斧柄的装饰不生成额外接触，实际后撤和移位由原生战技负责。</summary>
internal static partial class Brushwork
{
    /// <summary>斧的背钩取刃向的反侧。勾、拖与反削共用同一段内弧。</summary>
    private static void AxeBeard(InkLines l,in Held h,float sweep,float turn,in Pigment c,float a)
    {
        var away=Turn(-h.Axis,turn)*h.R;
        var hinge=h.Tip+away*.31f;
        var side=Vector2.Perpendicular(away);
        var end=hinge+side*sweep;
        Horn(l,h.Tip,end,away*.24f,.119f*h.R,c,a);
        l.Line(end,end-away*.137f,.091f,c.Lit,a,h.Back);
    }

    /// <summary>追步时斧头落在脚步之后，锋面在追到身前时才亮起来。</summary>
    internal static void LongStride(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.39f,.47f,c,true);
        var behind=Clamp01(-Vector2.Dot(h.Tip-h.Grip,h.Front));
        var q=h.Grip-h.Axis*.31f;
        Tassel(l,h,.17f,.73f,.14f,Blood,2);
        l.Line(q,h.Grip,.129f,c.Lit,h.A*.93f,h.Back);
        BladeFlash(l,h,.91f-.47f*behind,.13f,c);
    }

    /// <summary>回身反斩由斧背向外扫出厚短的反弧。</summary>
    internal static void BackhandArc(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var radius=h.Tip-h.Grip;
        var side=Vector2.Perpendicular(radius);
        float sign=Sign(Vector2.Dot(side,h.Velocity));
        Crescent(l,h.Grip,radius,side,0,-sign*(.23f+h.Speed),.17f*h.R,c,h.A,h.Back);
        AxeBeard(l,h,.31f*sign,.13f,c,h.A);
    }

    /// <summary>投斧回山蓄起离心力，锋端转矩只在尚未脱手的时间可见。</summary>
    internal static void HurlingWeight(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var pivot=Vector2.Lerp(h.Grip,h.Tip,.67f);
        var d=(h.Tip-pivot)+h.Axis*.27f;
        var n=Vector2.Perpendicular(d);
        for(int i=0;i<2;i++)
            Arc(l,pivot,d,n,h.Time*9+i*PI,2.31f,.11f,c,h.A,h.Back,true);
        ChasingBands(l,h,2,.14f,c);
    }

    /// <summary>钩斧先探后拉。内钩随回手速度收紧，未钩到人时没有拉扯线。</summary>
    internal static void HookedBeard(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float grip=Clamp01(-Vector2.Dot(h.Velocity,h.Front)*.073f);
        AxeBeard(l,h,.57f-.31f*grip,.31f+.83f*grip,c,h.A);
        var tendon=Vector2.Lerp(h.Tip,h.Grip,.29f);
        l.Line(h.Grip,tendon,.11f,c.Core,h.A*(.37f+.61f*grip),h.Back);
    }

    /// <summary>横柄的两副铁箍在架锋时靠拢，受招由当时的持柄判定。</summary>
    internal static void HorizontalGrip(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        for(int j=-1;j<=1;j+=2)
        {
            var q=Vector2.Lerp(h.Grip,h.Tip,.41f+(.31f-.13f*h.Raise)*j);
            Slab(l,q-h.Side*.14f,h.Axis*.113f,h.Side*.073f,h.Side*.31f,c,h.A,h.Back);
        }
        l.Line(h.Grip+h.Side*.081f,h.Tip+h.Side*.081f,.069f,c.Lit,h.A,h.Back);
    }

    /// <summary>上撩时碎屑按斧口方向向下拉出，对手是否离地由受击结算决定。</summary>
    internal static void RisingChip(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        for(int j=0;j<4;j++)
        {
            float u=Repeat(j*.29f+3*h.Time,1);
            var q=h.Tip-Vector2.up*u*(.19f+.67f*h.Speed)+h.Side*(.17f*Sin(j*7));
            Facet(l,q,q+Vector2.up*.19f,h.Front*.11f,c,h.A*(1-u),h.Back);
        }
        AxeBeard(l,h,.31f,-.21f,c,h.A);
    }

    /// <summary>拖刃后撤的尖端刮地，柄上亮面向握点退去。</summary>
    internal static void LowDrag(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.29f,.21f,c);
        var toe=h.Tip-Vector2.up*.19f;
        for(int j=-1;j<=1;j+=2)
        {
            var d=h.Side*j*.13f;
            l.Line(toe+d,toe+d+h.Front*(.17f+.67f*h.Speed),.077f,c.Lit,h.A,true);
        }
        ChasingBands(l,h,1,.19f,c,true);
    }

    /// <summary>裂甲重劈的斧面蓄住一簇赤火。格挡成功时没有破甲碎片。</summary>
    internal static void CleavingForce(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var q=h.Tip-h.Axis*.21f;
        float f=h.Raise*h.Drop;
        Blaze(l,q,Vector2.up*(1-.43f*h.Speed)-h.Velocity.normalized*.39f,.47f*h.R*f,h.Time,c,h.A,h.Back);
        AxeBeard(l,h,-.51f,.37f,c,h.A);
        BladeFlash(l,h,1.07f,.26f,c);
    }

    /// <summary>三步连斧逐步加重。已走完的三段分开，不在空处补一道整圆。</summary>
    internal static void ThreeBeats(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.51f,.31f,c);
        for(int i=0;i<=Min(2,h.Stage);i++)
        {
            var joint=Vector2.Lerp(h.Grip,h.Tip,.21f+i*.21f);
            Gloss(l,joint,.117f*h.R,.91f,c,h.A,h.Back);
        }
        BladeFlash(l,h,.61f+h.Stage*.19f,.113f+h.Stage*.043f,c);
    }

    /// <summary>旋轮挥斧将刃外的速度化作两层不等长的轮辋。</summary>
    internal static void Dervish(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var toe=p.At+Vector2.up*.57f;
        var d=h.Tip-toe;
        var n=Vector2.Perpendicular(d);
        float sign=Sign(Vector2.Dot(n,h.Velocity));
        Arc(l,toe,d,n,0,-sign*(.21f+h.Speed*1.19f),.157f,c,h.A,h.Back,true);
        Arc(l,toe,d*.83f,n*.83f,0,-sign*(.13f+.73f*h.Speed),.081f,c,h.A,h.Back,true);
    }
}
