using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>观星的游管、地平圈、晷针和实测点独立运动。与直接驱使星宿的斗柄、双星和落芒区分。</summary>
internal static partial class Brushwork
{
    /// <summary>观星仪有地平圈、浑轴和游管。内圈的转轴与外圈错开，读数沿实测方向移动。</summary>
    private static void Armillary(InkLines l,Vector2 at,float r,float t,float turn,in Pigment c,float a)
    {
        var x=Vector2.right*r;var y=Vector2.up*r;
        var axis=Ray(1.3f+.17f*turn)*r;
        var trace=Vector2.Perpendicular(axis)*Cos(1.61f*t);
        l.Line(at-axis*1.17f,at+axis*1.17f,.119f,c.Base,a);
        Arc(l,at,x,y*.43f,.11f,6.17f,.103f,Pigment.Bronze,a,false,false,r*.49f);
        Arc(l,at,axis,trace,0,6.26f,.086f,c,a,false,false,r*.37f);
        Arc(l,at,x*.91f,y*.93f,.31f,6.16f,.077f,Pigment.Bronze,a);
        var sight=axis*Sin(t)+trace*Cos(t);
        l.Line(at-sight*.61f,at+sight,.13f,c.Lit,a);
        Gloss(l,at+sight,.13f*r,.79f,c,a);
        StarCore(l,at,.29f*r,t,c,a);
    }

    /// <summary>引星的来光自天际斜切，着力点是曲折飞行的星核，不延着光柱增加判定。</summary>
    internal static void Starlance(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        Trail(l,p,4.03f*r,.149f*r,c,a,.17f);
        var ray=new Vector2(-.61f,1.87f)*r;
        Facet(l,p.At,p.At+ray,p.Y*.27f,c,a*.71f,p.Behind);
        StarCore(l,p.At,.89f*r,t*5.31f,c,a,p.Behind);
        var off=p.Y*(.47f*Sin(t*7));
        Glint(l,p.At+ray*.67f+off,.34f*r,t,c,a,p.Behind);
        Shade(l,new(p.At.x,p.Ground),r,a,Max(0,p.At.y-p.Ground));
    }

    /// <summary>星标贴着地面立起刻尺，沿实际照查的直线分出光钉。</summary>
    internal static void FixedStar(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        Armillary(l,p.At+Vector2.up*.96f,.59f,p.Time,t,c,a);
        if(p.Section.sqrMagnitude<.01f)return;
        l.Line(p.At,p.At+p.Section,.079f,c.Fleck,a,true);
        for(int i=1;i<=5;i++)
        {
            var q=p.At+p.Section*(i*.2f);
            var h=Vector2.up*(.31f+.63f*Sin(PI*t));
            l.Part(q.y-p.Ground);
            l.Line(q,q+h,.074f,c.Lit,a);
            Glint(l,q+h,.26f,t,c,a);
            l.Line(q-p.Y*.23f,q+p.Y*.23f,.11f,c.Core,a,true);
        }
    }

    /// <summary>步斗的七个节点只取人物确实走过的路程。少走三步，便少留三点。</summary>
    internal static void SevenSteps(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){StarCore(l,p.At,.47f,p.Time,c,p.Working);return;}
        var prev=new Vector2(p.At.x,p.Ground);
        for(int i=0;i<7;i++)
        {
            var foot=p.Path.Behind(i*.74f,out float rest);
            if(rest>0)break;
            float a=p.Working*(1-i*.104f);
            var q=(Vector2)foot+p.Y*(i%2==1?.19f:-.21f);
            l.Part(q.y-p.Ground);
            l.Line(prev,q,.071f,c.Lit,a,true);
            StarCore(l,q,.31f,2*p.Time+i,c,a,true);
            if(i==0)l.Line(q,p.At,.08f,c.Fleck,a);
            prev=q;
        }
    }

    /// <summary>星辉复核后再合衣，天光不合只见空晷，不能提前画护身成功。</summary>
    internal static void FittedSky(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        bool covered=(p.Contents&(int)PracticeStep.Effective)!=0;
        var q=p.At+(p.ActionAge<0?Vector2.zero:p.Section);
        l.Part(q.y-p.Ground);
        Armillary(l,q+Vector2.up*1.61f,.71f,p.Time,t,c,a);
        if(!covered)return;
        for(int j=-1;j<=1;j+=2)
        {
            var root=p.At+Vector2.up*1.38f;
            var edge=new Vector2(j*.89f,-.21f);
            Drape(l,root,edge,Vector2.down*1.07f*t,.17f,p.Time,c,a,2,true);
            for(int i=0;i<3;i++)
                Glint(l,root+edge*(.31f+.29f*i)+Vector2.down*(t*.34f*i),.21f,t,c,a);
        }
    }

    /// <summary>陨铁先见地影，碎石晚半拍追上。击地火星服从实伤回执。</summary>
    internal static void MeteorCore(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        // 地影由实有飞行截面投出。只从经过的位置取尾焰方向，蓄力时可先见岩壳。
        var back=(-p.X+Vector2.up*1.53f).normalized;
        if(p.Path is { Knots:>1 } trace)
        {
            var wake=InkPose.Project(trace[1])-p.At;
            if(wake.sqrMagnitude>.001f)back=wake.normalized;
        }
        float fire=p.ActionAge<0?p.Phase*.49f:.49f+.51f*Window(p.Phase,0,.23f);
        float roll=p.ActionAge<0?1.17f*p.Phase:1.17f+p.Time*(1.71f+p.Phase*1.37f);
        Trail(l,p,r*3.76f,.39f*r,c,a,.16f);
        l.Part(.07f*r);
        Blaze(l,p.At,back,r*(.71f+.63f*fire),p.Time,Pigment.Flame,a*fire,p.Behind);
        for(int j=0;j<3;j++)
        {
            var q=p.At+back*r*(.73f+.46f*j)+Vector2.Perpendicular(back)*r*(.39f*Sin(5*p.Time+j*3));
            Crag(l,q,r*(.23f-.041f*j),p.Time*3+j,RockGrain.Ironstone,a*fire,p.Behind);
        }
        var iron=new InkPose(p.At,Vector2.right*(r*.872f),Vector2.up,p.Time,roll,p.Scale,p.Seed,
            extrusion:p.X.normalized,ground:p.Ground);
        InkPatterns.StoneShell(l,iron,RockGrain.Ironstone,a,false,p.Behind,fire);
        l.Part(-.73f*r);
        Glint(l,p.At-back*r*.61f,.34f*r,p.Time*4,c,a*fire,p.Behind);
    }

    /// <summary>移星沿原主至接收者走一条弧，原地的星点渐灭，末端才亮。</summary>
    internal static void PassStarlight(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*1.53f;
        if(t==0){StarCore(l,q,.46f,p.Time,c,a);return;}
        var end=q+p.Section;
        Strand(l,q,end,Vector2.up*.79f,.033f,p.Time,.079f,c.Lit,a);
        for(int j=0;j<4;j++)
        {
            float u=Window(t,j*.107f,.61f+j*.107f);
            var at=Vector2.Lerp(q,end,u)+Vector2.up*(3.16f*u*(1-u));
            l.Part(u*p.Section.y);
            StarCore(l,at,.39f-j*.049f,p.Time*4+j,c,a);
        }
    }

    /// <summary>借辰记下日晷投影。只见今日的影，不预演三日后的天光。</summary>
    internal static void BrassClock(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var at=p.At+new Vector2(-1.31f,.29f);
        LuoPan(l,at,.91f,Vector2.up,.41f*t,c,a);
        var needle=at+new Vector2(.49f,1.39f);
        Facet(l,at,needle,Vector2.right*.17f,c,a);
        var end=at+Oval(2.81f+t*.61f)*.81f;
        l.Line(at,end,.139f,c.Edge,a);
        if(t>0)Glint(l,needle,.34f,t,Pigment.Glass,a);
    }

    /// <summary>斗转锁住浑轴，星点在不同倾角上从阵缘归心。</summary>
    internal static void RotatingSphere(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*.89f;
        Armillary(l,q,r*.46f,p.Time,t,c,a);
        for(int j=0;j<7;j++)
        {
            var d=Ray(j*.897f+p.Time);
            var toe=p.At+d*r*(.91f-.53f*t);
            var hill=toe+Vector2.up*(.49f+.37f*Sin(p.Time*7+j));
            l.Part(toe.y-p.Ground);
            StarCore(l,hill,.39f,p.Time,c,a);
            l.Line(hill,q,.079f,c.Lit,.47f*a);
        }
    }

    /// <summary>周天盘从游管、一层星轮到七曜共转，最后架起双柱，主角在柱间可见。</summary>
    internal static void Planetarium(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var q=p.At+Vector2.up*r*1.83f;
        l.Part(1.37f);
        if(p.Seed==1)
        {
            var axis=Ray(1.13f+.31f*Sin(p.Time*2))*r;
            var cross=Vector2.Perpendicular(axis)*.21f;
            var near=q-axis*.63f;
            var far=q+axis*.91f;
            Plane(l,near-cross,far-cross,cross*2,c.Base,a);
            l.Line(near,far,.149f,c.Lit,a);
            Lens(l,far,cross*1.49f,.16f,p.Time,c,a);
            StarCore(l,far+axis*.43f,.239f*r,p.Time,Pigment.Bronze,a);
            return;
        }
        Armillary(l,q,r*(.74f+.17f*p.Seed),p.Time,p.Phase,c,a);
        if(p.Seed==4)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var toe=p.At+new Vector2(1.41f*j,.71f)*r;
                Plinth(l,toe,.47f*r,1.31f*r,Pigment.Bronze,a);
            }
        }
        if(p.Seed>=3)
            for(int j=0;j<7;j++)
                StarCore(l,q+Oval(p.Time+j*.897f,.71f)*r*2.09f,.29f*r,p.Time+j,c,a);
    }

    internal static void StarDust(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<4;j++)
        {
            var q=p.At+Ray(j*2.41f)*p.Phase+Vector2.up*(.37f+p.Phase);
            Glint(l,q,.24f,2*p.Phase+j,c,1-p.Phase);
        }
    }
}
