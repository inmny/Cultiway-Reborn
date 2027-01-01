using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>养蜂的工虫、蜂巢、访花和迁群与寄生蛊分开。蜂翼分层，蜂腹留有手绘节纹。</summary>
internal static partial class Brushwork
{
    /// <summary>工蜂的腹节与鞘翅分开。左右翅根高低差随转弯方向改变；远处只留翅缘与琥珀腹纹。</summary>
    private static void Bee(InkLines l,Vector2 at,Vector2 x,float r,float t,float bank,float a,bool back=false)
    {
        if(r<.05f)return;
        var y=Vector2.Perpendicular(x);
        for(int side=-1;side<=1;side+=2)
        {
            float u=.61f+.28f*Sin(31*t+side*.19f);
            var root=at+y*r*side*.17f;
            var tip=root+y*r*(side*(u+.14f)+bank*.23f)-x*r*.36f+Vector2.up*r*.17f;
            var joint=Vector2.Lerp(root,tip,.64f);
            l.Face(root,joint+x*r*.36f,tip,"#c7edf3",.89f*a,back);
            l.Face(root,joint-x*r*.24f,tip,"#6998b1",.86f*a,back);
            if(l.Detail>.41f)l.Line(joint,tip,.068f,"#fffef0",a,back);
        }
        l.Picture(T.WingCase,at-x*r*.1f,r,Atan2(x.y,x.x),a,back);
        l.Spot(at+x*r*.43f,.29f*r,"#33253d",a,back,.81f);
        if(l.Detail>.27f)l.Spot(at+x*r*.54f+Vector2.up*.077f*r,.113f*r,"#c4f277",a,back);
    }

    /// <summary>巢室以六边薄蜡围口。中心深下去，开口只从上沿掀起。</summary>
    private static void Comb(InkLines l,Vector2 q,float r,float closed,in Pigment c,float a,bool back=false)
    {
        var down=Vector2.down*(.26f*r);
        for(int j=0;j<6;j++)
        {
            var v=Oval(j*1.047f+.52f,.73f)*r;
            var edge=Oval((j+1)*1.047f+.52f,.73f)*r;
            if(j>=2)Plane(l,q+v,q+edge,down,c.Edge,a,back);
            l.Face(q,q+v,q+edge,j<3?c.Base:c.Mid,a,back);
            l.Line(q+v,q+edge,.091f,j>2?c.Core:c.Lit,a,back);
        }
        if(closed>0)Gloss(l,q,r*.61f*closed,.81f,c,a,back);
    }

    /// <summary>引虫漂着一滴蜜，工蜂从不同高度靠近，再尝试回绕。</summary>
    internal static void Forager(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        Trail(l,p,r*2.66f,.147f*r,c,a,.27f);
        Gloss(l,p.At,.46f*r,.86f,c,a,p.Behind);
        for(int j=0;j<3;j++)
        {
            float f=j*2.094f+7*t;
            var offset=Oval(f,.69f)*r*(.97f+.23f*Sin(t*11+j));
            var d=Ray(f+1.57f);
            l.Part(offset.y);
            Bee(l,p.At+offset,d,.69f*r,t+j,Sin(f),a,p.Behind);
        }
    }

    /// <summary>同类花株之间只带去一粒真花粉。取粉后飞行，落蕊时再展开花冠。</summary>
    internal static void VisitBud(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        if(t<=0){Bee(l,p.At+Vector2.up*1.13f,p.X,.58f,p.Time,.1f,a);return;}
        var from=p.At+Vector2.up*.89f;var to=from+p.Section;
        float u=Window(t,.11f,.79f);
        var q=Vector2.Lerp(from,to,u)+Vector2.up*Sin(u*PI)+p.Y*(.31f*Sin(2*PI*u));
        Blossom(l,from,.47f,1-u*.39f,p.Time,a);
        l.Part(p.Section.y);
        Blossom(l,to,.54f,.39f+.61f*u,p.Time,a);
        l.Part(p.Section.y*u);
        Bee(l,q,p.X,.69f,p.Time,Cos(u*PI),a);
        Gloss(l,q-Vector2.up*.16f,.139f,.94f,c,a);
    }

    /// <summary>探路虫独飞，触角向两侧轮流偏转，眼光只沿实际探过的地方留下。</summary>
    internal static void DartingBee(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,r*4.23f,.087f,c,a,.19f);
        Bee(l,p.At,p.X,r*1.51f,p.Time,.16f,a,p.Behind);
        for(int i=-1;i<=1;i+=2)
        {
            var nose=p.At+p.X*r*.61f;
            var tip=nose+Turn(p.X,i*.67f+.27f*Sin(12*p.Time))*r*.93f;
            l.Line(nose,tip,.076f,c.Edge,a,p.Behind);
            Glint(l,tip,r*.21f,.53f,c,a,p.Behind);
        }
    }

    /// <summary>虫幕分层悬停，只有受击那束虫群先让开再聚合。</summary>
    internal static void VeilingWings(InkLines l,in InkPose p,in Pigment c)
    {
        float a=Clamp01(p.Y.magnitude*2);
        if(a<.01f)return;
        int n=l.Detail>.43f?17:9;
        for(int j=0;j<n;j++)
        {
            float u=Repeat(j*.618f+p.Time*.371f,1);
            float angle=j*2.41f+3*p.Time;
            var d=p.X*(.91f*Sin(angle))+p.Y*(.47f+.41f*Cos(angle+.87f*j));
            var impact=d-p.Section;
            float burst=p.Working*Clamp01(1-impact.magnitude*.69f);
            var toe=p.At+p.X*(.91f*Sin(angle));
            l.Part(toe.y-p.Ground);
            var q=p.At+d+impact.normalized*.51f*burst;
            Bee(l,q,Ray(angle+1.57f),.27f+.14f*u,p.Time+j,Sin(angle),a);
            if(j%3==0)l.Spot(toe,.14f,c.Edge,a*.39f,true,.53f);
        }
    }

    /// <summary>巢盖裂开后只向真正的新生幼虫留一道蜜线，不画一窝假幼虫。</summary>
    internal static void HatchComb(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var hive=p.At+Vector2.up*.61f;
        Comb(l,hive,.84f,1-Window(t,.09f,.61f),c,a);
        if(t<=0)return;
        var baby=p.At+p.Section;
        Drop(l,hive,baby,Vector2.up*.79f,Window(t,.26f,.91f),.18f,c,a);
        l.Part(p.Section.y);
        Arc(l,baby,Vector2.right*.46f,Vector2.up*.28f,1.71f,t*5.27f,.093f,c,a,true);
    }

    /// <summary>裂蛹时壳片短退，虫翼再展。回血与净厄只出现在实际获益的亲虫一侧。</summary>
    internal static void CastShell(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,.07f,.59f),a=p.Working,r=p.Scale;
        Trail(l,p,1.71f*r,.11f*r,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Y*j*(.23f+.69f*t)-p.X*t*r;
            Spine(l,q+p.X*.73f*r,q-p.X*.87f*r,p.Y*.31f*j,.24f*r,Pigment.Rock,a*(1-t),p.Behind,.41f);
        }
        Bee(l,p.At,p.X,r*1.43f*t,p.Time,.33f,a,p.Behind);
    }

    /// <summary>迁群只留气味标记，转场由真实虫体承担。</summary>
    internal static void ScentRoute(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        if(p.ActionAge<0){Comb(l,p.At,.47f,.63f,c,a,true);return;}
        for(int i=0;i<8;i++)
        {
            float u=Clamp01(1.69f*p.Phase-.086f*i);
            var at=p.At+p.Section*u+p.Y*(.14f*Sin(3*i+6*u));
            l.Spot(at,.099f,c.Lit,a,true);
            if(i==0)Comb(l,at,.39f,.47f,c,a,true);
        }
    }

    /// <summary>绕巢的八字舞分高低过身，巢房压在中心，工蜂各走各的回路。</summary>
    internal static void DancingCloud(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        int n=l.Detail>.5f?13:7;
        Comb(l,p.At,r*.31f,.74f,c,a,true);
        for(int i=0;i<n;i++)
        {
            float u=p.Time*(2.73f+.21f*(i%3))+i*2.41f;
            var x=Ray((i%3)*1.04f);var y=Vector2.Perpendicular(x);
            var d=(x*Sin(u)+y*(.49f*Sin(2*u)))*r*.84f;
            var path=(x*Cos(u)+y*Cos(2*u)).normalized;
            l.Part(d.y);
            Bee(l,p.At+d+Vector2.up*(.71f+.37f*Cos(u*3)),path,.41f,p.Time+i,Sin(u),a);
        }
    }

    /// <summary>从一滴蜜到悬在云端的金巢。房口层层打开，飞出的每束仍由本场的阵列承担。</summary>
    internal static void GoldenComb(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*r*1.93f;
        l.Part(1);
        int n=p.Seed==1?1:p.Seed==2?3:7;
        for(int j=0;j<n;j++)
        {
            var d=j==0?Vector2.zero:Oval(j*1.047f,.73f)*r*1.14f;
            l.Part(.91f+d.y);
            Comb(l,q+d,.67f*r,.51f+.43f*Sin(j+4*p.Time),c,a);
        }
        if(p.Seed==4)
            for(int j=-1;j<=1;j+=2)
            {
                var side=new Vector2(j*1.33f,.33f)*r;
                for(int i=0;i<3;i++)
                    Fold(l,q+side*.71f,q+side+new Vector2(j*1.31f,.71f*Sin(11*p.Time)-i*.41f)*r,
                        Vector2.up*.31f*r,Sin(7*p.Time),Pigment.Glass,a);
            }
    }

    internal static void StartledWings(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+new Vector2(j*p.Phase,.46f+p.Phase);
            Bee(l,q,Ray(j>0?.69f:2.37f),.41f,p.Time+j,j,1-p.Phase);
        }
    }
}
