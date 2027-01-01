using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>长枪动作以原生枪尖、杆端、步幅和段位取样。花点与余锋只依附现有动作。</summary>
internal static partial class Brushwork
{
    /// <summary>破甲时枪锋狭直，枪杆上的两道白光收向枪尖。</summary>
    internal static void NarrowBore(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        TwistSteel(l,h,1.61f,.38f,0,c);
        TwistSteel(l,h,1.61f,.38f,PI,c);
        ChasingBands(l,h,2,.19f,c);
        if(h.Drive<=0)Glint(l,h.Tip,.19f*h.R,h.Time*4,c,h.A,h.Back);
        else Facet(l,h.Tip-h.Axis*.79f,h.Tip,h.Side*.113f,c,h.A,h.Back);
    }

    /// <summary>破阵的前后势分开，枪尖拨风，冲过的位置留下成对蹄痕。</summary>
    internal static void BreakLine(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.53f,.49f,c,true);
        for(int j=-1;j<=1;j+=2)
        {
            var wing=h.Tip-h.Axis*(.57f+.53f*h.Speed)+h.Side*(.41f*j*h.R);
            Spine(l,h.Tip,wing,h.Side*(.13f*j),.117f,c,h.A,h.Back);
        }
    }

    /// <summary>架杆时枪杆中段是支点。前锋和后手各有一枚向内的护扣。</summary>
    internal static void GuardShaft(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        for(int j=-1;j<=1;j+=2)
        {
            var q=Vector2.Lerp(h.Grip,h.Tip,.5f+.31f*j);
            Arc(l,q,h.Axis*.19f,h.Side*.37f,-1.57f*j,3.14f*j,.093f,c,h.A,h.Back,true);
            l.Line(q-h.Side*.23f,q+h.Side*.23f,.077f,c.Fleck,h.A,h.Back);
        }
    }

    /// <summary>重杆压下时柄端留暗弧，锋端按尖速翻亮。</summary>
    internal static void LeverStroke(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var q=Vector2.Lerp(h.Grip,h.Tip,.31f);
        var lower=h.Grip-Vector2.up*.29f;
        Spine(l,lower,q,-Vector2.up*.21f,.117f,c,h.A,true);
        // 杆腹压出弧面，红缨在杆尾经过以后再甩正。
        var lag=Vector2.ClampMagnitude(-h.Velocity*.067f,1.47f);
        var heel=h.Grip-h.Axis*.34f;
        Spine(l,heel,h.Tip,lag*.43f,h.R*(.05f+.085f*h.Speed),c,h.A*.87f,true);
        BladeFlash(l,h,1.53f,.21f,c);
        Tassel(l,h,.84f,1.08f,.14f,Blood);
    }

    /// <summary>绊步的擦痕留在地表，蛇形尘头由实际横向尖速决定。</summary>
    internal static void EarthSerpent(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var toe=h.Tip-Vector2.up*.31f;
        var x=h.Velocity.normalized;
        // 尘蛇由后手沿枪腹游至枪锷。低扫真正提速时，尾端才被甩离枪杆。
        var belly=h.Grip-Vector2.up*.27f;
        float swing=Vector2.Dot(h.Side,h.Velocity);
        for(int i=1;i<=9;i++)
        {
            float v=i/9f;
            float bend=Sin(v*PI*2-h.Time*7)*(.27f+.16f*h.Speed);
            var pt=Vector2.Lerp(h.Grip-Vector2.up*.27f,toe,v)+
                h.Side*(h.R*Sin(PI*v)*(bend-.21f*Clamp(swing*.053f,-1,1)));
            var skin=Vector2.Perpendicular((pt-belly).normalized)*h.R*(.052f+.093f*v);
            l.Line(belly,pt,skin.magnitude*2.1f,c.Edge,h.A,h.Back);
            Facet(l,belly,pt,skin,c,h.A,h.Back);
            belly=pt;
        }
        var prev=toe;
        var jaw=h.Axis*h.R;
        for(int side=-1;side<=1;side+=2)
        {
            var start=toe-jaw*.56f+h.Side*(side*.19f);
            Spine(l,start,toe+h.Axis*.17f,h.Side*(side*.21f),.139f,c,h.A);
            l.Spot(start,.109f,c.Core,h.A);
        }
        for(int j=1;j<=7;j++)
        {
            float u=j/7f;
            var next=toe-x*(u*1.76f*h.Speed)+h.Side*(.29f*Sin(9*u-h.Time*13)*u);
            l.Line(prev,next,.24f*(1-.51f*u),c.Edge,h.A*(1-u),true);
            l.Line(prev+Vector2.up*.08f,next+Vector2.up*.08f,.16f*(1-.61f*u),c.Lit,h.A*(1-u),true);
            l.Spot(next,.117f,c.Fleck,h.A*(1-u),true);
            prev=next;
        }
    }

    /// <summary>燕尾分叉向后，退至原脚印外侧时尾梢收窄。</summary>
    internal static void SwallowFlight(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.39f,.21f,c);
        float r=h.R*(1-.61f*h.T);
        for(int j=-1;j<=1;j+=2)
        {
            var q=h.Grip-h.Axis*r*.57f+h.Side*(j*.39f*r);
            Feather(l,h.Grip,q,r*.139f,.26f*j,c,h.A,h.Back);
        }
    }

    /// <summary>苍穹坠击抬身先投垂线，实际着地才由地面系统开裂。</summary>
    internal static void HeavenPlunge(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float height=Max(0,p.At.y-p.Ground);
        if(!h.Reflection)Shade(l,h.Ground,h.R,h.A,height);
        for(int j=-1;j<=1;j+=2)
        {
            var q=h.Tip+h.Side*j*.21f;
            Facet(l,q,q+Vector2.up*(.29f+height*.61f),h.Front*.137f,c,h.A,h.Back);
        }
        ChasingBands(l,h,3,.19f,c);
    }

    /// <summary>梨花连点每一刺从不同花瓣蓄势。受击后落瓣另按接触回执。</summary>
    internal static void PearBlossoms(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float r=h.R*(.43f-.19f*h.Speed);
        var bud=h.Tip-h.Axis*.19f;
        for(int j=0;j<5;j++)
        {
            var d=Turn(h.Axis,j*1.2566f+h.Stage*.91f+h.Time*1.39f);
            var q=bud+d*r;
            Facet(l,bud,q,Vector2.Perpendicular(d)*.13f,c,h.A,h.Back);
            l.Spot(q,.079f,c.Core,h.A,h.Back);
        }
    }

    /// <summary>花瓣从命中的枪尖剥开，击空时不散。</summary>
    internal static void BudScatter(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<4;i++)
        {
            var d=Ray(i*1.57f+p.Time*5);
            var q=p.At+d*p.Phase*.61f;
            Leaf(l,q,q+d*.19f,.11f,.53f,c,p.Working);
        }
    }

    /// <summary>贯阵刺在前端短暂叠出几片窄截面，杆后的白锋延至前手。</summary>
    internal static void AcrossLines(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        for(int j=0;j<3;j++)
        {
            var q=Vector2.Lerp(h.Grip,h.Tip,.43f+.23f*j);
            float r=(.13f+j*.047f)*h.R;
            Crescent(l,q,h.Axis*r*.53f,h.Side*r,-1.73f,3.46f,.091f,c,h.A,h.Back);
        }
        if(h.Drive>0)l.Line(h.Grip,h.Tip,.127f,c.Core,h.A*.83f,h.Back);
    }

    /// <summary>落枪的石屑朝受力端卷，砸空与命中都不代替地面接触。</summary>
    internal static void RingingStone(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        for(int j=0;j<5;j++)
        {
            var d=Oval(j*1.2566f+h.Time*7,.49f);
            var q=(h.Reflection?h.Tip:h.Ground)+d*(.81f-.34f*h.Raise);
            if(!h.Reflection)l.Spot(q,.117f,c.Edge,h.A,true,.43f);
            var above=q+Vector2.up*(.23f*h.Raise*h.Drop);
            Crag(l,above,.13f*h.R,h.Time*4+j,c,h.A);
        }
        Tassel(l,h,.73f,.47f,.14f,Blood,2);
    }

    /// <summary>挑起只在枪端留下向上的余势，第二段接刺改成向前贴锋。</summary>
    internal static void CatchingStar(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var tail=h.Stage==0?Vector2.down:-h.Axis;
        Spine(l,h.Tip,h.Tip+tail*(.71f*h.R),h.Side*.37f,.13f,c,h.A,h.Back);
        Glint(l,h.Tip,.24f*h.R,h.Time*9,c,h.A,h.Back);
        if(h.Stage>0)ChasingBands(l,h,3,.16f,c);
    }

    /// <summary>回马枪以旧脚点作转身支点，长缨沿回身速度翻过枪杆。</summary>
    internal static void TurnedPike(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.41f,.57f,c);
        if(!h.Reflection)
        {
            var pivot=Vector2.Lerp(h.Start,h.Ground,.61f);
            Arc(l,pivot,h.Front*.71f,h.Across*.71f,h.T*4,3.79f,.113f,c,h.A,true,true);
        }
        Tassel(l,h,.81f,1.23f,.149f,Blood,4);
    }

    /// <summary>拒阵的脚边只留两道侧锚。迎击真正发生时交给原有接触效果。</summary>
    internal static void HaltCharge(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        if(!h.Reflection)
        {
            for(int i=-1;i<=1;i+=2)
            {
                var foot=h.Ground+h.Across*(i*.47f);
                var end=foot-h.Front*.43f;
                Facet(l,foot+h.Front*.27f,end,h.Across*.16f,c,h.A,true);
                l.Line(foot,foot+h.Across*.19f*i,.11f,c.Edge,h.A,true);
            }
        }
        ChasingBands(l,h,2,.23f,c,true);
    }

    /// <summary>旋身把枪尖和后手的速度分开，一端擦亮一端甩出缨尾。</summary>
    internal static void WindmillPike(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        BladeFlash(l,h,1.39f,.17f,c);
        var end=h.Grip-h.Axis*.37f;
        var d=Vector2.Perpendicular(h.Axis);
        for(int j=-1;j<=1;j+=2)
            Spine(l,end,end-h.Axis*.31f+d*(j*.39f*h.R),d*j*.19f,.094f,Blood,h.A,h.Back);
    }
}
