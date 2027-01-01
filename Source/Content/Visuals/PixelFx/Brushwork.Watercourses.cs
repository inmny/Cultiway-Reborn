using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>水势在浅滩卷起，水帘遇击让出水花，阵脚散去时逆瀑随之收水。</summary>
internal static partial class Brushwork
{
    /// <summary>水剪。水边先鼓起暗腹，朝外的白线在浪尖回卷。</summary>
    private static void Wavelet(InkLines l,Vector2 foot,Vector2 dir,float r,float lift,
        float clock,in Pigment c,float a,bool back=false)
    {
        var w=Vector2.Perpendicular(dir)*r;
        var high=Vector2.up*lift*r;
        var q=foot+dir*r*.21f;
        var leading=q+high+dir*(.34f*r);
        Plane(l,foot-w,foot+w,high*.37f,c.Base,a*.47f,back);
        l.Face(foot-w,q+high,foot+w,c.Mid,a*.84f,back);
        l.Face(foot-w,q+high,leading,c.Lit,a*.86f,back);
        l.Face(foot+w,q+high,leading,c.Base,a*.63f,back);
        Spine(l,foot-w,leading,high*.19f,.118f*r,c,a,back);
        Spine(l,leading,foot+w,high*.27f,.11f*r,c,a,back);
        for(int i=-1;i<=1;i++)
        {
            float drift=Repeat(clock*.94f+i*.36f,1);
            var bead=leading+w*i*.53f+dir*(r*.58f*drift)+high*(.47f*Sin(PI*drift));
            l.Spot(bead,.11f*r,c.Core,a*(1-drift),back,.82f);
        }
    }

    /// <summary>游鳞水箭依原来的鱼身弯曲。两列压水痕来自实走鱼路，鱼未过处没有浪。</summary>
    internal static void SilverFry(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        if(p.Path!=null)for(int i=1;i<=3;i++)
        {
            var v=p.Path.Behind((.64f+i*1.04f)*r,out float left);
            if(left>.02f)break;
            var pos=InkPose.Project(v);
            var n=Vector2.Perpendicular(p.X);
            for(int j=-1;j<=1;j+=2)
            {
                var start=pos+n*j*(.33f+i*.23f)*r;
                var tip=start+(n*j*.53f-p.X*.72f)*r;
                Spine(l,start,tip,n*.19f*j*r,.108f,c,a*(1-.21f*i),p.Behind);
            }
        }
        MeridianInk.Fish(l,p,c);
    }

    /// <summary>踏浪中途从水面拨出鲸尾般的两扇水翅，陆地不出浪。</summary>
    internal static void SurfFlukes(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int i=-1;i<=1;i+=2)
        {
            var axis=Turn(p.X,1.06f*i);
            var q=p.At+axis*(.28f+1.33f*t)-p.X*(1.16f*t);
            Wavelet(l,q,axis,.67f+.18f*t,1.41f*Sin(PI*t),p.Time,c,1-t*t);
        }
    }

    /// <summary>踏步前脚下仅有试探的两条涟纹。</summary>
    internal static void RippleHeel(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=0;j<2;j++)
        {
            float u=Window(m.Open+m.Out,j*.26f,.94f+j*.26f);
            var at=p.At+p.X*(.56f*u-.19f*j);
            Arc(l,at,new(.94f*u,0),new(0,.46f*u),.24f+u*3.4f,PI*1.27f,.082f,c,m.Amplitude,true,true);
        }
    }

    /// <summary>拨脉以两指悬起水线，先紧后松。落处实伤才返一线白沫。</summary>
    internal static void RillFork(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.21f,.17f);
        for(int j=-1;j<=1;j+=2)
        {
            var finger=m.Hand+m.Y*j*(.17f+.33f*m.Open);
            var other=m.Root-m.X*.36f+m.Y*j*.31f;
            Torrent(l,other,finger,Vector2.down*(.47f-.42f*m.Open+.19f*m.Out),.12f,p.Time,c,m.Amplitude);
            Gloss(l,finger,.119f,1.2f,c,m.Amplitude);
        }
    }

    /// <summary>息火先挤出薄雾，扇面发散后只为熄灭的火留下白汽。</summary>
    internal static void SprayFan(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.13f);
        for(int j=-2;j<=2;j++)
        {
            var d=Turn(m.X,j*.43f*m.Open);
            float f=(1-.13f*Abs(j))*(.81f*m.Open+.83f*m.Out);
            var tip=m.Hand+d*f;
            l.Line(m.Hand,tip,.129f,c.Lit,m.Amplitude*.54f);
            l.Spot(tip,.11f+.18f*m.Out,c.Core,m.Amplitude*.74f,false,.71f);
        }
    }

    /// <summary>水弹由散珠聚为一颗，释出时塌成半月。</summary>
    internal static void GatherDrops(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=0;j<6;j++)
        {
            var d=Oval(j*PI/3+m.Angle*5,.83f);
            var q=m.Hand+d*(1.04f-.88f*m.Open+.62f*m.Out)+p.X*m.Out*.45f;
            Gloss(l,q,(.127f+.083f*m.Open)*m.Size,.84f,c,m.Amplitude,d.y>0);
        }
    }

    /// <summary>润雨从指间放出一团小雨云，珠线向下渐断，与息火横向散雾有别。</summary>
    internal static void CloudSprinkler(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.11f,.47f);
        var bank=m.Hand+Vector2.up*(.63f+.77f*m.Open);
        Vapour(l,bank,(.61f+.43f*m.Open)*m.Size,.23f,p.Time,c,m.Amplitude*.71f,true);
        for(int j=-2;j<=2;j++)
        {
            float v=Repeat(j*.387f+1.62f*m.Angle,1);
            var q=bank+new Vector2(j*.29f,-.23f-.88f*v);
            l.Line(q,q-Vector2.up*.17f,.091f,c.Core,m.Amplitude*Sin(PI*v));
        }
    }

    /// <summary>绊流用低位的脚弯压出回钩，手从另一侧抽回。</summary>
    internal static void CounterCurrent(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.13f,-.36f);
        float bend=.36f+.47f*m.Open;
        var hook=m.Hand+p.X*bend+p.Y*.44f;
        Torrent(l,m.Hand,hook,-p.Y*bend,.23f,p.Time,c,m.Amplitude);
        Arc(l,hook-p.X*.21f,p.X*.21f,p.Y*.31f,0,PI*1.39f,.11f,c,m.Amplitude,false,true);
    }

    /// <summary>饮泉。脚下的一缕水沿手臂上升，在嘴边收束。</summary>
    internal static void CuppedRill(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.34f,.18f);
        var top=Vector2.Lerp(m.Hand,p.At+Vector2.up*1.21f,m.Open*m.Open);
        Torrent(l,p.At+m.X*.66f,top,m.X*.51f,.23f,m.Angle,c,m.Amplitude);
        Wavelet(l,top,-p.X,.34f,.61f,p.Time,c,m.Amplitude);
    }

    /// <summary>引水实际交换两块地，水按旧水格到新水格的次序通过一道浅渠。</summary>
    internal static void WaterRace(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){RillFork(l,p,c);return;}
        float u=Window(p.Phase,0,.68f);
        float v=Window(p.Phase,.33f,1);
        var start=p.At+p.Section*v;
        var tip=p.At+p.Section*u;
        Torrent(l,start,tip,p.Y*(Sin(PI*(u-v))*.29f),.61f,p.Time,c,p.Working,true);
        Wavelet(l,tip,p.X,.61f,Sin(u*PI)*.78f+.31f,p.Time,c,p.Working);
    }

    /// <summary>藏身雾沿受术人两侧交错升起，高处轻薄，脚下先消失。</summary>
    internal static void MistMantle(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){SprayFan(l,p,c);return;}
        var end=p.At+p.Section;
        for(int j=0;j<4;j++)
        {
            float theta=p.Time*3+PI*.5f*j;
            var d=Oval(theta,.56f);
            var q=end+d*.79f+Vector2.up*(.27f+.36f*j+.37f*p.Phase);
            l.Part(p.Section.y+d.y*.79f);
            Vapour(l,q,.61f+.43f*p.Phase,.24f,theta,c,p.Working*(.51f-.058f*j),d.y>0);
        }
    }

    /// <summary>水帘的水头始终覆盖真实挡面。受击一束短暂反卷，邻束继续下泻。</summary>
    internal static void Spillway(InkLines l,in InkPose p,in Pigment c)
    {
        float width=p.X.magnitude,high=p.Y.magnitude,a=Clamp01(high*1.62f);
        int n=Clamp(CeilToInt(width*3.89f),5,17);
        var dx=p.X/n;
        float plane=Vector2.Dot(p.Section,p.X)/Max(.001f,p.X.sqrMagnitude);
        for(int i=0;i<n;i++)
        {
            float f=(i+.5f)*2/n-1;
            var toe=p.At+f*p.X;
            float dent=Exp(-21*(plane-f)*(plane-f))*p.Working;
            var top=toe+p.Y+Vector2.up*(.11f*Sin(8*p.Time+i));
            var shift=Vector2.Perpendicular(p.X.normalized)*(.18f+.38f*dent);
            float t=Repeat(p.Time*1.66f+.388f*i,1);
            l.Part(toe.y-p.Ground);
            Plane(l,toe-dx,toe+dx,p.Y,c.Base,a*.35f);
            l.Line(top-dx,top+dx,.15f,c.Lit,.89f*a);
            Spine(l,top,toe,shift,.19f+.061f*Cos(i),c,a*.86f);
            var fall=Vector2.Lerp(top,toe,t)+shift*(4*t*(1-t));
            l.Line(fall,fall-p.Y*.119f,.11f,c.Core,a*Sin(PI*t));
            l.Spot(toe,.24f,c.Lit,a*.74f,false,.51f);
            if(dent>.05f)Wavelet(l,toe,-shift.normalized,.63f,dent*1.8f,p.Time,c,a);
        }
    }

    /// <summary>将瘴息压成一截墨芯。只在实耗瘴气后留下水珠。</summary>
    internal static void FilterReeds(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.14f,.13f);
        for(int i=-2;i<=2;i++)
        {
            var q=m.Hand+m.Y*i*(.27f-.17f*m.Open);
            var tip=q+Vector2.up*(.72f+.071f*Cos(3*i))+m.X*.16f;
            l.Line(q,tip,.128f,c.Base,m.Amplitude);
            l.Line(Vector2.Lerp(q,tip,m.Open),tip,.083f,c.Lit,m.Amplitude);
            Gloss(l,q+Vector2.down*m.Out*.56f,.119f,1.15f,c,m.Amplitude);
        }
    }

    /// <summary>水牢从真实的壁段逆升，顶端折流。阵脚空缺处不搭桥。</summary>
    internal static void InvertedWell(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int j=0;j<b.Total;j++)
        {
            var foot=b.Foot(j);var n=b.Normal(j);var x=b.Bar(j);
            if(!b.Live(j))
            {
                if(j==b.Landed)l.Spot(foot,b.Size,c.Lit,b.A*.68f,true,.36f);
                continue;
            }
            l.Part(foot.y-p.Ground);
            var top=foot+Vector2.up*b.Size*(2.81f+.34f*Sin(6*p.Time+j)+.29f*b.Press(j));
            b.Edge(l,j,c.Fleck);
            var bend=-n*b.Size*.47f;
            for(int side=-1;side<=1;side+=2)
                Torrent(l,foot+x*side,top+x*side*.63f,bend,b.Size*.61f,p.Time+(side>0?.36f:0),c,b.A);
            Wavelet(l,top,-n,b.Size*1.31f,.93f,p.Time,c,b.A);
        }
    }

    /// <summary>潜鳞入涧只托起一湾水。结阵后水瀑向上倒流，群鲤逆行穿过最高一折。</summary>
    internal static void SkyTorrent(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,time=p.Time;
        int streams=Min(p.Seed,1+(p.Contents+1)/2);
        if(p.Seed==3)
        {
            // 涡口在两支水脉之间逐层下沉。它只是将成的余势，水牢要等真实的击退落脚。
            float sink=Window(p.Phase,0,.81f);
            var neck=p.At+Vector2.up*r*(1.41f-.61f*sink);
            for(int i=0;i<3;i++)
            {
                float reach=r*(.56f+.17f*i);
                Arc(l,neck+Vector2.up*(i*.29f*r),Vector2.right*reach,Vector2.up*(reach*.37f),
                    -time*6+i,4.71f,.13f,c,a*.86f,true,true);
            }
        }
        for(int j=0;j<streams;j++)
        {
            float side=j-(streams-1)*.5f;
            var q=p.At+new Vector2(side*.53f,.11f)*r;
            var high=q+new Vector2(.31f*Sin(time*2+j)+side*.78f,.41f+p.Seed*.79f-.24f*Abs(side))*a*r;
            var bend=Vector2.right*(.21f+.4f*Sin(time*2+side))*r;
            Torrent(l,q,high,bend,.41f*r,time,c,a*.86f,true);
            Wavelet(l,high,p.X,.55f*r,.71f,time,c,a,true);
            if(p.Seed>=2)
            {
                float t=Repeat(time*.91f+j*.423f,1);
                var fin=Vector2.Lerp(q,high,t)+bend*(t*(1-t)*4);
                Carp(l,fin,(high-q+bend*(4-8*t)).normalized,r*.46f,t*7,Pigment.Bronze,a*Sin(PI*t),true);
            }
        }
    }
}
