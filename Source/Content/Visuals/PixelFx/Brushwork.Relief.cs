using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>活动部件的顶面、立面和地影分别按本拍受力取样。</summary>
internal static partial class Brushwork
{
    /// <summary>局部曲面上的圆与扁弧。地面的圆保持原版投影，转成立面才逐渐压扁。</summary>
    private static Vector2 Oval(float angle,float flat=.48f)=>new(Cos(angle),flat*Sin(angle));

    /// <summary>落脚处压暗。地影不随离地高度走，悬得越高影子越散。</summary>
    private static void Shade(InkLines l,Vector2 foot,float radius,float alpha,float lift=0)
    {
        l.Spot(foot,radius*(.73f+.18f*lift),"#1e2534",alpha*.33f/(1+.38f*lift),true,.34f);
        if(l.Detail>.34f)l.Spot(foot,radius*.45f,"#201733",alpha*.39f/(1+lift),true,.32f);
    }

    /// <summary>同一粒玉、生漆、瞳仁都可以翻面。顶上的反光点不随转向翻到背光处。</summary>
    private static void Gloss(InkLines l,Vector2 at,float r,float flat,in Pigment c,float a,bool rear=false)
    {
        if(r<=.012f||a<=.01f)return;
        l.Spot(at-Vector2.up*r*.12f,r*1.09f,c.Edge,a,rear,flat);
        l.Spot(at,r*.94f,c.Base,a,rear,flat);
        var top=at+new Vector2(-.07f,.24f*flat)*r;
        l.Spot(top,r*.85f,c.Mid,a,rear,flat*.93f);
        l.Spot(top+new Vector2(-.17f,.13f*flat)*r,r*.63f,c.Lit,a,rear,flat*.76f);
        if(l.Detail>.27f)l.Spot(top+new Vector2(-.38f,.25f*flat)*r,r*.29f,c.Core,a,rear,Max(.41f,flat));
    }

    /// <summary>两条轮廓之间留出厚薄变化。用截面的上缘、背面和刃脊拼接相邻瓦片。</summary>
    private static void Facet(InkLines l,Vector2 root,Vector2 tip,Vector2 waist,
        in Pigment c,float a,bool rear=false,float along=.48f)
    {
        Vector2 mid=Vector2.LerpUnclamped(root,tip,along);
        var lobe=mid+waist;var toe=mid-waist;
        l.Face(root,lobe,tip,c.Mid,a,rear);
        l.Face(root,tip,toe,c.Base,a,rear);
        l.Face(mid,lobe,tip,c.Lit,a,rear);
        l.Line(root,toe,.084f,c.Edge,a,rear);
        l.Line(toe,tip,.07f,c.Edge,a,rear);
        if(l.Detail>.14f)l.Line(root,Vector2.Lerp(mid,tip,.74f),.071f,c.Core,a,rear);
    }

    /// <summary>带厚度的断环。横轴和纵轴可独立倾斜，后片根据脚点落在人物背后。</summary>
    private static void Arc(InkLines l,Vector2 at,Vector2 x,Vector2 y,float start,float sweep,
        float width,in Pigment c,float a,bool ground=false,bool taper=false,float depth=0)
    {
        int n=Max(3,CeilToInt(Abs(sweep)*(l.Detail<.5f?1.9f:3.8f)));
        Vector2 previous=at+x*Cos(start)+y*Sin(start);
        for(int i=1;i<=n;i++)
        {
            float u=i/(float)n,t=start+sweep*u;
            var b=at+x*Cos(t)+y*Sin(t);
            float w=width*(taper?(.09f+.91f*Sin(PI*(i-.5f)/n)):1);
            if(!ground && Abs(depth)>.001f)l.Part(Sin(t)*depth);
            var rise=Vector2.up*w*.51f;
            l.Line(previous-rise,b-rise,w*1.18f,c.Edge,a*.86f,ground);
            l.Line(previous,b,w,i%4==1?c.Mid:c.Lit,a,ground);
            if(l.Detail>.26f&&(i%4==2||i%4==3))l.Line(previous+rise*.46f,b+rise*.46f,w*.5f,c.Core,a,ground);
            previous=b;
        }
        if(!ground && Abs(depth)>.001f)l.Part(0);
    }

    /// <summary>竹枝、发簪、角、刃或骨节沿同一弯曲中线分段，尖端收窄，节根保留暗扣。</summary>
    private static void Spine(InkLines l,Vector2 start,Vector2 end,Vector2 bow,float girth,in Pigment c,float a,
        bool rear=false,float endWidth=.04f)
    {
        var axis=end-start;
        if(axis.sqrMagnitude<.0009f||a<=.01f)return;
        int n=l.Detail<.42f?4:7;
        var last=start;
        var side=Vector2.Perpendicular((axis+4*bow).normalized);
        var low=start-side*girth;
        var high=start+side*girth;
        for(int i=1;i<=n;i++)
        {
            float t=i/(float)n;
            Vector2 next=start+axis*t+bow*(4*t*(1-t));
            Vector2 y=Vector2.Perpendicular((axis+bow*(4-8*t)).normalized)*girth*Lerp(1,endWidth,t*t);
            var bottom=next-y;var top=next+y;
            l.Face(low,last,next,c.Base,a,rear);
            l.Face(low,next,bottom,c.Base,a,rear);
            l.Face(high,last,next,c.Mid,a,rear);
            l.Face(high,next,top,i<=1?c.Base:c.Lit,a,rear);
            l.Line(low,bottom,.086f,c.Edge,a,rear);
            l.Line(high,top,.06f,i%3==1?c.Fleck:c.Core,a,rear);
            low=bottom;high=top;last=next;
        }
    }

    /// <summary>沿真实轨迹逐段减细，取样不足时收短，不在转弯前方拖出虚线。</summary>
    private static void Trail(InkLines l,in InkPose p,float length,float width,in Pigment c,float alpha,
        float swing=0)
    {
        if(p.Path==null)return;
        Vector2 prev=p.At;
        for(int i=1;i<=8;i++)
        {
            float u=i*.125f;
            var foot=p.Path.Behind(length*u,out float rest);
            if(rest>0)break;
            l.Part(foot.y-p.Ground);
            var next=InkPose.Project(foot)+p.Y.normalized*(swing*u*Sin(p.Time*18-u*6));
            l.Line(prev,next,width*(1-.79f*u),i>4?c.Mid:c.Lit,alpha*(1-.84f*u),p.Behind);
            prev=next;
        }
        l.Part(0);
    }

    /// <summary>一瞬的四出高光。只用于反光、绷断或实效触点。</summary>
    private static void Glint(InkLines l,Vector2 at,float size,float turn,in Pigment c,float a,bool rear=false)
    {
        Vector2 d=Ray(turn)*size;var n=Vector2.Perpendicular(d);
        l.Face(at-d,at+n*.17f,at+d,c.Lit,a,rear);
        l.Face(at-d,at-n*.17f,at+d,c.Core,a,rear);
        l.Line(at-n*.71f,at+n*.71f,.074f,c.Core,a,rear);
        l.Spot(at,size*.19f,c.Core,a,rear);
    }

    /// <summary>把画稿中的一笔由脚下压向真实受力方向。</summary>
    private static Vector2 Push(in InkPose p)=>p.Section.sqrMagnitude>.0001f?p.Section.normalized:p.X;
}
