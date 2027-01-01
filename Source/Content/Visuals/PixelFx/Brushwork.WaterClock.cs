using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>刻漏、旧脚印、已消耗时间和实际回返的距离分别取样。不预判一次溯回会否成功。</summary>
internal static partial class Brushwork
{
    /// <summary>漏壶上下各有一只开口，倒置时余沙先贴侧壁，再归到下层。</summary>
    private static void Clepsydra(InkLines l,Vector2 q,float r,float turn,float fullness,
        in Pigment c,float a,bool back=false)
    {
        var x=Ray(turn)*r*.47f;var y=Vector2.Perpendicular(x)*1.47f;
        for(int j=-1;j<=1;j+=2)
        {
            var rim=q+y*j;
            l.Face(rim-x,q,rim+x,c.Mid,a*.51f,back);
            l.Line(rim-x,rim+x,.147f*r,c.Edge,a,back);
            l.Line(rim-x*.81f,rim+x*.81f,.089f*r,c.Lit,a,back);
            l.Line(rim-x,q,.08f,c.Fleck,a,back);
            l.Line(rim+x,q,.08f,c.Core,a*.79f,back);
            var sand=Vector2.Lerp(rim,q,j>0?fullness:1-fullness);
            l.Face(rim-x*.77f,rim+x*.77f,sand,Pigment.Bronze.Lit,a*.94f,back);
            // 滴漏进入另一只碗的方向由翻身后的身轴决定。
            var shaft=rim+x*j;
            l.Line(shaft,shaft-y*j*2,.079f,Pigment.Bronze.Mid,a,back);
        }
        l.Line(q,q-y*.66f,.079f,Pigment.Bronze.Core,a,back);
    }

    /// <summary>流沙缓刻。漏壶经过实走的每一截才撒出一粒金沙，长短由距离决定。</summary>
    internal static void HourTrail(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?0:p.Phase;
        Clepsydra(l,p.At,p.Scale*1.36f,-.29f+PI*Window(u,.07f,.86f),1-u,c,p.Working,p.Behind);
        if(p.Path==null)return;
        for(int i=1;i<=8;i++)
        {
            var v=p.Path.Behind(i*.49f*p.Scale,out float left);
            if(left>.03f)break;
            var q=InkPose.Project(v)+new Vector2(.13f*Sin(i*4.3f),-.081f*i);
            l.Part(v.y-p.Ground);
            l.Spot(q,.107f,Pigment.Bronze.Lit,p.Working*(1-.079f*i),p.Behind);
        }
    }

    /// <summary>疾时。三道指针自受术者肩上拨过，末端依次消散。</summary>
    internal static void BorrowedHours(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0)
        {
            Clepsydra(l,p.At+Vector2.up*.94f,.74f,p.Phase*.33f,.76f,c,p.Working);
            return;
        }
        var q=p.At+p.Section+Vector2.up*.94f;
        l.Part(p.Section.y);
        Arc(l,q,new(1.03f,0),new(0,.81f),.27f,4.81f,.114f,c,p.Working,false,true);
        for(int i=0;i<3;i++)
        {
            var d=Oval(1.46f-2*PI*Window(p.Phase,i*.12f,.71f+i*.12f),.81f);
            Needle(l,q+d*(1.13f-.19f*i),q,.097f,Pigment.Bronze,p.Working*(1-i*.13f));
        }
    }

    /// <summary>时停。真计时环内刻一支静止晷针，环缘按剩余时长逐格失光。</summary>
    internal static void NoonLock(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float left=p.ActionAge<0?1:1-p.Phase;
        var east=Vector2.right;
        for(int i=0;i<12;i++)
        {
            float theta=PI*i/6;
            var d=Ray(theta);
            var toe=p.At+d*(.873f*r);
            var v=Vector2.Perpendicular(d);
            var lit=i<12*left;
            var width=(i%3==0?.17f:.091f)*r*.53f;
            l.Part(toe.y-p.Ground);
            l.Face(toe-v*width,toe+v*width,toe-d*.24f,lit?c.Lit:c.Edge,a*.81f,true);
            if(lit&&i%3==0)
                Slab(l,toe,v*width,d*.087f,Vector2.up*.39f,Pigment.Bronze,a*.79f);
        }
        var axis=p.ActionAge<0?Turn(east,-p.Phase*4.71f):Vector2.up;
        Needle(l,p.At+axis*(r*.64f),p.At-axis*.27f,.14f,c,a,true);
        l.Picture(T.Sundial,p.At+Vector2.up*.29f,.93f,.017f,a,true);
    }

    /// <summary>旧足印只驻留到延迟届满，未移动和被打断都不会出现折返线。</summary>
    internal static void FootInTime(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-t*t;
        for(int j=-1;j<=1;j+=2)
        {
            var offset=p.Y*j*.17f+p.X*j*.19f;
            l.Spot(p.At+offset,.149f,c.Base,a,true,.69f);
            l.Line(p.At+offset,p.At+offset+p.X*.21f,.143f,c.Lit,a,true);
        }
        Arc(l,p.At,new(.61f,0),new(0,.39f),.38f,(1-t)*PI*2,.071f,c,a,true,true);
    }

    /// <summary>若真回返，亮痕从抵达前的旧脚点退向已确认的着陆点，途中受阻就停在那里。</summary>
    internal static void Rewound(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        if(p.Section.sqrMagnitude<.017f)return;
        var at=p.At+p.Section*(1-Window(t,0,.93f));
        l.Line(p.At,at,.13f,c.Base,1-t,true);
        int n=Clamp(CeilToInt(p.Section.magnitude*1.4f),1,7);
        for(int j=0;j<=n;j++)
        {
            float f=j/(float)n;
            var q=p.At+p.Section*f;
            float u=1-Window(t,.59f*(1-f),.81f+.19f*(1-f));
            l.Spot(q,.31f,c.Edge,u*.51f,true,.47f);
            l.Line(q,q+Vector2.up*(.43f+.71f*u),.149f,c.Lit,u*.61f,true);
        }
        Glint(l,at,.17f,t*PI,c,1-t);
    }

    /// <summary>溯回以流水代指时间。两岸符刻不动，河水倒着过桥。</summary>
    internal static void YesterdayFord(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var x=Turn(p.X,-.39f);var y=Vector2.Perpendicular(x);
        for(int j=-2;j<=2;j++)
        {
            var mid=p.At+y*(r*.29f*j);
            var d=x*r*Sqrt(1-.0841f*j*j);
            Torrent(l,mid+d,mid-d,y*(.11f*r*Sin(j+1)),.143f*r,p.Time,c,a*.54f,true);
            if(j%2==0)
            {
                l.Part(mid.y-p.Ground);
                l.Line(mid+y*.13f,mid-y*.13f,.107f,Pigment.Bronze.Core,a,true);
            }
        }
        var side=y*(.63f*r);
        if(Abs(side.x)<.26f*r)side.x=Sign(side.y)*.39f*r;
        for(int i=0;i<7;i++)
        {
            float v=(i-3)*.333f;
            var toe=p.At+side*v;
            l.Part(toe.y-p.Ground);
            Slab(l,toe,side*.159f,x*.13f*r,Vector2.up*(.39f-.21f*v*v),Pigment.Bronze,a*.79f);
        }
    }

    /// <summary>岁月长河由一只漏壶开起。上游分汊，倒流的水皆从在场的刻漏汇入同一条河。</summary>
    internal static void RiverOfYears(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var ranks=new RankLine(p,p.Seed);
        int n=ranks.Slots;
        var end=p.At+Vector2.up*(1.17f*r);
        for(int j=0;j<n;j++)
        {
            if(!ranks.Present(j))continue;
            float s=j-(n-1)*.5f;
            var q=end+new Vector2(s*1.19f,1.54f-.31f*Abs(s)+.13f*Sin(t*4+j))*r;
            if(n>=2)Torrent(l,q,end,new Vector2(.49f*Sin(t*3+j),-.56f)*r,.21f*r,t,c,a*.71f,true);
            if(p.Seed==3)
            {
                var bend=new Vector2(.63f,-.09f)*r;
                for(int k=0;k<3;k++)
                {
                    float beat=Repeat(t*1.21f+k/3f,1);
                    Drop(l,end,q,bend,beat,.17f*r,c,a);
                }
                Arc(l,end,Vector2.right*r*.61f,Vector2.up*r*.19f,-t*5,5.41f,.096f,c,a,true);
            }
            Clepsydra(l,q,.57f*r,.19f*s+PI*Window(p.Phase,.27f,.79f),1-p.Phase,c,a,true);
        }
        if(p.Seed==4)
        {
            Torrent(l,end-Vector2.right*r*2.49f,end+Vector2.right*r*2.49f,Vector2.up*.39f*r,.47f*r,t,c,a*.93f,true);
            for(int j=0;j<3;j++)
            {
                var q=end+Vector2.right*((Repeat(t*.47f+j*.31f,1)-.51f)*4*r);
                Carp(l,q+Vector2.up*.43f,Vector2.left,.61f*r,t*11+j,Pigment.Bronze,a,true);
            }
        }
    }
}
