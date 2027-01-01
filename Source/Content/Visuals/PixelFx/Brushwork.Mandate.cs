using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>国运、军阵和传令的形体，阙楼与印台以俯视下的檐口和地基定深度。</summary>
internal static partial class Brushwork
{
    /// <summary>地面的石台按前沿压暗，上面留受光沿。多个台阶共用真实地脚。</summary>
    private static void Plinth(InkLines l,Vector2 at,float r,float h,in Pigment c,float a)
    {
        var x=Vector2.right*r;
        var y=Vector2.up*(r*.38f);
        var w=at-x;
        var e=at+x;
        var s=at-y;
        var up=Vector2.up*h;
        Plane(l,w,s,up,c.Base,a);
        Plane(l,s,e,up,c.Edge,a);
        l.Face(w+up,s+up,e+up,c.Mid,a);
        l.Face(e+up,at+y+up,w+up,c.Lit,a);
        l.Line(w+up,s+up,.072f,c.Core,a);
        l.Line(s+up,e+up,.052f,c.Fleck,a);
    }

    /// <summary>持节旗的立杆、枪纂和两枚流苏。</summary>
    private static void Pennon(InkLines l,Vector2 toe,float r,float turn,float wind,in Pigment c,float a)
    {
        var y=Turn(Vector2.up,turn);
        var top=toe+y*(1.56f*r);
        var x=Vector2.Perpendicular(y)*r;
        l.Part(toe.y-l.Ground);
        Shade(l,toe,r*.49f,a);
        l.Line(toe,top,.12f*r,c.Edge,a);
        l.Line(toe+x*.041f,top+x*.041f,.064f*r,Pigment.Bronze.Lit,a);
        Facet(l,top-y*.19f,top+y*.43f,x*.101f,Pigment.Bronze,a);
        Drape(l,top,x*.86f,-y*(r*.61f),.18f*r,wind,c,a,3);
        Strand(l,top,top+x*1.16f,y*.19f,.07f,wind*5,.076f,c.Lit,a);
    }

    /// <summary>奉天敕书左右展开。诏令的缃黄绢面后方可见卷轴外缘。</summary>
    internal static void Patent(InkLines l,in InkPose p,in Pigment c)
    {
        float w=p.Scale*(p.ActionAge<0?.22f+.74f*p.Phase:.96f);
        var edge=Turn(Vector2.right,.13f*Sin(11*p.Time))*w;
        var h=Vector2.up*(p.Scale*.63f);
        Drape(l,p.At-edge+h,edge*2,-h*2,.082f,p.Time,Pigment.Bronze,p.Working,0,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            var pole=p.At+edge*j;
            l.Line(pole-h*1.3f,pole+h*1.3f,.127f,c.Edge,p.Working,p.Behind);
            Gloss(l,pole+h*1.3f,.091f,.86f,c,p.Working,p.Behind);
        }
        for(int i=-1;i<=1;i++)
            l.Line(p.At+h*(i*.43f)-edge*.63f,p.At+edge*(i==0?.56f:.29f)+h*(i*.43f),.075f,c.Base,p.Working,p.Behind);
    }

    /// <summary>铜鼓两棒错开，振纹向受鼓舞的同伴滚去。</summary>
    internal static void DrumSignal(InkLines l,in InkPose p,in Pigment c)
    {
        var hub=p.At+Vector2.up*.79f;
        l.Spot(hub,.57f,c.Base,p.Working,false,.69f);
        l.Spot(hub+Vector2.up*.16f,.51f,Pigment.Bronze.Lit,p.Working,false,.51f);
        for(int i=-1;i<=1;i+=2)
        {
            var d=Turn(Vector2.up,i*.62f);
            var ball=hub+new Vector2(.22f*i,.19f+.34f*Abs(Sin(p.Time*12+i)));
            l.Line(ball,ball+d*.61f,.081f,c.Edge,p.Working);
            Gloss(l,ball,.113f,.92f,c,p.Working);
        }
        if(p.ActionAge<0)return;
        var spot=hub+p.Section*Window(p.Phase,0,.7f);
        l.Part(spot.y-hub.y);
        Arc(l,spot,p.Y*.46f,p.X*.21f,.13f,5.93f,.109f,c,p.Working);
    }

    /// <summary>众志的方砖由受护者脚下垒上肩头。</summary>
    internal static void JacketWall(InkLines l,in InkPose p,in Pigment c)
    {
        var centre=p.At+p.Section;
        int count=p.ActionAge<0?1:Min(4,1+FloorToInt(p.Phase*8));
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<count;i++)
        {
            var root=centre+new Vector2(j*(.33f+(i%2)*.081f),.19f*i);
            l.Part(centre.y-p.Ground+.19f);
            Plinth(l,root,.29f,.21f,c,p.Working);
        }
    }

    /// <summary>旗先插，帛后扬。立到哪一面由真实阵拍决定。</summary>
    internal static void FourFlags(InkLines l,in InkPose p,in Pigment c)
    {
        var rim=new Rim(p);
        for(int j=0;j<rim.Total;j++)
        {
            var foot=rim.Foot(j);
            if(j>=rim.Landed){Shade(l,foot,.63f,p.Working);continue;}
            if(!rim.Live(j))continue;
            rim.Track(l,j,c);
            l.Part(foot.y-p.Ground);
            float gust=Sin(p.Time*5.4f+j*.79f);
            float catchUp=rim.Press(j);
            Pennon(l,foot,1.09f-.17f*catchUp,.14f*gust+.23f*catchUp,p.Time+j,c,p.Working);
        }
    }

    /// <summary>在施术者掌前先合两块岩根，挡面与缺口仍由实际墙身绘制。</summary>
    internal static void BraceStone(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge>=0)return;
        for(int j=-1;j<=1;j+=2)
        {
            var at=p.At+p.X*.56f+p.Y*(j*(.69f-.54f*p.Phase));
            l.Part(at.y-p.Ground);
            Plinth(l,at,.36f,.13f+.29f*p.Phase,c,p.Working);
        }
    }

    /// <summary>灵障有可见的交经，梭子沿中心线穿行。</summary>
    internal static void ShuttleShield(InkLines l,in InkPose p,in Pigment c)
    {
        float q=Cos(p.Time*5);
        var at=p.At+p.Y*q+Vector2.up*.68f;
        l.Part(at.y-p.Ground-.68f);
        Facet(l,at-p.Y*.29f,at+p.Y*.29f,p.X*.13f,c,.83f*p.Working);
        if(l.Detail>.41f)Strand(l,p.At-p.Y,p.At+p.Y,Vector2.up*(.39f+q*.31f),.04f,p.Time*8,.069f,c.Lit,p.Working*.66f);
    }

    /// <summary>传讯用一枚分成两半的虎符。接到消息的半枚停在受讯者身边。</summary>
    internal static void MatchingToken(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,0,.63f);
        var origin=p.At+Vector2.up*.78f;
        for(int j=0;j<2;j++)
        {
            var toe=origin+p.Section*(t*j)+Vector2.up*((j-.5f)*.27f);
            l.Part(toe.y-origin.y);
            Plinth(l,toe,.37f,.16f,c,p.Working);
            l.Line(toe-Vector2.right*.23f,toe+Vector2.right*.22f,.079f,c.Core,p.Working);
        }
        if(t>0)l.Line(origin,origin+p.Section*t,.059f,c.Lit,(1-t)*p.Working,true);
    }

    /// <summary>唤醒的声羽，羽枝沿羽轴错开。</summary>
    internal static void AwakeQuill(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<3;i++)
        {
            var at=p.At+p.X*(.17f*i);
            Spine(l,at,at-p.X*.35f+p.Y*(j*(.24f-i*.043f)),p.Y*j*.073f,.073f,c,p.Working);
        }
    }

    /// <summary>雷励发力前，腕上电梭分段亮起。</summary>
    internal static void RollingDrum(InkLines l,in InkPose p,in Pigment c)
    {
        var head=p.At+Vector2.up*.69f;
        for(int j=-1;j<=1;j+=2)
        {
            var node=head+p.Y*(j*.33f)+p.X*.31f;
            Strand(l,head,node+p.X*.37f,Vector2.up*.32f,.13f,p.Time*23,.079f,c.Fleck,p.Working);
            Gloss(l,node,.16f,.81f,c,p.Working);
        }
    }

    /// <summary>国运盘成束带，符节贴在腰封中央。</summary>
    internal static void GoldCincture(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.49f;
        float r=.56f+.43f*(1-p.Phase);
        Arc(l,at,Vector2.right*r,Vector2.up*.24f,p.Time*3,6.1f,.136f,c,p.Working,false,false,.31f);
        l.Part(-.33f);
        Plinth(l,at-Vector2.up*.18f,.23f,.12f,c,p.Working);
        Drape(l,at+Vector2.left*.16f,Vector2.right*.32f,Vector2.down*.46f,.09f,p.Time,Pigment.Flame,p.Working,3);
    }

    /// <summary>戈阵按真实击退侧分开，戈首向外，不在阵心画圆盾。</summary>
    internal static void TwoColumns(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        var n=p.Y.normalized;
        for(int i=-1;i<=1;i+=2)
        for(int j=-1;j<=1;j++)
        {
            var at=p.At+(p.X*(j*.46f)+n*(i*(.19f+.49f*p.Phase)))*r;
            var tip=at+Vector2.up*.74f+n*(i*.51f);
            l.Part(at.y-p.Ground);
            l.Line(at,tip,.124f,c.Edge,p.Working);
            Facet(l,tip-p.X*.19f,tip+p.X*.34f,n*.19f,Pigment.Steel,p.Working);
            Plinth(l,at,.27f,.39f,c,p.Working);
        }
    }

    /// <summary>点将令的签头向已选的敌人一压，朱线沿原路传出。</summary>
    internal static void GeneralOrder(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?0:Window(p.Phase,0,.29f);
        var start=p.At+Vector2.up*.73f;
        var end=start+p.Section*u;
        l.Line(start,end,.092f,c.Lit,p.Working);
        l.Part(end.y-start.y);
        Pennon(l,end-Vector2.up*.42f,.71f,.63f-u,p.Time,c,p.Working);
        var tip=end+Vector2.up*.13f;
        Facet(l,tip+Vector2.up*.71f,tip,p.Y*.136f,Pigment.Bronze,p.Working);
    }

    /// <summary>回师旗左卷右收，旗尾顺着实际飞行方向翻面。</summary>
    internal static void RecallPennon(InkLines l,in InkPose p,in Pigment c)
    {
        float side=p.Seed%2==0?1:-1;
        var point=p.At+p.Y*side;
        l.Line(p.At-p.Y*side,point,.096f,c.Edge,p.Working,p.Behind);
        Drape(l,point,-p.X*(p.Scale*1.71f),-p.Y*1.18f*side,.21f,p.Time,c,p.Working,2,p.Behind);
        Facet(l,point-p.Y*.16f,point+p.Y*.37f,p.X*.126f,Pigment.Bronze,p.Working,p.Behind);
    }

    /// <summary>四座角楼跟着封疆进度立起。边界向里收，留出阵外地块。</summary>
    internal static void CornerKeeps(InkLines l,in InkPose p,in Pigment c)
    {
        var rim=new Rim(p);
        float size=Clamp(Sqrt(p.Scale)*.72f,.78f,1.39f);
        for(int j=0;j<rim.Total;j++)
        {
            var toe=rim.Foot(j);
            if(j>=rim.Landed){Shade(l,toe,.53f*size,p.Working);continue;}
            if(!rim.Live(j))continue;
            rim.Track(l,j,c);
            l.Part(toe.y-p.Ground);
            float t=j==rim.Landed-1?p.Phase:1;
            float lift=Window(t,0,.31f),stop=Sin(PI*Window(t,.16f,.67f));
            float high=(.23f+.62f*lift)*size;
            var eave=toe+Vector2.up*(high+.23f*stop);
            Plinth(l,toe,.56f*size,high,Pigment.Rock,p.Working);
            Plinth(l,toe+Vector2.up*high,.34f*size,.18f*size,c,p.Working);
            Roof(l,eave+Vector2.up*(size*.14f),.71f*size,.43f*size,.27f*size,c,p.Working);
            if(l.Detail>.28f)
            {
                var plaque=toe+Vector2.up*(high*.71f);
                l.Line(plaque,plaque-Vector2.up*(high*.36f),.21f*size,c.Edge,p.Working);
                l.Spot(plaque-Vector2.up*(high*.17f),.057f*size,Pigment.Bronze.Core,p.Working,false,.87f);
            }
        }
    }

    /// <summary>巡城时持节，敕令成印，最后让印纽与四角旌栏同时显化。</summary>
    internal static void ImperialSeal(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var at=p.At+Vector2.up*(r*(1.53f-.61f*p.Phase));
        l.Part(.92f);
        if(p.Seed==1){Pennon(l,at,.83f,.09f,p.Time,c,a);return;}
        if(p.Seed==2)
        {
            var ranks=new RankLine(p,9);
            for(int i=0;i<ranks.Slots;i++)
            {
                if(!ranks.Present(i))continue;
                int row=i/3;
                float lifted=Sin(PI*Window(p.Phase,row*.06f,.44f+row*.06f));
                var place=at+new Vector2((i%3-1)*.69f,(1-row)*.54f+lifted*.29f)*r;
                l.Part(.63f+(1-row)*r*.54f);
                Plinth(l,place,r*.301f,r*.26f,c,a);
                Gloss(l,place+Vector2.up*.31f*r,.126f*r,.77f,Pigment.Bronze,a);
            }
            return;
        }
        if(p.Seed==3)
        {
            Archway(l,at-Vector2.up*r*.87f,Vector2.right*r*1.29f,2.13f*r,
                1-Window(p.Phase,.06f,.61f),p.Time,c,a,true);
            l.Part(.47f);
        }
        Plinth(l,at,r*1.08f,r*.71f,c,a);
        Oni(l,at+Vector2.up*r,r*.56f,.42f,c,a);
        if(p.Seed==4)for(int j=-1;j<=1;j+=2)
            Pennon(l,at+Vector2.right*r*j,.69f,.17f*j,p.Time,Pigment.Flame,a);
    }
}
