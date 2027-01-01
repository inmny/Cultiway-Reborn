using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>附身的泥足和冰壳使用同一个状态跟随入口。飞行中不预画束缚，解除时按原材料散去。</summary>
internal static partial class Brushwork
{
    /// <summary>湿泥翻滚时能看到一整块被掀起的草根，运到足边才滑散。</summary>
    internal static void Sod(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float a=u.Fade,r=p.Scale*(.18f+.29f*u.Cock);
        float roll=u.Travel*PI*1.28f+u.Slip*1.6f;
        Shade(l,new Vector2(p.At.x,p.Ground),r*1.17f,a,.63f);
        for(int j=0;j<5;j++)
        {
            float t=roll+j*1.253f;
            var stem=p.At+Ray(t)*(.47f*r);
            Gloss(l,stem,r*(.48f+.13f*Sin(j+roll)),.81f,c,a);
            if((j&1)==1)Leaf(l,stem,p.At+Ray(t+.23f)*r*1.4f,.17f*r,t,Pigment.WildBough,a);
        }
    }

    /// <summary>泥扣黏在实际脚点，外层裂成湿润的土块。慢速解除时两脚边的泥丝分别扯断。</summary>
    internal static void WetClasp(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float flood=Window(p.Time,0,.146f);
        int n=4+2*RoundToInt(r);
        Shade(l,p.At,r*1.13f,a);
        for(int j=0;j<n;j++)
        {
            float t=j*2*PI/n;
            var dir=Oval(t,.68f);
            var rim=dir*r*(.27f+.51f*flood-.22f*Min(1,p.Time*1.61f)+.189f*(1-a));
            var mud=p.At+rim;
            bool behind=dir.y>0;
            l.Part(rim.y);
            var knot=p.At+dir*.214f+Vector2.up*(.29f*p.Section.x*a);
            l.Spot(mud,.37f*r,c.Base,a,true,.43f);
            Gloss(l,mud,.26f*r,.56f,c,a,behind);
            var bend=Vector2.up*(r*.128f*Sin(4*p.Time+t));
            Strand(l,mud,knot,bend,.013f,t,.153f*r*a,c.Mid,a,behind);
            Strand(l,mud+Vector2.up*.092f,knot,bend,.04f,t,.071f,c.Lit,a,behind);
            if((j&1)==1&&p.Time<.46f)
            {
                var splash=mud+Vector2.up*(r*.571f*Sin(PI*p.Time/.46f));
                Gloss(l,splash,r*.105f,.89f,c,a,behind);
            }
        }
    }

    /// <summary>落霜有六瓣先导薄针，贴住时只有针尖抵到受术者身上。</summary>
    internal static void FrostFurls(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float r=p.Scale,a=u.Fade;
        float gather=1-.54f*u.Travel;
        for(int j=0;j<6;j++)
        {
            var d=Oval(j*PI/3+u.Cock*.43f+u.Travel*.98f,.59f);
            var at=p.At+d*r*.72f*gather;
            l.Part(at.y-p.Ground);
            Facet(l,at,at+Vector2.up*(.29f+.39f*u.Cock)*r-d*r*u.Travel*.47f,
                Vector2.right*(.087f*r),c,a,d.y>0);
        }
    }

    /// <summary>冰封从地脚交叠成透亮薄片，人物轮廓留在中央。冰花从片内抽出，解封才向外碎落。</summary>
    internal static void FrostLattice(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,height=p.Section.x;
        float crack=1-a;
        int n=r>1.62f?10:6;
        Shade(l,p.At,r*.96f,a);
        for(int j=0;j<n;j++)
        {
            float t=j*2*PI/n+.15f;
            var v=Oval(t,.62f);
            bool back=v.y>0;
            float grow=Window(p.Time,0,.17f+.071f*Abs(v.x));
            var d=v*r*(.54f+.79f*crack);
            var foot=p.At+d+Vector2.up*(r*.31f*Sin(PI*crack));
            var lean=v*.14f*r*(crack*3-.81f);
            var top=foot+lean+Vector2.up*((height*(back?1.11f:.59f)+
                r*(.39f+.133f*Sin(j*5)))*a*grow);
            var side=new Vector2(-Sin(t),Cos(t)*.38f)*r*.281f;
            var ridge=Vector2.Lerp(foot,top,.78f);
            l.Part(d.y);
            l.Face(foot-side,foot+side,ridge,c.Base,a*.61f,back);
            l.Face(foot+side,top,ridge+side*.82f,c.Mid,a*.74f,back);
            l.Face(foot-side,top,ridge-side*.56f,c.Lit,a*.55f,back);
            l.Line(foot-side,top,.079f,c.Fleck,a,back);
            l.Line(ridge+side*.82f,top,.083f,c.Core,a,back);
            if(j%3==0)
                Rime(l,ridge,.22f*r,Window(p.Time,.09f,.32f),t,.94f,c,a,back);
            if(crack>.05f)
            {
                var tip=top+Vector2.up*(.48f*r*Sin(PI*crack))+d*.49f*crack;
                Facet(l,tip,tip+Ray(t+crack*3)*r*.24f,side*.38f,c,a,back);
            }
        }
    }

    /// <summary>晃影是一只绕着视线扑翅的夜蛾。触发迷乱才从翅眼里剥出成对的残像。</summary>
    internal static void ButterflyShade(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float a=u.Fade,r=p.Scale*(.43f+.31f*u.Cock);
        float flap=Cos(p.Time*23+u.Travel*4.7f+u.Turn*4.9f);
        float tilt=.23f*Sin(p.Time*18)+u.Turn;
        var y=Ray(PI*.5f+tilt);
        var x=new Vector2(y.y,-y.x);
        var pivot=p.At+Vector2.up*(.31f+.13f*flap);
        Shade(l,new Vector2(p.At.x,p.Ground),r*.87f,a,.69f);
        for(int j=-1;j<=1;j+=2)
        {
            var up=y*(.31f*flap*r);
            var span=x*(j*(.68f+.26f*flap)*r);
            var fan=pivot+span+up;
            var root=pivot-y*.18f*r;
            Leaf(l,root,fan-y*.46f*r,.31f*r,tilt+.4f,c,a);
            Leaf(l,pivot,fan+y*.33f*r,.38f*r,flap*.62f,c,a);
            Gloss(l,Vector2.Lerp(pivot,fan,.71f),.13f*r,.78f,Pigment.Arc,a);
            Facet(l,pivot+y*.19f*r,pivot+y*.47f*r+span*.29f,x*.043f*r,c,a);
            if(u.Turn>0)
            {
                var shade=fan+span*u.Turn*1.16f;
                var wing=span*.46f;
                Leaf(l,shade,shade+wing+up,.19f*r,u.Turn*3,c,a*.67f,true);
                Leaf(l,shade,shade-wing+up,.19f*r,u.Turn*3,c,a*.67f,true);
            }
        }
        Spine(l,pivot+y*.21f*r,pivot-y*.44f*r,x*.07f*r,.098f*r,Pigment.Bronze,a);
    }

    /// <summary>净疫取一束艾叶，捻开的暗红火星循叶脉游走，瘟气散时从烟心脱下一粒黑灰。</summary>
    internal static void Moxa(InkLines l,in InkPose p,in Pigment c)
    {
        var u=new TouchMotion(p);
        float r=p.Scale,a=u.Fade;
        var root=p.At-Vector2.up*r*.18f;
        var head=root+Vector2.up*r*(.59f+.18f*u.Travel);
        var fire=Pigment.Flame;
        for(int j=0;j<5;j++)
        {
            float t=j*.69f-.32f*PI;
            Vector2 x=new(Sin(t),Cos(t));
            var tip=head+x*r*.53f;
            Leaf(l,root,tip,.164f*r,t+.81f*Sin(p.Time*6+j),c,a,j%2==0);
            if(j%2==0)
            {
                var spark=Vector2.Lerp(root,tip,Window(u.Travel+.21f*u.Cock,0,1));
                Gloss(l,spark,.087f*r,.81f,fire,a);
            }
        }
        Knot(l,root+Vector2.up*.239f*r,.165f*r,.48f,Pigment.Bronze,a);
        if(u.Turn<=0)return;
        for(int j=-1;j<=1;j+=2)
        {
            var q=head+Vector2.up*(1.1f*r*u.Turn)+Vector2.right*(j*.26f*Sin(u.Turn*PI)*r);
            Strand(l,head,q,Vector2.left*.34f*j*r,.077f,u.Turn*9,.157f*r,c.Core,a*.72f);
            Leaf(l,q,q+Vector2.right*(j*.38f*r),.101f*r,u.Turn,c,a);
        }
        l.Spot(head+Vector2.right*r*u.Turn-Vector2.up*r*u.Turn*u.Turn,.104f*r,c.Edge,a);
    }
}
