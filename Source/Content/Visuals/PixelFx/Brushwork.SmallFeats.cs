using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>真正在术者掌中相合的部件与已经到达对手、器物和地块的术身分开。</summary>
internal static partial class Brushwork
{
    /// <summary>温灯从手里向外送出。两条流苏落得比灯身慢，真正驱走虚弱才有暖光回肩。</summary>
    internal static void WarmTassels(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.17f);
        var q=m.Hand+Vector2.up*.31f;
        Lantern(l,q,.71f,m.Angle,c,m.Amplitude,true);
        for(int j=-1;j<=1;j+=2)
        {
            var pin=q+new Vector2(.23f*j,-.29f);
            var end=pin-p.X*(m.Out*.57f+.17f*Sin(m.Angle*7))+Vector2.down*.49f;
            Strand(l,pin,end,m.Y*.24f*j,.071f,m.Angle,.094f,c.Lit,m.Amplitude);
            Gloss(l,end,.11f,.79f,c,m.Amplitude);
        }
    }

    /// <summary>续步从受伤的足跟起两片夹板，最后抽掉支撑，不替受助者虚画一段脚印。</summary>
    internal static void WillowSplint(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?Window(p.Phase,0,.81f):1;
        var heel=p.At;
        Shade(l,heel,.41f,p.Working);
        var x=Vector2.right*(.49f-.29f*t);
        for(int i=-1;i<=1;i+=2)
        {
            var pivot=heel+x*i;
            var d=Turn(Vector2.up,-i*(1-t)*.83f);
            Lamina(l,pivot,d,.49f,1-t,c,p.Working);
            l.Line(pivot,pivot+d*.79f,.067f,Pigment.Rock.Lit,p.Working);
        }
        var band=heel+Vector2.up*(.69f*t);
        Arc(l,band,x*1.49f,Vector2.up*.149f,0,6.28f*t,.077f,c,p.Working);
    }

    /// <summary>伏藤从手腕摘开束环，四枚卷曲触须先散入泥下，再由原来贴地的蔓鞭出手。</summary>
    internal static void BindweedCoil(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.36f);
        var root=m.Hand-Vector2.up*.39f;
        float squeeze=1-.68f*m.Open;
        for(int j=-1;j<=1;j+=2)
        {
            var tip=root+m.X*m.Open*.41f+m.Y*j*(.21f+.21f*m.Open);
            Spine(l,m.Root,tip,m.Y*.31f*j,.11f,c,m.Amplitude);
            Arc(l,tip,m.X*.51f*squeeze,m.Y*j*.39f*squeeze,m.Angle*3,5.49f,.081f,c,m.Amplitude);
            Leaf(l,tip,tip+m.Y*j*.37f,.17f,m.Angle*3,c,m.Amplitude);
        }
        Knot(l,m.Hand,.29f,squeeze,Pigment.Bronze,m.Amplitude*(1-m.Open));
    }

    /// <summary>净疫把一绺草绳浸在小药盏里。药滴落下，驱疫成功才有烟叶散去。</summary>
    internal static void RueCup(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.16f);
        var q=m.Hand-Vector2.up*.27f;
        l.Picture(T.TeaCup,q,.91f,m.Out*.37f,m.Amplitude);
        var pin=m.Hand+m.Y*.41f+Vector2.up*(.21f+.67f*m.Open);
        var tip=pin-m.Y*.31f-Vector2.up*.46f;
        Twig(l,pin,tip,.111f,.91f,m.Angle*7,c,m.Amplitude);
        Drop(l,tip,q,Vector2.right*.13f,Repeat(m.Angle*1.71f,1),.13f,Pigment.Glass,m.Amplitude);
    }

    /// <summary>扬砂以掌下的一小撮砂绷起扇面。地面受墙裁切仍由原术负责。</summary>
    internal static void SandFlick(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.23f,-.19f);
        var toe=m.Hand-Vector2.up*.41f;
        Crag(l,toe,.31f*(1-.77f*m.Open),m.Angle,c,m.Amplitude);
        for(int i=-3;i<=3;i++)
        {
            var q=toe+Turn(m.X,m.Open*i*.39f)*(.11f+.57f*m.Open);
            float v=Repeat(m.Angle*1.71f+i*.14f,1);
            var h=Vector2.up*.71f*Sin(v*PI);
            var flake=Vector2.Lerp(toe,q,v)+h;
            l.Line(flake,flake+m.X*.121f,.103f,i%2==0?c.Base:c.Lit,m.Amplitude);
        }
    }

    /// <summary>石楔在真实墙根露出两道凿槽，打中建筑时沿楔尖迸裂。</summary>
    internal static void WedgeSeam(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?p.Phase*.21f:.21f+p.Phase*.79f;
        float r=p.Scale,a=p.Working;
        var toe=p.At;
        for(int j=-1;j<=1;j+=2)
        {
            var pin=toe+p.Y*.31f*r*j;
            var tip=toe+p.X*.41f*r+Vector2.up*(.81f*t*r);
            var end=pin-p.X*(.49f*r);
            l.Face(pin,end,tip,j<0?c.Base:c.Mid,a*.71f);
            l.Line(end,tip,.094f*r,c.Lit,a);
            l.Line(pin,tip,.071f*r,c.Edge,a);
        }
    }

    /// <summary>泼潮用手背卸力。指下的水扇只随掌缘起伏，推到新水位才留下湿痕。</summary>
    internal static void SprayingFingers(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.21f,-.17f);
        var d=Turn(m.X,(m.Open-.81f)*1.13f);
        Palm(l,m.Hand,d,.59f,.83f*(1-m.Open),1,c,m.Amplitude);
        for(int j=-2;j<=2;j++)
        {
            var tip=m.Hand+Turn(d,.39f*j)*(.61f+.19f*m.Open);
            Drop(l,m.Hand,tip,Vector2.up*.43f,m.Open,.113f,c,m.Amplitude);
        }
    }

    /// <summary>冰槌的受力箍落在实际槌头，压裂细缝在触敌前逐渐合拢。</summary>
    internal static void MalletHoop(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.ActionAge<0?p.Phase:1,a=p.Working;
        var x=p.X*r;
        var y=p.Y*(.49f*p.Section.x);
        for(int j=-1;j<=1;j+=2)
        {
            var at=p.At+y*j;
            var up=Vector2.up*p.Section.y;
            l.Line(at-x,at-x+up,.087f,c.Lit,a);
            l.Line(at-x+up,at+x+up,.122f,c.Core,a);
            l.Line(at+x,at+x+up,.077f,c.Base,a);
            var tip=at+x*j*(1-t);
            Glint(l,tip,.149f,t*3,c,a);
        }
    }

    /// <summary>解缚把滞涩的细绳绞到一枚楔子上。真的解开以后绳结才从对方腕边撤去。</summary>
    internal static void WindingKey(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.19f);
        var d=Turn(p.X,m.Angle*2);
        var up=Vector2.Perpendicular(d);
        var at=m.Hand;
        Spine(l,at-d*.39f,at+d*.57f,up*.11f,.17f,Pigment.Rock,m.Amplitude);
        for(int i=-2;i<=2;i++)
        {
            var q=at+d*i*.116f;
            Arc(l,q,d*.11f,up*(.41f-.21f*m.Open),i*.29f+m.Angle*4,5.23f,.073f,c,m.Amplitude);
        }
        Strand(l,m.Root,at-up*.17f,up*(1-m.Open),.049f,m.Angle,.091f,c.Lit,m.Amplitude);
    }

    /// <summary>岔火从两道铜嘴中探出不同火舌，一先一后吐尽。</summary>
    internal static void TwinSpouts(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Contents!=0){ FurnaceJet(l,p,c);return; }
        var m=new Mudra(p,.07f);
        for(int j=-1;j<=1;j+=2)
        {
            float t=Window(m.Open,j>0?.21f:0,1);
            var d=Turn(m.X,j*(.11f+.37f*t));
            var q=m.Hand+d*.39f;
            Lamina(l,m.Hand,d,.31f,m.Angle,Pigment.Bronze,m.Amplitude);
            Blaze(l,q,d,.59f*t,m.Angle*3+j,c,m.Amplitude);
        }
    }

    /// <summary>按真火走过的轴分节。红根卷白芯，气焰向上翻，余烬先从喷口剥离。不能跨过实际火锋。</summary>
    private static void FurnaceJet(InkLines l,in InkPose p,in Pigment c)
    {
        float after=Clamp01((p.Time-p.Section.x)/Max(.01f,p.Section.y));
        float left=1-Window(after,.32f,1);
        if(left<.01f||p.X.sqrMagnitude<.0001f)return;
        var d=p.X.normalized;
        var origin=p.At+d*p.Extrusion.x;
        float heat=InverseLerp(1,3.6f,p.Working);
        float width=p.Scale*Lerp(.86f,1.09f,heat);
        int steps=Clamp(CeilToInt(p.X.magnitude*1.87f),3,l.Detail>.37f?13:7);
        float root=Window(after,0,.92f)*.83f;
        var last=origin+p.X*root;
        for(int i=1;i<=steps;i++)
        {
            float u=Lerp(root,1,i/(float)steps);
            float phase=p.Time*22f-u*7.17f+p.Contents*1.8f;
            float h=Sin(u*PI);
            float bright=left*(.76f+.22f*Cos(phase));
            var baseAt=origin+p.X*u;
            l.Part((baseAt.y+p.At.y)*.5f-p.At.y);
            var current=baseAt+p.Y*(width*.39f*h*Sin(phase))+Vector2.up*(width*(.24f+.17f*Cos(phase*1.7f)));
            float w=width*(1.13f-.52f*u)*left;
            l.Line(last,current,2.15f*w,c.Base,bright);
            l.Line(last,current,1.39f*w,c.Mid,left);
            l.Line(last,current,.69f*w,c.Lit,left);
            if(i%2==0||i==steps)l.Spot(current,.51f*w,c.Core,left);
            float f=width*(1.41f+heat+.58f*Cos(phase*1.47f))*(.53f+h*.52f);
            var crest=Vector2.up*.97f-d*(.21f+.31f*after)+p.Y*(.27f*Sin(phase));
            var wick=current+Vector2.up*(.12f*width);
            if(i%2!=0||l.Detail>.53f)Blaze(l,wick,crest,f*(1-.53f*after),p.Time+i*.17f,c,bright);
            if(l.Detail>.36f)
            {
                var spark=wick+Vector2.up*(f*(1.5f+.49f*Sin(phase))+after*.57f);
                l.Line(spark,spark+crest*(.113f+after*.18f),.067f,c.Fleck,left);
            }
            last=current;
        }
        if(p.Extrusion.y==1)
        {
            var cap=origin+p.X;
            l.Part(cap.y-p.At.y);
            for(int j=-1;j<=1;j+=2)
                Blaze(l,cap,Vector2.up*.73f+p.Y*(j*.51f)-d*.43f,width,p.Time+.13f*j,c,left);
        }
    }

    /// <summary>连叶共用一根叶柄，两道冷亮的叶筋时开时合，不替任何一叶添加打击。</summary>
    internal static void DoubleMidrib(InkLines l,in InkPose p,in Pigment c)
    {
        var heel=p.At-p.X*.47f*p.Scale;
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(p.X,j*(.31f+.25f*Cos(7*p.Time)));
            var tip=heel+d*.61f*p.Scale;
            Spine(l,heel,tip,p.Y*j*.23f,.087f,c,p.Working);
            for(int k=0;k<3;k++)
            {
                var q=Vector2.Lerp(heel,tip,.31f+k*.17f);
                l.Line(q,q+p.Y*j*.21f,.067f,c.Lit,p.Working*.83f);
            }
        }
        Gloss(l,heel,.13f,.67f,c,p.Working);
    }

    /// <summary>影剪的暗刃在身后绞合。去掉对手疾行后才见断影飘离。</summary>
    internal static void DarkHinge(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale*.53f,t=p.ActionAge<0?0:p.Phase;
        var joint=p.At-p.X*r*.13f;
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(p.X,j*(.73f-.67f*Window(t,.43f,.83f)));
            var ring=joint-d*r;
            Arc(l,ring,d*.29f*r,Vector2.Perpendicular(d)*.51f*r,0,PI*2,.107f,c,p.Working);
            var tip=joint+d*r*1.39f;
            Facet(l,joint,tip,Vector2.Perpendicular(d)*.13f*r,c,p.Working);
        }
        Gloss(l,joint,.137f,.69f,Pigment.Bronze,p.Working);
    }
}
