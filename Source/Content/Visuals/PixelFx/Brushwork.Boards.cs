using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>形体按动作分件。只消费在场快照，不读取人物和地图。</summary>
internal static partial class Brushwork
{
    /// <summary>阵图和挡面从同一条法线取样。灰位不拦截，失位不显示。</summary>
    private readonly struct Rim(in InkPose p)
    {
        internal readonly int Total=Clamp((int)p.Section.x,3,16), Landed=(int)p.Extrusion.x, Broken=p.Contents&65535;
        internal readonly float R=p.Scale, D=p.Scale*p.Extrusion.y, A=p.Working, T=p.Phase;
        internal readonly Vector2 At=p.At;
        internal bool Live(int i) => i<Landed && (Broken&1<<i)==0;
        internal Vector2 Normal(int i) => PlacedArt.Radial(i,Total);
        internal Vector2 Foot(int i) => At+Normal(i)*D;
        internal Vector2 Bar(int i) => Vector2.Perpendicular(Normal(i))*(R*PlacedArt.HalfEdge);
        internal float Press(int i) => i==Landed-1?Sin(PI*Clamp01(T*2.3f)):0;
        internal float Size => Clamp(R*.157f,.39f,.82f);

        /// <summary>原有落区每拍以一道直线切进圆内。保留还没被前面各边切去的弦，勿将法力范围当作挡箭的实墙。</summary>
        internal bool Chord(int i,out Vector2 start,out Vector2 end)
        {
            var axis=Normal(i);
            var side=Vector2.Perpendicular(axis);
            var foot=Foot(i);
            float half=Sqrt(Max(0,R*R-D*D));
            float low=-half,high=half;
            for(int j=0;j<Min(Total,Landed);j++)
            {
                if(j==i||!Live(j))continue;
                var n=Normal(j);
                float travel=Vector2.Dot(side,n);
                if(Abs(travel)<.0001f)continue;
                float crossing=D*(1-Vector2.Dot(axis,n))/travel;
                if(travel>0)high=Min(high,crossing);
                else low=Max(low,crossing);
            }
            start=foot+side*low;
            end=foot+side*high;
            return high-low>.01f;
        }

        /// <summary>截面在地面只是一道细纹。受力时中间一亮，折断后从头到尾一并消失。</summary>
        internal void Track(InkLines l,int i,in Pigment colour)
        {
            if(!Live(i)||!Chord(i,out var start,out var end))return;
            float force=Press(i);
            l.Line(start,end,.113f+.086f*force,colour.Edge,.61f*A,true);
            l.Line(start,end,.071f,colour.Lit,(.57f+.41f*force)*A,true);
            if(l.Detail<.29f)return;
            var foot=Foot(i);
            for(int j=0;j<2;j++)
            {
                var outwards=j==0?start:end;
                var mark=Vector2.Lerp(foot,outwards,.13f+.74f*force);
                l.Line(mark,Vector2.Lerp(mark,outwards,.27f),.089f,colour.Core,A,true);
                l.Spot(outwards,.079f,colour.Fleck,.78f*A,true);
            }
        }

        /// <summary>仅已生效的棱画实线，断口留空。</summary>
        internal void Edge(InkLines l,int i,string tone)
        {
            var q=Foot(i);var h=Bar(i);
            l.Line(q-h,q+h,.18f,"#251930",A,true);
            l.Line(q-h,q+h,.082f,tone,A,true);
        }
    }

    /// <summary>拈子离手。每次坠落只有一个十字，已落的子留在受力位置。</summary>
    internal static void Point(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int i=0;i<=b.Landed && i<b.Total;i++)
        {
            bool set=b.Live(i);
            if(!set && i!=b.Landed)continue;
            var x=b.Foot(i);
            var y=b.Bar(i);
            l.Part(x.y-b.At.y);
            float r=b.Size*(b.Total>=8?1.36f:1),hit=b.Press(i);
            if(set)b.Edge(l,i,c.Lit);
            else
            {
                l.Line(x-y,x+y,.08f,c.Core,b.A*.8f,true);
                var n=b.Normal(i)*r*1.65f;
                l.Line(x-n,x+n,.08f,c.Core,b.A*.8f,true);
            }
            float fall=set?0:1-b.T*b.T;
            float height=fall*r*(p.Tension<0?1.65f:p.Tension>0?4.9f:3.6f);
            float wide=r*(1+.98f*fall+.36f*hit);
            l.Spot(x,r*(.99f-.46f*fall),c.Edge,b.A*.7f,true,.6f);
            Jade(l,x+Vector2.up*height-y*(fall*.42f),wide,i%2==1,fall*PI,b.A);
            if(hit>0)Fracture(l,x,r,Min(1,b.T*2.3f),c,b.A,i);
        }
    }

    /// <summary>外侧黑子轮流逼近，实线钳口只在触地后扣紧。</summary>
    internal static void Pincer(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int i=0;i<b.Total;i++)
        {
            var x=b.Foot(i);var n=b.Normal(i);var h=b.Bar(i);
            l.Part(x.y-b.At.y);
            if((b.Broken&1<<i)!=0)continue;
            float s=Clamp01(i-b.Landed+1-b.T);
            if(b.Live(i))
            {
                b.Edge(l,i,"#ea9f42");
                for(int j=-1;j<=1;j+=2)
                {
                    var q=x+h*j;
                    var tip=q-n*b.Size*(.72f+.42f*b.Press(i));
                    l.Face(x,q,tip,"#302034",b.A*.87f,true);
                    l.Line(q,tip,.1f,c.Lit,b.A,true);
                }
            }
            var toe=x+n*(s*s*b.R*.58f);
            l.Spot(toe,b.Size,c.Edge,b.A*.54f,true,.43f);
            Jade(l,toe+Vector2.up*(s*.58f),b.Size,false,s*.94f,b.A*(1-s*.72f));
        }
    }

    /// <summary>双子对挤。裂隙随争力收紧，拔掉的实子另由被夺方送出。</summary>
    internal static void Contest(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        float t=b.Landed==0?b.T:1;
        var centre=b.At+Vector2.up*.49f;
        for(int j=-1;j<=1;j+=2)
        {
            var drift=new Vector2(j,.42f*j);
            var q=centre+drift*b.Size*(2.85f-1.6f*t+.13f*Sin(p.Time*23));
            Jade(l,q,b.Size*1.48f,j==1,j*.74f,b.A);
            var a=q-.58f*b.Size*drift;
            l.Line(a,a+Vector2.up*.35f,.09f,j==1?c.Edge:c.Core,t*b.A);
        }
        var point=centre+Vector2.up*.52f;
        for(int i=1;i<=5;i++)
        {
            var next=centre+new Vector2((i%2-.5f)*.27f,.52f-.2f*i);
            l.Line(point,next,.1f,c.Lit,b.A*t);
            point=next;
        }
        for(int i=0;i<b.Landed&&i<b.Total;i++)
            if(b.Live(i))b.Edge(l,i,i%2==0?c.Lit:c.Core);
    }

    /// <summary>四方锁定时天元才触地。未成局始终留出中心空位。</summary>
    internal static void Keystone(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        bool closed=b.Landed==b.Total&&b.Broken==0;
        for(int i=0;i<b.Total;i++)
        {
            if((b.Broken&1<<i)!=0)continue;
            var q=b.Foot(i);
            float f=b.Live(i)?1:i==b.Landed?b.T*.7f:.21f;
            l.Part(q.y-b.At.y);
            if(b.Live(i))
            {
                b.Edge(l,i,c.Core);
                var n=b.Normal(i);
                l.Line(q,b.At+n*b.Size*(closed?0:.91f),.12f,c.Lit,b.A,true);
                l.Spot(Vector2.Lerp(q,b.At,b.T*.78f),.13f,c.Core,b.A,true);
            }
            Jade(l,q,b.Size*.87f,true,1-f,b.A*f);
        }
        l.Part(0);
        float drop=closed?0:b.Landed==b.Total-1?1-Pow(b.T,3):1;
        var u=b.At+Vector2.up*(b.Size*(3.3f*drop+.09f));
        l.Spot(b.At,b.Size*(closed?1.84f:.91f),c.Edge,b.A*.62f,true,.61f);
        Jade(l,u,b.Size*(1.66f+.28f*drop),false,.54f*drop,b.A);
        if(closed)Fracture(l,b.At,b.Size*2.2f,b.T,c,b.A);
        else l.Line(u,b.At,.07f,c.Lit,b.A*.52f,true);
    }

    /// <summary>唯一整盘。每片栅面以实际挡面为铰链，由平摊翻成立壁。</summary>
    internal static void Trellis(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        float side=b.D*.703f;
        for(int i=-3;i<=3;i++)
        {
            var d=side*i/3;
            l.Line(b.At+new Vector2(d,-side),b.At+new Vector2(d,side),.074f,c.Core,.55f*b.A,true);
            l.Line(b.At+new Vector2(-side,d),b.At+new Vector2(side,d),.074f,c.Core,.55f*b.A,true);
        }
        for(int i=0;i<b.Total;i++)
        {
            if((b.Broken&1<<i)!=0 || i>b.Landed)continue;
            bool set=b.Live(i);
            float t=set?1:b.T,angle=1.57f*t;
            var q=b.Foot(i);var h=b.Bar(i);var n=b.Normal(i);
            var dy=(Vector2.up*Sin(angle)-n*Cos(angle))*1.12f;
            float a=b.A*(set?1:.48f);
            l.Part(q.y-b.At.y);
            Plane(l,q-h,q+h,dy,"#193248",a*.54f);
            for(int j=-2;j<=2;j++)
            {
                var x=q+h*(j*.5f);
                l.Line(x,x+dy,.09f,c.Lit,a);
            }
            for(int j=0;j<=2;j++)
                l.Line(q-h+dy*(j*.5f),q+h+dy*(j*.5f),.083f,c.Core,a);
            Jade(l,q+dy,b.Size*.82f,i%2!=0,1-t,a);
        }
    }

    /// <summary>玉子沿实高逐枚叠起。上下各留半枚厚度，受击时只让命中列错开。</summary>
    private static void StackStones(InkLines l,Vector2 q,Vector2 across,float h,float r,
        float press,float time,bool white,float alpha)
    {
        int count=Clamp(CeilToInt(h/(r*.91f)),1,l.Detail>.21f?7:4);
        var shift=across*(press*r*.67f);
        var head=q+Vector2.up*h+shift;
        string shade=white?"#968691":"#2a233c",light=white?"#d7c9bd":"#584968";
        if(h>r*.41f)
        {
            l.Line(q,head,1.62f*r,"#191324",alpha);
            l.Line(q,head,1.41f*r,shade,alpha);
            var face=Vector2.left*(.42f*r);
            l.Line(q+face,head+face,.28f*r,light,alpha);
        }
        for(int j=0;j<count;j++)
        {
            float u=(j+.67f)/count;
            var lifter=Vector2.up*h*u+shift*(u*u);
            var at=q+lifter-Vector2.up*Min(r*.18f,h*.12f);
            float pitch=(j+1==count?.51f:.94f)-.36f*press+Sin(time*4+j)*.057f;
            Jade(l,at,r*(j+1==count?1:.94f),white,pitch,alpha);
        }
    }

    /// <summary>断路以黑白两列封住整条挡面。落脚从中央向两旁起势，穿过来的冲击沿原命中点散出碎玉。</summary>
    internal static void Palisade(InkLines l,in InkPose p,in Pigment c)
    {
        float w=p.X.magnitude,h=p.Y.magnitude;
        if(w<.03f||h<.02f)return;
        int n=Clamp(RoundToInt(w*1.14f),3,11);
        var across=Vector2.Perpendicular(p.X.normalized);
        float fade=p.ActionAge<0?1:1-Window(p.Phase,0,.97f);
        for(int i=0;i<n;i++)
        {
            float f=(i+.5f)*2/n-1;
            var q=p.At+p.X*f;
            float r=w/n*1.07f;
            float rise=Clamp01(h/(r*1.61f)-.39f*Abs(f));
            float opacity=rise*fade;
            if(opacity<.01f)continue;
            l.Part(q.y-p.At.y);
            var start=q+across*((1-rise)*r);
            Shade(l,q,r,opacity);
            float load=p.Working*Clamp01(1-(p.X*f-p.Section).magnitude/Max(.1f,r*1.55f));
            float reach=h*(.31f+.69f*fade);
            StackStones(l,start,across,reach,r,load,p.Time+i*.36f,(i&1)!=0,opacity);
            if(load>0)Fracture(l,q+Vector2.up*(reach*.63f),r,1-load,c,load);
            if(i!=0)l.Line(q,q-p.X*(2f/n),.12f,c.Lit,opacity,true);
        }
    }
}
