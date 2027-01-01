using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>脚下水路、停下的位置与回身点由实物控制器给出，画面只读取本拍的数值。</summary>
internal static partial class Brushwork
{
    /// <summary>割沫的锋在真实水路头部，开出的两道浅口不能长过已行距离。</summary>
    internal static void TideParting(InkLines l,in InkPose p,in Pigment c)
    {
        float distance=Min(1.21f,p.Extrusion.x);
        float a=p.Working;
        if(distance<.051f)return;
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(-p.X,j*.43f);
            var q=p.At+d*distance;
            Spine(l,p.At,q,p.Y*j*.13f,.139f,c,a,true);
            for(int i=0;i<3;i++)
            {
                float f=Repeat(p.Time*2.4f+i*.36f,1);
                var top=Vector2.Lerp(p.At,q,f)+Vector2.up*.27f*Sin(PI*f);
                l.Spot(top,.083f,c.Core,a*(1-f));
            }
        }
    }

    /// <summary>沫汐在水上聚成一条重浪，遇到真正的岸线才分作落地水珠。</summary>
    internal static void BreakerFoam(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time;
        float r=Min(1.21f,p.Scale),a=p.Working;
        if(p.Contents==0)
        {
            Wavelet(l,p.At,p.X,r*.76f,.51f+.23f*Sin(12*t),t,c,a);
            return;
        }
        float d=Clamp01(p.Extrusion.x-p.Extrusion.y);
        for(int j=0;j<6;j++)
        {
            var tip=p.At+p.Y*((j-2.5f)*.37f*(.57f+d));
            var q=tip+Vector2.up*(.13f+.71f*Sin(PI*d)*Abs(Sin(j+1)));
            l.Part(tip.y-p.Ground);
            Gloss(l,q,r*.17f,1.13f,c,a);
            l.Line(q,q+p.X*.21f,.084f,c.Fleck,a);
        }
    }

    /// <summary>回电从转折处沿已经经过的路线撤回，返身时原先齐开的铜翼压到电芯两边。</summary>
    internal static void TurningVolt(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time;
        bool returning=p.Contents!=0;
        var q=p.At;
        float lead=Min(.81f*r,p.Section.magnitude);
        var end=q-p.X*lead;
        for(int i=-1;i<=1;i+=2)
        {
            var spur=end+p.Y*(i*r*(returning?.17f:.47f));
            Facet(l,spur,q,Vector2.Perpendicular((q-spur).normalized)*.11f,Pigment.Bronze,p.Working);
            Discharge(l,spur,q,.088f,t+i,.097f,c,p.Working);
        }
        if(p.Section.sqrMagnitude>.021f)
            Discharge(l,q,q+Vector2.ClampMagnitude(p.Section,1.69f),.083f,t,.21f,c,p.Working);
    }

    /// <summary>滚砾咬地，较小的砂粒沿所走路线向两侧落下。</summary>
    internal static void SkippingGrit(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null)
        {
            l.Spot(p.At,.29f,c.Edge,p.Working*.37f,true,.37f);
            return;
        }
        for(int j=1;j<=6;j++)
        {
            var point=p.Path.Behind(j*.31f,out float remaining);
            if(remaining>.01f)break;
            var q=(Vector2)point;
            float s=j*.17f;
            var edge=q+p.Y*(j%2==0?.37f:-.37f)*s;
            var spot=edge+Vector2.up*Sin(s*PI)*.39f;
            l.Part(edge.y-p.Ground);
            Shade(l,edge,.13f,p.Working);
            Facet(l,spot-p.X*.13f,spot+p.X*.13f,p.Y*.129f,c,p.Working*(1-.13f*j));
        }
    }

    /// <summary>流雷贴地。引子从掌沿放入两道曲折细针，不在未知折路间画直线。</summary>
    internal static void SnakeKey(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.21f,-.33f);
        var last=m.Hand;
        for(int j=0;j<5;j++)
        {
            var q=m.Hand+p.X*((j+1)*.21f)+p.Y*(Sin(5*j-9*m.Angle)*.19f)-Vector2.up*.09f*j;
            l.Line(last,q,.151f,c.Base,m.Amplitude);
            l.Line(last,q,.077f,c.Core,m.Amplitude);
            last=q;
        }
        Gloss(l,last,.16f,.61f,Pigment.Bronze,m.Amplitude);
    }

    /// <summary>叩雷以铜环击门，环上的紫芒要等铆钉撞在一起才跳起。</summary>
    internal static void BronzeKnocker(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.17f,.23f);
        var q=m.Hand;
        float tilt=.51f+.43f*Sin(m.Angle*5);
        Arc(l,q,new(.43f,0),new(0,.49f*tilt),0,PI*2,.147f,Pigment.Bronze,m.Amplitude);
        var stud=q+Vector2.up*(.61f-.47f*m.Open);
        Gloss(l,stud,.21f,.81f,c,m.Amplitude);
        if(m.Open>.61f)Discharge(l,stud,q-Vector2.up*.39f*tilt,.087f,m.Angle,.14f,c,m.Amplitude);
    }

    /// <summary>迸光从掌中三棱镜折出冷暖两条短线。释放后的长线受真实障碍约束。</summary>
    internal static void SplitSpectrum(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var x=Turn(Vector2.right,m.Angle*.74f);
        Prism(l,m.Hand,x*.41f,p.Y*.23f,m.Hand+Vector2.up*.86f,.37f,c,m.Amplitude);
        var q=m.Hand+Vector2.up*.37f;
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(m.X,j*(.23f+.47f*m.Open));
            var tip=q+d*(.31f+.61f*m.Open);
            l.Line(q,tip,.089f,j<0?c.Lit:Pigment.Bronze.Lit,m.Amplitude);
        }
    }

    /// <summary>亮结不是实心高塔。四片不同色的琉璃靠向白芯，最后一瞬从束带里透出折光。</summary>
    internal static void CutLens(InkLines l,in InkPose p,in Pigment c)
    {
        float a=Window(p.Phase,0,.39f);
        float r=Min(1.64f,Sqrt(p.Scale))*(.32f+.59f*a);
        float pinch=Window(p.Phase,.37f,1);
        float rise=(.16f+Sin(PI*pinch)*.43f)*r;
        var eye=p.At+Vector2.up*(.23f*r+rise);
        Shade(l,p.At,.66f*r,a,rise);
        for(int i=0;i<4;i++)
        {
            var x=Turn(p.X,i*PI*.5f+(.88f-.88f*pinch));
            var foot=p.At+x*r*(.47f-.25f*pinch);
            var start=foot+Vector2.up*(rise*.82f);
            var tip=eye+Vector2.up*r*(.68f+.23f*x.y)+x*r*(.66f-.49f*pinch);
            l.Part(foot.y-p.Ground);
            var skin=i%2==0?c:Pigment.Moon;
            Prism(l,start,Vector2.right*r*.187f,Vector2.up*r*.113f,tip,.60f,skin,.92f*a);
            l.Line(start,tip,.062f,skin.Core,a);
        }
        l.Part(-.07f);
        Gloss(l,eye,r*(.19f+.068f*pinch),.87f,Pigment.Bronze,a);
        l.Spot(eye,.117f*r,c.Core,a);
    }

    /// <summary>颜色分开以后，白芯沿地面迅速收掉。每一瓣都以该方向的实测挡点为限。</summary>
    internal static void DispersedLight(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,scale=Min(1.53f,Sqrt(p.Scale));
        float from=Window(t,.017f,.79f)*.77f;
        float a=1-Window(t,.22f,.96f);
        var q=p.At+Vector2.up*.112f;
        var mid=q+p.X*from;
        var end=q+p.X;
        var width=p.Y*(.59f+.37f*Sin(t*PI));
        l.Part(p.X.y*.47f);
        l.Face(mid+width*.26f,mid-width*.26f,end,c.Lit,a*.88f);
        l.Line(mid,end,.125f*scale,c.Core,a);
        for(int j=-1;j<=1;j+=2)
        {
            var tail=q+p.X*(from*.43f+.17f);
            var rim=end+width*(j*.71f);
            l.Line(tail,rim,.082f,j<0?c.Fleck:c.Mid,a);
            if(l.Detail<.28f)continue;
            for(int n=0;n<3;n++)
            {
                float u=(.19f+.27f*n+.19f*t);
                var foot=p.At+p.X*u+width*(j*(.29f+n*.21f));
                l.Part(foot.y-p.Ground);
                var w=foot+Vector2.up*(.048f+(.22f+.16f*n)*Sin(PI*t)*scale);
                var tip=w+Vector2.up*(.21f+.11f*n)*(1-t)+p.X*.072f;
                Facet(l,w,tip,Vector2.right*.079f*scale,c,a);
            }
        }
        if(p.Contents==0)Gloss(l,q,.24f*scale*(1-t),.73f,c,a);
    }

    /// <summary>泉涌先有一圈向外鼓起的井沿，水柱中的人物落地以后另有飞沫。</summary>
    internal static void WellLip(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        for(int j=0;j<6;j++)
        {
            var d=Ray(j*PI/3);
            var q=p.At+d*r*.87f;
            var side=Vector2.Perpendicular(d);
            l.Part(q.y-p.Ground);
            float lift=p.ActionAge<0?.07f:.14f+.089f*Sin(11*p.Time-j);
            Slab(l,q,side*.38f*r,d*r*.11f,Vector2.up*lift,c,a*.79f,true);
            if(p.ActionAge>=0)l.Spot(q+Vector2.up*lift,.087f,c.Core,a,true);
        }
    }

    /// <summary>收帆的风绳越收越短。减速成功后从实际制动点吹出最后一口风。</summary>
    internal static void ClewLine(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.21f);
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(p.X,j*.83f);
            var tip=m.Hand+d*(1.19f-.83f*m.Open)+Vector2.up*(.87f-.29f*m.Open);
            Strand(l,m.Hand,tip,m.Y*j*.37f,.091f,m.Angle,.11f,c.Fleck,m.Amplitude);
            Knot(l,tip,.179f,.67f,c,m.Amplitude);
        }
    }

    /// <summary>鱼跃离水后收拢两片鱼鳍，尾梢只在旧水路上滴水。</summary>
    internal static void WaterFins(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        for(int j=-1;j<=1;j+=2)
        {
            float grip=1-.61f*Sin(PI*p.Phase);
            var end=p.At-p.X*.79f+p.Y*j*.67f*grip;
            l.Between(T.Fin,p.At,end,.41f*j,a);
            if(p.Path==null)continue;
            var v=p.Path.Behind(j>0?.71f:1.43f,out float rest);
            if(rest>.039f)continue;
            var foot=InkPose.Project(v)+Vector2.down*.23f;
            l.Part(v.y-p.Ground);
            Gloss(l,foot,.119f,1.37f,c,a);
        }
    }

    /// <summary>砂展开掌如撒豆，指骨之间的三束沙流斜着掠过掌缘。</summary>
    internal static void PourSand(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.13f);
        for(int j=-1;j<=1;j++)
        {
            var edge=m.Hand+Turn(p.X,j*.46f*m.Open)*.69f;
            var pivot=m.Hand+p.Y*j*.16f;
            l.Line(m.Root,pivot,.093f,c.Lit,m.Amplitude);
            Drop(l,pivot,edge,Vector2.up*.31f,Repeat(m.Angle+j*.37f,1),.121f,c,m.Amplitude);
            l.Spot(edge,.093f,c.Fleck,m.Amplitude);
        }
    }

    /// <summary>烬星周围的烧蚀纹逐拍被拖入中心。实际被牵走的脚点另留热痕。</summary>
    internal static void CoalOrbit(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,a=p.Working;
        for(int j=0;j<8;j++)
        {
            float v=Repeat(t*.69f+j*.27f,1);
            var d=Ray(j*.79f+v*1.11f);
            var q=p.At+d*(p.Scale*(1-.84f*v));
            var h=Turn(d,.49f);
            var tip=q+h*.39f;
            Facet(l,q,tip,Vector2.Perpendicular(h)*.13f,c,a*Sin(PI*v),true);
            l.Spot(q,.089f,c.Core,a,true);
        }
    }

    /// <summary>养枝顺入叶尖的药汁留出蜿蜒的绿色络脉。</summary>
    internal static void OiledBud(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var end=m.Hand+Vector2.up*.49f+m.X*.31f;
        Leaf(l,m.Root,end,.41f,m.Angle*3,c,m.Amplitude);
        var q=Vector2.Lerp(m.Root,end,m.Open);
        Gloss(l,q,.161f,1.11f,Pigment.Glass,m.Amplitude);
        var d=Vector2.Perpendicular((end-m.Root).normalized);
        for(int i=-1;i<=1;i+=2)
            l.Line(q,q+d*i*.27f,.073f,c.Core,m.Amplitude*m.Open);
    }

    /// <summary>跳炭有一截冷硬的外壳，火屑在落点附近向上反跳。</summary>
    internal static void CinderSkip(InkLines l,in InkPose p,in Pigment c)
    {
        float h=Max(0,p.Extrusion.y);
        var d=Ray(p.Time*13);
        var toe=p.At+d*.19f;
        Facet(l,toe,toe-d*.47f,Vector2.Perpendicular(d)*.21f,Pigment.Rock,p.Working);
        Embers(l,toe,-p.X*.43f,.57f,1.17f/(1+h),4,p.Time*2.19f,c,p.Working);
    }

    /// <summary>压浪。上宽下尖的水坠先把天光压入尖端，触地后只沿真实推力方向破开。</summary>
    internal static void TidalRam(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var point=p.At-Vector2.up*p.Section.y;
        float h=p.ActionAge<0?Window(p.Phase,0,.77f):1;
        var cap=p.At+Vector2.up*p.Section.y*h;
        var x=new Vector2(r,.047f*r);
        var z=new Vector2(-.11f*r,.41f*r);
        for(int j=0;j<5;j++)
        {
            float theta=j*1.26f+p.Time*4;
            var d=x*Cos(theta)+z*Sin(theta);
            var outer=cap+d*h;
            l.Part(d.y*h);
            var next=x*Cos(theta+1.26f)+z*Sin(theta+1.26f);
            l.Face(point,outer,cap+next*h,j%2==0?c.Mid:c.Base,a*.57f);
            l.Line(point,outer,.093f,c.Lit,a*.91f);
            if(j%2==0)l.Spot(outer,.109f,c.Core,a);
        }
        Arc(l,cap,x*h,z*h,0,PI*2,.121f,c,a);
    }

    /// <summary>滑行结束才喷出向前破开的分浪，不把被挡后的半程补成足额推开。</summary>
    internal static void PartedSurf(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Extrusion.x<=0)return;
        for(int i=-1;i<=1;i+=2)
        {
            var d=Turn(p.X,.87f*i);
            var q=p.At+d*(.33f+.81f*p.Phase);
            l.Part(q.y-p.Ground);
            Wavelet(l,q,d,.63f,1.23f*Sin(PI*p.Phase),p.Time,c,1-p.Phase);
        }
    }

    /// <summary>击铜取一枚朝外的圆钹，击点先闪出金色锤痕。</summary>
    internal static void BronzeClash(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.17f);
        var q=m.Hand;
        var x=Turn(m.X,.19f*m.Open);
        var n=Vector2.Perpendicular(x);
        Arc(l,q,x*.27f,n*.57f,0,2*PI,.134f,Pigment.Bronze,m.Amplitude);
        Gloss(l,q,.19f,.77f,Pigment.Bronze,m.Amplitude);
        var tip=q-x*(.77f-.71f*m.Open);
        l.Line(m.Root-n*.43f,tip,.117f,c.Base,m.Amplitude);
        Gloss(l,tip,.17f,.83f,c,m.Amplitude);
        if(m.Open>.81f)Discharge(l,q,q+n*.49f,.086f,m.Angle,.147f,c,m.Amplitude);
    }
}
