using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>薄膜和镶边分别选材，沿同一条曲面边界生长。实体使用随受力方向转动的切面。</summary>
internal static partial class InkPatterns
{
    /// <summary>按真实投影取镜缘。仅在退去时横向合拢。</summary>
    private static Vector2 Oval(in InkPose p,float angle,float size=1)=>
        p.At+p.Extrusion*.5f+(p.X*(Cos(angle)*p.Phase)+p.Y*Sin(angle))*size;

    /// <summary>把同一面上的刻线和反光钉在倾斜镜身上。</summary>
    internal static void GlassFace(InkLines l,in InkPose p,float closer)
    {
        var centre=new Vector3(p.At.x,p.Ground,p.Section.x)+(Vector3)(p.Extrusion*.5f);
        l.Sheet(centre,p.X*p.Phase,Vector3.forward*p.Section.y,closer);
    }

    /// <summary>整片平镜只组装一次，装饰和镜面共用同一轮层次与预算。</summary>
    internal static void HandMirror(InkLines l,in InkPose p,in Pigment ink)
        => SetGlass(l,p,Pigment.Bronze);

    /// <summary>冷色平镜沿真实镜沿结晶。</summary>
    internal static void FrostGlass(InkLines l,in InkPose p,in Pigment ink)
    {
        SetGlass(l,p,Pigment.Glass);
        FrostEdge(l,p,ink);
    }

    private static void SetGlass(InkLines l,in InkPose p,in Pigment rim)
    {
        if (p.Y.sqrMagnitude < .0005f) return;
        Rim(l,p,rim);
        if (Abs(p.X.x) > .072f*p.Scale) Film(l,p,Pigment.Glass);
    }

    /// <summary>霜从镜边升起，根部随镜轴转动。</summary>
    private static void FrostEdge(InkLines l,in InkPose p,in Pigment c)
    {
        for (int i=-2;i<=2;i++)
        {
            var root = p.Point(i*.41f,.63f-.08f*i*i);
            var tip = root + p.Y*(.33f+.16f*Mathf.Cos(i*2+p.Time*4)) + p.X*(i*.09f);
            l.Between(ArtTiles.Glacier,root,tip,p.Scale*.23f,p.Phase);
        }
    }

    /// <summary>内部有深浅变化的薄膜。掠过的反光带按弦长裁进曲面。</summary>
    internal static void Film(InkLines l, in InkPose p, in Pigment ink)
    {
        GlassFace(l,p,.004f);
        int steps = 18 + 2 * (int)(Min(12, 5 * p.Scale) * l.Detail);
        for (int i = 0; i < steps; i++)
        {
            float a = i * 2 * PI / steps, b = (i + 1) * 2 * PI / steps;
            Vector2 u = Oval(p, a), v = Oval(p, b);
            l.Face(p.At+p.Extrusion*.5f,u,v,Sin(a)>0?ink.Mid:ink.Base,.44f*p.Phase);
            l.Line(Oval(p, a, .88f), Oval(p, b, .88f), .095f, ink.Lit, .79f * p.Phase);
            if (i % 4 != 0 && l.Detail > .25f)
                l.Line(Oval(p, a, .74f), Oval(p, b, .74f), .075f, ink.Fleck, .38f * p.Phase);
        }
        for (int j = 0; j < 3; j++)
        {
            float q = Repeat(p.Time * 1.65f + j * .39f, 1) * 2 - 1;
            float a = Acos(q);
            Vector2 start = Oval(p, a + .44f, .86f), end = Oval(p, .44f - a, .86f);
            l.Line(start, end, j == 0 ? .21f : .09f, ink.Lit, .45f * p.Phase);
            l.Line(start, Vector2.Lerp(start, end, .46f), .08f, ink.Core, .81f * p.Phase);
        }
        Glint(l, Oval(p, p.Time * 6f, .85f), .14f, ink, p.Phase);
    }

    /// <summary>暗底承托金属边，薄亮面随转角游走，内外分段错开。</summary>
    internal static void Rim(InkLines l, in InkPose p, in Pigment ink)
    {
        if(p.Y.sqrMagnitude<.0005f)return;
        int steps=16+(l.Detail>.4f?8:0)+(l.Detail>.7f&&p.Scale>1.6f?8:0);
        float a=p.Phase;
        float width=Clamp(.133f+.059f*Sqrt(p.Scale),.12f,.32f);
        Vector3 pivot=new(p.At.x,p.Ground,p.Section.x);
        var x=(Vector3)p.X*p.Phase;
        var y=Vector3.forward*p.Section.y;
        var depth=(Vector3)p.Extrusion;
        for(int j=0;j<steps;j++)
        {
            float angle=2*PI*j/steps,next=2*PI*(j+1)/steps;
            Vector3 first=pivot+x*Cos(angle)+y*Sin(angle);
            Vector3 last=pivot+x*Cos(next)+y*Sin(next);
            Vector2 u=InkPose.Project(first+depth*.5f),v=InkPose.Project(last+depth*.5f);
            Vector2 left=u-p.Extrusion,right=v-p.Extrusion;
            // 每一圈的镶边都有外壁与回钩，不再依靠强行扭歪镜面露出正面。
            float face=Sin((angle+next)*.5f)-p.X.normalized.y*Cos((angle+next)*.5f);
            if(face>-.03f)
            {
                l.Sheet((first+last)*.5f,(last-first)*.5f,depth*.5f);
                string color=Sin(angle)>.55f?ink.Mid:ink.Base;
                l.Face(u,v,left,color,a);
                l.Face(left,v,right,color,a);
                l.Line(left,right,width,ink.Edge,a);
                l.Line(left,u,.072f,(j&3)==1?ink.Lit:ink.Edge,a);
                var q=Vector2.Lerp(u,left,.42f);
                l.Line(q,Vector2.Lerp(v,right,.42f),width*.48f,ink.Lit,a);
                if((j&3)==1)
                    l.Spot(q,width*.69f,ink.Core,a,false,.83f);
            }
            l.Part((first.y+last.y)*.5f-p.Ground+p.Extrusion.y*.5f-.009f);
            l.Line(u,v,width*1.28f,ink.Edge,a);
            l.Line(u,v,width*.81f,Cos(angle*3-p.Time*5)>.38f?ink.Core:ink.Lit,a);
            if(j%4==1)l.Spot(u,width*.64f,ink.Core,a);
        }
        GlassFace(l,p,.014f);
        for (int i = 0; i < 4; i++)
        {
            float at = i * PI * .5f;
            var point = Oval(p, at);
            Vector2 along = (point - p.At).normalized * .24f, side = Vector2.Perpendicular(along) * .55f;
            l.Face(point - side, point + side, point + along, ink.Lit, p.Phase);
            l.Face(point - side, point + side, point - along, ink.Mid, p.Phase);
            l.Spot(point, .085f, ink.Core, p.Phase);
        }
    }

    /// <summary>贴地翻出的尘团与逆向跳石，离地后落回原地。</summary>
    internal static void Wake(InkLines l, in InkPose p, in Pigment ink)
    {
        float r = p.Scale;
        int count = 4 + (int)(l.Detail * 16);
        float speed = Min(1f, p.Time * 3f);
        for (int i = 0; i < 5; i++)
        {
            float drift = Repeat(p.Time * 3.2f + i * .38f, 1);
            var tip = p.Point(drift * r * speed, (i - 2) * .35f * r);
            l.Line(tip, tip + p.X * ((.42f + r * .5f) * speed), .09f, ink.Fleck, 1 - drift, true);
        }
        for (int i = 0; i < count; i++)
        {
            float t = Repeat(Noise(p.Seed, i) + p.Time * 2.8f, 1);
            Vector2 at = p.Point(t * Min(1.8f, p.Time * 4), (Noise(p.Seed, 50 + i) * 2 - 1) * r * .7f);
            l.Spot(at, (.16f + t * .38f) * r, ink.Fleck, (1 - t) * .68f, true, .56f);
            if (i % 2 == 0)
                l.Spot(at + Vector2.up * (4 * t * (1 - t) * r * .55f), .09f * (1 - t), ink.Base, 1 - t);
        }
    }

    /// <summary>破碎后先见厚块，再见切角和地面尘团。落点留在接触附近。</summary>
    internal static void Shatter(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, scale = Sqrt(p.Scale), fade = Saturate((1 - t) * 2.4f);
        l.Spot(p.At, (.25f + t * .8f) * scale, ink.Mid, .35f * fade, true, .45f);
        int n = 6 + (int)(l.Detail * Min(20, 9 * p.Scale));
        for (int i = 0; i < n; i++)
        {
            float q = Noise(p.Seed, i);
            Vector2 spin = Ray(i * 2.4f + t * 5);
            Vector2 pos = p.At + (Ray(i * 2.4f) * (.15f + .76f * t) + p.X * (t - .24f)) * q * scale;
            pos.y += (t * (1 - t) * (1.7f + q * 2.6f) - t * t * .25f) * scale;
            Vector2 a = spin * ((.14f + q * .17f) * scale * (1 - .8f * t));
            Vector2 b = Vector2.Perpendicular(a) * .7f;
            l.Face(pos - b, pos + b, pos + a, ink.Lit, fade);
            l.Face(pos - b, pos + b, pos - a, ink.Base, fade);
        }
    }
}
