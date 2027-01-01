using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>虫翅要比腹节快，行蛊与归巢分开。供养、孵化与反哺只读真实契约结果。</summary>
internal static partial class Brushwork
{
    /// <summary>头、胸甲、腹节和两对薄翅沿朝向独立转动。远处先舍掉足和翅脉。</summary>
    private static void Beetle(InkLines l,Vector2 at,Vector2 d,float r,float t,in Pigment c,float a,bool wing=true,bool rear=false)
    {
        var x=d*r;var n=Vector2.Perpendicular(x);
        if(wing)for(int j=-1;j<=1;j+=2)
        {
            float q=t*31+j*.51f;
            var tip=at+n*(j*(.54f+.63f*Abs(Sin(q))))-x*.36f+Vector2.up*(r*.33f*Cos(q));
            l.Face(at+x*.26f,tip,at-x*.41f,c.Fleck,.68f*a,rear);
            l.Line(at,tip,r*.109f,c.Core,a,rear);
            if(l.Detail>.61f)l.Line(at,tip-x*.31f,.086f*r,c.Lit,a,rear);
        }
        if(r>.31f && l.Detail>.46f)
        for(int j=-1;j<=1;j+=2)
        for(int i=-1;i<=1;i++)
        {
            var root=at+x*(.27f*i);
            var knee=root+n*(.42f*j);
            var toe=knee+x*(.17f*Sin(i+t*18))-.27f*x+n*(.16f*j);
            l.Line(root,knee,.094f*r,c.Base,a,rear);
            l.Line(knee,toe,.071f*r,c.Edge,a,rear);
        }
        Spine(l,at,at-x*.99f,n*(.11f*Sin(12*t)),r*.37f,c,a,rear);
        Gloss(l,at,r*.41f,.92f,c,a,rear);
        l.Spot(at+x*.46f,r*.26f,c.Edge,a,rear);
        l.Spot(at+x*.51f+n*.14f,r*.12f,c.Core,a,rear);
    }

    /// <summary>飞蛊从袖内弹出，腹针落在气流后侧。</summary>
    internal static void Stinger(InkLines l,in InkPose p,in Pigment c)
    {
        var x=p.X;
        float a=p.Working,r=p.Scale;
        Trail(l,p,r*2,.09f,c,a,.19f);
        Beetle(l,p.At,x,r*1.26f,p.Time+p.Seed*.29f,c,a,p.ActionAge>=0||p.Phase>.66f,p.Behind);
        var end=p.At-x*(r*1.53f);
        l.Line(end,end+x*r*.51f,.103f,c.Lit,a,p.Behind);
    }

    /// <summary>噬灵蛊贴低空折行，口器前伸。灵珠另读实际被蚕食的余量。</summary>
    internal static void Weevil(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale*1.34f;
        Beetle(l,p.At,p.X,r,p.Time,c,p.Working,false,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            var root=p.At+p.X*(.34f*r);
            var tip=root+p.X*r+p.Y*(.32f*j*Sin(p.Time*15));
            Spine(l,root,tip,p.Y*(j*.29f),.119f,c,p.Working,p.Behind);
        }
        Shade(l,new(p.At.x,p.Ground),r,p.Working);
    }

    /// <summary>惑心蛊的蛾背在两翅间张开人眼。</summary>
    internal static void PoisonMoth(InkLines l,in InkPose p,in Pigment c)
    {
        var d=Turn(p.X,.19f*Sin(13*p.Time));
        Moth(l,p.At,d,p.Scale*1.46f,p.Time*11,c,p.Working,p.Behind);
        Pupil(l,p.At,p.Y.normalized,p.Scale*.62f,Abs(Sin(8*p.Time)),Sin(p.Time*5),Pigment.Bronze,p.Working,p.Behind);
    }

    /// <summary>同命牵线的两端固定在本人与实际得血的本命蛊。没有交割时只留胸前一跳。</summary>
    internal static void TwinHeart(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var source=p.At+Vector2.up*.62f;
        if(p.ActionAge<0){Gloss(l,source,.18f+.12f*Sin(t*PI),1,c,a);return;}
        var dest=p.At+p.Section+Vector2.up*.32f;
        float h=.47f+1.13f*Clamp01(1-p.Section.magnitude*.24f);
        var bow=Vector2.up*h;
        float pulse=Sin(t*PI*3);pulse*=pulse;
        var root=source+Vector2.up*.32f;
        var target=dest+Vector2.up*.33f;
        Strand(l,root,target,bow*.54f,.124f,p.Time*12,.053f,"#682035",a);
        for(int j=0;j<3;j++)
        {
            float u=SmoothStep(0,1,Clamp01(t*1.38f-j*.159f));
            var drop=Vector2.Lerp(root,target,u)+bow*Sin(PI*u);
            l.Part(p.Section.y*u-.21f);
            float r=(.28f+.144f*Clamp01(p.Extrusion.x/12))*(1-j*.26f);
            var d=(p.Section+Vector2.up*(h*PI*Cos(PI*u))).normalized;
            if(j==0)Beetle(l,drop,d,r*1.64f,p.Time,c,a);
            else Gloss(l,drop,r*.76f,1.12f,c,a);
        }
        l.Part(-.29f);
        Gloss(l,root,.21f+(.19f*pulse),.87f,c,a*(1-t));
        l.Part(p.Section.y-.23f);
        float bloom=Window(t,.49f,.8f);
        Arc(l,target,Vector2.right*(.39f+.27f*bloom),Vector2.up*.37f,t*9,5.37f,.111f,c,bloom*a);
        Gloss(l,target,.187f+.19f*pulse,1.04f,c,a*bloom);
    }

    /// <summary>背翅先振，前足随之钩合。由下而上搭出活甲，留出正脸。</summary>
    internal static void Carpet(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=Clamp(p.Scale,.88f,1.53f);
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<4;i++)
        {
            float t=p.ActionAge<0?p.Phase*.26f:.26f+.74f*p.Phase;
            float q=Window(t,i*.069f,.51f+i*.107f);
            float hop=Sin(PI*q);
            var d=new Vector2(j*(1.45f+.09f*i-q*(1.12f-i*.072f)),.07f*i+.71f*hop+.22f*i*q);
            var at=p.At+d*r;
            l.Part(i%2==0?.17f:-.23f);
            var axis=Turn(Vector2.up,j*(1.31f-q*1.97f));
            Beetle(l,at,axis,(.41f+.049f*i)*r,p.Time+i*.37f,c,a,q<.78f);
            if(q>.63f)
            {
                var side=Vector2.right*(j*.27f*r);
                Facet(l,at-Vector2.up*.33f,at+axis*.34f,side,c,a*Window(q,.63f,1));
                l.Line(at,at+side,.076f,c.Fleck,a);
            }
        }
    }

    /// <summary>孵化时卵壳从中间错开，露出的幼蛊由实体接替。</summary>
    internal static void Hatch(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var root=p.At+(p.ActionAge<0?Vector2.zero:p.Section);
        l.Part(root.y-p.Ground);
        Shade(l,root,.57f,a);
        for(int j=-1;j<=1;j+=2)
        {
            var low=root+Vector2.right*(j*(.06f+t*.56f));
            var tip=low+Vector2.up*(.86f-t*.54f)+Vector2.right*(j*t*.23f);
            Spine(l,low,tip,new Vector2(j*.27f,0),.21f,c,a);
        }
    }

    /// <summary>巢心由六个小室相抱。归巢时先见蜂道，再见巢门逐次合拢。</summary>
    internal static void Nest(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase,r=p.Scale;
        for(int i=0;i<6;i++)
        {
            float angle=i*PI/3;
            var d=Ray(angle);
            var gate=p.At+Oval(angle)*.44f;
            var toe=p.At+d*Lerp(r,.48f,t);
            l.Part(gate.y-p.Ground);
            Gloss(l,gate,.25f,.81f,Pigment.Bronze,a);
            l.Spot(gate,.123f*(1-t*.73f),c.Edge,a);
            if(p.ActionAge<0)continue;
            l.Line(toe,gate,.061f,c.Fleck,.34f*a,true);
            l.Part(toe.y-p.Ground);
            Beetle(l,toe+Vector2.up*(.16f+.51f*Sin(PI*t)),-d,.25f,p.Time+i,c,a);
        }
    }

    /// <summary>两路虫潮以相反速度盘成瘴。近景保留头胸和振翅，远景仅削减次要小虫。</summary>
    internal static void DancingGnats(InkLines l,in InkPose p,in Pigment c)
    {
        int n=l.Detail<.38f?3:7;
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<n;i++)
        {
            float u=(i+.42f)/n;
            float angle=p.Time*(j>0?2.96f:-1.97f)+u*6.3f;
            var axis=Ray(angle);
            var foot=p.At+axis*(p.Scale*u);
            float lift=.33f+.28f*Sin(p.Time*6+i*2.38f);
            l.Spot(foot,.46f,c.Mid,p.Working*.19f,true,.81f);
            l.Part(foot.y-p.Ground);
            Beetle(l,foot+Vector2.up*lift,Vector2.Perpendicular(axis)*j,.24f+lift*.11f,p.Time+i,c,p.Working,i%3==0);
        }
    }

    /// <summary>蛊后从茧状的腹节中逐步展翅，腹纹只按在场份数点亮。</summary>
    internal static void SwarmQueen(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*1.77f;
        float r=p.Scale;
        l.Part(1.1f);
        Beetle(l,at,Vector2.up,r,p.Time*.24f,c,p.Working,p.Seed>=2);
        // 腹节不随阵势缩短。有蛊出巢时对应的翼斑变暗，折损时只少它所占的那一节。
        var brood=new RankLine(p,l.Detail<.36f?6:14);
        for(int i=0;i<brood.Slots;i++)
        {
            if(!brood.Present(i))continue;
            float side=brood.Slots==1?0:i%2==0?-1:1;
            float row=i/2;
            var origin=at+new Vector2(side*(.26f-.019f*row),.29f-.21f*row)*r;
            float lift=brood.Open(i);
            float s=r*(.211f-.012f*row);
            var wing=new Vector2(side*(.32f+.17f*Sin(p.Time*7+i)),.19f);
            var tip=origin+wing*r*(.47f+lift*.73f);
            bool flying=!brood.Waiting(i);
            if(side!=0)Facet(l,origin,tip,Vector2.Perpendicular(wing)*s,c,p.Working*(flying?.38f:.88f));
            Gloss(l,origin,s*(flying?.71f:1),.67f,c,p.Working);
        }
        if(p.Seed<3)return;
        for(int i=-1;i<=1;i+=2)
        {
            var root=at+Vector2.right*i*r*.31f;
            var tip=at+new Vector2(i*1.44f,1.29f)*r;
            Spine(l,root,tip,new Vector2(-.37f*i,.33f),.14f,c,p.Working);
            Pupil(l,tip,Turn(Vector2.right,i*.61f),r*.41f,.87f,p.X.x,Pigment.Bronze,p.Working);
        }
    }

    /// <summary>实有毒痕。</summary>
    internal static void VenomBead(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j+=2)
            Gloss(l,p.At+new Vector2(t*.23f*j,.79f-.73f*t*t),.16f,.84f,c,1-t);
    }

    /// <summary>得养的脉息。</summary>
    internal static void BloodPulse(InkLines l,in InkPose p,in Pigment c)
    {
        var focus=p.At+Vector2.up*.46f;
        var reach=.76f*Sin(PI*p.Phase);
        Spine(l,focus-Vector2.right*reach,focus+Vector2.right*reach,Vector2.up*.32f,.092f,c,1-p.Phase);
    }

    /// <summary>甲衣裹合。</summary>
    internal static void ShieldBack(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var off=Vector2.right*(j*(.74f-p.Phase*.51f));
            Facet(l,p.At+off,p.At+off+Vector2.up*.91f,off*.37f,c,1-p.Phase);
        }
    }

    /// <summary>裂开的卵壳落在真实子代身边。</summary>
    internal static void CrackShell(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<5;j++)
        {
            var axis=Ray(j*1.257f);
            var at=p.At+axis*p.Phase*.61f+Vector2.up*(.46f*Sin(p.Phase*PI));
            Facet(l,at,at+axis*.26f,Vector2.Perpendicular(axis)*.12f,c,1-p.Phase);
        }
    }
}
