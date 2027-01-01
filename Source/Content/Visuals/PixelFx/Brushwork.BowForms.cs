using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>弦口随真实蓄力和脚下节拍，离弦后沿主图或本地场中这一支箭的实测切向画箭尾。</summary>
internal static partial class Brushwork
{
    /// <summary>握弓处是铰点，弦口沿实拍蓄力后退。释放后不再把搭箭画回原位。</summary>
    private static void StringDraw(InkLines l,in Held h,float angle,float size,float draw,in Pigment c)
    {
        var d=Turn(h.Front,angle);
        var side=Vector2.Perpendicular(d);
        var bow=h.Grip+d*.21f*h.R;
        float step=Clamp01(draw);
        var nock=bow-d*h.R*(.097f+.39f*step);
        for(int j=-1;j<=1;j+=2)
        {
            var tip=bow+side*j*size*(1-.17f*step)-d*.14f;
            l.Line(nock,tip,.063f,c.Core,h.A*.81f,h.Back);
            l.Spot(tip,.089f,c.Fleck,h.A,h.Back);
        }
        if(h.Drive==0)l.Line(nock,bow+d*.37f*h.R,.087f,c.Lit,h.A,h.Back);
    }

    /// <summary>快弓的亮口短促拉开，放手后只余一个小结。</summary>
    internal static void QuickNock(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StringDraw(l,h,.13f,.43f*h.R,h.Raise,c);
        Glint(l,h.Grip,.19f*h.R,h.Time*4,c,h.A);
    }

    /// <summary>远射沿弓臂逐点收光，满弓才亮箭羽的肩。</summary>
    internal static void BentBow(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StringDraw(l,h,.29f,.69f*h.R,h.Raise,c);
        var hand=h.Grip-h.Front*h.R*.43f;
        var span=h.Across*h.R;
        for(int j=-1;j<=1;j+=2)
        {
            var q=hand+span*(j*.59f*(1-h.Raise));
            Facet(l,hand-h.Front*.26f,q+h.Front*.23f,span*j*.11f,c,h.A,h.Back);
            // 弯角弓的两副弓耳先朝前蓄劲，再随手向后折。金线沿两处真正相交的弦梢合拢。
            var bend=h.Grip+h.Front*(h.R*.23f)+span*(j*(1.06f-.23f*h.Raise));
            var pin=bend-h.Front*h.R*(.13f+.38f*h.Raise)+span*.24f*j;
            Horn(l,h.Grip,bend,h.Front*h.R*.31f,h.R*.137f,c,h.A);
            Facet(l,bend,pin,h.Front*h.R*.107f,Pigment.Bronze,h.A,h.Back);
            l.Line(pin,hand,.067f,c.Fleck,h.A*(.53f+.37f*h.Raise),h.Back);
        }
        if(h.Raise>.73f)Glint(l,hand,.37f*h.R,h.Time*3,c,h.A,h.Back);
    }

    /// <summary>奔射的残风沿手臂和脚步共同拖后。</summary>
    internal static void StridingBow(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StepTrack(l,h,.31f,.43f,c,true);
        var joint=h.Grip-h.Front*.13f;
        Feather(l,joint,joint-h.Front*.57f+h.Across*.29f,.17f,.53f,c,h.A,h.Back);
        StringDraw(l,h,.07f,.49f*h.R,h.Raise,c);
    }

    /// <summary>边退边射。脚跟压住退路，弦口朝向来敌。</summary>
    internal static void PartingShot(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        var retreat=h.Ground-h.Start;
        if(retreat.sqrMagnitude>.01f)
            Facet(l,h.Start,h.Ground,h.Across*.173f,c,h.A,true);
        StringDraw(l,h,.19f,.51f*h.R,h.Raise,c);
        Tassel(l,h,.07f,.71f,.11f,Pigment.Bronze,2);
    }

    /// <summary>侧移横射以外侧弓梢点亮弯月，左右脚交换时亮边一起换侧。</summary>
    internal static void FlankShot(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float side=Sign(Vector2.Dot(h.Reflection?h.Velocity:h.Ground-h.Start,h.Across));
        var edge=h.Grip+h.Across*(side*.31f);
        Crescent(l,edge,h.Front*.39f,h.Across*.39f,-.73f*side,side*1.57f,.11f,c,h.A,h.Back);
        StepTrack(l,h,.49f,.19f,c);
        StringDraw(l,h,.21f*side,.43f*h.R,h.Raise,c);
    }

    /// <summary>三响以真实段号退去一枚弦结。第一段结束后不会一次亮齐三支箭。</summary>
    internal static void ThreeFlights(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StringDraw(l,h,.057f,.47f*h.R,h.Raise,c);
        for(int i=h.Stage;i<3;i++)
        {
            var knot=h.Grip+h.Across*((i-1)*.36f*h.R)-h.Front*.31f;
            float remaining=i==h.Stage?1-h.Drive:1;
            var tail=knot-h.Front*h.R*(.31f+.23f*(i-h.Stage));
            Feather(l,knot,tail+h.Across*((i-1)*.17f),h.R*.137f,.47f,c,h.A*remaining,h.Back);
            Gloss(l,knot,.115f*h.R,.81f,c,h.A*remaining,h.Back);
        }
    }

    /// <summary>贯列先压低两翼，箭前只余窄窄的穿孔。</summary>
    internal static void PiercingDraw(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StringDraw(l,h,.017f,.53f*h.R,h.Raise,c);
        var tip=h.Grip+h.Front*.71f;
        Lens(l,tip,h.Across*.31f,.14f,h.Time*4,c,h.A,h.Back);
        Facet(l,h.Grip,tip,h.Across*.086f,c,h.A,h.Back);
    }

    /// <summary>雨射的弓梢向上抬，开弦时掌上留出稀疏云气。</summary>
    internal static void ArrowCloud(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        float angle=Sign(h.Front.x)*1.07f*h.Raise;
        StringDraw(l,h,angle,.61f*h.R,h.Raise,c);
        var top=h.Grip+Vector2.up*(.57f+.39f*h.Raise);
        Vapour(l,top,.71f,.29f,h.Time,c,h.A*.87f,true);
    }

    /// <summary>跃身时弓梢在脚点上方依次下压，腾起与落地的分寸由角色决定。</summary>
    internal static void JumpingDraw(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StringDraw(l,h,-Sign(h.Front.x)*.67f*h.Raise,.57f*h.R,h.Raise,c);
        if(!h.Reflection)Shade(l,h.Ground,.79f,h.A,Max(0,p.At.y-p.Ground));
        var span=h.Across*.61f;
        for(int j=-1;j<=1;j+=2)
            Feather(l,h.Grip,h.Grip+span*j+Vector2.up*.53f,.11f,.43f*j,c,h.A,h.Back);
    }

    /// <summary>封路的弦势铺出扇面。离弦以后的每条箭路由实际生成的箭负责。</summary>
    internal static void BowFan(InkLines l,in InkPose p,in Pigment c)
    {
        var h=new Held(p);
        StringDraw(l,h,.11f,.61f*h.R,h.Raise,c);
        var q=h.Grip;
        float opening=.37f+.43f*h.Raise;
        Arc(l,q,h.Front*h.R*1.04f,h.Across*h.R,-opening,2*opening,.109f,c,h.A,h.Back,true);
        for(int j=-2;j<=2;j++)
        {
            var d=Turn(h.Front,.47f*j*opening);
            var nib=q+d*(h.R*(1.13f-.097f*Abs(j)));
            l.Line(q,nib,.096f,c.Fleck,h.A*h.Raise,h.Back);
            Facet(l,nib,nib-d*h.R*.34f,Vector2.Perpendicular(d)*(.097f*h.R),c,h.A*h.Raise,h.Back);
        }
    }

    /// <summary>快箭只有一道向后收尖的尾迹。</summary>
    internal static void NeedleFlight(InkLines l,in InkPose p,in Pigment c) =>
        Facet(l,p.At-p.X,p.At,p.Y*.061f,c,.89f,p.Behind);

    /// <summary>重箭挤出两片风压，前低后高随真实速度改变。</summary>
    internal static void CloudPiercer(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=-1;i<=1;i+=2)
            Spine(l,p.At,p.At-p.X+p.Y*.21f*i,p.Y*.11f*i,.087f,c,.83f,p.Behind);
    }

    internal static void ChaseArrow(InkLines l,in InkPose p,in Pigment c)
    {
        var fin=p.At-p.X*.71f;
        Feather(l,fin,fin-p.X*.37f+p.Y*.16f,.101f,.67f,c,.93f,p.Behind);
    }

    internal static void FallingBack(InkLines l,in InkPose p,in Pigment c)
    {
        var toward=p.X.normalized;
        for(int j=0;j<2;j++)
            Crescent(l,p.At-p.X*(.73f+j*.37f),toward*.12f,p.Y*.19f,-1.19f,2.38f,.073f,c,.87f,p.Behind);
    }

    internal static void CrosswindShot(InkLines l,in InkPose p,in Pigment c)
    {
        var rear=p.At-p.X*1.37f;
        Spine(l,p.At,rear,p.Y*.17f,.097f,c,.89f,p.Behind);
        l.Spot(rear,.071f,c.Core,.91f,p.Behind);
    }

    /// <summary>连珠箭以离弦段的实际序号携带羽结。</summary>
    internal static void TripletFlight(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<=Min(2,p.Contents);i++)
            Gloss(l,p.At-p.X*(.31f+.26f*i),.081f,.89f,c,.87f,p.Behind);
    }

    internal static void ShaftDrill(InkLines l,in InkPose p,in Pigment c)
    {
        var x=p.X.normalized;
        for(int i=0;i<3;i++)
        {
            float u=Repeat(p.Time*3.73f+i/3f,1);
            Arc(l,p.At-p.X*u,x*.073f,p.Y*.17f,p.Time*7,5.13f,.081f,c,Sin(PI*u),p.Behind);
        }
    }

    /// <summary>雨箭的尾光在下坠时逐渐变长，不能用固定的水平方向。</summary>
    internal static void RainShaft(InkLines l,in InkPose p,in Pigment c)
    {
        float down=Clamp01(-p.Extrusion.y);
        var end=p.At-p.X*(.61f+.73f*down);
        Facet(l,end,p.At,p.Y*.097f,c,.87f,p.Behind);
        if(down>.39f)Glint(l,end,.19f,p.Time*7,c,.71f,p.Behind);
    }

    internal static void DivingFeather(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=-1;i<=1;i+=2)
            Feather(l,p.At-p.X*.39f,p.At-p.X*.93f+p.Y*i*.19f,.081f,i*.23f,c,.93f,p.Behind);
    }

    internal static void ScatteredQuills(InkLines l,in InkPose p,in Pigment c)
    {
        Facet(l,p.At-p.X*.97f,p.At-p.X*.41f,p.Y*.17f,c,.89f,p.Behind);
        l.Spot(p.At,.079f,c.Core,.89f,p.Behind);
    }
}
