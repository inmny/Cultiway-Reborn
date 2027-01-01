using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>观照与回手。显形、取灵和禁声都发生在确认实效的部位。</summary>
internal static partial class Brushwork
{
    /// <summary>贴着来向旋开的暗尘，明亮的灵气只在实扣后出现。</summary>
    internal static void LeakingDust(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<6;i++)
        {
            float u=i/6f;
            var off=p.Y*(Cos(u*9+p.Time*24)*.23f)+Vector2.up*(.23f*Sin(u*9+p.Time*24));
            l.Spot(p.At+off-p.X*u,.094f-u*.054f,c.Mid,p.Working,p.Behind);
        }
    }

    /// <summary>执灯的手降到膝间，不接管原术已有的扫光。</summary>
    internal static void LowTorch(InkLines l,in InkPose p,in Pigment c)
    {
        var hinge=p.At+Vector2.up*(1.45f-p.Phase*.57f)+p.X*.66f;
        var bottom=hinge+Vector2.down*.43f+p.X*(.16f*Sin(p.Time*9));
        float a=p.Working;
        l.Line(hinge,bottom,.06f,c.Edge,a);
        Gloss(l,bottom,.27f,1.14f,c,a);
        l.Line(bottom+new Vector2(-.23f,.23f),bottom+new Vector2(.23f,.23f),.119f,c.Base,a);
        Spine(l,bottom,bottom+p.X*.57f,Vector2.up*.13f,.07f,c,a);
    }

    /// <summary>每一拍绕一圈，瞳孔拧向落点。线端只是巡看的方向。</summary>
    internal static void WanderEye(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase*(PI*2),r=p.Scale;
        var x=Ray(t);
        var toe=p.At+x*(r*.86f);
        var at=toe+Vector2.up*(.69f+.22f*Sin(3*t));
        Arc(l,p.At,Vector2.right*r,Vector2.up*r,t-2.17f,2.24f,.113f,c,p.Working,true,true);
        l.Part(toe.y-p.Ground);
        Shade(l,toe,.47f,p.Working);
        l.Face(at,p.At+p.Y.normalized*.42f,p.At-p.Y.normalized*.42f,c.Fleck,.19f*p.Working,true);
        Pupil(l,at,Vector2.right,.63f,.81f+.19f*Sin(3*t),-x.x,c,p.Working);
    }

    /// <summary>念掌先托起石屑，一掌推出后散在通路两侧。</summary>
    internal static void PushingHand(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,.02f,.34f);
        var hand=p.At+p.Section*t;
        var h=hand+Vector2.up*.85f;
        l.Part(hand.y-p.Ground);
        Shade(l,hand,1.21f,p.Working);
        Palm(l,h,Turn(Vector2.up,-p.X.x*.37f),.65f+t*.48f,1-t,1,c,p.Working);
        for(int i=0;i<7;i++)
        {
            float u=(i+1)/8f;
            var root=p.At+p.Section*(u*t)+p.Y*(i%2==0?.41f:-.52f);
            var tip=root+Vector2.up*(.39f+Abs(Sin(i+p.Time*7))*.18f);
            l.Part(root.y-p.Ground);
            Facet(l,tip,tip+p.X*.27f,p.Y*.11f,Pigment.Rock,p.Working);
            Shade(l,root,.155f,p.Working);
        }
    }

    /// <summary>两尖在实际止点相抵。封咒的结果由眉锁另行接手。</summary>
    internal static void Clash(InkLines l,in InkPose p,in Pigment c)
    {
        bool tagged=(p.Contents&16)!=0;
        float u=p.ActionAge<0?0:Window(p.Phase,0,.29f);
        float a=p.Working;
        var axis=p.X;
        var n=p.Y;
        float curl=Sin(p.Time*12.7f);
        var source=p.At+Vector2.up*.96f;
        var foot=p.At+p.Section*u;
        var meet=foot+Vector2.up*.96f;
        float rack=1-Window(p.Phase,.54f,.91f);
        float pull=Min(2.42f,p.Section.magnitude);
        var root=meet-axis*(pull*(.72f+.28f*rack)*u+.68f)+n*.12f;
        var head=source-axis*.27f;
        l.Part(.21f);
        Pupil(l,head,Turn(Vector2.right,axis.y*.36f),.52f+.26f*rack,
            p.ActionAge<0?p.Phase:1-.29f*u,axis.x,c,a);
        if(p.ActionAge<0)
        {
            Spine(l,source,source+axis*(.26f+.61f*p.Phase),n*(.31f*(1-p.Phase)),.117f,c,a);
            return;
        }
        if((root-source).sqrMagnitude>.47f)
            Strand(l,source,root,n*(.11f+.29f*rack*curl),.13f,p.Time*14,.074f,c.Lit,a*.84f);
        l.Part(foot.y-p.Ground);
        Facet(l,root,meet,n*(.133f+.091f*rack),c,a);
        var eye=Vector2.Lerp(root,meet,.13f);
        Pupil(l,eye,axis,.346f,.71f,curl,c,a);
        if(!tagged||u<=.03f)return;
        // 只有识海相接时才有迎面一针。若止在屏、墙上，留原针在截点。
        float resistance=Window(u,.26f,.91f);
        var other=Turn(-axis,-.66f+.38f*resistance+.16f*curl);
        var brace=Vector2.Perpendicular(other);
        var stem=meet-other*(.37f+.85f*resistance);
        Facet(l,stem,meet,brace*.188f,Pigment.Bronze,a*resistance);
        var kick=Vector2.up*(.34f+.38f*resistance);
        var crosswise=Vector2.right*(.28f+.15f*curl);
        Arc(l,meet,crosswise,kick,p.Time*13,3.81f,.105f,c,a*resistance,false,true);
        Arc(l,meet,crosswise*1.28f,kick*.81f,PI+p.Time*13,2.51f,.089f,Pigment.Bronze,a*resistance,false,true);
    }

    /// <summary>泥丸盾三份各有独立眼睑。待发闭眼，放行后迟半拍睁开。</summary>
    internal static void Blink(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,s=p.Scale;
        float open=p.ActionAge<0?.16f:Window(p.Phase,0,.34f);
        var axis=Turn(Vector2.right,.22f*Sin(p.Time*9+p.Seed));
        var wing=Vector2.Perpendicular(axis)*s;
        Spine(l,p.At-wing,p.At+wing,p.X*s*.49f,s*.24f,c,a,p.Behind);
        Pupil(l,p.At,axis,.83f*s,open,p.X.x,c,a,p.Behind);
    }

    /// <summary>指根、掌纹和掌眼按三拍展开，地面印记只占实际落阵范围。</summary>
    internal static void EyedPalm(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working,r=p.Scale;
        var centre=p.At+Vector2.up*(.71f+.45f*Sin(t*PI));
        Shade(l,p.At,r,a);
        Arc(l,p.At,Vector2.right*r,Vector2.up*r,1.03f*p.Extrusion.x,4.51f,.11f,c,a*.71f,true,true);
        l.Part(.31f);
        Palm(l,centre,Vector2.up,Max(.62f,r*.69f),p.ActionAge<0?.82f:.49f-.43f*Sin(PI*t),1,c,a);
        for(int i=0;i<3;i++)
            Arc(l,centre,Vector2.right*(.44f+i*.12f),Vector2.up*(.23f+i*.11f),t*5.4f+i*2,1.69f,.072f,c,a);
        Pupil(l,centre,Vector2.right,r*.32f,Sin(t*PI),Cos(t*PI),Pigment.Bronze,a);
    }

    /// <summary>手从同一背脊展开。未发的手合十，出手数来自实际在场的念锋。</summary>
    internal static void ThousandHands(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var back=p.At+Vector2.up*(1.21f*r);
        l.Part(1.25f);
        if(p.Seed==1)
        {
            Pupil(l,back+Vector2.up*.77f,Vector2.right,.58f,p.ActionAge<0?.12f:1,p.X.x,c,a);
            return;
        }
        var hands=new RankLine(p,l.Detail<.29f?4:10);
        for(int i=0;i<hands.Slots;i++)
        {
            if(!hands.Present(i))continue;
            float side=i%2==0?1:-1;
            float angle=side*(.38f+.43f*(i/2)+.09f*Sin(p.Time*5+i));
            var axis=Turn(Vector2.up,angle);
            var wrist=back+axis*(r*(1.45f+.31f*Sin(i*.94f+p.Time*6)));
            wrist+=hands.Lean(i,.36f*r);
            Spine(l,back,wrist,new Vector2(-.42f*side,-.41f),r*.23f,c,a,false,.42f);
            Palm(l,wrist,axis,r*.58f,hands.Waiting(i)?.94f:.06f,(int)side,c,a);
            if(p.Seed>=4)Pupil(l,wrist,Turn(Vector2.right,angle),r*.27f,.83f,0,Pigment.Bronze,a);
        }
        if(p.Seed>2)
        {
            Facet(l,back,back+Vector2.up*1.2f,Vector2.right*.68f,c,a);
            Pupil(l,back+Vector2.up*.51f,Vector2.right,.64f,p.ActionAge<0?.19f:1,p.X.x,Pigment.Glass,a);
        }
    }

    /// <summary>实扣的灵力越少，离开的珠串越短。</summary>
    internal static void CutBeads(InkLines l,in InkPose p,in Pigment c)
    {
        int count=Clamp(CeilToInt(p.Extrusion.x*.7f),1,7);
        for(int j=0;j<count;j++)
        {
            float q=Clamp01(p.Phase*1.46f-.073f*j);
            var at=p.At+Vector2.up*(.63f+.49f*Sin(PI*q))-p.X*(q*(.63f+count*.23f));
            Gloss(l,at,.116f,1,c,1-q);
        }
    }

    /// <summary>禁声封口，末端扣紧。</summary>
    internal static void BrowLock(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var head=p.At+Vector2.up*.92f;
        for(int j=-1;j<=1;j+=2)
            Spine(l,head+Vector2.right*(j*(.76f-.66f*t)),head,Vector2.up*(j*.13f),.102f,c,1-t*t);
        if(t>.25f)Glint(l,head,.43f*(1-t),.42f,c,1-t);
    }

    /// <summary>已解开的线头向相反方向松弛。</summary>
    internal static void Unlace(InkLines l,in InkPose p,in Pigment c)
    {
        // 逐层解开缠在衣摆处的死结，每层的两端分向左右。最多保留三道可辨的绳头。
        int levels=Clamp(p.Removed,1,3);
        for(int i=0;i<levels;i++)
        {
            float t=Window(p.Phase,.136f*i,1),a=Clamp01(1.39f-1.41f*t);
            float swing=.77f+.24f*i;
            var at=p.At+Vector2.up*(.54f+.46f*i);
            for(int j=-1;j<=1;j+=2)
            {
                float loose=Sin(PI*.74f*t);
                var bend=new Vector2(j*(.16f+.35f*loose),-.49f*t);
                var end=at+new Vector2(j*(.29f+swing*1.39f*t),-.16f*loose);
                var tip=end+new Vector2(j*(.12f+.23f*t),.41f+.28f*loose);
                l.Part(-.16f);
                Strand(l,tip,end,bend,.063f,p.Time*12+i,.16f,c.Edge,a);
                Strand(l,tip,end,bend,.063f,p.Time*12+i,.081f,c.Fleck,a);
                l.Spot(end,.107f,c.Core,a);
                l.Line(end,end+new Vector2(-j*.16f,-.21f),.071f,c.Mid,a);
            }
        }
    }

    /// <summary>照见真人，脚侧各泛一片光。</summary>
    internal static void WakeLamp(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At;float t=p.Phase;
        Arc(l,at,Vector2.right*(.32f+t),Vector2.up*(.18f+.61f*t),.42f,5.54f,.092f,c,1-t,true);
        Glint(l,at+Vector2.up*(1.11f+t*.52f),.45f,.27f,c,1-t);
    }
}
