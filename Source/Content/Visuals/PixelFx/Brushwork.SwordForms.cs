using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>剑格、刃面与剑首共用原动作，折步、反刺、回身、穿敌的余势各从实际脚位与锋尖生出。</summary>
internal static partial class Brushwork
{
    /// <summary>沉锋从剑格收光，速度抬起后光面沿锋尖拖成偏重的彗尾。</summary>
    internal static void CometSteel(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var q=Vector2.Lerp(h.Grip,h.Tip,h.Raise);
        float force=SmoothStep(0,1,h.Raise)*h.Drop;
        float scale=h.R*(.39f+.61f*force);
        // 压住剑背的两块寒铁先朝外错开，挥动时流光沿上一次真实速度贴向剑脊。
        for(int j=-1;j<=1;j+=2)
        {
            var heel=h.Grip+h.Side*(j*scale*.37f);
            var feather=q-h.Axis*scale*.39f+h.Side*j*scale*(.23f+.24f*(1-h.Speed));
            Facet(l,heel,feather,h.Side*(scale*.117f),c,h.A,h.Back);
            Spine(l,feather,q,h.Side*(j*scale*.17f),scale*.093f,c,h.A,h.Back);
        }
        var lag=Vector2.ClampMagnitude(-h.Velocity*.094f,scale*1.63f);
        if(h.Speed>.1f)Facet(l,q+lag,q,h.Side*scale*.21f,c,h.A,h.Back);
        Glint(l,q,h.R*(.15f+.29f*h.Raise),h.Time*4,c,h.A,h.Back);
        if(h.Speed>.19f)BladeFlash(l,h,1.36f,.21f,c);
        else ChasingBands(l,h,2,.23f,c);
    }

    /// <summary>窄缝刺的两条小刃由手背贴到剑尖，刃面在最前端合成一点。</summary>
    internal static void NeedleGap(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        for(int j=-1;j<=1;j+=2)
        {
            var lip=h.Grip+h.Side*j*(.29f-.21f*h.Raise);
            l.Line(lip,h.Tip,.067f,c.Fleck,h.A,h.Back);
            l.Spot(lip,.109f,c.Base,h.A,h.Back);
        }
        l.Spot(h.Tip,.123f*h.R,c.Core,h.A,h.Back);
    }

    /// <summary>剑格张开成为短促的十字。守势亮在护手，挡实后再生迸光。</summary>
    internal static void Quillons(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var grip=Vector2.Lerp(h.Grip,h.Tip,.19f);
        for(int j=-1;j<=1;j+=2)
        {
            var end=grip+h.Side*h.R*.43f*j;
            Spine(l,grip,end+h.Axis*.21f,h.Side*j*.119f,h.R*.14f,c,h.A,h.Back);
            l.Line(end,h.Tip,.07f,c.Lit,h.A*.69f,h.Back);
        }
    }

    /// <summary>截步的锋口低贴在地。只沿尖端实际划过的方向翻尘。</summary>
    internal static void KneeCut(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var d=Vector2.ClampMagnitude(-h.Velocity*.043f,.83f);
        var q=h.Tip-Vector2.up*.19f;
        Arc(l,q,h.Front*.31f,h.Across*.31f,.11f,3.37f,.099f,c,h.A,true,true);
        for(int j=1;j<4;j++)
        {
            var m=q+d*(j*.31f);
            l.Spot(m,h.R*(.14f-.023f*j),Pigment.Rock.Fleck,h.A*h.Speed,true,.43f);
        }
    }

    /// <summary>回刺先留下两次脚点间的折角，剑上露出一截反向倒钩。</summary>
    internal static void SidestepThrust(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        if(!h.Reflection)
        {
            var knee=h.Start+h.Across*Vector2.Dot(h.Ground-h.Start,h.Across);
            l.Line(h.Start,knee,.079f,c.Mid,h.A*.81f,true);
            l.Line(knee,h.Ground,.11f,c.Lit,h.A,true);
        }
        Horn(l,h.Tip-h.Axis*.11f,h.Tip-h.Axis*.39f+h.Side*.19f,h.Side*.137f,.113f*h.R,c,h.A);
    }

    /// <summary>回身削的贴身半弧以腰侧为心，末端接在真实剑尖上。</summary>
    internal static void RearCut(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var pivot=p.At+Vector2.up*.73f;
        var span=h.Tip-pivot;
        var sign=Sign(Vector2.Dot(Vector2.Perpendicular(span),h.Velocity));
        var sweep=-sign*(.51f+h.Speed*.93f);
        Crescent(l,pivot,span,Vector2.Perpendicular(span),0,sweep,.117f*h.R,c,h.A,h.Back);
    }

    /// <summary>退时剑根在内，剑尖始终遮住正面。</summary>
    internal static void GuardedExit(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.39f,.41f,c);
        var end=h.Tip-h.Axis*.19f;
        var shadow=h.Grip-h.Front*h.R*.47f;
        l.Face(h.Grip,end,shadow,c.Mid,h.A*.41f,h.Back);
        l.Line(end,shadow,.079f,c.Lit,h.A,h.Back);
        ChasingBands(l,h,1,.19f,c,true);
    }

    /// <summary>连斩中第一剑走刃背，第二剑开两翼，末剑在尖端收圆。</summary>
    internal static void RapidCrown(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        BladeFlash(l,h,.97f+.31f*h.Stage,.17f,c);
        // 保留每一击不同朝向的半轮剑冠，若下一击未到，不提前拼完。
        float sweep=SmoothStep(0,1,h.T);
        float dir=(h.Stage&1)==0?1:-1;
        var wheel=h.Grip+(h.Tip-h.Grip)*.37f;
        float radius=(h.Tip-wheel).magnitude;
        Arc(l,wheel,h.Axis*radius,h.Side*radius*.73f,-dir*(.48f+sweep*1.43f),
            dir*(.37f+sweep*1.52f),.138f*h.R,c,h.A,h.Back,true);
        // 实际出到第几剑，剑冠上就亮几枚反向小刃。每枚先由柄根翻起再逐渐入冠。
        float w=Min(radius,.97f*h.R);
        for(int k=0;k<=Min(h.Stage,4);k++)
        {
            float slot=-dir*(.53f+.63f*k);
            var d=Turn(h.Axis,slot);
            var grip=wheel+d*w*.57f;
            float form=k==h.Stage?Clamp01(h.Raise*1.7f):1;
            var at=wheel+Turn(d,dir*.37f*(1-form))*w*(.61f+.73f*form);
            l.Between(T.Broadsword,grip,at,w*.23f,h.A,0,h.Back);
            Glint(l,at,.149f*h.R,slot,c,h.A*form,h.Back);
        }
        if(h.Stage==0)return;
        for(int j=-1;j<=1;j+=2)
        {
            var wing=h.Tip-h.Axis*.43f+h.Side*j*.37f*h.R;
            Feather(l,h.Tip,wing,.117f,j*.73f,c,h.A,h.Back);
        }
        if(h.Stage>1)Arc(l,h.Tip,h.Axis*.31f,h.Side*.31f,h.Time*7,5.43f,.097f,c,h.A,h.Back,true);
    }

    /// <summary>穿身路上开一条细亮切口。路程不足时该切口也短。</summary>
    internal static void DividingLine(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var seam=h.Ground-h.Start;
        if(seam.sqrMagnitude>.011f)
        {
            var d=Vector2.Perpendicular(seam.normalized);
            var rise=Vector2.up*.63f;
            Facet(l,h.Start+rise,h.Ground+rise,d*.133f,c,h.A,true);
            l.Line(h.Start,h.Ground,.11f,c.Edge,h.A,true);
        }
        ChasingBands(l,h,3,.11f,c);
    }

    /// <summary>折步保留实际转折处的前后差，换锋时短缨甩向另一边。</summary>
    internal static void BrokenCross(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var s=h.Stage==0?1:-1;
        var turn=h.Axis+h.Side*.69f*s;
        var fold=Vector2.Lerp(h.Grip,h.Tip,.62f)-h.Side*(s*.33f*h.R);
        Facet(l,h.Tip-turn*.91f,h.Tip,h.Axis*.23f,c,h.A,h.Back);
        // 上一刃只留折痕。返锋与原剑路交叉，第一剑被打断就没有第二笔。
        var lag=Vector2.ClampMagnitude(-h.Velocity*.044f,1.04f);
        Spine(l,h.Tip,fold+lag,h.Side*.14f*s,h.R*.16f,c,h.A,h.Back);
        if(h.Stage>0)
            Facet(l,fold-h.Axis*.69f+h.Side*.58f,fold+h.Axis*.51f-h.Side*.56f,
                (h.Side+h.Axis)*.127f,c,h.A*(1-h.T*.58f),true);
        var offset=h.Side*.29f*s;
        Spine(l,h.Grip,h.Grip+offset-h.Axis*.39f,offset*.73f,.081f,c,h.A,h.Back);
        StepTrack(l,h,.37f,.23f,c);
    }
}
