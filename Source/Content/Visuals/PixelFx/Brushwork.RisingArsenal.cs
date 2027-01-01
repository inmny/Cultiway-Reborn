using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>升棱、举矛、回针、转辉分别依附地脚、真刃、反弹后的针眼和当拍光刃。</summary>
internal static partial class Brushwork
{
    /// <summary>升棱由地面切出冷暖两色的棱面，散去的折光依次从下缘折回。</summary>
    internal static void MirroredFlute(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?p.Phase*.33f:.33f+p.Phase*.67f;
        float h=p.Scale;
        var q=p.At;
        for(int j=0;j<3;j++)
        {
            var root=q-p.X*(.31f*j*h);
            var d=Turn(p.X,j*2.097f+t);
            var a=root+d*.27f*h;
            var v=Vector2.up*(.77f+.21f*j);
            var top=root+v*h*Window(t,j*.11f,.57f+j*.11f);
            Facet(l,a,top,p.Y*.11f*h,c,p.Working*.81f);
            var gleam=Vector2.Lerp(a,top,Repeat(j*.23f+t*2,1));
            l.Line(gleam,gleam+Turn(d,.39f)*.21f,.083f,j==1?Pigment.Bronze.Core:c.Core,p.Working);
        }
    }

    /// <summary>举矛，金错的刃脊后倒悬两缕缨，穿过弯道仍按当前矛尖的方向摆动。</summary>
    internal static void PointTassels(InkLines l,in InkPose p,in Pigment c)
    {
        if (p.Path is not {Knots:>=3} rod) return;
        float release=p.Contents==0?0:p.Phase;
        float a=p.Working*(1-Window(release,.14f,1));
        float r=Clamp(p.Scale,.64f,2.17f);
        float wind=InverseLerp(1,3.17f,p.Extrusion.y);
        var point=InkPose.Project(rod[1]);
        var neck=InkPose.Project(rod[0]);
        var end=InkPose.Project(rod[2]);
        var d=(point-neck).normalized;
        if (d.sqrMagnitude<.5f) d=p.X;
        var n=Vector2.Perpendicular(d);
        var shift=-d*(release*(p.Contents==1?.27f:.53f));
        point+=shift;neck+=shift;end+=shift;
        var steel=Tempered;
        l.Part((rod[0].y+rod[2].y)*.5f-p.Ground);
        l.Line(end,neck,.177f*r,steel.Edge,a);
        l.Line(end+n*.029f*r,neck+n*.029f*r,.083f*r,steel.Lit,a);
        Gloss(l,end,.102f*r,.69f,c,a);
        for(int j=0;j<3;j++)
        {
            var q=Vector2.Lerp(neck,end,.12f+.09f*j);
            l.Line(q-n*(r*.102f),q+n*(r*.102f),.076f,c.Mid,a);
        }
        l.Part(rod[0].y-p.Ground);
        for(int j=-1;j<=1;j+=2)
        {
            var last=neck;
            var lastV=neck;
            for(int i=1;i<=6;i++)
            {
                float t=i/6f;
                float u=p.Time*17-4.72f*t+j*.68f+release*1.7f;
                float fan=t*(.15f+.12f*wind+.28f*release);
                var at=Vector2.LerpUnclamped(neck,end,t*(.67f+j*.13f));
                at+=n*r*(j*fan+Sin(u)*.22f*t)-Vector2.up*(.14f*t*t*(1+release));
                l.Line(last,at,(.13f-.057f*t)*r,Pigment.Flame.Mid,a);
                if(i%2==1)l.Line(last,at,.063f,c.Lit,a);
                last=at;
                // 真正的刃口之外只有游丝。卷风跟着矛柄绕半周，在撞墙或入肉时往矛尾剥开。
                var veil=Vector2.LerpUnclamped(neck,end,t*1.37f)+n*r*j*(.07f+.43f*Sin(PI*t)+.13f*Sin(u));
                l.Line(lastV,veil,.071f+.03f*wind,Pigment.Glass.Lit,a*(.27f+.46f*wind));
                lastV=veil;
            }
        }
        l.Part((rod[1].y+rod[0].y)*.5f-p.Ground);
        var edge=n*(.149f*r);
        Facet(l,neck-d*.081f,point,edge,steel,a,false,.37f);
        l.Line(neck+edge*.33f,point,.07f,Pigment.Glass.Core,a);
        var barb=Vector2.Lerp(neck,point,.36f);
        l.Line(barb-edge,neck,.079f,c.Lit,a);
        Arc(l,neck,n*.21f*r,d*.077f*r,0,2*PI,.077f,c,a);
        if(p.Contents is 1 or -1&&rod.Knots>3)
        {
            var stop=InkPose.Project(rod[3]);
            l.Part(rod[3].y-p.Ground);
            Glint(l,stop,.54f*(1-release),release,c,a);
            if(p.Contents<0)
                for(int j=-1;j<=1;j+=2)
                {
                    var chip=stop+(n*j-d*.45f)*release*r;
                    l.Line(chip,chip-n*j*.157f,.097f,steel.Core,a);
                }
        }
    }

    /// <summary>流银在前沿汇作一滴沉重的汞，扯长后有细丝缩回，余珠留在地面而非半空。</summary>
    internal static void MercuryThreads(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At;
        float r=p.Scale;
        if(p.Path==null)
        {
            Gloss(l,root,.31f*r,.69f,c,p.Working);
            return;
        }
        for(int j=-1;j<=1;j++)
        {
            float age=Repeat(p.Time*2.19f+j*.39f,1);
            if(!Aft(l,p,.41f+1.19f*age,out var q))continue;
            var tip=q+p.Y*(.19f*Cos(age*6.28f)*j*r);
            Spine(l,root,tip,p.Y*j*.19f*r,.177f*(1-age)*r,c,p.Working,true);
            Gloss(l,tip,.19f*r*(1-.39f*age),.59f,c,p.Working*(1-age*age),true);
        }
    }

    /// <summary>弯枝如挽短弓，留在曲路上的芽苞被先后弹开。</summary>
    internal static void WillowBow(InkLines l,in InkPose p,in Pigment c)
    {
        if(!Aft(l,p,.71f,out var q))q=p.At-p.X*.49f;
        var tip=p.At;
        float tilt=.49f*Cos(p.Time*6);
        var centre=(tip+q)*.5f+p.Y*tilt;
        Spine(l,tip,q,p.Y*tilt,.11f,c,p.Working);
        l.Line(tip,q,.073f,c.Fleck,p.Working);
        for(int i=-1;i<=1;i+=2)
            Leaf(l,centre,centre+p.Y*i*.47f-p.X*.17f,.144f,tilt*i,c,p.Working);
    }

    /// <summary>回针的针眼随确认过的折向转弯，不从上一帧跨墙拉出一条假弦。</summary>
    internal static void ThreadEye(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path is not {Knots:2})return;
        var eye=OnCurtain(p.Path[0]);
        var point=OnCurtain(p.Path[1]);
        var axis=(point-eye).normalized;
        var side=Vector2.Perpendicular(axis);
        float r=.19f*p.Scale;
        Arc(l,eye,axis*r*1.47f,side*r*.79f,0,PI*2,.079f,c,p.Working);
        Needle(l,point,eye,r*.31f,c,p.Working);
        Glint(l,Vector2.Lerp(eye,point,Repeat(p.Time*3.9f,1)),r,p.Time*7,c,p.Working);
    }

    /// <summary>撞在真墙上，针眼被震出两重错开的回响。</summary>
    internal static void StruckEye(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        float r=.19f+.43f*t;
        var toe=p.At+Vector2.up*p.Extrusion.y;
        for(int i=0;i<2;i++)
        {
            var q=toe+p.X*(.19f+i*.27f)*t;
            Arc(l,q,p.Y*r,p.X*.54f*r,-1.27f+i*PI,2.69f,.091f,c,1-t);
        }
    }

    /// <summary>转辉在当下能够扫到的光路内滑过一道明暗分界。从枢纽到挡面都用已裁切的两端。</summary>
    internal static void SunlitRadius(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path is not {Knots:2})return;
        var q=OnCurtain(p.Path[0]);
        var next=OnCurtain(p.Path[1]);
        var d=next-q;
        var side=Vector2.Perpendicular(d.normalized)*p.Scale;
        Glint(l,q,.29f,p.Time*13,c,p.Working);
        for(int i=0;i<4;i++)
        {
            float t=Repeat(i*.25f+p.Time*3,1);
            var tip=q+d*t;
            var head=q+d*Min(t+.13f,1);
            float pulse=Sin(PI*t);
            Facet(l,tip,head,side*(.13f*pulse),c,p.Working*pulse);
        }
    }

    /// <summary>瓦雨的小筒瓦由中脊分为向光面和背光面，滚转时釉边交替闪亮。</summary>
    internal static void RainShingles(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        var d=Turn(p.X,p.Time*7.17f);
        var n=Vector2.Perpendicular(d);
        float turn=Sin(p.Time*13.3f);
        var root=p.At-d*r*.27f;
        var end=p.At+d*r*.27f;
        var lift=Vector2.up*.14f*r;
        for(int i=-1;i<=1;i+=2)
        {
            var delta=n*r*i*(.29f+turn*i*.073f)-lift;
            Plane(l,root,end,delta,i<0?c.Mid:c.Base,p.Working);
            l.Line(root+delta,end+delta,.067f,c.Edge,p.Working);
        }
        l.Line(root,end,.093f,c.Lit,p.Working);
    }

    /// <summary>分霜沿母晶的两道天然解理面抬起霜刺。碰到障碍提前停止时不假造分支。</summary>
    internal static void FrostCleavage(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float split=p.ActionAge<0?0:Window(p.Phase,.39f,1);
        for(int i=-1;i<=1;i+=2)
        {
            var root=p.At+p.Y*r*i*.097f;
            var tip=root-p.X*.53f*r+p.Y*r*i*(.17f+.23f*split);
            Prism(l,root,p.Y*.13f,p.X*.117f,tip,.63f,c,a*.83f);
            l.Line(root,tip,.069f,(i==1||split>.47f)?c.Core:c.Lit,a);
        }
    }

    /// <summary>萤合的药光从两边靠近，在身前相聚。生命确实恢复才有缝合余线。</summary>
    internal static void MendingPair(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        float t=p.ActionAge<0?0:Window(p.Phase,.17f,.89f);
        for(int j=-1;j<=1;j+=2)
        {
            var off=p.Y*j*(.51f+.23f*Sin(p.Time*13))*(1-t);
            var firefly=p.At+off;
            Gloss(l,firefly,.137f,1.11f,c,a);
            Glint(l,firefly,.21f,13*p.Time+j,c,a*.73f);
            if(Aft(l,p,j>0?.81f:.49f,out var q))
                Strand(l,q+off,firefly,p.Y*j*.31f,.031f,p.Time,.083f,c.Fleck,a*.73f);
        }
    }

    /// <summary>火龙卷在外缘吸起短炭，逐圈抬升，渐近内焰后才被烧成火星。</summary>
    internal static void RisingBrands(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        for(int j=0;j<9;j++)
        {
            float u=Repeat(t*1.17f+j*.23f,1);
            var d=Ray(j*2.41f+u*4+1.31f*t);
            var root=p.At+d*(r*(1-.71f*u));
            var at=root+Vector2.up*r*1.61f*u*u;
            var tip=at+Vector2.Perpendicular(d)*.33f;
            l.Part(root.y-p.Ground);
            float heat=Sin(u*PI);
            Facet(l,at,tip,d*.13f,u<.41f?Pigment.Rock:c,a*heat,d.y>0);
            if(u>.39f)l.Line(tip,tip+Vector2.up*.23f,.099f,c.Core,a*heat,d.y>0);
        }
    }

    /// <summary>追星矢的辅星随飞矢已走过的路弯转，一组里每支矢的明暗相位不同。</summary>
    internal static void FallingEscort(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time;
        if(p.Path==null)
        {
            var q=p.At+p.X*.29f;
            Glint(l,q,.29f*r,t*5+p.Seed,c,p.Working);
            return;
        }
        var last=p.At;
        for(int i=1;i<=7;i++)
        {
            if(!Aft(l,p,i*.319f,out var q))break;
            var point=q+p.Y*(.21f*Sin(i*1.7f+t*13+p.Seed)*r);
            float a=p.Working*(1-i*.117f);
            l.Line(last,point,.067f,c.Lit,a);
            if(i%3==2)Glint(l,point,.14f*r,i+t*7,c,a);
            last=point;
        }
    }
}
