using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>田间作业从当次交割取受力点。阵泉从确实连通的地格长出。</summary>
internal static partial class Brushwork
{
    /// <summary>正当受力的那一格与施术者所指位置分开时，才补入一段从远到近的引子。</summary>
    private static void IntakeWick(InkLines l,in InkPose p,Vector2 end,in Pigment c,float a)
    {
        if(p.Section.sqrMagnitude<.29f)return;
        var from=p.At+p.Section;
        var bow=Vector2.up*Min(.81f,.27f*p.Section.magnitude);
        Strand(l,from,end,bow,.057f,p.Time,.081f,c.Lit,a*.59f,true);
        Drop(l,from,end,bow,Window(p.Phase,0,.37f),.117f,c,a);
    }

    /// <summary>催生从领受灵力的根部破土，先有嫩茎，再是两轮子叶。空地无苗。</summary>
    internal static void SeedlingLadder(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        float r=p.Scale*Min(1.57f,.83f+.19f*p.Extrusion.x);
        var root=p.At;
        IntakeWick(l,p,root,c,a);
        Shade(l,root,.49f*r,a);
        var d=new Vector2(.21f*Sin(p.Time*7),1.51f)*r;
        var last=root;
        for(int i=0;i<4;i++)
        {
            float t=Window(p.Phase,.097f*i,.31f+.099f*i);
            if(t==0)break;
            int sign=i%2==0?-1:1;
            var joint=last+d*(.24f*t)+Vector2.right*(sign*.077f*r*t);
            Spine(l,last,joint,new(sign*.046f*r,0),r*(.137f-i*.022f),c,a);
            var tip=joint+new Vector2(sign*.61f,.63f-.47f*t)*t*r;
            Leaf(l,joint,tip,.21f*r*t,1.71f-1.51f*t,c,a);
            l.Spot(tip,.068f*t*r,c.Core,a);
            last=joint;
        }
        Gloss(l,last,.19f*r,.81f,Pigment.Spirit,a);
    }

    /// <summary>截咒从两侧合拢镇言铜夹。唇前的半句咒文散成短划，夹口留一道朱砂印。</summary>
    internal static void PinchedWords(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working,r=p.Scale;
        float close=Window(t,0,.29f)-.079f*Sin(PI*Window(t,.29f,.47f));
        var q=p.At+Vector2.up*(.89f+.37f*Window(t,.43f,1))*r;
        IntakeWick(l,p,q,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var inner=q+Vector2.right*(j*r*(.77f-.77f*close));
            var outwards=Turn(Vector2.right*j,j*.29f*(1-close));
            var pin=inner+outwards*.41f*r;
            var clasp=Vector2.Perpendicular(outwards)*j*.31f*r;
            var top=pin+Vector2.up*.11f*r;
            l.Between(T.JadeClasp,top-clasp,top+clasp,-j*.93f*r,a);
            var tail=pin+outwards*.31f*r;
            var end=tail+outwards*.43f*r+Vector2.up*.27f*r*Sin(t*9+j);
            Strand(l,tail,end,Vector2.down*.17f*r,.049f,p.Time,.117f*r,c.Lit,a);
            Gloss(l,end,.091f*r,.71f,c,a);
            for(int i=0;i<3;i++)
            {
                var d=Ray(j*(.69f+i*.47f));
                var drop=q+d*(.59f+.63f*t)*r-Vector2.up*(t*t)*r;
                l.Line(drop,drop+Turn(d,t*9)*.21f*r,.081f,c.Lit,a*close);
            }
        }
        if(close>.87f)Wax(l,q+Vector2.up*.11f*r,r*.31f,close,Pigment.Flame,a,1);
    }

    /// <summary>助炉送火。风箱的折面压扁，熔芯才随这一道力变亮。</summary>
    internal static void ForgeBellows(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase,a=p.Working;
        var dir=p.X.x>=0?Vector2.right:Vector2.left;
        float squeeze=Window(t,.079f,.39f)-.31f*Window(t,.51f,.89f);
        var mouth=p.At+Vector2.up*(.81f*r)+dir*.29f*r;
        var joint=mouth-dir*.57f*r;
        IntakeWick(l,p,joint,c,a);
        var edge=joint-dir*((1.17f-.51f*squeeze)*r);
        var gap=Vector2.up*((.39f-.24f*squeeze)*r);
        var mid=(edge+joint)*.5f;
        l.Face(joint,edge-gap,edge+gap,Pigment.Bronze.Edge,a);
        for(int i=-1;i<=1;i+=2)
        {
            var pivot=mid-gap*(.47f*i);
            var blade=Vector2.up*.19f*r-dir*gap.y*.29f*i;
            l.Between(T.BellowsLeaf,pivot-blade,pivot+blade,-dir.x*(1.21f-.51f*squeeze)*r,a);
        }
        Shade(l,p.At+dir*.29f*r,.59f*r,a);
        l.Picture(T.FurnaceMouth,mouth,1.33f*r,.037f*Sin(9*t),a);
        Gloss(l,mouth-Vector2.up*.09f*r,.187f*r,.73f,c,a*squeeze);
        var throat=mouth+Vector2.up*.37f*r;
        Blaze(l,throat,Vector2.up,.53f*r*squeeze,t*3,c,a);
        Embers(l,throat,dir*.39f*r,.57f*r,1.29f*r*squeeze,7,t*1.43f,c,a);
    }

    /// <summary>春泉的水脉自下而上顶出圆润的泉眼。遇到缺失的作用格不补水。</summary>
    internal static void RisingBrooks(InkLines l,in InkPose p,in Pigment c)
    {
        float v=Repeat(p.Time/.75f-(p.Seed&7)*.083f,1);
        float a=p.Working*(.49f+.47f*Sin(v*PI));
        float r=.31f+.13f*v;
        var baseAt=p.At;
        l.Spot(baseAt,r,c.Mid,a*.63f,true,.59f);
        Arc(l,baseAt,new(r,0),new(0,r*.59f),v*PI,4.09f,.083f,c,a,true,true);
        var tip=baseAt+new Vector2(.14f*Sin(v*5),.78f)*Sin(PI*v);
        Spine(l,baseAt,tip,p.Y*.14f,.19f,c,a,true);
        Gloss(l,tip,.16f,1.17f,c,a,true);
    }

    /// <summary>环泉只在有水的弧段生萍。以阵心为准，叶尖顺流翻面，中心保持空白。</summary>
    internal static void TurningEddies(InkLines l,in InkPose p,in Pigment c)
    {
        float v=Repeat(p.Time/.75f+Atan2(p.X.y,p.X.x)/PI,1);
        float a=p.Working,r=.46f;
        var from=p.At-p.Y*r;
        var end=p.At+p.Y*r;
        var bow=p.X*.137f;
        Strand(l,from,end,bow,.051f,p.Time,.13f,c.Lit,a*.73f,true);
        var q=Vector2.Lerp(from,end,v)+bow*4*v*(1-v);
        float edge=Sin(PI*v);
        if((p.Seed&2)==0)
            Leaf(l,q,q+p.Y*.37f-p.X*.16f,.18f,v*2.67f,Pigment.Spirit,a*edge,true);
        else Gloss(l,q,.141f,.71f,c,a*edge,true);
    }

    /// <summary>唤灵提着半盏灯，松手时灯焰向将要落地的方向偏斜。</summary>
    internal static void SpiritLure(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.29f,.49f);
        var loop=m.Hand+Vector2.up*.23f;
        var q=loop-Vector2.up*.61f+m.X*(Sin(m.Angle*7)*.24f);
        l.Line(loop,q,.071f,c.Edge,m.Amplitude);
        l.Picture(T.TempleLight,q,.71f,m.Angle*.31f,m.Amplitude);
        var flame=q+Vector2.up*.19f+m.X*.89f*m.Out;
        Gloss(l,flame,.17f+.1f*m.Open,1.33f,c,m.Amplitude);
        Spine(l,q,flame,Vector2.up*.29f,.11f,c,m.Amplitude);
    }

    /// <summary>真正落地的灵体留下半爿破壳，残片向两侧坠回原处。</summary>
    internal static void BrokenEgg(InkLines l,in InkPose p,in Pigment c)
    {
        float open=Window(p.Phase,0,.41f);
        float a=1-p.Phase;
        Shade(l,p.At,.69f,a);
        for(int j=0;j<6;j++)
        {
            var d=Ray(j*PI/3);
            var root=p.At+d*(.43f+.29f*open);
            var tip=root+d*(open*.51f)+Vector2.up*(1.21f-open*.86f);
            l.Part(root.y-p.Ground);
            Facet(l,root,tip,Vector2.Perpendicular(d)*.33f,c,a,d.y>0);
            l.Spot(tip+Vector2.up*.41f*Sin(PI*p.Phase),.091f,c.Core,a);
        }
    }
}
