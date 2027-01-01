using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>天地诸法的笔法。轴取当前投影，横截面取实际阵位，摆动只改变枝叶、翎羽和流苏。</summary>
internal static class MeridianInk
{
    /// <summary>法体自己的左右和前后。</summary>
    private static Vector2 At(in InkPose p, float x, float y) => p.At + (p.X * x + p.Y.normalized * y) * p.Scale;

    /// <summary>俯视下的一段弧线。断开端留下亮点，交错时远弧退到后层。</summary>
    private static void Arc(InkLines l, Vector2 at, float radius, float flat, float from, float span,
        string color, float alpha, float width, bool floor = false)
    {
        int steps = l.Detail > .36f ? 22 : 12;
        var prev = at;
        for (int i = 0; i <= steps; i++)
        {
            float t = from + span * i / steps;
            var pt = at + new Vector2(Cos(t), flat * Sin(t)) * radius;
            if (i > 0) l.Line(prev, pt, width * (.52f + .48f * i / steps), color, alpha, floor || Sin(t) > 0);
            prev = pt;
        }
        l.Spot(prev, .87f * width, color, alpha, floor);
    }

    /// <summary>双面叶片，羽轴从根部延伸至尖端。</summary>
    private static void Leaf(InkLines l, Vector2 start, Vector2 end, float width, in Pigment c, float a, bool rear)
    {
        var d = end - start;
        var h = new Vector2(-d.y, d.x).normalized * width;
        var mid = start + d * .41f;
        l.Face(start, mid + h, end, c.Mid, a, rear);
        l.Face(start, mid - h, end, c.Base, a, rear);
        l.Line(start, end, Max(.055f, width * .29f), c.Lit, a, rear);
    }

    /// <summary>枣核破壳，两侧细藤先蜷再舒，叶片由根至梢依次翻出。</summary>
    internal static void Pod(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        for (int j = -1; j <= 1; j += 2)
        {
            var last = p.At;
            for (int i = 1; i <= 12; i++)
            {
                float f = i / 12f;
                float q = f * 6.4f - p.Time * 10 + p.Seed;
                var pt = At(p, -f * 2.27f, j * (.39f + .44f * Sin(q)) * f);
                l.Line(last, pt, s * (.23f - .13f * f), c.Base, a);
                if (i % 3 == 0) Leaf(l, pt, pt + p.Y * (j * .55f) - p.X * (.46f * s), .17f * s, c, a, j > 0);
                last = pt;
            }
        }
        l.Between(ArtTiles.SeedPod, At(p,-.66f,0), At(p,.85f,0), 1.04f * s, a, rear:p.Behind);
        for (int side = -1; side <= 1; side += 2)
            l.Between(ArtTiles.Barb, At(p,.18f,side*.26f),
                At(p,-.97f,side*(.61f+.15f*Sin(p.Time*13))), side*.39f*s, a, rear:p.Behind);
    }

    /// <summary>鱼脊反向传波，尾鳍后甩，箭尖始终对准当前航向。</summary>
    internal static void Fish(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        float beat = p.Time * 14 + p.Seed;
        var last = At(p, -1.96f, .48f * Sin(beat - 6));
        for (int j = -1; j <= 1; j += 2)
        {
            var tip = last + (p.Y * (j*.65f + .32f*Cos(beat-6)) - p.X*s*.89f);
            l.Between(ArtTiles.Fin, last, tip, j * .48f*s, a, rear:p.Behind);
        }
        int links = l.Detail > .35f ? 7 : 4;
        for (int i = links - 1; i >= 0; i--)
        {
            float f = i / (float)links;
            var at = At(p, -1.96f*f, .48f*f*Sin(beat - 6*f));
            float r = (1 - .68f*f)*s;
            var overlap = (at-last).normalized * (r*.27f);
            l.Between(ArtTiles.ScaleMail, last-overlap, at+overlap, r, a, rear:p.Behind);
            last = at;
        }
        for (int j = -1; j <= 1; j += 2)
            l.Between(ArtTiles.Fin, At(p,.13f,j*.32f), At(p,-.61f,j*(.88f+.14f*Sin(beat))),
                j * .39f*s, a, rear:p.Behind);
        l.Between(ArtTiles.Carp, At(p,-.32f,0), At(p,.94f,0), 1.14f*s, a, rear:p.Behind);
    }

    /// <summary>雷篆从纸首逐折点亮。支电只在符脚和边角间短暂沟通。</summary>
    internal static void Talisman(InkLines l, in InkPose p, in Pigment c)
    {
        float a = p.Working, s = p.Scale, t = p.Time * 17 + p.Seed;
        var last = At(p,.92f,0);
        for (int i = 1; i <= 13; i++)
        {
            var pt = At(p, .92f - i * .24f, .029f * i * Sin(t - i * .64f));
            l.Line(last, pt, .72f * s, c.Edge, a, p.Behind);
            l.Line(last, pt, .53f * s, "#ffdb79", a, p.Behind);
            var h = p.Y * (i % 2 == 0 ? -.22f : .22f);
            if (i > 6) l.Line(last - h, pt + h, .115f * s, "#bb3429", a, p.Behind);
            if (i % 3 == 1)
            {
                var fork = pt + h * (3.6f + 1.61f * Cos(Floor(t) + i));
                l.Line(pt, fork, .21f * s, c.Mid, .87f * a);
                l.Line(pt, fork, .087f * s, c.Core, a);
                l.Line(fork, fork - p.X * (.54f * s) + h, .091f * s, c.Lit, a);
            }
            last = pt;
        }
        l.Between(ArtTiles.Writ, At(p,-.67f,.14f*Sin(t-3)), At(p,1,0), s*1.05f, a, rear:p.Behind);
    }

    /// <summary>风眼内外反转，外缘有断续的细刃。</summary>
    internal static void Pinwheel(InkLines l, in InkPose p, in Pigment c)
    {
        for (int i = 0; i < 4; i++)
        {
            float t = i * PI * .5f + p.Time * 9 + p.Seed;
            Arc(l,p.At,p.Scale,.89f,t,1.23f,c.Lit,p.Working,.16f * p.Scale);
            Arc(l,p.At,p.Scale * .63f,.81f,-t,1.41f,c.Core,p.Working,.085f * p.Scale);
            var dir = new Vector2(Cos(t),.76f*Sin(t));
            l.Between(ArtTiles.Breeze,p.At+dir*p.Scale*.22f,p.At+dir*p.Scale,
                .48f*p.Scale,p.Working,p.Scale*dir.y,p.Behind || Sin(t)>0);
        }
    }

    /// <summary>漏壶随行进微倾，流沙沿来路逆卷。</summary>
    internal static void Hour(InkLines l, in InkPose p, in Pigment c)
    {
        l.Picture(ArtTiles.TimeSand, p.At, 1.18f*p.Scale, -.32f*Sin(7*p.Time), p.Working, p.Behind);
        Arc(l,p.At,p.Scale,.62f,p.Time*6,3.7f,"#f8cc71",p.Working,.08f*p.Scale);
        for (int i = 0; i < 11; i++)
        {
            float f = Repeat(i * .27f + p.Time * 1.6f,1);
            l.Spot(At(p,-1.83f * f, .62f * Sin(9 * f + p.Time)),p.Scale * .11f,"#ffd995",p.Working * (1-f));
        }
    }

    /// <summary>三条倾斜的经线绕同一枚混元珠翻面。</summary>
    internal static void Knot(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        l.Spot(p.At,.49f * s,"#261736",a);
        l.Spot(p.At,.24f * s,c.Core,a);
        for (int j = 0; j < 3; j++)
        {
            float t = p.Time * 5 + j * 2.094f;
            var prev = p.At;
            for (int i = 0; i <= 24; i++)
            {
                float f = i * PI / 12;
                var at = p.At + new Vector2(Cos(f)*Cos(t)-.4f*Sin(f)*Sin(t),
                    Cos(f)*Sin(t)+.4f*Sin(f)*Cos(t)) * s;
                if(i>0) l.Line(prev,at,s * .094f,j==0?c.Core:j==1?c.Mid:c.Lit,a,Sin(f)>0);
                prev = at;
            }
        }
    }

    /// <summary>波纹盘旋升起，水柱在前后两层分开。</summary>
    internal static void Whirlpool(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        l.Spot(p.At,s,c.Base,.36f*a,true,.83f);
        // 波头有阴面，泡沫沿上沿翻过。内圈较快，落水时回到原来的阵眼。
        int waves = l.Detail < .4f ? 5 : 8;
        for (int i = 0; i < waves; i++)
        {
            float u = Repeat(p.Time*.81f + i*.382f,1);
            float t = p.Time*(4.5f + .19f*i) + i*2.4f;
            float radius = s*(1-.38f*u);
            var centre = p.At + Vector2.up * (s * .83f * u);
            float light = a * Sin(PI*u);
            Arc(l,centre,radius,.65f,t,2.03f,c.Base,light,s*.21f);
            Arc(l,centre + Vector2.up*(s*.071f),radius,.65f,t,2.03f,c.Mid,light,s*.17f);
            var root = centre + new Vector2(Cos(t+2),.65f*Sin(t+2))*radius;
            var tip = root + new Vector2(-.34f*Sin(t+2),.24f+.12f*Cos(t+2))*s;
            l.Between(ArtTiles.Spume, root, tip, s*.32f, light, root.y-centre.y, Sin(t+2)>0);
        }
    }

    /// <summary>八根界桩与断续灵锁。</summary>
    internal static void Enclosure(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        for(int i=0;i<8;i++)
        {
            float t = .7854f * i;
            var bottom = p.At + new Vector2(Cos(t),Sin(t)) * s;
            float h = SmoothStep(0, 1, (p.Time - .025f*i)*5);
            var top = bottom + Vector2.up * (s * (.69f + .045f * Cos(6 * p.Time + i))*h);
            l.Spot(bottom,s*.2f,c.Edge,a*.71f,true,.49f);
            l.Between(ArtTiles.StonePost, bottom, top, s*.31f, a, bottom.y-p.At.y, bottom.y>p.At.y);
            var next = p.At + new Vector2(Cos(t+PI/4),Sin(t+PI/4))*s;
            var last = top;
            for (int j = 1; j <= 6; j++)
            {
                float f = j/6f;
                var point = Vector2.Lerp(bottom,next,f) + Vector2.up*(s*h*(.69f-.18f*Sin(PI*f)));
                l.Line(last,point,.053f*s,j%2==0 ? c.Lit : c.Mid,a, i<4);
                last = point;
            }
        }
    }

    /// <summary>向内撕开的缝隙两侧，碎片朝裂口回卷。</summary>
    internal static void Breach(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        for(int j=-1;j<=1;j+=2)
        {
            var prev = p.At;
            for(int i=0;i<=18;i++)
            {
                float u = i / 18f;
                float h = Sin(PI * u) * (.24f + .09f * Sin(i * 4) + .04f * Sin(i + p.Time * 8));
                var at = p.At + new Vector2(j*h + .53f*(u-.5f),u*1.86f-.93f) * s;
                if(i>0)
                {
                    l.Face(prev,at,p.At,"#18102d",a,true);
                    var lip = Vector2.right * (j*.08f*s);
                    l.Line(prev+lip,at+lip,.14f*s,c.Base,a,true);
                    l.Line(prev,at,.047f*s,c.Lit,a,true);
                }
                prev = at;
            }
            for(int i=0;i<11;i++)
            {
                float u = Repeat(p.Time*1.25f + i*.32f,1);
                var pt = p.At + new Vector2(j * (.95f-.79f*u),.61f * Sin(i*13+u)) * s;
                l.Picture(ArtTiles.ShardViolet,pt,s*(.19f-.13f*u),i+u*5,a*Sin(PI*u),pt.y>p.At.y);
            }
        }
    }

    /// <summary>短针缓行，长针逆走，正反两弧同刻相遇。</summary>
    private static void Dial(InkLines l, Vector2 at, float s, float t, float a, in Pigment c, bool rear)
    {
        l.Spot(at,s,c.Edge,a * .65f,rear);
        Arc(l,at,s,.96f,t * 3,5.9f,"#ffda87",a,s * .085f,rear);
        Arc(l,at,s * .72f,.96f,-t * 4,5.34f,c.Lit,a,s * .074f,rear);
        for(int i=0;i<14;i++)
        {
            float f = i<12 ? i * PI / 6 : i==12 ? t * -7 : t * 1.6f;
            var d = new Vector2(Cos(f),Sin(f)) * s;
            l.Line(at + d * (i<12?.78f:0),at + d * (i==13?.51f:.96f),s * .055f,
                i<12?"#ffca73":c.Core,a,rear);
        }
    }

    /// <summary>逆流绕过黄铜漏壶。沙粒逆着壶口向上回卷。</summary>
    internal static void River(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        Dial(l,p.At,s,p.Time,a,c,true);
        for (int i = 0; i < 7; i++)
        {
            float angle = i*2.4f - p.Time*2.1f;
            var at = p.At + new Vector2(Cos(angle),Sin(angle)) * (.72f*s);
            float f = Repeat(p.Time*1.3f+i*.37f,1);
            l.Line(at,at+Vector2.up*(s*.38f*f),s*.048f,"#f4b15d",a*(1-f),true);
            l.Spot(at+Vector2.up*(s*.38f*f),s*.047f,c.Core,a*Sin(f*PI),true);
        }
        l.Picture(ArtTiles.TimeSand,p.At+Vector2.up*s*.12f,s*.64f,.13f*Sin(p.Time*5),a,true);
    }

    /// <summary>留影以连帧残照逐次收拢，最后只剩一层镜光。</summary>
    internal static void Echoes(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        for (int i = 2; i >= 0; i--)
        {
            float t = p.Time*3-i*.64f;
            var at = p.At + new Vector2(.53f*Sin(t), .34f*Cos(t))*s;
            l.Spot(at,.31f*s,c.Base,a*.65f,true,.36f);
            l.Picture(ArtTiles.EchoRobe,at+Vector2.up*.39f*s,s*.74f,.09f*Sin(t),a*(1-.31f*i),true);
            Arc(l,at,.42f*s,.46f,t,3.5f,c.Lit,a*.67f,.05f*s,true);
        }
    }

    /// <summary>混沌撕碎外圈，碎片沿螺线陷入暗心。</summary>
    internal static void Collapse(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        l.Spot(p.At,.57f*s,c.Edge,a,true,.74f);
        for (int i = 0; i < 12; i++)
        {
            float t = Repeat(p.Time*.94f+i*.381f,1);
            float angle = i*2.4f + 6*t*t;
            float r = s*(1-.88f*t);
            var at = p.At + new Vector2(Cos(angle), .84f*Sin(angle))*r;
            l.Picture(ArtTiles.ShardViolet,at,.32f*r,-angle,a*Sin(t*PI),true);
            if (i%3==0) Arc(l,p.At,r,.84f,angle,.92f,c.Lit,a*.6f,.07f*s,true);
        }
    }

    /// <summary>瘴泡从巢底各自鼓起，破裂后只留半圈余沫。</summary>
    internal static void Nest(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale;
        l.Spot(p.At,s,c.Base,p.Working*.54f,true);
        for(int i=0;i<13;i++)
        {
            float u=Repeat(p.Time*1.16f+i*.38f,1);
            var at=p.At+new Vector2(Cos(i*2.4f),Sin(i*2.4f))*(s*.71f)+Vector2.up*(s*u*.4f);
            if (u < .79f)
                l.Picture(ArtTiles.OilBead,at,s*(.16f+.28f*u),0,p.Working,Sin(i*2.4f)>0);
            else Arc(l,at,s*.22f,1,i+u,4.7f,c.Lit,p.Working*(1-u)*4,s*.043f);
        }
    }

    /// <summary>木刺从落点逐圈破土，分枝沿主干展开。</summary>
    internal static void Grove(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        int count = l.Detail < .33f ? 7 : 12;
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.4f;
            float h = SmoothStep(0,1,4*p.Time - i*.13f);
            var root = p.At + new Vector2(Cos(angle), Sin(angle)) * (s * (.45f + .38f * (i % 2)));
            bool back = root.y > p.At.y;
            float sway = .13f * Sin(p.Time*4+i*1.73f);
            var top = root + new Vector2(.21f*Cos(angle)+sway, .73f+.29f*Sin(i*5)) * (s*h);
            l.Spot(root, .19f*s*h, c.Edge, a*.74f, true, .47f);
            if (h < .06f) continue;
            float depth = root.y - p.At.y;
            l.Between(ArtTiles.Barb,root,top,s*(i%2==0 ? .42f : -.39f),a,depth,back);
            float open = SmoothStep(0,1,(h-.3f)*1.5f);
            var fork = Vector2.Lerp(root,top,.64f);
            l.Picture(ArtTiles.Briar,fork,.59f*s*open,-sway*2,a,back,depth);
            if (l.Detail > .48f)
                l.Between(ArtTiles.FleckLeaf,fork,top+Vector2.right*.17f*s,s*.17f*open,a,depth,back);
        }
    }

    /// <summary>飞沙由低处卷向高处，龙卷的尖端留在真实阵心。</summary>
    internal static void Twister(InkLines l, in InkPose p, in Pigment c)
    {
        for (int i = 0; i < 11; i++)
        {
            float f = Repeat(p.Time * .91f + i * .29f, 1);
            var at = p.At + new Vector2(.17f * Sin(7 * p.Time - f * 3), 1.41f * f) * p.Scale;
            float t = p.Time*9+i;
            float r = (.18f+.71f*f) * p.Scale;
            var leaf = at + new Vector2(Cos(t), .39f*Sin(t))*r;
            l.Picture(ArtTiles.FleckLeaf, leaf, .18f*p.Scale, -t, p.Working*(1-f), Sin(t)>0);
            Arc(l, at, r, .39f, t, 3.2f,
                i%3==0?c.Core:c.Lit, p.Working*(1-f*f), .086f*p.Scale);
        }
    }
}
