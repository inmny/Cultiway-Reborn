using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>形体按动作分件。只消费在场快照，不读取人物和地图。</summary>
internal static partial class Brushwork
{
    /// <summary>换位先从两端翻起，成交后才露出异色背面。脚点在成交前后互换。</summary>
    internal static void Hinge(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.Phase,a=p.Working;
        bool lifting=p.ActionAge<0;
        float turn=(lifting?u:1-Window(u,0,.56f))*PI*.5f;
        var side=Vector2.Perpendicular(p.Section.normalized);
        for(int i=0;i<2;i++)
        {
            var q=p.At+p.Section*i;
            l.Part(q.y-p.At.y);
            float r=p.Scale*.94f;
            l.Spot(q,r,c.Edge,.66f*a,true,.64f);
            var top=q+Vector2.up*r*Sin(turn);
            Jade(l,top,r,i==1,turn,a,lifting&&u<.63f);
            if(turn>1.05f)l.Line(top-Vector2.right*r,top+Vector2.right*r,.1f,c.Core,a);
        }
        Strand(l,p.At,p.At+p.Section,side*Sin(turn),0,0,.083f,c.Core,a*Sin(turn),true);
    }

    /// <summary>拔出真实边心。玉子缩入掌中，碎光没入胸口。</summary>
    internal static void Recall(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var end=p.At+p.Section+Vector2.up*.65f;
        if(p.ActionAge<0)
        {
            l.Spot(p.At,.66f,c.Edge,a*.66f,true,.59f);
            for(int j=-1;j<=1;j+=2)
                l.Between(T.Ivory,p.At+new Vector2(j*(1-.42f*t),1),p.At+new Vector2(.26f*j,.13f),.24f,a);
            return;
        }
        float s=Window(t,0,.68f);
        var point=Vector2.Lerp(p.At,end,s)+Vector2.up*Sin(PI*s)*1.58f;
        float crack=Window(t,.58f,.94f);
        Jade(l,point,.59f*p.Scale*(1-crack),false,s*PI,a*(1-crack));
        if(crack>0)Fracture(l,end,.69f,crack,c,a);
        l.Spot(end,.45f,c.Core,a*crack*.74f);
    }
}
