using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>从实际地缝截面分出两壁，再按这一拍的受力方向翻出岩石或火舌。</summary>
internal static partial class Brushwork
{
    /// <summary>由相邻截面接起的地层。内壁、断口和干燥的表土都在受力带内，纵向拉长也不改岩片厚度。</summary>
    private static void ChippedLip(InkLines l,Vector2 a,Vector2 b,Vector2 left,Vector2 right,in Pigment c,
        float opening,float light,float alpha)
    {
        var outerA=a+left;
        var outerB=b+right;
        var rimA=a+left*(.24f+.49f*opening);
        var rimB=b+right*(.31f+.53f*opening);
        var dot=Vector2.Lerp(rimA,rimB,.46f+.21f*light);
        Stratum(l,rimA,a,rimB,b,light>0?c.Base:c.Edge,alpha);
        Stratum(l,outerA,rimA,outerB,rimB,light>.32f?"#684135":"#3b262a",alpha*.94f);
        if(l.Detail<.17f)return;
        l.Face(outerA,rimA,dot,light>0?"#a96942":"#49313a",alpha,true);
        l.Line(rimA,dot,.061f,light>.41f?c.Lit:c.Mid,alpha,true);
        if(l.Detail>.52f&&light>-.11f)
        {
            l.Line(Vector2.Lerp(outerB,outerA,.34f),dot,.083f,"#331e27",alpha,true);
            l.Line(Vector2.Lerp(outerB,outerA,.47f),outerB,.063f,Pigment.Rock.Lit,alpha,true);
        }
    }

    /// <summary>一束焰在根部卷向低压侧，再折回高处。越接近正对观察者时，焰梢越要错开前一束。</summary>
    private static void RollingFlame(InkLines l,Vector2 baseAt,Vector2 lift,float w,float clock,
        float lean,in Pigment c,float a)
    {
        if(lift.sqrMagnitude<.0025f||w<.015f)return;
        var step=Vector2.right*lean;
        var fold=step*(.68f+.23f*Sin(clock*1.38f));
        var shoulder=baseAt+lift*.41f+fold;
        var tip=baseAt+lift*(.88f+.12f*Cos(clock))+step*.34f;
        var width=Vector2.Perpendicular(lift.normalized)*w;
        var lower=baseAt-width*.47f;
        var upper=baseAt+width*.52f;
        var mid=shoulder-width*.83f;
        var mouth=shoulder+width*.76f;
        l.Face(lower,upper,mid,c.Edge,a);
        l.Face(upper,mouth,mid,c.Base,a);
        l.Face(mid,mouth,tip,c.Mid,a);
        var tongue=shoulder+lift*.25f-fold*.46f;
        l.Face(baseAt-width*.31f,baseAt+width*.46f,tongue,c.Lit,a);
        l.Line(baseAt,shoulder,.53f*w,c.Core,a);
        l.Line(shoulder,Vector2.Lerp(shoulder,tip,.64f),.37f*w,c.Lit,a);
        if(l.Detail<.33f)return;
        var mote=tip+step*.32f+lift*(.15f+.12f*Sin(clock*1.7f));
        l.Line(mouth,mouth+step*.18f+lift*.37f,.37f*w,c.Base,a*.87f);
        l.Spot(mote,w*.24f,c.Fleck,a*(.5f+.42f*Cos(clock*2)));
    }

    /// <summary>从真实起裂点向两侧掀开，先露炭底再翻侧焰。端点已被山墙、河岸或灵屏截断。</summary>
    internal static void FireFault(InkLines l,in InkPose p,in Pigment c)
    {
        bool falling=p.ActionAge>=0;
        float stretch=SmoothStep(.071f,1,Clamp01(p.Working*1.22f));
        float close=falling?p.Phase:0;
        float heat=falling?1:Window(p.Phase,0,.97f);
        float peel=heat*(1-Window(close,.12f,.91f));
        float a=(.72f+.28f*p.Working)*(1-Window(close,.59f,1));
        if(a<.014f||p.Section.y-p.Section.x<=.04f)return;
        var span=p.Y;
        float width=span.magnitude;
        var axis=p.X;
        float size=Clamp(p.Scale,.67f,2.43f);
        float weight=Clamp(width,.22f,1.65f);
        float length=Max(-p.Section.x,p.Section.y);
        float spacing=Max(.58f+.22f*size,length/18);
        float clock=falling?close*5.34f:p.Phase*2.91f-2.91f;
        float random=(p.Seed%577)*1.93f;
        // 根脚只取纵向偏移。头顶的亮焰可以错向，但预警、黑壁和真实接触不能分家。
        for(int side=-1;side<=1;side+=2)
        {
            float end=(side<0?-p.Section.x:p.Section.y)*stretch;
            var first=p.At;
            var across=span*(.41f+.39f*peel);
            for(int i=0;i<18&&i*spacing<end-.015f;i++)
            {
                float u=Min(end,(i+1)*spacing);
                float t=Min(1,u/Max(.01f,length));
                float grain=Sin(random+side*(i*4.27f+1.41f));
                float chip=Cos(random*.71f+side*(i*2.72f+3.11f));
                float narrow=1-.61f*Window(u/end,.84f,1);
                float lip=(.19f+.24f*p.Working+.35f*peel)*narrow;
                var offset=span*(grain*(.16f+.14f*(1-peel)));
                var last=p.At+axis*(side*u)+offset;
                var next=span*(lip*(1+.097f*chip));
                ChippedLip(l,first,last,across,next,c,peel,-grain,a);
                ChippedLip(l,first,last,-across,-next,c,peel,grain,a);
                float burn=Window(p.Working,.28f,.79f)*(.41f+.55f*peel);
                l.Line(first,last,weight*(.23f+.18f*peel),c.Mid,a*burn,true);
                var root=Vector2.Lerp(first,last,.45f+.21f*grain);
                if(chip>-.52f)l.Line(first,root,.104f+.051f*peel,c.Core,burn*a,true);
                first=last;
                across=next;
                if(heat<=0)continue;
                float rise=Window(heat,.29f*t,.89f+.1f*t);
                float drop=Window(close,.07f+.23f*(1-t)+.088f*chip,.82f-.12f*t);
                float height=rise*(1-drop)*(.86f+.57f*size)*(.94f+.27f*grain+.23f*chip);
                if(height<=.07f)continue;
                float arc=clock+i*1.59f+side*1.72f;
                float bend=(.29f+.46f*Abs(axis.y))*(.83f+.17f*Cos(arc));
                int flip=(i&1)==0?side:-side;
                float baseWidth=Min(1.17f,weight*.77f+.081f);
                var lift=Vector2.up*height+Vector2.right*(.23f*Sin(arc)*height);
                l.Part(root.y-p.Ground);
                RollingFlame(l,root,lift,baseWidth,arc,bend*flip*height,c,a);
                if(l.Detail<.36f||chip<-.49f)continue;
                var lower=root+span*(.31f*flip);
                l.Part(lower.y-p.Ground-.02f);
                RollingFlame(l,lower,lift*.63f,baseWidth*.55f,arc+2,-.61f*bend*flip*height,c,a);
            }
        }
    }
}
