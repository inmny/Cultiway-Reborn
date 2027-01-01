using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>茶叶、杯盏、壶嘴和分出的茶汤取自同一份受领名单，落空不画满盏。</summary>
internal static partial class Brushwork
{
    /// <summary>盏口比底足宽，白瓷外有一线青釉。杯内明暗随浸出的茶汤变化。</summary>
    private static void Saucer(InkLines l,Vector2 toe,float r,float fill,in Pigment c,float a)
    {
        var x=Vector2.right*r;var y=Vector2.up*r;
        Shade(l,toe,r*.91f,a);
        Gloss(l,toe,r*.83f,.29f,c,a);
        var lip=toe+y*.59f;
        var baseAt=toe+y*.09f;
        l.Spot(baseAt,.47f*r,"#485768",a,false,.41f);
        l.Face(baseAt-x*.39f,lip-x,lip+x,"#82a8a6",a);
        l.Face(baseAt+x*.39f,baseAt-x*.39f,lip+x,"#709491",a);
        l.Face(baseAt-x*.26f,lip-x*.76f,lip+x*.13f,"#c6e2d9",a);
        Arc(l,baseAt+y*.24f,x*.74f,y*.26f,PI,PI,.083f,c,a);
        l.Spot(lip,r,"#fff6d8",a,false,.43f);
        l.Spot(lip,r*.83f,"#769e98",a,false,.38f);
        if(fill<=0)return;
        var centre=lip-y*.091f*(1-fill);
        l.Spot(centre,r*(.51f+.27f*fill),c.Mid,a,false,.37f);
        l.Line(centre-x*.41f,centre-x*.09f,.072f,c.Core,a*fill);
        l.Spot(centre+x*.31f,r*.11f,c.Lit,a*fill);
    }

    /// <summary>盏上热气向上飘散。偏移在根部最小，离开器口后才受风。</summary>
    private static void Steam(InkLines l,Vector2 mouth,float r,float time,float wind,in Pigment c,float a)
    {
        for(int i=-1;i<=1;i++)
        {
            float u=Repeat(time*1.43f+i*.31f,1);
            var q=mouth+new Vector2(i*.21f+wind*u,u*.67f)*r;
            var tip=q+new Vector2(.19f*Sin(4*time+i)+wind*.67f,.72f)*r;
            Strand(l,q,tip,Vector2.right*.13f*r*Sin(2*i+6*time),.037f,time,.078f,c.Fleck,a*(1-u));
        }
    }

    /// <summary>茶壶的把、嘴、身盖分别随腕倾斜，壶流从真正的嘴端发出。</summary>
    private static Vector2 Kettle(InkLines l,Vector2 centre,float r,float tip,in Pigment c,float a)
    {
        var x=Ray(-tip)*r;var y=Vector2.Perpendicular(x);
        var handle=centre-x*.68f+y*.14f;
        Arc(l,handle,x*.47f,y*.42f,.39f,5.69f,.139f*r,c,a);
        var mouth=centre+x*1.31f+y*.53f;
        Spine(l,centre+x*.51f,mouth,-y*.13f,.199f*r,c,a,false,.49f);
        Gloss(l,centre,.86f*r,.79f,c,a);
        Gloss(l,centre+y*.61f,.53f*r,.47f,c,a);
        Gloss(l,centre+y*.81f,.13f*r,.89f,Pigment.Bronze,a);
        return mouth;
    }

    /// <summary>以杯为泉眼，泉水由实判定最外圈向内回卷，回澜时逆转。</summary>
    internal static void DrawPool(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        Saucer(l,p.At+Vector2.right*.74f,.71f,t,c,a);
        if(p.ActionAge<0)return;
        float r=p.Scale*(1-BeatShape.Wave(t,(p.Contents&4)!=0));
        float half=Acos(Clamp(p.Section.x,-1,1));
        for(int j=0;j<2;j++)
            Arc(l,p.At,p.X*(r+.24f*j),p.Y*(r+.24f*j),-half,half*2,.181f-j*.071f,
                j==0?Pigment.Glass:c,a,true,true);
        for(int j=0;j<8;j++)
        {
            float q=half*Sin(1.81f*j+t*1.61f);
            var x=Turn(p.X,q);
            var d=x*r;
            var toe=p.At+d;
            l.Part(d.y);
            Spine(l,toe,toe-x*.39f+Vector2.up*(.31f+.24f*Sin(17*t+j)),x*.23f,.139f,Pigment.Glass,a);
            if(j%2==0)Leaf(l,toe,toe+Vector2.Perpendicular(x)*.54f,.134f,t*8+j,c,a);
        }
    }

    /// <summary>煎雪先裹一撮青芽，外缘雪晶在下坠途中融化，水汽向后翻。</summary>
    internal static void SnowCap(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase,a=p.Working;
        Trail(l,p,2.49f*r,.129f*r,c,a,.21f);
        var bud=p.At+p.X*(.39f*r);
        Leaf(l,p.At-p.X*r*.69f,bud,r*.31f,p.Time*7,Pigment.Spirit,a,p.Behind);
        for(int j=0;j<6;j++)
        {
            var x=Ray(j*1.047f+p.Time*4);
            var tip=p.At+x*r*(.91f-.39f*t);
            l.Line(p.At,tip,.083f,c.Core,a,p.Behind);
            for(int k=-1;k<=1;k+=2)
            {
                var joint=Vector2.Lerp(p.At,tip,.57f);
                l.Line(joint,joint+Turn(x,k*.81f)*r*.29f,.067f,c.Lit,a,p.Behind);
            }
        }
        Shade(l,new(p.At.x,p.Ground),r,a,Max(0,p.At.y-p.Ground));
    }

    /// <summary>清茶向外推开浊气。先见茶盖挑开，后见头上的一缕清白。</summary>
    internal static void LiftHaze(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var at=p.At+(t>0?p.Section:Vector2.zero);
        l.Part(at.y-p.Ground);
        var cup=at+new Vector2(-.74f,.51f);
        Saucer(l,cup,.57f,.79f,c,a);
        Gloss(l,cup+new Vector2(.56f*t,.49f+.61f*t),.51f,.41f,c,a);
        if(t>0)Steam(l,cup+Vector2.up*.34f,1.21f,p.Time,.64f,c,a);
    }

    /// <summary>入口极淡，气息回暖时才在受者身后抽出两片回芽。</summary>
    internal static void SecondBrew(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+(t>0?p.Section:Vector2.zero);
        l.Part(q.y-p.Ground);
        var leaf=q+Vector2.up*.67f;
        float ready=Window(t,.33f,.78f);
        Gloss(l,leaf,.22f+ready*.17f,.89f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var end=leaf+new Vector2(.81f*j,.71f)*ready;
            Leaf(l,leaf,end,.29f*ready,2*t,c,a);
        }
    }

    /// <summary>散瘴借香风沿扇口扫开，显形只照到实际被解除藏匿的人。</summary>
    internal static void FragrantAir(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working,r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        Blossom(l,p.At+Vector2.up*.71f,.54f,t,p.Time,a);
        if(p.ActionAge<0)return;
        float half=Acos(Clamp(p.Section.x,-1,1));
        for(int j=0;j<6;j++)
        {
            var d=Turn(p.X,half*(j*.37f-.96f));
            var q=p.At+d*r+Vector2.up*.47f;
            l.Part(d.y*r);
            var y=Vector2.Perpendicular(d);
            Strand(l,q-d*.81f,q,y*.23f,.094f,p.Time,.089f,c.Fleck,a);
            Leaf(l,q,q+Turn(d,Sin(7*t+j))*.41f,.163f,t*4,c,a);
        }
    }

    /// <summary>定神一叶悬在眉上，风停后叶尖不再颤动。</summary>
    internal static void LoneBud(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var toe=p.At+(p.ActionAge<0?Vector2.zero:p.Section);
        l.Part(toe.y-p.Ground);
        var baseAt=toe+Vector2.up*(1.34f+.46f*t);
        var tip=baseAt+Ray(1.31f+.92f*Sin(13*t)*(1-t))*.91f;
        Leaf(l,baseAt,tip,.31f,t*7,c,a);
        Glint(l,tip,.37f*t,t,c,a);
    }

    /// <summary>一壶只画一次。多位实际受领者按顺序分流，各自杯内的水位随落茶上升。</summary>
    internal static void PouringTea(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        int step=p.Contents>1?(int)p.Extrusion.y:0;
        var centre=p.At+new Vector2(-.91f,1.39f);
        float tip=.34f+.61f*Sin(t*PI);
        var spout=step==0?Kettle(l,centre,.69f,tip,c,a):centre+Ray(-tip)*.91f+Ray(1.57f-tip)*.37f;
        if(t==0)return;
        var q=p.At+p.Section+new Vector2(.47f,.46f);
        float f=Window(t,.047f*step,.59f+.047f*step);
        l.Part(p.Section.y);
        Saucer(l,q,.56f,f,c,a);
        if(f>0&&f<1)
            Strand(l,spout,Vector2.Lerp(spout,q+Vector2.up*.34f,f),Vector2.up*.51f,.021f,p.Time,.119f,c.Lit,a);
        Steam(l,q+Vector2.up*.39f,.79f,p.Time,.19f,c,a*f);
    }

    /// <summary>洗尘从盏中铺出一潭，青叶轻浮，脉冲走过才荡起水线。</summary>
    internal static void JadePond(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        l.Spot(p.At,r,c.Mid,a*.28f,true,.93f);
        float fade=1-p.Phase;
        Arc(l,p.At,Vector2.right*r*p.Phase,Vector2.up*r*p.Phase,.31f,5.81f,.091f,c,a*fade,true);
        for(int i=0;i<5;i++)
        {
            var d=Ray(i*1.257f+.74f*p.Time);
            var q=p.At+d*r*.74f;
            Leaf(l,q,q+Vector2.Perpendicular(d)*.66f,.21f,p.Time+i,c,a,true);
        }
        Saucer(l,p.At+Vector2.up*.37f,.71f,.93f,c,a);
    }

    /// <summary>茶烟从石亭下升起，亭边煮雪，亭外一盏沉浮。</summary>
    internal static void MistPavilion(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;var q=p.At+Vector2.up*1.39f*r;
        l.Part(r);
        if(p.Seed>=3)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var post=q+Vector2.right*1.21f*j*r;
                l.Line(post,post+Vector2.up*1.47f*r,.19f*r,Pigment.Rock.Base,a);
            }
            Roof(l,q+Vector2.up*1.47f*r,1.91f*r,.61f*r,.41f,c,a);
        }
        Saucer(l,q,r*(p.Seed==1?.83f:1.21f),a,c,a);
        Steam(l,q+Vector2.up*.61f*r,r,p.Time,.31f,c,a);
        if(p.Seed==2)
        {
            // 一芽两叶在盏上舒开，回澜沿着相反的方向收叶。
            float bloom=1-Abs(2*p.Phase-1);
            var bud=q+Vector2.up*r*(.71f+.17f*Sin(6*p.Time));
            for(int j=-1;j<=1;j+=2)
                Leaf(l,bud,bud+new Vector2(j*(.33f+.53f*bloom),.86f-.37f*bloom)*r,
                    .17f*r,.43f+.37f*bloom,Pigment.WildBough,a);
            Facet(l,bud,bud+Vector2.up*.91f*r,Vector2.right*r*.17f,Pigment.Glass,a);
        }
        if(p.Seed==4)
        {
            var lip=Kettle(l,q+new Vector2(-1.31f,1.13f)*r,.71f*r,.34f+p.Phase*.81f,Pigment.Rock,a);
            Strand(l,lip,q+Vector2.up*.61f*r,Vector2.up*.21f,.064f,p.Time,.11f,c.Lit,a);
        }
    }
}
