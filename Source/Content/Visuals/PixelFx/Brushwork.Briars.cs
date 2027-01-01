using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>木枝沿真实生长线逐节冒芽。前沿碰到阻挡便收根，叶腋朝两侧发出新枝。</summary>
internal static partial class Brushwork
{
    /// <summary>树干外包两层错开的木皮，切口和皮缝随粗细增加，不按总身长放大。</summary>
    private static void WoodStem(InkLines l,Vector2 a,Vector2 b,float radius,float taper,
        float age,in Pigment c,float alpha,bool back)
    {
        if(radius<=.014f||(a-b).sqrMagnitude<.002f)return;
        var x=(b-a).normalized;
        var n=Vector2.Perpendicular(x);
        if(n.y<-.1f)n=-n;
        l.Line(a,b,radius*1.99f,c.Edge,alpha,back);
        l.Line(a,b,radius*1.61f,c.Base,alpha,back);
        l.Line(a+n*radius*.21f,b+n*radius*.21f,radius*.85f,c.Mid,alpha,back);
        l.Line(a+n*radius*.54f,b+n*radius*.47f,Max(.069f,radius*.26f),c.Lit,alpha,back);
        if(l.Detail<=.25f)return;
        for(int i=0;i<3;i++)
        {
            float u=.108f+i*.253f;
            var q=Vector2.Lerp(a,b,u);
            var seam=q+n*(radius*Sin(i*2.61f+age)*.57f);
            var to=Vector2.Lerp(seam,b,.28f)+n*radius*.17f;
            l.Line(seam,to,.071f,i==1?c.Lit:c.Edge,alpha*.81f,back);
        }
        l.Spot(a,radius*.86f,c.Base,alpha,back,.74f);
        l.Spot(a+n*radius*.15f,radius*.62f,c.Mid,alpha,back,.81f);
        if(taper>.51f)l.Line(a-radius*n*.36f,a+radius*n*.37f,.064f,c.Lit,alpha,back);
    }

    /// <summary>穿枝的主茎压在草面上，倒钩顶端露出淡黄的木芯。枝尖受阻钝折，节间随后自行松开。</summary>
    internal static void GrowingBriar(InkLines l,in InkPose p,in Pigment c)
    {
        float length=p.Section.magnitude;
        if(length<.02f)return;
        float r=Clamp(p.Extrusion.x,.19f,1.62f);
        float a=p.Working;
        var twig=new Pigment("#322335","#492b2d","#7d4830","#ce8750","#ffe197","#dcb275");
        var last=p.At;
        int n=Clamp(CeilToInt(length/Max(.73f,1.37f*r)),2,15);
        float step=length/n;
        for(int j=0;j<n;j++)
        {
            float travel=(j+1)*step;
            float angle=j*2.39f+p.Seed*.51f;
            int sign=(j&1)==0?1:-1;
            float ready=Window(length-travel+step,0,.78f)*Window(p.Time,0,.115f);
            float wilt=Window(p.Phase,.023f*j,.66f+.023f*j);
            float sway=Sin(PI*travel/length)*(.52f*Sin(angle+.53f)+.19f*Sin(angle+9*p.Time));
            var ground=p.At+p.X*travel;
            var at=ground+p.Y*(r*.56f*sway);
            var tip=at+Vector2.up*r*(.26f+.23f*sway)*(1-wilt);
            float width=r*(.57f-.32f*travel/length);
            bool back=p.X.y>.13f&&j==0;
            l.Part((at.y+last.y)*.5f-p.Ground);
            l.Line(last-Vector2.up*.08f,at,.91f*r,"#1a3021",a*.41f,true);
            WoodStem(l,last,tip,width,1f,angle,twig,a,back);
            if(j<n-1&&ready>.1f)
            {
                float bud=ready*(1-.76f*wilt);
                var off=p.Y*(sign*r*.91f)+p.X*(-step*.39f);
                var node=tip+off*bud+Vector2.up*(.38f+r*.25f)*bud;
                float curl=.28f*Sin(12*p.Time+angle);
                var hook=node-p.X*(Min(step*.58f,.55f)*bud)+Vector2.up*r*.19f;
                l.Part(at.y+off.y*.61f-p.Ground);
                Spine(l,tip,node,p.X*.1f,r*.247f,twig,a,back,.37f);
                var brim=Vector2.Perpendicular((hook-node).normalized)*(.087f+r*.067f)*bud;
                Facet(l,node,hook,brim,Pigment.Bronze,a,back);
                Leaf(l,node,node+(p.Y*sign*.37f+Vector2.up*.73f+p.X*curl)*bud*(.65f+r*.48f),
                    (.113f+.24f*r)*bud,angle+curl,c,a,back);
                if(l.Detail>.37f)
                    Leaf(l,tip,tip+(-p.Y*sign*.81f+p.X*.23f)*r*bud,.28f*r*bud,angle*.37f,c,a,true);
            }
            if(j==n-1)
            {
                l.Part(ground.y-p.Ground);
                if(p.Contents>0)
                    Cap(l,tip,.41f*r,.55f,.22f*r,angle,twig,a);
                else
                {
                    var nose=Vector2.Lerp(last,tip,.057f);
                    Facet(l,nose,tip,p.Y*width,twig,a);
                    l.Line(nose+p.Y*width*.37f,tip,.081f,twig.Core,a);
                }
            }
            last=tip;
        }
    }
}
