using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>短梭、羽翎和种壳用不同受力方式。经过的尘、水和电光都贴在原术走过的路上。</summary>
internal static partial class Brushwork
{
    /// <summary>接在真实飞行记录上的装饰。原位停住、偏航或碰壁时不向未走过的地方延长。</summary>
    private static bool Aft(InkLines l,in InkPose p,float span,out Vector2 toe)
    {
        toe=p.At;
        if(p.Path==null)return false;
        var point=p.Path.Behind(span,out float left);
        if(left>.025f)return false;
        l.Part(point.y-p.Ground);
        toe=InkPose.Project(point);
        return true;
    }

    /// <summary>裁枝扣指如剪，张口两片青锋从枝条两侧剪合。斩中树冠才有木屑。</summary>
    internal static void BranchPruners(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        float open=.87f*(1-m.Open)+.13f+.27f*m.Out;
        for(int i=-1;i<=1;i+=2)
        {
            var d=Turn(m.X,open*i);
            var pin=m.Hand-d*.39f;
            Arc(l,pin,d*.29f,Vector2.Perpendicular(d)*.189f,0,PI*2,.091f,Pigment.Bronze,m.Amplitude);
            var end=m.Hand+d*.87f;
            Spine(l,pin,end,m.Y*i*.13f,.17f,c,m.Amplitude);
            l.Line(m.Hand,end,.069f,c.Core,m.Amplitude);
        }
        Gloss(l,m.Hand,.127f,.73f,Pigment.Bronze,m.Amplitude);
    }

    /// <summary>烙线上间隔分明的火眼沿真实过处留下压过的黑痕，最前一枚还未冷却。</summary>
    internal static void BurnishedEye(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        if(p.Path==null)
        {
            Spindle(l,p.At,p.X,.49f*r,p.Time*7,c,p.Working);
            return;
        }
        var prev=p.At;
        for(int i=1;i<=8;i++)
        {
            if(!Aft(l,p,i*.31f,out var q))break;
            float a=(1-i*.09f)*p.Working;
            l.Line(prev,q,.11f*r,c.Edge,a);
            var across=p.Y*(.13f*r*Cos(i*1.57f+p.Time*9));
            l.Line(q-across,q+across,.11f*r,i<=3?c.Lit:c.Mid,a);
            if(i%2==1)l.Spot(q,.081f*r,c.Core,a);
            prev=q;
        }
    }

    /// <summary>横弧以两枚偏侧的小电珠拖住背弧，飞过半程后换边。</summary>
    internal static void StaticAntlers(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        for(int side=-1;side<=1;side+=2)
        {
            float offset=.46f*side*Cos(p.Phase*3.61f);
            var toe=p.At+p.Y*offset;
            Gloss(l,toe,.137f,.89f,c,a);
            if(!Aft(l,p,.91f+side*.21f,out var tail))tail=p.At;
            Discharge(l,toe,tail,.076f,p.Time+side,.117f,c,a);
        }
    }

    /// <summary>飞岩翻过时阴阳面换位，凸起的石脊上有一道分叉矿纹。</summary>
    internal static void OreBand(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=.36f*p.Scale,a=p.Working;
        var d=Turn(p.X,t*9.7f);
        var x=Vector2.Perpendicular(d);
        var top=p.At+d*r;
        var bottom=p.At-d*r;
        var v=p.At+x*r*.26f;
        l.Line(bottom,v,.113f,c.Edge,a);
        l.Line(v,top,.069f,c.Lit,a);
        l.Line(v,p.At+x*r*.83f,.089f,c.Fleck,a);
        if(Aft(l,p,.59f,out var q))
            Facet(l,q,q-d*.24f,x*.114f,c,a);
    }

    /// <summary>木萤沿刚掠过的路径展收两片透明鞘翅，夜色里的明灭从尾囊向外传。</summary>
    internal static void FireflySheath(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=p.Scale,a=p.Working;
        float wing=.19f+.29f*Abs(Sin(27*t));
        for(int side=-1;side<=1;side+=2)
            Leaf(l,p.At,p.At+(-p.X*.31f+p.Y*(wing*side))*r,.103f*r,t*17,Pigment.Glass,a*.79f);
        for(int j=1;j<=5;j++)
        {
            if(!Aft(l,p,j*.31f,out var q))break;
            float size=.121f*(1-.093f*j)*r;
            l.Spot(q,size,c.Core,a*(.63f+.33f*Cos(t*7-j*.83f)));
        }
    }

    /// <summary>拨翎借风卷羽。进风的一面露出白羽骨，另一面只留下半透明的丝絮。</summary>
    internal static void WindQuill(InkLines l,in InkPose p,in Pigment c)
    {
        float turn=Sin(p.Time*8.6f);
        var tip=p.At+p.X*.27f;
        var aft=p.At-p.X*.72f+p.Y*turn*.23f;
        Feather(l,aft,tip,.17f,turn*.37f,c,p.Working);
        if(!Aft(l,p,.89f,out var q))return;
        Spine(l,q,tip,p.Y*turn*.51f,.061f,c,p.Working*.73f);
    }

    /// <summary>砂螺的脊旋向后加宽。看得见的疏密取自刚刚走过的距离。</summary>
    internal static void AugerFlutes(InkLines l,in InkPose p,in Pigment c)
    {
        var last=p.At;
        for(int i=1;i<=8;i++)
        {
            if(!Aft(l,p,i*.16f,out var q))
            {
                if(i==1)Spindle(l,p.At,p.X,.37f,p.Time*11,c,p.Working);
                break;
            }
            float coil=i*1.17f+p.Time*21;
            var upper=q+p.Y*(i*.043f*Sin(coil));
            l.Line(last,upper,.137f,Cos(coil)<0?c.Base:c.Lit,p.Working,Cos(coil)<0);
            l.Spot(upper,.084f,c.Core,p.Working*.69f);
            last=upper;
        }
    }

    /// <summary>霜锥从锥口逐瓣旋开散热的雪棱，后端余霜顺下刺方向剥离。</summary>
    internal static void SnowDrill(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        var root=p.At-p.X*.47f;
        for(int j=0;j<3;j++)
        {
            float u=2.094f*j+p.Time*9;
            var point=root+p.Y*(.27f*Cos(u))+p.X*Sin(u)*.117f;
            Facet(l,point,p.At,p.Y*.11f,c,a,Sin(u)<0);
            if(Aft(l,p,1.17f-j*.19f,out var q))
                l.Line(q+p.Y*.29f*Cos(u+.47f),point,.067f,c.Lit,a*.81f);
        }
    }

    /// <summary>跳籽在种壳两边各留一半绒毛。下降时绒毛兜风，回升才贴身收细。</summary>
    internal static void SeedFluff(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        float drag=p.Section.y<0?.81f:.26f;
        for(int i=-2;i<=2;i++)
        {
            var d=Turn(-p.X,i*drag*.79f);
            var tip=p.At+d*r*(.49f+.11f*Cos(i+13*p.Time));
            Strand(l,p.At,tip,p.Y*i*.07f,.039f,p.Time,.064f,c.Fleck,p.Working);
            l.Spot(tip,.086f*r,c.Core,p.Working);
        }
    }

    /// <summary>檐砾尾部的灰砂一颗一颗向后坠。落在瓦上与打进夯土的余响不同。</summary>
    internal static void EaveDust(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){Crag(l,p.At,.31f,p.Time,c,p.Working);return;}
        for(int i=1;i<=7;i++)
        {
            if(!Aft(l,p,.23f*i,out var q))break;
            var delta=new Vector2(Sin(i*4.13f)*.21f,-.021f*i*i);
            var d=Ray(i*3.9f+p.Time*7);
            Facet(l,q+delta,q+delta+d*.19f,Vector2.Perpendicular(d)*.108f,c,p.Working*(1-i*.11f));
        }
    }

    /// <summary>瓦片在真实檐角压碎。破片保留瓦背的釉色。</summary>
    internal static void GlazeChips(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-t;
        var centre=p.At+Vector2.up*Max(0,p.Extrusion.y);
        for(int j=-2;j<=2;j++)
        {
            var d=Turn(-p.X,j*.87f);
            var q=centre+d*(t*1.31f)+Vector2.up*(Sin(PI*t)*.67f-t*t*.57f);
            var axis=Turn(d,t*j*3);
            PlateScale(l,q,axis*.139f,Vector2.Perpendicular(axis)*.23f,t*PI,c,a);
        }
    }
}
