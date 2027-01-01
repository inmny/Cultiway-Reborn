using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class Brushwork
{
    /// <summary>在已有的局部画布内沿两端生出一条渐细的骨架。平滑摆动与折线共用端点和明暗面。</summary>
    internal static void Tendril(PixelWorldCanvas layer,Vector2 start,Vector2 end,float width,float bend,
        float time,in Pigment color,float opacity,bool broken=false)
    {
        var axis=end-start;
        if(axis.sqrMagnitude<1||opacity<.025f)return;
        var n=Vector2.Perpendicular(axis.normalized);
        var last=start;
        for(int i=1;i<=8;i++)
        {
            float u=i*.125f;
            float angle=broken?i*2.83f+Floor(time*7)*1.3f:u*5-time;
            var point=start+axis*u+n*(bend*Sin(PI*u)*Sin(angle));
            float r=Max(.52f,width*(1-.82f*u));
            layer.Bar(last,point,r+.62f,color.Edge,opacity*.76f);
            layer.Bar(last,point,r,color.Mid,opacity);
            layer.Bar(last-n*(r*.27f),point-n*(r*.27f),Max(.5f,r*.44f),i<6?color.Lit:color.Core,opacity);
            last=point;
        }
    }

    /// <summary>前短后长的鳞甲。顺着关节切两面，末端始终留一道浅色崩边。</summary>
    internal static void Scute(PixelWorldCanvas layer,Vector2 root,Vector2 tip,float radius,in Pigment c,float a)
    {
        var axis=tip-root;
        var n=Vector2.Perpendicular(axis.normalized)*radius;
        Vector2 l=root-n,h=root+n,f=tip-n*.62f,g=tip+n*.62f;
        layer.Poly(c.Edge,a,l,h,g,tip+axis*.24f,f);
        layer.Poly(c.Base,a,l,root,tip,f);
        layer.Poly(c.Mid,a,root,h,g,tip);
        layer.Poly(c.Lit,a,h,root,root-axis*.22f,l);
        layer.Bar(l,root,.61f,c.Core,a);
    }
    /// <summary>以真正的脊端为刃尖，剑首和剑格向后展开。剑穗引出反向余势。</summary>
    internal static void Hilt(PixelWorldCanvas layer,Vector2 guard,Vector2 tip,float angle,float a,in Pigment c)
    {
        var x=(tip-guard).normalized;
        var n=Vector2.Perpendicular(x);
        float span=Clamp((tip-guard).magnitude*.25f,3,8);
        var end=guard-x*span*1.38f;
        Tendril(layer,end,end-x*span*1.75f+n*(Sin(angle)*span),1.39f,span*.52f,angle,Pigment.Flame,a);
        layer.Bar(guard,end,2.12f,c.Edge,a);
        layer.Bar(guard,end,.93f,c.Lit,a);
        for(int j=-1;j<=1;j+=2)
        {
            var wing=guard+n*(span*j);
            Scute(layer,guard,wing+x*span*.42f,1.75f,Pigment.Bronze,a);
        }
        layer.Bar(guard,tip,1.39f,c.Mid,a);
        layer.Bar(guard+n*.69f,tip,.63f,c.Core,a);
        layer.Disc(guard,1.84f,1.84f,c.Core,a);
    }

    /// <summary>一笔可回卷的厚边。位移由贝塞尔曲线给出，亮面始终朝屏幕左上，弯过来时不会忽然换边。</summary>
    internal static void Plume(PixelWorldCanvas layer, Vector2 root, Vector2 joint, Vector2 tip, float width,
        in Pigment ink, float opacity, float throat = .46f, int cuts = 6)
    {
        if (opacity < .018f || width < .14f) return;
        Vector2 prev = root;
        for (int i = 1; i <= cuts; i++)
        {
            float v = i / (float)cuts;
            var spine = Vector2.Lerp(Vector2.Lerp(root, joint, v), Vector2.Lerp(joint, tip, v), v);
            var dir = (spine - prev).normalized;
            var normal = Vector2.Perpendicular(dir);
            if (normal.x + normal.y > 0) normal = -normal;
            float u = (i - .5f) / cuts;
            float w = Max(.38f, width * (throat * (1-u) + (1-throat) * Sin(PI * u)) * (1 - u*u*.61f));
            layer.Bar(prev, spine, w + .57f, ink.Edge, opacity * .73f);
            layer.Bar(prev, spine, w, i == cuts ? ink.Lit : ink.Mid, opacity);
            if (w > .88f)
            {
                var shift = normal * (.41f * w);
                layer.Bar(prev - shift, spine - shift, .45f * w, ink.Base, opacity * .92f);
                layer.Bar(prev + shift, spine + shift, Max(.52f, .39f * w), ink.Lit, opacity);
                if (i + 2 >= cuts || i == 2)
                    layer.Bar(prev + shift * 1.21f, spine + shift * 1.21f, .57f, ink.Core, opacity);
            }
            prev = spine;
        }
    }

    /// <summary>每缕先弯腰、再翻起一截短焰。余火离开同一条中线，无需在每帧另抽随机数。</summary>
    internal static void Flicker(PixelWorldCanvas layer, Vector2 basePoint, Vector2 lift, float w, float phase,
        in Pigment ink, float opacity)
    {
        float push = Sin(phase * 1.37f);
        var drift = Vector2.Perpendicular(lift) * (.21f * push);
        var mid = basePoint + lift * .59f + drift;
        var rim = basePoint + lift * (.93f + .17f * Cos(phase)) - drift;
        Plume(layer, basePoint, mid, rim, w, ink, opacity, .59f, 5);
        layer.Bar(basePoint, Vector2.Lerp(basePoint, mid, .71f), Max(.5f, w * .27f), ink.Core, opacity);
        if (push < .53f) return;
        layer.Disc(rim + lift * (.28f * push), w * .24f, w * .33f, ink.Fleck, opacity * push);
    }
}
