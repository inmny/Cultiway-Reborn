using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>混沌诸法以分、合、消为次序，按交割的真灵、供能阵位和消去的护持取样。</summary>
internal static partial class Brushwork
{
    /// <summary>逆转的两片玉璧。黑白孔沿各自的圆心收张，在缺口处仍能看见地面。</summary>
    private static void TwinJade(InkLines l,Vector2 q,float r,float turn,float incline,
        float open,in Pigment c,float a,bool rear=false)
    {
        var x=Vector2.right*r;
        var y=Vector2.up*r*incline;
        for(int i=0;i<2;i++)
        {
            var dye=i==0?c:Pigment.Glass;
            float angle=turn+PI*i;
            var d=x*Cos(angle)+y*Sin(angle);
            var at=q+d*open*.34f;
            Arc(l,at,x,y,angle,2.97f,r*.31f,dye,a,rear,true);
            var bead=at+d*.87f;
            Gloss(l,bead,.37f*r,incline,dye,a,rear);
            l.Spot(bead,.133f*r,i==0?c.Core:c.Edge,a,rear,incline);
        }
    }

    /// <summary>归元以两片反光玉璧回合，尾迹只采旧行路上的虚实碎片。</summary>
    internal static void UncutJade(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float spin=p.Seed*.87f+p.Time*6.1f;
        if(p.Path!=null)
        for(int i=1;i<=5;i++)
        {
            var pt=p.Path.Behind(.53f*i*r,out float rest);
            if(rest>.01f)break;
            var foot=InkPose.Project(pt);
            var d=Ray(i*.79f+spin);
            Facet(l,foot,foot+d*r*.41f,Vector2.Perpendicular(d)*.137f*r,i%2==0?c:Pigment.Glass,
                a*(1-.17f*i),p.Behind);
        }
        TwinJade(l,p.At,r*.91f,spin,.74f+.16f*Sin(spin),1-p.Phase,c,a,p.Behind);
    }

    /// <summary>破幕先将破甲楔按进拇指与食指之间，再贴着盾缘打出。</summary>
    internal static void WedgeGrip(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.21f);
        var tip=m.Hand+m.X*(.54f+.39f*m.Open);
        for(int i=-1;i<=1;i+=2)
        {
            var q=m.Hand+m.Y*i*(.36f-.23f*m.Open);
            l.Line(m.Root,q,.153f,c.Edge,m.Amplitude);
            l.Line(q,tip,.128f,c.Lit,m.Amplitude);
        }
        Facet(l,m.Hand,tip,m.Y*.19f,c,m.Amplitude);
    }

    /// <summary>震环由两只手镯反向相击，环身振幅衰减。</summary>
    internal static void RingClappers(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int i=-1;i<=1;i+=2)
        {
            var q=m.Hand+m.Y*i*(.71f-.54f*m.Open+.21f*Sin(m.Out*8));
            var d=Turn(m.Y,i*m.Angle);
            Arc(l,q,d*.43f,Vector2.Perpendicular(d)*.27f,0,2*PI,.123f,
                i>0?c:Pigment.Bronze,m.Amplitude);
        }
        if(m.Open>.77f)Glint(l,m.Hand,.39f*m.Open,m.Angle*4,Pigment.Bronze,m.Amplitude);
    }

    /// <summary>乱晶的引子在掌中散开，爆出的真碎晶仍由原有分裂器各自追迹。</summary>
    internal static void FirstShatter(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int i=0;i<5;i++)
        {
            var d=Ray(i*1.26f+3*m.Angle);
            var foot=m.Hand+d*(.17f+.71f*m.Out);
            var x=Vector2.Perpendicular(d)*.17f;
            Prism(l,foot,x,d*.13f,foot+d*(.47f+.16f*Cos(5*i)),.74f,c,m.Amplitude);
        }
    }

    /// <summary>合晶从掌边到掌心相向收拢，两块切面闭合后才见亮缝。</summary>
    internal static void ClosingGeode(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=-1;j<=1;j+=2)
        {
            var at=m.Hand+m.Y*j*(.91f-.61f*m.Open);
            Prism(l,at,m.X*.36f,m.Y*j*.17f,m.Hand,.21f,c,m.Amplitude);
        }
        l.Line(m.Hand-m.X*.27f,m.Hand+m.X*.29f,.085f,c.Core,m.Open*m.Amplitude);
    }

    /// <summary>乱线挑开一综相缠的色线。确认破法后才在受术者身上断线。</summary>
    internal static void TangledWard(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.11f);
        for(int j=-2;j<=2;j++)
        {
            var from=m.Root+p.Y*j*.21f;
            var to=m.Hand-p.Y*j*(.23f+.11f*m.Out)+m.X*.47f;
            Strand(l,from,to,p.Y*.41f*Sin(j+4*m.Angle),.13f,m.Angle,.083f,
                j%2==0?c.Lit:Pigment.Bronze.Lit,m.Amplitude);
        }
    }

    /// <summary>化灵沿真实支付后地脉能接下的份量掰开金丹，不满的部分仍归本人。</summary>
    internal static void SownLight(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){ClosingGeode(l,p,c);return;}
        int n=Clamp(CeilToInt(p.Extrusion.x*.5f),1,6);
        for(int j=0;j<n;j++)
        {
            float t=Window(p.Phase,.051f*j,.58f+.064f*j);
            var offset=p.Y*(j-(n-1)*.5f);
            l.Part(t*p.Section.y);
            Drop(l,p.At+Vector2.up*.69f,p.At+p.Section,Vector2.up*.79f+offset*.29f,t,.17f,
                Pigment.Bronze,p.Working);
        }
        var q=p.At+p.Section;
        l.Part(p.Section.y);
        TwinJade(l,q,.47f,p.Time*6,.51f,1-p.Phase,c,p.Working*p.Phase,true);
    }

    /// <summary>混融在实收的目标地格先卷黑液，再从心口浮出收得的净灵。</summary>
    internal static void FusingStream(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){RingClappers(l,p,c);return;}
        var at=p.At+p.Section;
        l.Part(p.Section.y);
        float u=Window(p.Phase,0,.69f);
        for(int j=0;j<3;j++)
        {
            float angle=j*2.09f+p.Time*7;
            var root=at+Oval(angle)*(.36f+1-u);
            var tip=at+Vector2.up*.79f*u;
            Spine(l,root,tip,Vector2.Perpendicular(root-at)*.27f,.21f,c,p.Working);
        }
        Gloss(l,at+Vector2.up*(.23f+.91f*u),u*Min(.43f,.14f+.051f*p.Extrusion.x),.87f,Pigment.Jade,p.Working);
    }

    /// <summary>破法梭斜穿法衣，滑轮两侧的绳迹在同一方向交叉。</summary>
    internal static void WardCutter(InkLines l,in InkPose p,in Pigment c)
    {
        var d=Turn(p.X,.37f*Sin(9*p.Time));
        Spindle(l,p.At,d,.89f*p.Scale,p.Time*11,c,p.Working,p.Behind);
        Facet(l,p.At,p.At+d*1.17f*p.Scale,p.Y*.37f,c,p.Working,p.Behind);
        Trail(l,p,p.Scale*3.9f,.13f,c,p.Working,.57f);
    }

    /// <summary>五色神光按实到的供力次序开五瓣羽翎，发束后闭合，缺一份时没有第五根。</summary>
    internal static void ElementPlume(InkLines l,in InkPose p,in Pigment c)
    {
        float f=p.Extrusion.y>0?1:0;
        float turn=Sin(p.Time*6+p.Contents)*.17f;
        var d=Turn(-p.X,.39f+turn);
        var q=p.At+Vector2.up*.17f;
        var tip=q+d*(1.16f-.47f*f)+Vector2.up*(.37f+.19f*Cos(turn));
        Feather(l,q,tip,.31f,turn+.31f,c,p.Working);
        Gloss(l,q,.174f,.87f,c,p.Working);
        Pupil(l,Vector2.Lerp(q,tip,.71f),d,.137f,.87f-.61f*f,.21f,c,p.Working);
    }

    /// <summary>湮灭以明暗两股气交绞，碎芒在近核处越卷越快。每拍只在当下的作用半径内留下星屑。</summary>
    internal static void VoidMill(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        float phase=p.Phase,collapse=Sin(phase*PI);
        float turn=t*2.6f+.17f*Sin(t*7)+p.Seed*.183f;
        // 两缕气下各有一股贴地暗潮。相邻扇面复用同一截面，林间留下原来的地色。
        Vector2 low=default,last=default,outer=default;
        for(int n=0;n<=24;n++)
        {
            float yaw=n==24?0:n*PI/12;
            var axis=Ray(yaw);
            float reach=FloorSpan(p.Path,yaw,r);
            float tide=Cos(yaw*2-turn*2);
            var inner=p.At+axis*Min(reach*.79f,r*(.32f+.046f*tide));
            var middle=p.At+axis*Min(reach*.89f,r*(.53f+.096f*tide));
            var edge=p.At+axis*Min(reach,r*(.81f+.112f*tide));
            if(n>0)
            {
                l.Face(p.At,low,inner,"#171732",a*.56f,true);
                Stratum(l,last,low,middle,inner,c.Base,a*(.29f+.079f*tide));
                Stratum(l,outer,last,edge,middle,c.Base,a*(.091f+.057f*tide));
            }
            low=inner;
            last=middle;
            outer=edge;
        }
        for(int j=0;j<2;j++)
        {
            var glow=j==0?c:Pigment.Glass;
            float angle=turn+PI*j;
            SpiralWake(l,p.At,r,angle,5.25f+.47f*collapse,.96f,.17f,a,t+j*.37f,glow,p.Path);
            if(l.Detail>.45f)
                SpiralWake(l,p.At,r*.89f,angle+.59f,5.93f,.93f,.064f,a*.53f,t,glow,p.Path);
            int n=l.Detail>.4f?12:6;
            for(int i=0;i<n;i++)
            {
                float u=Repeat(t*.77f+i*.381f,1);
                float arc=angle+u*u*4.1f+.84f*Sin(i*1.9f);
                var q=p.At+Oval(arc,.971f)*Min(FloorSpan(p.Path,arc,r),r*(1-.87f*u));
                var d=Ray(arc+1.96f);
                float chip=r*(.018f+.029f*Cos(i*.63f)*Cos(i*.63f));
                float presence=a*Sin(u*PI);
                l.Line(q-d*chip*(1+u*2),q,chip*.64f,glow.Fleck,presence,true);
                l.Spot(q,chip*.61f,glow.Core,presence,true,.93f);
            }
        }
        float core=r*(.27f-.057f*collapse);
        l.Spot(p.At,core,"#131224",a,true,.94f);
        TwinJade(l,p.At,core*.81f,turn*2.11f,.71f,.26f,c,a,true);
    }

    /// <summary>混沌初开。昼夜似两扇蚌壳错位，清气托向天，重浊压入地，交界处剩一丸元光。</summary>
    internal static void FirstDivision(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.Time,u=p.Extrusion.x;
        var heart=p.At+Vector2.up*(1.71f*r);
        float gap=u*(.63f+.33f*p.Phase);
        for(int j=-1;j<=1;j+=2)
        {
            var dye=j>0?Pigment.Glass:c;
            var q=heart+Vector2.up*r*j*gap;
            Arc(l,q,new(1.39f*r,0),new(0,r*.77f),0,j*PI,.31f*r,dye,a,true);
            if(p.Seed>=2)for(int i=0;i<4;i++)
            {
                var d=Oval((i+.51f)*PI*.25f*j,.61f);
                var toe=q+d*r*1.39f;
                if(j>0)Vapour(l,toe,.31f*r,.17f,t+i,dye,a*.71f,true);
                else Crag(l,toe,.29f*r,.97f,dye,a*.89f,true);
            }
        }
        if(p.Seed==3)
        {
            // 归虚时四角的碎块绕向同一个缺口。
            for(int i=0;i<4;i++)
            {
                float retreat=Repeat(t*1.11f+i*.27f,1);
                var axis=Ray(i*PI*.5f+retreat*.81f)*r;
                var point=heart+axis*(1.31f-retreat*.89f);
                Facet(l,point,point-axis*.53f,Vector2.Perpendicular(axis)*.18f,c,
                    a*Sin(PI*retreat),true);
            }
        }
        TwinJade(l,heart,r*.69f,t*3,.81f,1-gap,c,a,true);
        if(p.Seed==4)
            Glint(l,heart,r*.49f,.47f+Sin(t),Pigment.Bronze,a,true);
    }
}
