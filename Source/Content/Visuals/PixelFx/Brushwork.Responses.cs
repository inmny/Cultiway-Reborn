using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>两种依托交付时出现的余势。只取已确认的两端、用量与朝向。</summary>
internal static partial class Brushwork
{
    private static readonly Pigment IvoryVein=new("#472237","#97514c","#c0967b","#ffe7b1","#fff6d7","#ec4350");
    private static readonly Pigment Rouge=new("#35162a","#712131","#aa2930","#f25b43","#ffdc9f","#ffae61");

    /// <summary>血滴与电弧共用实际两端。每一段沿原地格分层，不把整条斜线粘在主人背后。</summary>
    private static Vector2 CurrentPoint(InkLines l,in InkPose p,float t,float bend)
    {
        float s=Clamp01(t);
        l.Part(p.Stroke.x*s-.028f);
        var end=p.At+p.Section+Vector2.up*Clamp(p.Stroke.y,.44f,1.15f);
        var n=Vector2.Perpendicular(p.Section.normalized);
        return Vector2.Lerp(p.At,end,s)+(Vector2.up*.66f+n*bend)*(4*s*(1-s));
    }

    /// <summary>刃口饮血，水滴逆着伤口飞返，末拍才合成悬在执剑者腕上的殷红剑穗。</summary>
    internal static void ReturningBlood(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase;
        float a=1-Window(t,.77f,1);
        for(int j=0;j<3;j++)
        {
            float v=Window(t,j*.095f,.52f+j*.091f);
            if(v<=0)continue;
            float bow=(j-1)*.39f;
            var tail=CurrentPoint(l,p,v-.17f,bow);
            for(int k=1;k<=4;k++)
            {
                var x=CurrentPoint(l,p,v-(4-k)*.042f,bow);
                l.Line(tail,x,(.032f+.027f*k)*r,k==4?c.Lit:c.Mid,a);
                tail=x;
            }
            Gloss(l,tail,.126f*r,.92f,c,a);
        }
        if(t<.45f)return;
        var clasp=CurrentPoint(l,p,1,0);
        float f=Window(t,.45f,.77f);
        var d=Turn(Vector2.down,.71f*Sin(t*9));
        for(int j=-1;j<=1;j++)
            Spine(l,clasp,clasp+Turn(d,j*.27f)*(.7f*f*r),p.X*(j*.18f),.098f*r,c,a);
        Gloss(l,clasp,.19f*r,.79f,Pigment.Bronze,a);
    }

    /// <summary>朱敕撕开石上墨迹。符背先翻出，随后显三笔，符角卷成掌中一迭。</summary>
    internal static void TornWrit(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-Window(t,.77f,1),r=p.Scale;
        float f=Window(t,0,.37f),travel=Window(t,.51f,.89f);
        var at=CurrentPoint(l,p,travel,-.31f)+Vector2.up*r*(.27f+Sin(PI*t)*.67f);
        var rise=Turn(Vector2.up,-.21f+.29f*Sin(PI*f))*r*(.27f+.66f*f)*(1-.41f*travel);
        var span=Vector2.Perpendicular(rise)*(.28f+.16f*Cos(7*t));
        Scroll(l,at,span,rise,.066f*r,(1-travel)*.11f*f,a);
        var last=at+rise*.86f;
        for(int i=1;i<=5;i++)
        {
            float alpha=Window(t,i*.062f,i*.062f+.17f);
            var q=at+rise*(.86f-.138f*i)+span*(i%2==0?.48f:-.39f);
            l.Line(last,q,.071f*r,Rouge.Mid,a*alpha);
            last=q;
        }
        if(t>.33f)l.Spot(last,.105f*r,Rouge.Base,a,false,.67f);
    }

    /// <summary>兽契落成后，画布的墨迹按爪印翻开，借来的身形由场内召物接手。</summary>
    internal static void PrintPelt(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase;
        float a=Window(t,0,.17f)*(1-Window(t,.49f,.97f));
        var top=p.At+Vector2.up*(.17f+r*Window(t,.03f,.55f));
        var x=Vector2.right*r*(.18f+.67f*Sin(PI*t));
        Scroll(l,top-x*.13f,x,Vector2.up*(.76f*r),.067f*r,.13f*Sin(t*7.54f),a,true);
        Paw(l,top,p.X+.31f*Vector2.up,r*.83f,.58f+.27f*Sin(PI*t),.33f,c,a,true);
        for(int j=-1;j<=1;j+=2)
        {
            var end=top+x*j+Vector2.up*(.61f*r);
            Fold(l,end,end+Vector2.up*.52f*r,Vector2.right*(r*.184f),j*4*t,c,a);
        }
    }

    /// <summary>药雾中的毒核不是一锅绿烟。外壳向两边裂开，三枚细刺向内扎住受药者。</summary>
    internal static void PoisonKernel(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase,b=Window(t,.05f,.51f),a=1-Window(t,.57f,.97f);
        var bead=p.At+Vector2.up*(.43f+r*.31f*Sin(PI*t));
        Gloss(l,bead,.26f*r*(1-.67f*b),.9f,Pigment.Moon,a);
        for(int j=-1;j<=1;j+=2)
        {
            var move=Turn(Vector2.right*j,j*(1.27f-b));
            var root=bead+move*r*(.18f+.51f*b);
            Leaf(l,root,root+Vector2.up*r*(.59f-.41f*b),.22f*r,j*.48f,c,a);
        }
        for(int i=0;i<3;i++)
        {
            var d=Ray(i*2*PI/3+.59f*t);
            float reached=Window(t,.16f+i*.057f,.41f+i*.057f);
            var heel=bead+d*r*(.67f-.29f*reached);
            Facet(l,heel,bead+d*r*(.61f-.59f*reached),Vector2.Perpendicular(d)*.113f*r,c,a);
        }
    }

    /// <summary>以残骸养出的异株。指骨探土成盏，叶脉由根际逐节染红，花萼围着一颗青黑种子错时翻开。</summary>
    internal static void BoneOrchid(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale;
        float bloom=Window(t,.09f,.63f),a=Window(t,0,.16f)*(1-Window(t,.76f,1));
        var stem=p.At+new Vector2(.21f*Sin(t*6.8f),.12f+1.51f*bloom)*r;
        Shade(l,p.At,.88f*r,a);
        l.Part(-.08f);
        for(int side=-1;side<=1;side+=2)
        {
            var baseAt=p.At+Vector2.right*(side*.63f*r);
            var knee=Vector2.Lerp(baseAt,stem,.39f)+Vector2.right*side*(.17f*r);
            Spine(l,baseAt,knee,Vector2.up*.12f,.116f*r,IvoryVein,a);
            Gloss(l,knee,.124f*r,.73f,IvoryVein,a);
            Spine(l,knee,stem,Vector2.right*(side*.19f),.094f*r,IvoryVein,a);
            var leaf=knee+new Vector2(side*(.64f+.23f*bloom),.38f+.28f*Cos(PI*t))*r;
            Leaf(l,knee,leaf,r*.28f,t*3.97f*side,Rouge,a);
            l.Line(knee,Vector2.Lerp(knee,leaf,Window(t,.14f,.58f)),.07f,IvoryVein.Lit,a);
        }
        for(int i=0;i<7;i++)
        {
            float s=Window(t,.19f+.037f*i,.56f+.036f*i);
            var d=Oval(2*PI*i/7+t*.78f,.56f);
            l.Part(.22f*d.y-.08f);
            var tip=stem+(d*(.14f+.64f*s)+Vector2.up*(.53f-.34f*s))*r;
            Leaf(l,stem,tip,r*(.106f+.102f*s),.84f+s*.7f,IvoryVein,a);
            var vein=Vector2.Lerp(stem,tip,.62f*s);
            l.Line(stem,vein,.074f,Rouge.Mid,a);
        }
        l.Part(-.31f);
        Gloss(l,stem,.197f*r,.78f,c,a);
        l.Spot(stem,.089f*r,Rouge.Edge,a);
    }
}
