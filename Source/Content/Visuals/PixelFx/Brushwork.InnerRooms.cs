using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>耳语、魇影、心锁和醒梦服从真实的声锋、锁定对象与受领者。</summary>
internal static partial class Brushwork
{
    /// <summary>受风的耳壳有外缘和向内卷的小骨，朝向独立于世界的上下。</summary>
    private static void EarShell(InkLines l,Vector2 q,Vector2 side,float r,float turn,
        in Pigment c,float a,bool rear=false)
    {
        var d=Turn(side,turn*.37f)*r;
        var up=Vector2.Perpendicular(d);
        Arc(l,q,d,up*.79f,-1.17f,4.96f,.137f*r+.047f,c,a,rear,true);
        Arc(l,q,d*.56f,up*.39f,1.73f,4.61f,.107f*r+.057f,c,a,rear,true);
        l.Spot(q+d*.37f,r*.19f,c.Fleck,a,rear);
    }

    /// <summary>从盲侧收来的耳语在实际波锋摺出起伏的声纹。</summary>
    internal static void CloseWhisper(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float r=p.Scale*(1-BeatShape.Wave(t,(p.Contents&4)!=0)),half=Acos(Clamp(p.Section.x,-1,1));
        var q=p.At+Vector2.up*1.11f;
        if(p.ActionAge<0)
        {
            EarShell(l,q,Vector2.right,.49f,p.Phase,c,a);return;
        }
        int n=l.Detail>.31f?22:11;
        bool wide=(p.Contents&1)!=0;
        for(int j=0;j<n;j++)
        {
            float u=(j+.5f)/n;
            var d=Turn(p.X,half*(2*u-1));
            var side=Vector2.Perpendicular(d);
            float strength=.19f+.37f*Abs(Sin(7*t+j*1.73f));
            var m=q+d*r;
            l.Part(r*d.y);
            var height=Vector2.up*strength;
            l.Line(m-height,m+height,.081f,c.Mid,a);
            l.Line(m-height*.41f,m+height*.41f,.083f,c.Core,a);
            l.Spot(m-height,.09f,c.Fleck,a);
            if(j%(wide?4:7)==1)EarShell(l,m,side,wide?.47f:.29f,t*6+j,c,a);
        }
    }

    /// <summary>低语贴到受术者耳畔才有余音。</summary>
    internal static void EchoShell(InkLines l,in InkPose p,in Pigment c) =>
        EarShell(l,p.At+Vector2.up*1.16f-p.X*.43f,Vector2.right,.31f+.11f*p.Phase,p.Phase,c,1-p.Phase);

    /// <summary>视线落下以后，摆锤以固定悬点往复。摆幅变小时透镜露出瞳心。</summary>
    internal static void PendulumGaze(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var pivot=p.At+Vector2.up*2.11f+p.X*.47f;
        float turn=.93f*Cos(13*t+.27f)*(1-.73f*t);
        var q=pivot+Turn(Vector2.down,turn)*1.29f;
        l.Line(pivot,q,.093f,c.Core,a);
        Lens(l,q,Turn(Vector2.right,turn)*.43f,.21f,p.Time*7,c,a);
        Pupil(l,q,Vector2.right,.34f,t,.43f*Sin(8*t),c,a);
        if(p.Section.sqrMagnitude>.01f)
        {
            var end=p.At+p.Section+Vector2.up*1.11f;
            Channel(l,q,end,t,.23f,c,a*.81f);
        }
    }

    /// <summary>噩梦沿地面向外掀起。没有到达的地方看不见退避的影子。</summary>
    internal static void Haunting(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0),half=Acos(Clamp(p.Section.x,-1,1));
        if(r<.81f)
        {
            Mask(l,p.At+Vector2.up*1.56f,.91f,.37f*t,.19f,c,a);return;
        }
        int n=half>2?11:5;
        for(int j=0;j<n;j++)
        {
            float s=(j+.5f)/n;
            var d=Turn(p.X,half*(s*2-1));
            var foot=p.At+d*r;
            var head=foot+Vector2.up*(.91f+.37f*Sin(11*t+j*3.71f));
            l.Part(foot.y-p.At.y);
            var w=Vector2.Perpendicular(d)*.43f;
            l.Face(foot-d*Min(1.23f,r),head-w,head+w,c.Edge,a*.57f);
            Mask(l,head,.57f,d.x*.31f,.1f*Sin(11*t+j),c,a);
            if(l.Detail>.37f)for(int k=-1;k<=1;k+=2)
                Horn(l,head+w*k,head+w*1.47f*k+Vector2.up*.61f,Vector2.right*.16f*k,.13f,c,a);
        }
    }

    /// <summary>两片蝶翼夹着梦眼合拢，现有的魅惑通路独立处理目标和控制权。</summary>
    internal static void DreamHalf(InkLines l,in InkPose p,in Pigment c)
    {
        var h=p.At+Vector2.up*1.73f;
        Moth(l,h,Vector2.up,.91f,p.Time,c,p.Working);
        Pupil(l,h,Vector2.right,.49f,1-.79f*p.Phase,p.X.x,c,p.Working);
    }

    /// <summary>双井同气相通，流线宽度取实得魔力，接收失败不画整条线。</summary>
    internal static void TwoWells(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*1.26f;
        Lens(l,q,Vector2.right*.47f,.09f,p.Time*4,c,a);
        if(p.ActionAge<0)return;
        var end=q+p.Section;
        float w=Clamp01(p.Extrusion.x/16);
        Torrent(l,q,end,Vector2.up*.67f,.09f+.21f*w,t,c,a);
        l.Part(p.Section.y);
        Lens(l,end,Vector2.right*(.31f+.39f*w),.21f,-p.Time*4,c,a);
    }

    /// <summary>双闩朝心口扣紧，锁芯出现在实际承力端。</summary>
    internal static void InnerLatch(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*1.06f;
        float a=p.Working,t=p.Phase;
        if(p.Section.sqrMagnitude<.01f)
        {
            Padlock(l,q,.57f,1,c,a);return;
        }
        var end=q+p.Section;
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.Y*j*.21f;
            var slide=d*(1-Window(t,.29f,.67f))*2;
            var bolt=end+slide;
            l.Line(q+d,bolt,.091f,c.Lit,a*.83f);
            l.Line(bolt,bolt-p.X*.61f,.137f,c.Core,a);
        }
        Padlock(l,end,.81f,1-Window(t,.31f,.71f),c,a);
    }

    /// <summary>醒梦撩去两片覆眼黑纱，醒者本身由清除状态的回执指定。</summary>
    internal static void UnveilDream(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var q=p.At+(p.ActionAge<0?Vector2.zero:p.Section)+Vector2.up*1.31f;
        Pupil(l,q,Vector2.right,.53f,t,.31f*Sin(t*7),c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var toe=q+Vector2.right*j*.89f*t;
            Fold(l,toe-Vector2.up*.31f,toe+Vector2.up*(.57f+.37f*t),Vector2.right*(.31f*j),t,c,a*(1-t));
        }
    }

    /// <summary>众目次第张开。失去支撑的梦眼不再转动，也不连线。</summary>
    internal static void DreamAuditorium(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        if(b.Landed==0)Pupil(l,b.At+Vector2.up*1.31f,Vector2.right,.81f,p.Phase,0,c,b.A);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i);var side=b.Bar(i);
            var eye=q+Vector2.up*(.91f+.31f*Sin(6*p.Time+i));
            b.Edge(l,i,c.Mid);
            l.Part(q.y-b.At.y);
            for(int j=-1;j<=1;j+=2)
                Spine(l,q+side*.47f*j,eye+Vector2.right*.31f*j,side*.13f*j,.11f,c,b.A);
            float blink=i==b.Landed-1?Window(b.T,.01f,.47f):.83f+.17f*Sin(9*p.Time+i);
            Pupil(l,eye,Vector2.right,b.Size*1.16f,blink,-b.Normal(i).x,c,b.A);
            int next=(i+1)%b.Total;
            if(b.Live(next))l.Line(q,b.Foot(next),.09f,c.Base,b.A*.83f,true);
        }
    }

    /// <summary>由一耳到五感、七情、九窍。受扰后的回声和回澜返身都取法体实际相位。</summary>
    internal static void DreamTempest(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var q=p.At+Vector2.up*1.23f*r;
        int n=p.Seed<5?p.Seed:p.Seed==5?5:p.Seed==6?5:p.Seed==7?7:9;
        if(p.Seed>=5)
        {
            Mask(l,q,1.06f*r,.19f*Sin(t*3),.17f*Sin(t*9),c,a);
            if(p.Seed==6)
            {
                // 布带从两鬓收到眼前，垂下的余带还在动。它不代替真实的蒙蔽判定。
                float shut=Window(a,.11f,.71f);
                var x=Vector2.right*r;
                var brow=q+Vector2.up*r*.13f;
                l.Part(-.13f);
                for(int j=-1;j<=1;j+=2)
                {
                    var temple=brow+x*j*.64f;
                    var end=temple+x*j*(.27f+.37f*(1-shut))-Vector2.up*(r*(.39f+.49f*shut));
                    BindingCloth(l,temple,Vector2.Lerp(temple,brow,shut),Vector2.down*.14f,.14f*r,1.31f,shut,c,a);
                    BindingCloth(l,temple,end,x*(.23f*Sin(t*5+j)),.13f*r,t*2+j,shut,c,a);
                }
            }
        }
        for(int i=0;i<n;i++)
        {
            float spin=t*1.23f+i*PI*2/n;
            var d=Oval(spin,.79f);
            var edge=q+d*(r*(.47f+.13f*p.Seed));
            l.Part(edge.y-q.y);
            if(p.Seed==8)
            {
                // 九窍依次呼应。受声的那只小钟先侧摆，钟舌还会再响一拍。
                float wave=Sin(t*7-i*.73f);
                Bell(l,edge-Vector2.up*.17f*r,r*(.37f+.07f*wave),wave*.64f,c,a);
            }
            else if(p.Seed<3)EarShell(l,edge,Vector2.right,.33f*r,t,c,a);
            else Pupil(l,edge,Vector2.right,.37f*r,.71f+.29f*Sin(t*7+i),-d.x,c,a,d.y>0);
            if(p.Seed>=7)l.Line(edge,q,.069f,c.Lit,a*.39f,true);
            if(p.Seed==9&&i%2==0)Moth(l,edge+d*r*.67f,d.normalized,.41f*r,t+i,c,a,d.y>0);
        }
    }
}
