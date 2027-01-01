using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>每个法体只画自己。起手、投送、已落阵眼和横截面均来自本场。</summary>
internal static class ArtInk
{
    /// <summary>椭圆上的一点。</summary>
    private static Vector2 Orbit(float a, float r, float y = 1) => new(Cos(a) * r, Sin(a) * r * y);

    /// <summary>每支血流自有水头和倒卷的血沫，尾丝随速度拉开，吞取后横截面才会变宽。</summary>
    internal static void Tide(InkLines l, in InkPose p, in Pigment c)
    {
        float a = p.Working, s = p.Scale, t = p.Time + p.Seed * .76f;
        float length = p.ActionAge < 0 ? 0 : Min(1.41f, Min(p.Extrusion.x * .19f, p.ActionAge * 5));
        for (int j = -2; j <= 2; j++)
        {
            var last = p.At;
            for (int i = 1; i <= 15; i++)
            {
                float u = i / 15f;
                float h = j * .23f * Sin(PI * u) + .16f * Sin(8 * u - 9 * t + j * .7f);
                var pt = p.Point(-length * u, h) + Orbit(6 * t + j + 3 * u, .2f * s * (1 - u));
                float r = s * (.32f - .24f * u);
                l.Line(last, pt, r * 1.56f, c.Edge, a * (1 - u * .85f), true);
                l.Line(last, pt, r, j < 0 ? c.Mid : c.Base, a, p.Behind);
                l.Line(last + Vector2.up * r * .32f, pt + Vector2.up * r * .32f, r * .29f, c.Lit, a * (1 - u));
                last = pt;
            }
        }
        for (int i = 0; i < 10; i++)
        {
            float u = Repeat(t * 1.42f + i * .381f, 1);
            var pos = p.Point(-u * length * .82f, (i % 2 == 0 ? 1 : -1) * Sin(PI * u) * .87f);
            l.Picture(ArtTiles.RedPearl, pos, (.39f-.26f*u)*s, .17f*Sin(t*6+i), a, p.Behind);
            l.Spot(pos + Vector2.up * .05f, .06f * s, c.Core, a * (1 - u));
        }
    }

    /// <summary>寄念先绕器而出，俯冲时披帛后扬，爪尖向前探。</summary>
    internal static void Wraith(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working, t = p.Time;
        bool preparing = p.ActionAge < 0;
        var head = preparing ? p.At + Orbit(PI * 2 * p.Phase, s * (1 - p.Phase), .76f) : p.At;
        for (int j = -1; j <= 1; j++)
        {
            var prev = head;
            for (int k = 1; k <= 19; k++)
            {
                float u = k / 19f;
                var pt = head - (preparing ? Vector2.up : p.X) * ((1.86f + .24f * j) * u * s)
                    + p.Y * ((.54f * j + .27f * Sin(11 * u - t * 12 + j)) * u);
                l.Line(prev, pt, s * (.48f - .45f * u), c.Edge, a * (1 - u), true);
                l.Line(prev, pt, s * (.24f - .22f * u), j == 0 ? c.Mid : c.Lit, a * (1 - .75f * u), true);
                prev = pt;
            }
            if (j == 0) continue;
            var elbow = head - p.X * (.58f * s) + p.Y * (.76f * j);
            var paw = head + p.X * (s * (.31f + .26f * Sin(t * 9 + j))) + p.Y * (.63f * j);
            l.Line(head, elbow, .26f * s, c.Base, a);
            l.Line(elbow, paw, .17f * s, c.Mid, a);
            for (int i = -1; i <= 1; i++) l.Line(paw, paw + p.X * (.31f * s) + p.Y * (.12f * i), .066f * s, c.Core, a);
        }
        l.Picture(ArtTiles.Shade, head, 1.23f * s, .15f * Sin(t * 8), a, p.Behind);
    }

    /// <summary>每一拍由不同的弦先弯后放，弦端不动。</summary>
    internal static void Strings(InkLines l, in InkPose p, in Pigment c)
    {
        if (p.ActionAge >= 0) { Crest(l, p, c, 2); return; }
        for (int i = 0; i < 7; i++)
        {
            float bend = (i == (p.Seed * 3 + 1) % 7 ? .53f : .12f) * Sin(PI * p.Phase);
            var at = p.At + p.X * ((i - 3) * .115f);
            var last = at - p.Y;
            for (int n = 1; n <= 8; n++)
            {
                float u = n / 8f;
                var pt = at + p.Y * (2 * u - 1) - p.X * (bend * Sin(PI * u) * Cos(4 * PI * u + p.Time * 22));
                l.Line(last, pt, .066f, bend > .13f ? "#ffda73" : c.Lit, p.Working);
                last = pt;
            }
            l.Spot(at + p.Y, .09f, c.Core, p.Working);
        }
    }

    /// <summary>同一真实波锋的断续亮边。余纹逐条收短。</summary>
    private static void Crest(InkLines l, in InkPose p, in Pigment c, int count)
    {
        float s = p.Scale;
        for (int i = count - 1; i >= 0; i--)
        {
            var last = p.At;
            for (int k = 0; k <= 22; k++)
            {
                float q = k / 11f - 1, fade = 1 - q * q * .73f;
                var pt = p.Point(-(.23f * i + q * q * s * .27f + .062f * Sin(q * 10 + p.Time * 19 + i)),
                    q * (1 - .12f * i));
                if (k > 0)
                {
                    l.Line(last, pt, .19f * s * fade, c.Mid, .48f * p.Working);
                    l.Line(last, pt, .086f * s * fade, i == 0 ? c.Core : c.Lit, p.Working);
                }
                if (i == 0 && (k + p.Seed) % 4 == 0)
                    l.Spot(pt + p.X * (.13f * Sin(12 * p.Time + k)), .081f * s, "#ffe299", p.Working);
                last = pt;
            }
        }
    }

    /// <summary>棋盘与收气的边共用四个向量。下一手先在空中悬停，触地后才拉出封线。</summary>
    internal static void Stones(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        int count = (int)p.Extrusion.x;
        Vector2 x = new(.707f * s, .707f * s), y = new(-.707f * s, .707f * s);
        l.Face(p.At + x, p.At + y, p.At - x, c.Edge, .41f * a, true);
        l.Face(p.At + x, p.At - y, p.At - x, c.Edge, .41f * a, true);
        // 近沿的榫边比远沿低，落子仍取原有的四个杀位。
        Vector2 from = p.At+x;
        for (int edge = 0; edge < 4; edge++)
        {
            Vector2 to = p.At + (edge switch { 0 => y, 1 => -x, 2 => -y, _ => x });
            l.Line(from-Vector2.up*s*.045f,to-Vector2.up*s*.045f,.094f*s,c.Edge,a,true);
            l.Line(from,to,.065f*s,c.Base,a,true);
            l.Line(from,to,.022f*s,c.Lit,a,true);
            l.Picture(ArtTiles.EndCap,from,.17f*s,0,a,true);
            from = to;
        }
        int divisions = s > 3 ? 6 : 4;
        for (int i = 1 - divisions; i < divisions; i++)
        {
            float w = i / (float)divisions;
            var h = x * (1 - Abs(w));
            l.Line(p.At + y * w - h, p.At + y * w + h, .059f, c.Lit, .73f * a, true);
            h = y * (1 - Abs(w));
            l.Line(p.At + x * w - h, p.At + x * w + h, .059f, c.Lit, .73f * a, true);
        }
        for (int i = 0; i <= Min(count, 3); i++)
        {
            if ((p.Contents & 1<<i)!=0) continue;
            float drop = i == count ? 1 - Pow(p.Phase, 3) : 0;
            float angle = PI * .5f * (i + .5f);
            var foot = p.At + Orbit(angle, s * p.Extrusion.y);
            var h = Orbit(angle + PI * .5f, s * .43f);
            if (i < count) l.Line(foot - h, foot + h, .067f * s, c.Core, a, true);
            l.Spot(foot, s * .22f, c.Edge, a * .72f, true, .45f);
            if (i == count-1)
            {
                float ring = SmoothStep(0,1,p.Phase*2.4f);
                l.Spot(foot, s*(.22f+.24f*ring), c.Lit, a*.39f*(1-ring), true, .63f);
            }
            var piece = s>=2.7f ? (i%2==0?ArtTiles.BlackStone:ArtTiles.WhiteStone) :
                (i%2==0?ArtTiles.Obsidian:ArtTiles.Ivory);
            l.Picture(piece,
                foot + Vector2.up * ((drop+.062f)*s), .43f*s, drop*.19f, a, footOffset:foot.y-p.At.y);
        }
    }

    /// <summary>行笔、积墨、点睛，纸上的兽影随召唤落地而散。</summary>
    internal static void Scroll(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, t = p.ActionAge < 0 ? p.Phase : 1;
        float a = p.ActionAge < 0 ? p.Working : 1 - p.Phase;
        var mid = p.At + Vector2.up * (.68f*s*a);
        float open = SmoothStep(.07f, 1, Min(1,t*2.7f));
        var x = new Vector2(1,.094f) * (s*open);
        var y = new Vector2(-.12f,.63f)*s;
        l.Spot(p.At,s*.91f,c.Edge,.51f*a,true,.32f);
        // 宣纸逐段展开，边缘先起伏、再绷直，点睛后卷向地面。
        var last = mid-x;
        for (int i = 1; i <= 12; i++)
        {
            float f = i/12f;
            var at = mid+x*(2*f-1) + Vector2.up*(s*.074f*Sin(12*f-9*p.Time)*(1-.75f*open));
            l.Face(last-y,last+y,at+y,c.Core,.91f*a,true);
            l.Face(last-y,at-y,at+y,c.Core,.91f*a,true);
            l.Line(last-y,at-y,s*.078f,c.Base,a,true);
            l.Line(last+y,at+y,s*.045f,c.Lit,a,true);
            last = at;
        }
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var edge = mid + x*sign;
            l.Line(edge-y,edge+y,.19f*s,"#422734",a,true);
            l.Line(edge-y,edge+y,.094f*s,"#b16d38",a,true);
            l.Picture(ArtTiles.EndCap,edge+y,.23f*s,t*sign,a,true);
            l.Picture(ArtTiles.EndCap,edge-y,.21f*s,t*sign,a,true);
        }
        float draw = SmoothStep(0,1,InverseLerp(.22f,.76f,t));
        l.Picture(ArtTiles.TigerInk,mid,s*(1+.34f*draw),.09f,a*draw,true);
        if (t > .76f)
            for (int sign = -1; sign <= 1; sign += 2)
                l.Spot(mid + new Vector2(sign*.32f,.064f)*s,.061f*s,"#ffd963",a,true);
        var nib = t < .76f ? mid+Orbit(-13*t,.42f*s*(1-t),.71f) :
            mid+Vector2.right*((t<.88f ? -1 : 1)*.32f*s);
        l.Picture(ArtTiles.Brush,nib+new Vector2(.29f,.44f)*s,.71f*s,.12f*Sin(17*t),a);
    }

    /// <summary>从文火、武火到收丹，每一候火舌的半径沿用本拍热区。</summary>
    internal static void Kiln(InkLines l, in InkPose p, in Pigment c)
    {
        float stage = Max(0, p.Extrusion.x - 1), a = p.Working;
        float s = p.Scale * a;
        float h = p.ActionAge < 0 ? .31f : (.71f + .66f * Sin(stage * PI / 2) + .24f * Cos(p.Phase * PI));
        l.Spot(p.At, s, c.Edge, a * .59f, true, .68f);
        for (int i = 0; i < 13; i++)
        {
            float angle = i * 2.4f + p.Time * 3;
            float u = Repeat(p.Time * 1.76f + i * .37f, 1);
            var root = p.At + Orbit(angle, s * (.36f + .56f * (i % 3) / 2), .63f);
            var mid = Vector2.Lerp(root, p.At, u * .84f) + Vector2.up * (s * h * u);
            var tip = mid + Orbit(1.56f + .41f * Sin(11 * p.Time + i), .35f * s);
            var last = root;
            bool behind = Sin(angle) > 0;
            for (int j = 1; j <= 9; j++)
            {
                float f = j / 9f;
                float w = s * (.37f - .32f * f);
                var at = Vector2.Lerp(root, tip, f) + Vector2.right * (s * f * .16f * Sin(i + 6 * f - p.Time * 11));
                l.Line(last, at, w * 1.28f, c.Base, a * .47f, behind);
                l.Line(last, at, w, stage == 2 ? c.Lit : c.Mid, a * .91f, behind);
                l.Line(last, at, w * .53f, f < .44f ? c.Core : c.Lit, a * (1 - f), behind);
                if (j % 3 == 1) l.Spot(at, w * .31f, c.Core, a * .62f, behind);
                last = at;
            }
            l.Picture(ArtTiles.Fire, mid, s * (.54f - .36f * u), .38f * Sin(i + 9 * p.Time), a * (1 - u * u), Sin(angle) > 0);
            l.Spot(tip + Vector2.up * (u * s * .43f), .067f, c.Core, a * (1 - u));
        }
    }

    /// <summary>颈骨逐节仰起，鬃须滞后，颌下蓄压。离口后只剩传播中的声浪。</summary>
    internal static void Roar(InkLines l, in InkPose p, in Pigment c)
    {
        if (p.ActionAge >= 0) { Crest(l, p, c, 4); return; }
        CoilInk.Wyrm(l, p, c);
    }
}
