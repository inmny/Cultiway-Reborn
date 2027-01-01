using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>地脉、阵脚、楔和旗角分开绘制。困阵和杀阵按真实的逐边扣合与破损状态出图。</summary>
internal static partial class Brushwork
{
    /// <summary>入地的旗针沿飞行方向牵起土线，旗角滞后，地形的接缝留下墨痕。</summary>
    internal static void BuriedPennon(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,4.69f*r,.15f*r,c,a,.21f);
        var pin=p.At+p.X*.87f*r;
        var top=p.At-p.X*.67f*r+Vector2.up*r*.87f;
        l.Line(pin,top,.13f,c.Edge,a,p.Behind);
        Facet(l,p.At,pin,p.Y*.21f,Pigment.Bronze,a,p.Behind);
        Drape(l,top,-p.X*1.29f*r,(pin-top)*.43f,.23f*r,p.Time,c,a,3,p.Behind);
        l.Line(pin,new Vector2(pin.x,p.Ground),.086f,c.Fleck,a,true);
    }

    /// <summary>布旗、回灌与竣工共用一次工作回执，布成的阵脚仍由真实装置负责。</summary>
    internal static void PitchStandard(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var toe=p.At+p.X*.73f;
        bool done=(p.Contents&(int)PracticeStep.Delivered)!=0;
        if(done||t==0)
            Pennon(l,toe+Vector2.up*(1-Window(t,0,.43f)),1.14f,.63f*(1-Window(t,.11f,.53f)),p.Time,c,a);
        else
        {
            Slab(l,toe,new(.49f,.16f),new(-.17f,.29f),Vector2.up*.24f,c,a);
            Drop(l,p.At+Vector2.up*.71f,toe+Vector2.up*.31f,Vector2.up*.51f,t,.19f,Pigment.Jade,a);
        }
    }

    /// <summary>原阵眼松开、新阵眼落下。只牵动两处之间的地脉，旧旗距、空位与磨损由实阵显示。</summary>
    internal static void MoveCentre(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,.03f,.87f),a=p.Working;
        if(p.ActionAge<0){Knot(l,p.At+Vector2.up*.74f,.46f,p.Phase,c,a);return;}
        var q=p.At+p.Section*t;
        Arc(l,p.At,Vector2.right*.71f,Vector2.up*.51f,PI*t,6.19f*(1-t),.137f,c,a,true);
        Arc(l,p.At+p.Section,Vector2.right*.71f,Vector2.up*.51f,PI*t,6.19f*t,.137f,c,a,true);
        Strand(l,p.At,q,p.Y*.31f,.096f,p.Time,.117f,c.Lit,a,true);
        l.Part(q.y-p.Ground);
        var centre=q+Vector2.up*(.31f+.71f*Sin(PI*t));
        Slab(l,centre,p.X*.48f,p.Y*.43f,Vector2.up*.34f,Pigment.Bronze,a);
        Pennon(l,centre,.81f,Sin(t*PI)*.49f,p.Time,c,a);
    }

    /// <summary>困阵的四边分别落闩。某处旗脚已断，连到这面的绳结也不能补画。</summary>
    internal static void ClosedRanks(InkLines l,in InkPose p,in Pigment c)
    {
        var rim=new Rim(p);
        for(int i=0;i<rim.Total;i++)
        {
            if(!rim.Live(i))continue;
            var foot=rim.Foot(i);var bar=rim.Bar(i);
            rim.Edge(l,i,c.Lit);
            l.Part(foot.y-p.Ground);
            for(int j=-1;j<=1;j+=2)
            {
                var end=foot+bar*j;
                l.Line(end,end+Vector2.up*.71f,.137f,c.Edge,rim.A);
                Strand(l,foot+Vector2.up*.84f,end+Vector2.up*.56f,Vector2.down*.23f,
                    .061f,p.Time,.121f,c.Lit,rim.A);
            }
            Pennon(l,foot,.93f,.19f*rim.Press(i),p.Time+i,c,rim.A);
            Knot(l,foot+Vector2.up*.66f,.27f,.71f,c,rim.A);
        }
        if(rim.Landed==0)Knot(l,p.At+Vector2.up*.43f,.41f,p.Phase,c,p.Working);
    }

    /// <summary>护阵是面向来势的一堵栏架，护符落在栏的正面，受力后在真实击点拱起。</summary>
    internal static void Rampart(InkLines l,in InkPose p,in Pigment c)
    {
        float h=p.Y.magnitude,a=Clamp01(h*2);
        if(h<.02f)return;
        var x=p.X/4;
        var n=Vector2.Perpendicular(x.normalized);
        for(int i=-4;i<=4;i++)
        {
            var q=p.At+x*i;
            float dent=p.Working*Clamp01(1-Abs(Vector2.Dot(q-p.At-p.Section,x.normalized)));
            var top=q+p.Y*(i%2==0?1:.79f)-n*(.27f*dent);
            l.Part(q.y-p.Ground);
            l.Line(q,top,.17f,c.Edge,a);
            l.Line(q+x*.06f,top+x*.06f,.069f,c.Core,a);
            Facet(l,top-p.Y*.16f,top+p.Y*.13f,x*.26f,c,a);
            if(i==4)continue;
            Plane(l,q,q+x,top-q,c.Base,.31f*a);
            var mid=Vector2.Lerp(q,top,.51f);
            l.Line(mid,mid+x,.17f,c.Mid,a);
            if(i%2==0)Knot(l,mid,.24f,dent,c,a);
        }
    }

    /// <summary>破阵楔从砧侧射出，横过真刃路的棱。楔入与折断分别等命中和破阵回执。</summary>
    internal static void StakeHammer(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.43f;
        Mallet(l,q+Vector2.up*.89f,q+p.X*.43f+Vector2.up*(1-Window(t,.16f,.43f)),.91f,Pigment.Bronze,a);
        if(p.Section.sqrMagnitude<.001f)return;
        var end=q+p.Section;
        l.Line(q,end,.12f,c.Base,a,true);
        for(int j=0;j<4;j++)
        {
            float f=Clamp01(t*2.19f-j*.21f);
            var toe=q+p.Section*f;
            l.Part(toe.y-q.y);
            Facet(l,toe-p.X*.77f,toe+p.X*.29f,p.Y*.29f,c,a*(1-.19f*j),false,.23f);
        }
    }

    /// <summary>返旗外翻时带出朝内的长尾，阵眼的转向另取真实反转结果。</summary>
    internal static void TurningStandard(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,r*2.9f,.21f*r,c,a,.29f);
        var d=Turn(p.X,p.Time*7.3f)*r;
        var y=Vector2.Perpendicular(d);
        var head=p.At+y;
        l.Line(head,p.At-y,.119f,c.Edge,a,p.Behind);
        Drape(l,head,d*1.26f,-y*1.13f,.41f*r,p.Time,c,a,2,p.Behind);
        Arc(l,p.At,d*.77f,y*.84f,.31f,-4.76f,.11f,Pigment.Bronze,a,p.Behind,true);
    }

    /// <summary>杀阵的红旛挂倒刃，刀锋只伸到仍在场的阵边。</summary>
    internal static void ExecutingFlags(InkLines l,in InkPose p,in Pigment c)
    {
        var rim=new Rim(p);
        for(int i=0;i<rim.Total;i++)
        {
            if(!rim.Live(i))continue;
            var toe=rim.Foot(i);var cross=rim.Bar(i);
            rim.Edge(l,i,c.Mid);
            Pennon(l,toe,1.19f,.11f*Sin(4*p.Time+i),p.Time+i,c,rim.A);
            for(int j=-1;j<=1;j+=2)
            {
                var at=toe+cross*j*.67f;
                l.Part(at.y-p.Ground);
                Dao(l,at+Vector2.up*(1.31f-.37f*rim.T),at,.14f,j*.74f,rim.A,Pigment.Steel);
                Strand(l,toe+Vector2.up*1.51f,at+Vector2.up,Vector2.down*.24f,.033f,p.Time,.094f,c.Lit,rim.A);
            }
        }
        if(rim.Landed==0)Facet(l,p.At,p.At+Vector2.up*1.31f,Vector2.right*.36f,c,p.Working);
    }

    /// <summary>周天阵台从压地的八卦方位起势，七星轴托起旋转的上盘。</summary>
    internal static void PolarPavilion(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        int n=p.Seed==1?2:p.Seed==2?4:8;
        var mid=p.At+Vector2.up*(2.14f*r);
        for(int i=0;i<n;i++)
        {
            float angle=i*PI*2/n+p.Time*.51f;
            var d=Oval(angle,.48f)*r*1.86f;
            l.Part(d.y);
            var edge=mid+d;
            l.Line(edge,edge+Oval(angle+1.57f)*r*.61f,.129f,c.Lit,a);
            if(p.Seed==4)
                Strand(l,p.At+d,edge,Oval(angle+1.57f)*.19f,.027f,p.Time,.097f,c.Base,a*.76f);
            Jade(l,edge,.139f*r,i%2==0,.37f,a);
        }
        if(p.Seed>=3)RingGear(l,mid,.67f*r,.61f,-p.Time*2,Pigment.Bronze,a);
    }

    internal static void SnappedEdge(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int i=-1;i<=1;i+=2)
        {
            var q=p.At+p.Y*(t*i*.83f);
            Strand(l,q,q+p.Y*(i*.81f),Vector2.up*Sin(t*PI)*.47f,.05f,p.Time,.17f,c.Lit,1-t);
            Facet(l,q,q+p.X*.43f,p.Y*.137f,c,1-t);
        }
    }

    internal static void FlagTurns(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.37f;
        var x=Oval(-p.Phase*4.91f);
        Arc(l,q,Vector2.right*.91f,Vector2.up*.61f,0,-p.Phase*5.36f,.139f,c,1-p.Phase);
        Facet(l,q+x*.67f,q+x,Vector2.Perpendicular(x)*.29f,c,1-p.Phase);
    }
}
