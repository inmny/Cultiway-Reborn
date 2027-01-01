using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>取舍一脉从枝条、护叶与实付的气血落笔，受体以本次交割为准。</summary>
internal static partial class Brushwork
{
    /// <summary>岔枝的根、节和枝尖。萌芽先向光面展开，枯梢不会挂果。</summary>
    private static void Twig(InkLines l,Vector2 root,Vector2 tip,float girth,float life,
        float t,in Pigment c,float a,bool fruit=false)
    {
        var x=tip-root;var n=Vector2.Perpendicular(x.normalized);
        Spine(l,root,tip,n*(girth*1.31f),girth,Pigment.Rock,a);
        for(int i=0;i<3;i++)
        {
            int side=i%2==0?1:-1;
            var start=Vector2.Lerp(root,tip,.31f+.24f*i)+n*girth*.71f;
            var end=start+x*.18f+n*(side*(.19f+.69f*girth));
            l.Line(start,end,.074f,Pigment.Rock.Base,a);
            if(life<=.01f)continue;
            var leaf=Turn(x.normalized,side*.79f+.13f*Sin(t*5+i));
            Facet(l,end,end+leaf*(.37f*life),Vector2.Perpendicular(leaf)*(.14f*life),c,a);
            if(fruit && i!=1)Gloss(l,end-Vector2.up*.16f,girth*1.03f*life,.94f,Pigment.Flame,a);
        }
    }

    /// <summary>舍下未熟的一果留住另一个，落果沿路坠到地影。</summary>
    internal static void SpareFruit(InkLines l,in InkPose p,in Pigment c)
    {
        var foot=new Vector2(p.At.x,p.Ground);
        Shade(l,foot,p.Scale,p.Working);
        var root=p.At-p.X*p.Scale*.91f;
        var tip=p.At+p.X*p.Scale*.67f;
        Twig(l,root,tip,.143f,.83f,p.Time,c,p.Working);
        var fruit=Vector2.Lerp(root,tip,.71f);
        Gloss(l,fruit,.31f,.97f,Pigment.Flame,p.Working,p.Behind);
        var off=Vector2.Lerp(root,foot,Window(p.Phase,.11f,.74f));
        Gloss(l,off,.19f,.93f,c,p.Working,p.Behind);
    }

    /// <summary>移伤只交换实际损益，系带从痛处递到病人身边。</summary>
    internal static void TwoWounds(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var toe=p.At+p.Section;
        var source=p.At+Vector2.up*.61f;
        var dest=toe+Vector2.up*.61f;
        l.Part(toe.y-p.Ground);
        for(int j=-1;j<=1;j+=2)
        {
            var rise=Vector2.up*(j*.29f);
            Strand(l,source,dest,rise,.051f,p.Time*7,.067f,c.Mid,p.Working);
            if(p.ActionAge<0)continue;
            var at=Vector2.Lerp(source,dest,j<0?t:1-t)+rise*Sin(t*PI);
            Gloss(l,at,.13f,.76f,j<0?Pigment.Jade:c,p.Working);
        }
    }

    /// <summary>剪刃合到枝节。手腕与体术的实际横扫同拍。</summary>
    internal static void PruningHook(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var d=Joint(p)-p.At;
        var hand=p.At+Vector2.up*.68f;
        var joint=hand+d*.67f;
        l.Part(d.y*.71f);
        Spine(l,hand,joint,p.Y*.16f,.118f,Pigment.Rock,p.Working,false,.69f);
        var tip=hand+d;
        for(int j=-1;j<=1;j+=2)
        {
            var blade=tip+p.Y*(j*(.49f-.46f*Sin(t*PI)));
            Spine(l,joint,blade,p.Y*(j*.23f),.14f,Pigment.Steel,p.Working);
        }
        if(t<.53f)Twig(l,tip-Vector2.up*.37f,tip+Vector2.up*.59f,.083f,1,p.Time,c,p.Working);
    }

    /// <summary>补缺把两截枝桩接在一处，苞芽沿接缝抽出。</summary>
    internal static void Graft(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var at=p.At+p.Section;
        l.Part(at.y-p.Ground);
        for(int j=-1;j<=1;j+=2)
        {
            var point=at+new Vector2(j*.54f,.36f);
            Twig(l,point,at+new Vector2(j*(.37f-t*.33f),.93f),.098f,t,p.Time,c,p.Working);
        }
        if(p.Extrusion.x>0)Knot(l,at+Vector2.up*.69f,.31f,t,Pigment.Bronze,p.Working);
    }

    /// <summary>割爱折下一根血枝。断口在手中，前端随真实通路压向敌人。</summary>
    internal static void LostLimb(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At+Vector2.up*.58f;
        var tip=root+(p.ActionAge<0?p.X*.83f:p.Section);
        float a=p.Working;
        Twig(l,root,tip,.17f,0,p.Time,c,a);
        Gloss(l,root,.21f,.81f,Pigment.Flame,a);
        l.Part(tip.y-root.y);
        Facet(l,tip-p.X*.29f,tip+p.X*.31f,p.Y*.18f,c,a);
    }

    /// <summary>舍身转出的气血拖着长尾，施术者处留一粒未熄的火。</summary>
    internal static void LastSpark(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var start=p.At+Vector2.up*.63f;
        var end=start+p.Section;
        Gloss(l,start,.14f,.81f,Pigment.Bronze,p.Working);
        if(p.ActionAge<0)return;
        float reach=Clamp01(p.Extrusion.x/33f);
        for(int i=0;i<4;i++)
        {
            float q=Window(t,i*.06f,.78f+i*.07f);
            var at=Vector2.Lerp(start,end,q)+Vector2.up*(.54f+.19f*i)*Sin(PI*q);
            l.Part(at.y-start.y);
            Spine(l,at,at-p.X*(.31f+reach*.37f),Vector2.up*.13f,.124f,c,p.Working);
            Gloss(l,at,.19f,.84f,c,p.Working);
        }
    }

    /// <summary>护住一人的两片托叶在肩侧收口，叶脉从地面发出。</summary>
    internal static void HeldFruit(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var foot=p.At+p.Section;
        l.Part(foot.y-p.Ground);
        Shade(l,foot,.84f,p.Working);
        for(int i=-1;i<=1;i+=2)
        {
            var tip=foot+new Vector2(i*(.86f-.57f*t),1.29f);
            var side=Vector2.right*(i*.54f);
            Spine(l,foot,tip,side,.27f,c,p.Working);
            Strand(l,foot,tip,side*.94f,.023f,p.Time,.064f,c.Core,p.Working);
        }
    }

    /// <summary>枯与荣分别扎在阵眼两侧。活枝因步进结出果子，回生只在实伤后触发。</summary>
    internal static void HalfDead(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var n=p.Y.normalized;
        for(int j=-1;j<=1;j+=2)
        {
            var root=p.At+n*(j*r*.61f);
            l.Part(root.y-p.Ground);
            Shade(l,root,.76f,a);
            var tip=root+Vector2.up*(r*.76f)+p.X*(j*.44f);
            Twig(l,root,tip,.19f,j>0?Clamp01(p.Time):0,p.Time,c,a,true);
            l.Line(root,p.At,.113f,j>0?c.Lit:c.Base,a,true);
        }
        Arc(l,p.At,Vector2.right*r,Vector2.up*r,p.Time*.76f,3.13f,.113f,c,a,true,true);
    }

    /// <summary>枯枝、疏花、半树与桃源。果实只依还未散去的份数挂起。</summary>
    internal static void GardenGate(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var root=p.At+Vector2.up*.42f;
        l.Part(.91f);
        var ranks=new RankLine(p,5);
        int tips=ranks.Slots;
        for(int i=0;i<tips;i++)
        {
            if(!ranks.Present(i))continue;
            var end=root+Ray(1.57f+(i-(tips-1)*.5f)*.51f)*(r*1.69f);
            Twig(l,root,end,.18f,p.Seed==1?0:1,p.Time+i,c,a,p.Seed>2);
        }
        if(p.Seed==4)Roof(l,root+Vector2.up*(r*1.61f),r*1.61f,.47f*r,.27f*r,Pigment.Rock,a);
    }

    /// <summary>回春的一双嫩叶。</summary>
    internal static void NewLeaf(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var root=p.At+Vector2.up*(.61f+t*.71f);
        for(int j=-1;j<=1;j+=2)
            Facet(l,root,root+new Vector2(j*.37f,.34f),new Vector2(j*.117f,-.11f),c,1-t);
    }
}
