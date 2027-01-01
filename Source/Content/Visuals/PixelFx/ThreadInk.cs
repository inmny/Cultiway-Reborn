using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>绕行的刻片以真实脚点分层。旋转、出土和收缩各有自己的节奏。</summary>
internal static class ThreadInk
{
    internal static InkPattern Court(PixelImage tile, int count, float lift, float spin = 0,
        bool threads = false, bool inward = false) =>
        (InkLines l, in InkPose p, in Pigment c) =>
        {
            float size = p.Scale, fade = p.Working;
            float t = p.Time;
            var last = Vector2.zero;
            for (int i = 0; i <= count; i++)
            {
                int j = i % count;
                float a = 6.283185f * j / count + spin * t + p.Seed * .51f;
                float phase = Mathf.Repeat(t * 1.5f - j * .183f,1);
                float rise = Mathf.SmoothStep(0,1,t * 5 - .4f * (j % 3));
                float depth = Mathf.Sin(a);
                var offset = new Vector2(Mathf.Cos(a),depth * .75f);
                var basePoint = p.At + offset * (size * (inward ? 1 - .54f * phase : .88f));
                bool rear = depth > 0;
                float bob = Mathf.Sin(a * 3 + t * 6);
                var top = basePoint + Vector2.up * (size * Mathf.Min(lift,.79f) * rise * (.84f + .12f * bob));
                if (threads && i > 0) Fork(l,last,top,size * .028f,c,fade,rear,phase);
                if (threads && j%2 == 0 && i<count) Fork(l,top,p.At + Vector2.up*.12f,size*.018f,c,fade*.67f,rear,phase);
                last = top;
                if (i == count) continue;
                l.Spot(basePoint,size * .165f,c.Edge,.38f * fade,rear,.34f);
                float width = size * (.254f + .044f * bob) * (.36f + .64f * rise);
                if (lift >= 1)
                    l.Between(tile,basePoint,top - offset * (.21f * size),width,fade,0,rear);
                else l.Picture(tile,top,width,bob * .18f,fade,rear,basePoint.y - top.y);
                l.Spot(top + Vector2.up * width * .18f,size * .054f,c.Lit,fade * (1 - phase),rear);
            }
        };

    /// <summary>内塌的裂口、外旋的风带和翻腾的烟气。片屑沿弧线翻面，按地面纵深穿过人物。</summary>
    internal static InkPattern Eddy(PixelImage grain,int arms,float spin,float height,bool sink=false) =>
        (InkLines l,in InkPose p,in Pigment c) =>
        {
            float fade=p.Working, r=p.Scale;
            if (sink)
            {
                l.Spot(p.At,r*.54f,c.Base,fade*.65f,true,.65f);
                l.Spot(p.At+Vector2.up*r*.05f,r*.4f,c.Edge,fade*.87f,true,.63f);
            }
            int n=l.Detail < .52f ? 5 : 10;
            for (int i=0;i<arms;i++)
            {
                Vector2 prev=default;
                float baseAngle=6.283185f*i/arms+p.Seed*.37f;
                float phase=Mathf.Repeat(p.Time*1.53f+i*.31f,1f);
                for (int j=0;j<=n;j++)
                {
                    float f=(float)j/n;
                    float a=baseAngle+p.Time*spin+f*(sink?.56f:2.2f);
                    float rad=r*(sink ? 1-f*.71f : .92f-.34f*f);
                    float y=Mathf.Sin(a);
                    float raise=height*r*f*(.85f+.15f*Mathf.Cos(p.Time*7+i));
                    var point=p.At+new Vector2(Mathf.Cos(a)*rad,.68f*y*rad+raise);
                    bool rear=sink || y>0;
                    if (j>0)
                    {
                        float w=r*(sink?.054f:.029f)*(1.12f-.65f*f);
                        l.Line(prev,point,w*1.7f,sink?c.Edge:c.Mid,fade*.6f,rear);
                        l.Line(prev,point,w,sink?c.Base:c.Lit,fade*(.9f-.52f*f),rear);
                    }
                    if (j==(int)(phase*n))
                    {
                        float width=r*(.14f+.084f*Mathf.Sin(phase*Mathf.PI));
                        l.Picture(grain,point,width,a*.76f,fade*(1-f*f),rear,-raise);
                        l.Spot(point+Vector2.up*(width*.41f),r*.033f,c.Fleck,fade*(1-f),rear);
                    }
                    prev=point;
                }
            }
        };

    /// <summary>寻踪的目光从身边扫向外缘，只亮出正在掠过的一段。</summary>
    internal static void Search(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Time*5,r=p.Scale*(.3f+.66f*p.Phase);
        var eye=p.At+Vector2.up*.53f;
        l.Picture(ArtTiles.HawkEye,eye,.72f,.08f*Mathf.Sin(a),p.Working,true);
        Vector2 last=eye;
        for (int j=0;j<=16;j++)
        {
            var next=p.At+new Vector2(Mathf.Cos(a+j*.34f),.77f*Mathf.Sin(a+j*.34f))*r;
            l.Line(last,next,.07f,c.Lit,p.Working*(1-j/17f),true);
            last=next;
        }
    }

    internal static InkPattern Flight(PixelImage tile, int count, float length, bool spark = false) =>
        (InkLines l, in InkPose p, in Pigment c) =>
        {
            float r = p.Scale;
            for (int i = 0; i < count; i++)
            {
                float a = i * 6.283185f / count + p.Time * 7;
                float y = count == 1 ? 0 : Mathf.Cos(a);
                var tip = p.At + p.X * (r * (.53f - .21f * y)) + p.Y * (.64f * y);
                var root = tip - p.X * (r * length) - p.Y * (.26f * y);
                bool rear = p.Behind || y > .5f;
                var tail = root - p.X * r * .85f + p.Y * (.43f * Mathf.Sin(a + 2.2f));
                if (spark) Fork(l,tail,tip,r * .1f,c,p.Working,rear,Mathf.Repeat(a,1));
                else l.Line(tail,root,r * .12f,c.Mid,p.Working * .63f,rear);
                l.Between(tile,root,tip,r * (.73f - .12f * y),p.Working,0,rear);
                l.Spot(tip,r * .12f,c.Core,p.Working,rear);
            }
        };

    private static void Fork(InkLines l, Vector2 from, Vector2 to, float w, in Pigment c, float fade,
        bool rear,float phase)
    {
        var side = Vector2.Perpendicular(to - from);
        var start = from;
        for (int j = 1; j <= 4; j++)
        {
            var end = Vector2.Lerp(from,to,j * .25f);
            if (j < 4) end += side * (.13f * Mathf.Sin(j * 9 + phase * 23));
            l.Line(start,end,w * 2.1f,c.Mid,fade * .6f,rear);
            l.Line(start,end,w,c.Core,fade,rear);
            start = end;
        }
    }
}

internal static partial class ArtTiles
{
    /// <summary>断面朝上的蓝冰。窄亮边在左，背面分出两道裂缝。</summary>
    internal static readonly PixelImage Glacier = Cut(
        ".....aa..",
        "...aaWaA.",
        "..aWaaAA.",
        ".aWaaAnnk",
        ".aAAAnsnk",
        ".aWAAksnk",
        ".aWAAAnsk",
        "kaAAnnssk",
        "kaaAnnssk",
        "kaWAnksk.",
        "kAanAnsk.",
        "kAnnssk..",
        ".kkksk...");

    /// <summary>蚀雾中翻动的毒囊。</summary>
    internal static readonly PixelImage Cyst = Cut(
        "....m.t..",
        "...ktmk..",
        ".kkyttmk.",
        "kyyttmmmk",
        "kttmmtmik",
        ".kmmitik.",
        "..kiikk..");
}
