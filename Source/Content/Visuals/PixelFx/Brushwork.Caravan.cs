using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>镖车的车辕、辐条、篷和旗都随地面投影移动。实际镖货与手中工契各自结算。</summary>
internal static partial class Brushwork
{
    /// <summary>辐条随里程转动，远轮在箱后，近轮压住底板，架木指向前方。</summary>
    private static void CartWheel(InkLines l,Vector2 axle,Vector2 axis,float r,float spin,in Pigment c,float a,bool rear)
    {
        var x=axis*r;var y=Vector2.up*r;
        Arc(l,axle,x,y,0,PI*2,r*.21f,c,a,rear);
        for(int i=0;i<4;i++)
        {
            float theta=i*.786f+spin;
            var d=x*Cos(theta)+y*Sin(theta);
            l.Line(axle-d,axle+d,.073f,c.Lit,a,rear);
        }
        Gloss(l,axle,.24f*r,.86f,Pigment.Bronze,a,rear);
    }

    /// <summary>镖车沿地面轴承重。旗在车尾，双辕在车头，车篷的弧顶和轮轴分开绘制。</summary>
    private static void CoveredCart(InkLines l,Vector2 toe,Vector2 x,float r,float turn,in Pigment c,float a)
    {
        var y=Vector2.Perpendicular(x);
        if(y.y<0)y=-y;
        var q=toe+Vector2.up*.47f*r;
        Shade(l,toe,1.23f*r,a);
        l.Part(toe.y-l.Ground+y.y*.53f*r);
        CartWheel(l,q+y*.61f*r,x,.43f*r,turn,c,a,true);
        for(int j=-1;j<=1;j+=2)
        {
            var rail=q+y*(j*.39f*r);
            l.Line(rail-x*.99f*r,rail+x*1.73f*r,.13f*r,c.Edge,a);
            l.Line(rail,rail+x*1.73f*r,.084f*r,c.Mid,a);
        }
        l.Part(toe.y-l.Ground);
        Slab(l,q,x*.84f*r,y*.47f*r,Vector2.up*.21f*r,c,a);
        Crate(l,q+Vector2.up*.21f*r,.87f*r,.91f,Pigment.Rock,a);
        var ridge=q+Vector2.up*r*1.29f;
        for(int j=-1;j<=1;j+=2)
            Drape(l,ridge-x*.77f*r,x*1.54f*r,y*(.51f*r*j)-Vector2.up*.44f*r,.084f,turn,c,a,0,j>0);
        Pennon(l,toe-x*.69f*r,r*1.19f,.14f,turn,Pigment.Flame,a);
        l.Part(toe.y-l.Ground-y.y*.53f*r);
        CartWheel(l,q-y*.61f*r,x,.43f*r,turn,c,a,false);
    }

    /// <summary>探路旗箭以短绦示风，箭头划开雾带，来路逐寸退色。</summary>
    internal static void CourierDart(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var tip=p.At+p.X*r*.91f;
        var root=p.At-p.X*r*1.24f;
        Trail(l,p,r*3.19f,.089f,c,a,.19f);
        l.Line(root,tip,.104f,c.Core,a,p.Behind);
        Facet(l,p.At+p.X*r*.29f,tip,p.Y*.21f,Pigment.Steel,a,p.Behind);
        Drape(l,p.At-p.X*r*.43f,-p.X*r,p.Y*.79f,.27f,p.Time,Pigment.Flame,a,2,p.Behind);
        for(int j=-1;j<=1;j+=2)
            Spine(l,tip,p.At+p.Y*j*r*.57f,p.Y*j*.13f,.081f,c,a,p.Behind);
    }

    /// <summary>护送在客人两侧架成护肩，旗头先到，木盾后合。</summary>
    internal static void ShoulderShield(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var foot=p.At+(t>0?p.Section:Vector2.zero);
        for(int j=-1;j<=1;j+=2)
        {
            var q=foot+p.Y*(j*(1.21f-.47f*Window(t,.11f,.69f)));
            l.Part(q.y-p.Ground);
            var x=p.X*.49f;
            Slab(l,q,x,p.Y*.14f,Vector2.up*.83f,c,a);
            Knot(l,q+Vector2.up*.41f,.21f,t,Pigment.Bronze,a);
            if(j>0)Pennon(l,q,.91f,.26f-t*.23f,p.Time,c,a);
        }
    }

    /// <summary>锁货的铜扣落在委托人持货的位置，封签从上方斜贴到锁上。</summary>
    internal static void SealedCase(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        if(t==0){Knot(l,p.At+Vector2.up,.37f,p.Phase,c,a);return;}
        var q=p.At+p.Section+Vector2.right*.61f;
        l.Part(p.Section.y);
        Crate(l,q,.91f,Window(t,.26f,.71f),c,a);
        var lockAt=q+Vector2.up*(1.82f-Window(t,.01f,.61f));
        Charm(l,lockAt,new Vector2(.24f,-.69f),.13f,p.Time,0,Pigment.Flame,a);
    }

    /// <summary>追镖不是凭空预判路线。钉过之处留下两道车辙，钉头的环收回自己的余势。</summary>
    internal static void HomingSpike(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        if(p.Path!=null)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var last=new Vector2(p.At.x,p.Ground)+p.Y*j*.41f;
                for(int i=0;i<7;i++)
                {
                    var foot=p.Path.Behind((i+1)*.61f*r,out float rest);
                    if(rest>0)break;
                    var q=(Vector2)foot+p.Y*j*.41f;
                    l.Line(last,q,.087f,c.Base,a*(1-.11f*i),true);
                    last=q;
                }
            }
        }
        var toe=p.At-p.X*.61f*r;
        Spine(l,toe,p.At+p.X*.89f*r,Vector2.zero,.24f*r,Pigment.Steel,a,p.Behind);
        RingGear(l,toe,.49f*r,.61f,p.Time*7,c,a,p.Behind);
    }

    /// <summary>断后把背旗留在身后，再沿真正的横扫手程横刀回斩。</summary>
    internal static void ReturningSabre(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        int side=((int)p.Extrusion.x&1)==0?1:-1;
        var at=p.At+Vector2.up*.79f;
        var tip=Joint(p)+Vector2.up*.71f;
        Drape(l,at+Vector2.up*.59f,-p.X*(.97f+.61f*t),Vector2.down*.56f,.23f,p.Time,Pigment.Flame,a,2,true);
        Dao(l,at,tip,.18f,side*.97f,a,Pigment.Steel);
        if(t<=.13f||t>=.79f)return;
        var earlier=SweptBack(p,2);
        l.Face(at,tip,at+earlier,c.Lit,.39f*a);
        l.Line(tip,at+earlier,.091f,c.Core,a);
    }

    /// <summary>闯关旗从背后向前探，铃铛落后半步，马蹄沿已经走过的路交替显形。</summary>
    internal static void OpenRoute(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var shoulder=p.At+Vector2.up*.79f;
        var front=shoulder+p.X*(.74f+.73f*t)+Vector2.up*.61f;
        l.Line(shoulder,front,.131f,c.Base,a);
        Drape(l,front,-p.X*1.19f,Vector2.down*.46f,.19f,p.Time,Pigment.Flame,a,2);
        Bell(l,shoulder-p.X*.51f,.27f,Sin(p.Time*14),c,a);
        if(p.Path==null)return;
        for(int j=0;j<5;j++)
        {
            var step=p.Path.Behind(j*.89f,out float rest);
            if(rest>0)break;
            var toe=(Vector2)step+p.Y*(j%2==0?.23f:-.23f);
            Arc(l,toe,p.X*.21f,p.Y*.18f,-1.87f,3.79f,.073f,c,a*(1-.14f*j),true);
        }
    }

    /// <summary>同一道护面，镖旗由架杆拉出半垂的门帘，来袭的方向压弯绳口。</summary>
    internal static void EscortCurtain(InkLines l,in InkPose p,in Pigment c)
    {
        float height=p.Y.magnitude,a=Clamp01(height*2);
        var left=p.At-p.X;var right=p.At+p.X;
        Pennon(l,left,height*.59f,.079f,p.Time,c,a);
        Pennon(l,right,height*.59f,-.079f,p.Time+.63f,c,a);
        var top=left+p.Y;
        Strand(l,top,right+p.Y,Vector2.down*.34f,.11f,p.Time,.119f,Pigment.Bronze.Lit,a);
        for(int i=0;i<5;i++)
        {
            var foot=left+p.X*(i*.4f);
            float hit=p.Working*Clamp01(1-Abs(Vector2.Dot(p.Section-(foot-p.At),p.X.normalized)));
            l.Part(foot.y-p.Ground);
            var hang=foot+p.Y*.89f;
            var side=p.X*.37f;
            Drape(l,hang,side,-p.Y*(.53f-.21f*hit),.09f+.31f*hit,p.Time+i,c,a,3);
            if(i%2==0)Knot(l,hang+side*.5f-p.Y*.26f,.189f,.34f,Pigment.Bronze,a);
        }
    }

    /// <summary>车在阵心，护送旗在四条独立挡边上，断边不能继续拦截。</summary>
    internal static void WagonRing(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        CoveredCart(l,p.At,new Vector2(.94f,.34f),.97f,b.T*.11f,c,b.A);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            b.Edge(l,i,c.Core);
            var q=b.Foot(i);
            Pennon(l,q,.84f,.19f*b.Press(i),p.Time+i,Pigment.Flame,b.A);
            var x=b.Bar(i);
            Strand(l,q-x,q+x,Vector2.up*.39f,.056f,p.Time,.136f,c.Lit,b.A);
        }
    }

    /// <summary>万里镖旗下的车辕在前一节车辙之后出现，旗影随行进摆动。</summary>
    internal static void LongCaravan(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        int n=p.Seed==4?3:p.Seed==3?2:1;
        var axis=new Vector2(.93f,.37f);
        if(p.Seed==1)
        {
            // 探路先见轮与车辕，车厢留在关外。到第二手再把整车请出来。
            var axle=p.At+Vector2.up*r*1.29f;
            l.Part(.74f);
            l.Line(axle-axis*r*.61f,axle+axis*r*1.41f,.16f*r,c.Base,a);
            CartWheel(l,axle,axis,.68f*r,p.Time*3.1f,c,a,false);
            Facet(l,axle+axis*r,axle+axis*r*1.63f,Vector2.Perpendicular(axis)*.21f*r,
                Pigment.Bronze,a);
            return;
        }
        for(int i=0;i<n;i++)
        {
            var q=p.At+Vector2.up*r*1.27f+axis*(r*(1.87f*(i-.5f*(n-1))+.34f*Sin(p.Time)));
            CoveredCart(l,q,axis,r*.84f,p.Time*2.41f-i,c,a);
        }
    }
}
