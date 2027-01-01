using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>织梭、修补和护面共用经纬，阵边按场上断口收线，实物针脚用尽后不再出盾。</summary>
internal static partial class Brushwork
{
    /// <summary>两头小、中间藏纡的织梭，梭眼随经线来去。翻面时中孔仍留暗边。</summary>
    private static void Spindle(InkLines l,Vector2 q,Vector2 x,float r,float tilt,in Pigment c,float a,bool behind=false)
    {
        var y=Vector2.Perpendicular(x)*r;
        var nose=q+x*r;var tail=q-x*r;
        var belly=y*(.29f+.12f*Cos(tilt));
        Facet(l,tail,nose,belly,Pigment.Rock,a,behind);
        Facet(l,q-x*r*.59f,q+x*r*.57f,belly*.54f,c,a,behind);
        l.Line(q-x*r*.29f,q+x*r*.39f,.076f,c.Core,a,behind);
        l.Spot(tail+x*r*.31f,r*.118f,c.Edge,a,behind);
    }

    /// <summary>一段机杼，木梁、经线、上下交织的丝和运动梭各占一层。缺口直接取接触点。</summary>
    private static void Brocade(InkLines l,Vector2 toe,Vector2 x,Vector2 h,float time,float dent,
        Vector2 impact,in Pigment c,float a)
    {
        if(h.sqrMagnitude<.0001f)return;
        var n=Vector2.Perpendicular(x.normalized);
        int threads=l.Detail<.39f?6:10;
        var upper=toe+h;
        l.Line(toe-x,toe+x,.137f,c.Edge,a);
        l.Line(upper-x,upper+x,.147f,c.Mid,a);
        for(int j=0;j<=threads;j++)
        {
            float u=j*2f/threads-1;
            var foot=toe+x*u;
            l.Part(foot.y-l.Ground);
            float hit=dent*Clamp01(1-Abs(Vector2.Dot(x*u-impact,x.normalized)));
            var sag=n*(.093f*Sin(time*4.7f+j)-hit*.47f);
            Strand(l,foot,foot+h,sag,.037f,time,.081f,j%3==0?c.Core:c.Fleck,a);
        }
        for(int j=0;j<5;j++)
        {
            var at=toe+h*(.11f+.19f*j);
            var offset=n*(.092f*Cos(time*5+j));
            Strand(l,at-x,at+x,offset,.042f,time,.127f,j%2==1?c.Base:c.Lit,a);
        }
        var d=x*Sin(time*7);
        l.Part(toe.y-l.Ground+d.y);
        Spindle(l,toe+d+h*.53f,x.normalized,.48f,time,c,a);
    }

    /// <summary>引丝开一束经线，轴心真实转动，末端只沿既有来路铺丝。</summary>
    internal static void WarpReel(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        Trail(l,p,7.13f*r,.123f,c,a,.12f);
        var half=Turn(p.X,Sin(t*12)*.46f)*r*.47f;
        l.Line(p.At-half,p.At+half,.57f*r,c.Lit,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+half*j;
            Gloss(l,q,.41f*r,.81f,Pigment.Rock,a,p.Behind);
            l.Line(q,q+Ray(t*16)*r*.36f,.076f,c.Core,a,p.Behind);
        }
    }

    /// <summary>缠身两股丝分别从身前身后绕过，受者仍以实际束缚和脱离为准。</summary>
    internal static void DoubleStrand(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var at=p.At+Vector2.up*.83f;
        if(p.Section.sqrMagnitude<.01f)
        {
            Spindle(l,at,p.X,.54f,p.Time,c,a);return;
        }
        var to=at+p.Section;
        for(int i=0;i<2;i++)
        {
            float f=Clamp01(1.41f*t-i*.37f);
            var q=to+Vector2.up*(.31f-.53f*i);
            var bow=p.Y*((1-2*i)*(.71f-.49f*f));
            Strand(l,at,q,bow,.057f,p.Time,.1f,i==0?c.Core:c.Fleck,a);
            l.Part(p.Section.y);
            Arc(l,q,Vector2.right*(1.13f-.61f*f),Vector2.up*.34f,PI*i,f*6.13f,.137f,c,a,false,true,.27f);
        }
    }

    /// <summary>织面前后两层交替过梭。受力处经纬向里凹，压线的珠结随丝线轻动。</summary>
    internal static void WovenScreen(InkLines l,in InkPose p,in Pigment c)
    {
        var f = new Facing(p);
        if (f.High.y < .023f) return;
        float t = p.Time, a = Clamp01(f.High.y*1.41f);
        int count = Clamp(RoundToInt(f.Across.magnitude*2),4,11);
        // 每两股经丝先结一小段。侧看的梭道从前后两层间穿出，纬纹随撞击向两边传开。
        for (int i=0;i<count;i++)
        {
            int j = f.Across.y > 0 ? count-1-i:i;
            float u = (2*j+1f)/count-1;
            float phase = t*5.3f-j*1.07f;
            float hit = f.Dent(u,1.21f);
            float swell = .61f*Cos(phase)-hit*.76f;
            var toe = f.Pin(l,u,.036f,swell);
            var warp = f.High*.86f + f.Depth*.25f*Sin(phase);
            var dx = f.Across/count;
            var join = f.Depth*(.51f+hit*.69f);
            Plane(l,toe-dx,toe+dx,warp, j%2==0?c.Mid:c.Base, a*.45f);
            var lower=toe+warp*.21f;
            var upper=toe+warp*.81f;
            Strand(l,lower-dx,upper+dx,join,.023f,phase,.084f,c.Lit,a);
            Strand(l,lower+dx,upper-dx,-join,.019f,phase,.094f,c.Fleck,a);
            l.Line(toe+warp*.09f-dx,toe+warp*.09f+dx,.136f,c.Edge,a);
            l.Line(toe+warp-dx,toe+warp+dx,.094f,c.Core,a);
            Strand(l,toe,toe+warp,join*.65f,.021f,phase,.083f,c.Core,a);
            if (l.Detail>.39f)
            {
                var knot = toe+warp*.53f+join*.81f;
                l.Spot(knot,.122f,c.Core,a);
                l.Spot(toe-Vector2.up*.11f,.087f,Pigment.Bronze.Lit,a);
            }
        }
        float angle = t*5.39f;
        var needle=f.Pin(l,Sin(angle),.49f+.13f*Cos(angle),Cos(angle));
        Spindle(l,needle,f.Across.normalized,.53f,angle,c,a);
        for (int i=-1;i<=1;i+=2)
        {
            var toe = f.Pin(l,i,0);
            Slab(l,toe,f.Across.normalized*.106f,f.Depth*.79f,f.High*.97f,Pigment.Rock,a);
            Knot(l,toe+f.High,.23f,.61f,Pigment.Bronze,a);
        }
    }

    /// <summary>缝衣沿原裂口逐针跨过两边，针眼后面的线有一小截弛度。</summary>
    internal static void Darning(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+new Vector2(-1.13f,1.69f);
        for(int j=-1;j<=1;j+=2)
        {
            var start=q+Vector2.right*j*(.051f+.17f*(1-t));
            Drape(l,start,Vector2.right*.61f*j,Vector2.down*1.29f,.079f,p.Time,c,a);
        }
        var prev=q;
        for(int i=0;i<9;i++)
        {
            if(i*.103f>t)break;
            var next=q+new Vector2(i%2==1?.19f:-.19f,-.14f*i);
            l.Line(prev,next,.081f,c.Core,a);
            prev=next;
        }
        var head=prev+new Vector2(.49f*Cos(22*t),.29f);
        Needle(l,prev,head,.41f,c,a);
        Strand(l,head,head+new Vector2(.47f,-.14f),Vector2.down*.26f,.066f,p.Time,.068f,c.Fleck,a);
    }

    /// <summary>飞梭纵向穿经，金线走直，彩丝因风回摆。</summary>
    internal static void Shuttle(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,5.29f*r,.14f,c,a,.44f);
        Trail(l,p,4.99f*r,.059f,Pigment.Bronze,a);
        Spindle(l,p.At,p.X,r*1.41f,p.Time*12,c,a,p.Behind);
    }

    /// <summary>短刃以真实横扫位置压入两根拉紧的丝，阵线受损时才有另一层断丝反馈。</summary>
    internal static void ThreadKnife(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var at=p.At+Vector2.up*.86f;
        var cut=Joint(p)+Vector2.up*.87f;
        var axis=(cut-at).normalized;
        var y=Vector2.Perpendicular(axis);
        Dao(l,at,cut,.16f,.77f,a,c);
        for(int j=-1;j<=1;j+=2)
        {
            var knot=cut+y*(j*(.06f+Window(t,.31f,.83f)*.67f));
            Strand(l,at+y*.46f*j,knot,-axis*.21f,.082f,p.Time,.089f,c.Fleck,a);
        }
    }

    /// <summary>天衣从肩后斜披，前襟两线扣合，袖缘垂到腰下。</summary>
    internal static void RainCape(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?.31f*p.Phase:.31f+.69f*p.Phase;
        var neck=p.At+Vector2.up*1.29f;
        for(int j=-1;j<=1;j+=2)
        {
            var collar=neck+new Vector2(j*.16f,.08f);
            var cuff=new Vector2(j*(1.21f-.34f*t),-.26f);
            Drape(l,collar,cuff,new Vector2(.23f*j,-.97f),.19f,p.Time,c,a,3,true);
            Strand(l,collar,p.At+new Vector2(-j*.33f,.49f),new Vector2(.17f*j,.08f),.028f,p.Time,.107f,c.Lit,a);
            l.Line(collar+cuff,collar+cuff+Vector2.down*.59f,.093f,c.Fleck,a);
        }
        Knot(l,p.At+Vector2.up*.51f,.21f,t,Pigment.Bronze,a);
    }

    /// <summary>一座梭台只织自己那条边。断开的一侧不会由邻面补画整圈。</summary>
    internal static void FlyingLoom(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        if(b.Landed==0)Spindle(l,p.At+Vector2.up*.78f,p.X,.61f,p.Time,c,p.Working);
        for(int j=0;j<b.Total;j++)
        {
            if(!b.Live(j))continue;
            var at=b.Foot(j);var x=b.Bar(j);
            l.Part(at.y-p.Ground);
            b.Edge(l,j,c.Fleck);
            for(int k=-1;k<=1;k+=2)
            {
                var end=at+x*k;
                l.Line(end,end+Vector2.up*.87f,.11f,c.Mid,b.A);
                Strand(l,at+x*-1+Vector2.up*(.49f+.31f*k),at+x+Vector2.up*(.49f-.31f*k),
                    Vector2.down*.14f,.049f,p.Time,.099f,k>0?c.Core:c.Fleck,b.A);
            }
            Spindle(l,at+x*Sin(p.Time*7+j)*.81f+Vector2.up*.51f,x.normalized,.39f,p.Time,c,b.A);
        }
    }

    /// <summary>锦绣山河的纬线翻成青山，机架挂在上方，山肩随织梭从左到右显现。</summary>
    internal static void BrocadeSky(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;var toe=p.At+Vector2.up*1.31f*r;
        l.Part(1);
        if(p.Seed==1){Spindle(l,toe,Turn(p.X,.69f),r,p.Time,c,a);return;}
        Brocade(l,toe,Vector2.right*(r*(p.Seed*.51f)),Vector2.up*r*1.37f,p.Time,0,default,c,a);
        if(p.Seed==4)
            for(int j=-1;j<=1;j++)PaintedHill(l,toe+new Vector2(j*1.11f,.26f)*r,r*(1.09f-.23f*Abs(j)),p.Time,.93f*a,j);
    }

    internal static void SilkWrap(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=0;j<2;j++)Arc(l,p.At+Vector2.up*(.39f+.47f*j),Vector2.right*(.91f-.41f*t),Vector2.up*.23f,
            t*5+PI*j,5.77f,.083f,c,1-t,false,true,.24f);
    }

    internal static void TornWeft(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-2;j<=2;j++)
        {
            var toe=p.At+Vector2.up*(.49f+.18f*j);
            var y=Turn(p.X,j*.19f);
            for(int i=-1;i<=1;i+=2)
                Strand(l,toe+y*t*i,toe+y*1.11f*i,Vector2.up*(.31f*Sin(t*7+j)),.03f,t,.077f,c.Fleck,1-t);
        }
    }
}
