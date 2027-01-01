using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>锤柄与锤面通过真实速度分层。追步、顶退、格挡、回轮以及落锤各有不同支点。</summary>
internal static partial class Brushwork
{
    /// <summary>锤面的明暗只取真实的锤头坐标。离地时用虚线保留手上的牵力，落点另由触地判定给出。</summary>
    private static void HeadMass(InkLines l,in Held h,float width,float recoil,in Pigment c)
    {
        var link=Vector2.Lerp(h.Grip,h.Tip,.79f);
        var swing=h.Side*width*h.R;
        l.Line(link-swing,link+swing,.137f,c.Edge,h.A,h.Back);
        l.Line(link-swing*.91f,link+swing*.91f,.071f,c.Fleck,h.A,h.Back);
        var pull=Vector2.ClampMagnitude(h.Velocity*.031f,1);
        for(int j=-1;j<=1;j+=2)
        {
            var toe=link+swing*j;
            var tail=toe-h.Axis*.31f-pull*recoil;
            Facet(l,tail,toe,h.Side*.091f,c,h.A,h.Back);
        }
    }

    /// <summary>斧锤共用的撑地式。引导脚落稳以后才露出柄身铁箍。</summary>
    internal static void GuardFooting(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        if(!h.Reflection)
        {
            var q=h.Ground+h.Front*.17f;
            var w=h.Across*.53f;
            l.Line(q-w,q+w,.119f,c.Base,h.A,true);
            for(int j=-1;j<=1;j+=2)
            {
                var toe=q+w*j;
                l.Line(toe,toe-h.Front*.31f,.107f,c.Lit,h.A,true);
                Gloss(l,toe,.097f,.61f,c,h.A,true);
            }
        }
        // 双手抬起锁扣。锤身不离手，束带沿锤头两侧咬紧。
        for(int j=-1;j<=1;j+=2)
        {
            var root=h.Grip-h.Axis*.13f;
            var shoulder=Vector2.Lerp(h.Grip,h.Tip,.73f)+h.Side*(j*h.R*.44f);
            var hinge=shoulder-h.Axis*h.R*.39f;
            Facet(l,hinge,shoulder,h.Axis*h.R*.116f+Vector2.up*.096f,c,h.A,h.Back);
            Spine(l,root,hinge,h.Side*(.11f*j),.126f*h.R,Pigment.Bronze,h.A,h.Back);
            l.Line(shoulder,h.Tip,.129f,c.Lit,h.A,h.Back);
        }
        HeadMass(l,h,.19f,.13f,c);
    }

    /// <summary>追锤贴身，手走在前，锤头的余势与步子有半段相位差。</summary>
    internal static void MovingAnvil(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.37f,.51f,c);
        HeadMass(l,h,.26f,.83f,c);
        Tassel(l,h,.23f,.61f,.101f,Blood,2);
    }

    /// <summary>顶退时只见一方平面把力量推出，弧光不越过实物锤面。</summary>
    internal static void FlatThump(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var span=h.Across*.37f*h.R;
        var q=h.Tip-h.Front*.11f;
        l.Face(q-span,q+span,q-h.Front*.39f,c.Mid,h.A*.59f,h.Back);
        l.Line(q-span,q+span,.13f,c.Core,h.A,h.Back);
        for(int j=-1;j<=1;j+=2)
            l.Line(q+span*j,q+span*j-h.Front*.29f,.091f,c.Lit,h.A,h.Back);
    }

    /// <summary>蓄势落锤提起石沫，坠落时石沫沿锤身退开。</summary>
    internal static void SuspendedWeight(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        HeadMass(l,h,.37f,.41f,c);
        for(int j=0;j<5;j++)
        {
            var d=Oval(j*1.2566f+h.Time*2,.61f)*h.R;
            var toe=(h.Reflection?h.Grip:h.Ground)+d*.69f;
            var edge=h.Tip+d*(.39f+.17f*h.Speed);
            float u=Window(h.T,.07f,.47f)*h.Drop;
            var grit=Vector2.Lerp(toe,edge,u);
            Crag(l,grit,.127f*h.R,h.Time*4+j,c,h.A);
            if(!h.Reflection)l.Spot(toe,.117f,c.Edge,h.A*.71f,true,.39f);
        }
    }

    /// <summary>截锋的两条侧弧向上撩起。只有迎来真实兵器才见反震。</summary>
    internal static void RisingMallet(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        for(int j=-1;j<=1;j+=2)
        {
            var edge=h.Tip+h.Side*.23f*h.R*j;
            var up=Vector2.up*(.21f+.49f*h.Speed);
            Spine(l,edge-up,edge,h.Side*j*.17f,.109f,c,h.A,h.Back);
        }
        HeadMass(l,h,.27f,.23f,c);
    }

    /// <summary>拨围时锤腹拖走一截暗痕。</summary>
    internal static void DraggingWeight(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var tail=Vector2.ClampMagnitude(-h.Velocity*.079f,.91f);
        var foot=h.Tip-Vector2.up*.23f;
        var w=Vector2.Perpendicular(tail)*.31f;
        Facet(l,foot+tail,foot,w,c,h.A*.71f,true);
        l.Line(foot+w,foot+w+tail,.119f,c.Edge,h.A,true);
        HeadMass(l,h,.31f,.63f,c);
    }

    /// <summary>撤步只点亮握柄后端，和迎头下砸的力点相反。</summary>
    internal static void FallingHandle(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var end=h.Grip-h.Axis*.19f;
        StepTrack(l,h,.29f,.31f,c);
        Gloss(l,end,.16f*h.R,.91f,c,h.A,h.Back);
        ChasingBands(l,h,2,.11f,c,true);
        var trail=h.Grip+Vector2.ClampMagnitude(h.Velocity*.041f,.57f);
        l.Line(end,trail,.087f,c.Core,h.A,h.Back);
    }

    /// <summary>震退从握点向扇面两边分压。对手位移仍然取真实受力。</summary>
    internal static void RearwardPressure(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var q=h.Reflection?h.Grip:h.Ground+Vector2.up*.37f;
        float r=h.Raise*h.R*.81f;
        for(int j=-1;j<=1;j+=2)
            Arc(l,q,h.Front*r,h.Across*r,.13f*j,1.27f*j,.17f,c,h.A,false,true);
        // 反推的低压面从举锤时向内压，发力瞬间反向冲出一排厚重的锤纹。
        for(int j=-2;j<=2;j++)
        {
            var axis=Turn(h.Front,.51f*j);
            var centre=q+axis*r*(.61f+.54f*h.Drive);
            var head=centre+axis*h.R*(.29f+.14f*h.Drive);
            Facet(l,centre,head,Vector2.Perpendicular(axis)*h.R*.19f,c,h.A,h.Back);
            l.Line(centre,centre-axis*(r*(.19f+.36f*h.Drive)),.14f,c.Mid,h.A,h.Back);
        }
        HeadMass(l,h,.31f,.49f,c);
    }

    /// <summary>壁垒由固定的两脚向上撑起，巨影压在原架势后侧。</summary>
    internal static void BraceGuard(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var up=Vector2.up*h.R*(.57f+.84f*h.Raise);
        var side=new Vector2(h.Across.x,h.Across.y*.64f);
        var at=h.Reflection?h.Grip-h.Front*.31f:h.Ground+h.Front*.89f;
        // 撑出护梁和两块侧甲。侧视时沿高度外翻，避免铁板收成一条线。
        for(int j=-1;j<=1;j+=2)
        {
            var q=at+side*.91f*j;
            var lip=q+up+Vector2.right*(.32f*j*h.R);
            l.Part(h.Reflection?-.11f:q.y-h.Ground.y);
            Facet(l,q,lip,Vector2.right*.205f*h.R,c,h.A);
            l.Line(lip,h.Grip,.091f,c.Fleck,h.A,true);
            Facet(l,lip,at+up*.9f,Vector2.up*.17f,c,h.A,true);
            Gloss(l,lip,.19f*h.R,.76f,c,h.A);
        }
        RimLight(l,h,.11f,5.93f,.093f,c,h.A*.81f);
    }

    /// <summary>起跳时锤端拉出下垂的三道帘线，真正压地后才有裂痕。</summary>
    internal static void RainOfIron(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float height=Max(0,p.At.y-p.Ground);
        if(!h.Reflection)Shade(l,h.Ground,h.R,h.A,height);
        HeadMass(l,h,.39f,.47f,c);
        for(int i=-1;i<=1;i++)
        {
            var at=h.Tip+h.Side*(.19f*i);
            var drop=Vector2.up*(height*(.71f-.21f*Abs(i)));
            Needle(l,at,at-drop,.094f,c,h.A,h.Back);
        }
    }

    /// <summary>换步时左右受力不同，第二段锤面由先前内侧推向外侧。</summary>
    internal static void AlternateWeight(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float side=h.Stage==0?-1:1;
        StepTrack(l,h,.37f,.29f,c,true);
        HeadMass(l,h,.29f,.31f,c);
        var offset=h.Side*.37f*side;
        Horn(l,h.Tip-offset,h.Grip+offset,-h.Axis*.21f,.11f,c,h.A);
    }

    /// <summary>震地前扬起一圈细沙，地震的真正边界仍由地表采样。</summary>
    internal static void ShatteredSoil(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        if(!h.Reflection)
        {
            var q=h.Ground+h.Front*.79f;
            for(int j=0;j<7;j++)
            {
                var dust=q+Oval(j*.8976f,.57f)*(.71f-.39f*h.Raise);
                var up=Vector2.up*.21f*h.Raise*Abs(Sin(h.Time*7+j));
                l.Spot(dust,.13f,c.Edge,h.A*.71f,true,.37f);
                l.Spot(dust+up,.079f,c.Fleck,h.A);
            }
        }
        HeadMass(l,h,.33f,.79f,c);
    }

    /// <summary>回轮叠锤用握点内圈与锤面外圈分层表现力矩。</summary>
    internal static void IronCyclone(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var d=h.Tip-h.Grip;
        var perpendicular=Vector2.Perpendicular(d);
        float direction=-Sign(Vector2.Dot(h.Velocity,perpendicular));
        Arc(l,h.Grip,d,perpendicular,0,direction*(.31f+h.Speed),.151f,c,h.A,h.Back,true);
        Arc(l,h.Grip,d*.43f,perpendicular*.43f,0,direction*1.71f,.11f,c,h.A,h.Back,true);
        HeadMass(l,h,.34f,.57f,c);
    }
}
