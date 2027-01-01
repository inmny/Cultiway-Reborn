using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>共用的材料纹理。输入两轴限定可见范围，密度随画面预算变化，时间和种子由施放提供。</summary>
internal static partial class InkPatterns
{
    /// <summary>登记时将散开的材质笔法与环绕受术点的分件组合。每拍只读手中画稿和实际进度。</summary>
    internal static InkPattern Surround(InkPattern surface, global::PixelFx.PixelImage piece, float lift, float turns)
    {
        return Draw;

        void Draw(InkLines lines, in InkPose pose, in Pigment pigment)
        {
            surface(lines, pose, pigment);
            float t = Mathf.Clamp01(pose.Phase);
            float alpha = SmoothStep(0, 1, t * 7) * SmoothStep(0, 1, 4 * (1-t));
            float scale = Clamp(pose.Scale, .85f, 1.55f);
            int count = lines.Detail < .4f ? 3 : 5;
            for (int i = 0; i < count; i++)
            {
                float angle = 2*PI*(i/(float)count + turns*t);
                float radius = (.76f + .27f*Sin(t*PI+i)) * scale;
                Vector2 offset = new(Cos(angle)*radius, .52f*Sin(angle)*radius);
                var spot = pose.At + offset + Vector2.up*((.2f + t*lift)*scale);
                float width = (.4f + .13f*Sin(angle+t*7))*scale;
                lines.Picture(piece, spot, width, .34f*Cos(angle), alpha, offset.y>0, offset.y);
            }
        }
    }

    /// <summary>在当前截面里安排短纹，远景优先保留运动方向。</summary>
    private static int Strands(InkLines l, in InkPose p) =>
        1 + (int)(l.Detail * Min(12, 2 + (p.X.magnitude + p.Y.magnitude) * 2.4f));

    /// <summary>随物体移动的局部曲面，材质形变不改变原作用范围。</summary>
    private static Vector2 Shell(in InkPose p, float angle, float reach) =>
        p.Point(Cos(angle) * reach, Sin(angle) * reach);

    /// <summary>水和风的弧线沿边缘先聚后散，背光侧只画少量暗纹。</summary>
    internal static void Current(InkLines l, in InkPose p, in Pigment ink)
    {
        int n = Strands(l, p);
        bool foam = l.Detail > .48f && p.X.sqrMagnitude + p.Y.sqrMagnitude > .65f;
        for (int i = 0; i < n; i++)
        {
            float q = Noise(p.Seed, i), t = Repeat(p.Time * 1.9f + q, 1);
            float a = i * 2.4f + p.Time * 3.3f, r = .52f + .42f * q;
            float glow = Sin(t * PI) * p.Phase;
            Vector2 root = Shell(p, a, r), mid = Shell(p, a + .42f, r), tip = Shell(p, a + .73f, r * .86f);
            if (foam && i % 3 == 0)
                l.Between(ArtTiles.Spume, root, tip, Min(.39f, (root - tip).magnitude * .78f), glow * .77f);
            l.Line(root, mid, .125f, ink.Base, glow * .62f);
            l.Line(root, mid, .08f, ink.Fleck, glow);
            l.Line(mid, tip, .08f, ink.Lit, glow * .76f);
        }
    }

    /// <summary>从接触处向两侧溅起，先成水片，再断为水珠。</summary>
    internal static void Splash(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fade = 1 - t;
        int n = 4 + (int)(l.Detail * 9);
        for (int i = 0; i < n; i++)
        {
            float q = Noise(p.Seed, i);
            var step = Ray(i * 2.4f) * ((.33f + .73f * q) * p.Scale);
            Vector2 at = p.At + step * EaseOut(t) + Vector2.up * ((.48f + q) * 2.7f * t * fade);
            var tail = at - (step + Vector2.up * (.92f - 2 * t)) * (.32f * fade);
            l.Line(tail, at, .13f, ink.Mid, fade);
            l.Spot(at, .055f + .06f * fade, ink.Fleck, fade);
        }
        l.Spot(p.At, .34f * fade, ink.Core, fade * .75f);
    }

    /// <summary>双面叶片，一侧受光，另一侧收窄，脉络随转向移动。</summary>
    private static void Leaf(InkLines l, Vector2 root, Vector2 axis, in Pigment ink, float opacity)
    {
        if (l.Detail > .34f && axis.sqrMagnitude > .038f)
        {
            l.Between(ArtTiles.FleckLeaf, root, root + axis, axis.magnitude * .76f, opacity);
            return;
        }
        Vector2 mid = root + axis * .4f, side = Vector2.Perpendicular(axis) * .32f;
        l.Face(root, mid - side, root + axis, ink.Base, opacity);
        l.Face(root, mid + side, root + axis, ink.Lit, opacity);
        l.Line(root, root + axis * .7f, .075f, ink.Fleck, opacity * .83f);
    }

    /// <summary>按枝节错时展开。落在原形体的局部两轴内。</summary>
    internal static void Foliage(InkLines l, in InkPose p, in Pigment ink)
    {
        int n = Strands(l, p);
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.4f + p.Time * 1.8f, t = .6f + .4f * Sin(p.Time * 7 + i);
            Vector2 root = Shell(p, a, .52f);
            Leaf(l, root, (Shell(p, a + .31f, 1) - root) * (.66f + t * .34f), ink, p.Phase * t);
        }
    }

    /// <summary>散叶沿风向飞出后翻落。</summary>
    internal static void Leaves(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase;
        int n = 3 + (int)(l.Detail * 6);
        for (int i = 0; i < n; i++)
        {
            var pos = p.At + (Ray(i * 2.4f) + p.X * .36f) * (EaseOut(t) * p.Scale * .81f);
            pos.y += t * (1 - t) * 2.4f - t * t * .4f;
            Leaf(l, pos, Ray(i * 2.4f + 5 * t) * (.24f + Noise(p.Seed, i) * .22f), ink, 1 - t);
        }
    }

    /// <summary>金属和晶体沿真实棱面掠过的短亮线。</summary>
    internal static void Cleavage(InkLines l, in InkPose p, in Pigment ink)
    {
        int n = Strands(l, p);
        for (int i = 0; i < n; i++)
        {
            float q = Noise(p.Seed, i), x = q * 1.6f - .8f;
            float flash = Saturate(1 - Abs(Repeat(q - p.Time * 1.6f, 1) - .5f) * 4) * p.Phase;
            float y = (i % 2 == 0 ? .86f : -.86f) * Sqrt(1 - x * x);
            l.Face(p.Point(x - .15f, 0), p.Point(x, y), p.Point(x + .15f, .1f), ink.Lit, flash * .52f);
            l.Line(p.Point(x, y), p.Point(x + .15f, .1f), .08f, ink.Core, flash);
        }
    }

    /// <summary>颗粒在壳层沉降，保留底色和颗粒之间的空隙。</summary>
    internal static void Grit(InkLines l, in InkPose p, in Pigment ink)
    {
        int n = Strands(l, p) * 2;
        for (int i = 0; i < n; i++)
        {
            float t = Repeat(Noise(p.Seed, i) + p.Time * 2, 1);
            Vector2 at = Shell(p, i * 2.4f - t, .54f + .43f * t);
            float a = Sin(PI * t) * p.Phase;
            if (i % 5 == 0 && l.Detail > .46f)
                l.Picture(ArtTiles.Shale, at, .19f + t * .11f, t * 3 + i, a);
            else l.Spot(at, .05f + .04f * Noise(p.Seed + 13, i), i % 3 == 0 ? ink.Base : ink.Fleck, a);
        }
    }

    /// <summary>毒液和阴气向上渗出稀疏的空泡。</summary>
    internal static void Bubbles(InkLines l, in InkPose p, in Pigment ink)
    {
        int n = Strands(l, p);
        for (int i = 0; i < n; i++)
        {
            float t = Repeat(p.Time * 1.38f + Noise(p.Seed, i), 1);
            float a = Sin(t * PI) * p.Phase;
            Vector2 at = Shell(p, i * 2.4f, .7f * (1 - t * .36f)) + Vector2.up * (.3f * t);
            l.Spot(at, .14f * t, ink.Edge, .64f * a);
            l.Spot(at + new Vector2(-.03f, .04f), .07f, ink.Fleck, a);
        }
    }

    /// <summary>内层能量沿弧面汇向前沿。</summary>
    internal static void Charge(InkLines l, in InkPose p, in Pigment ink)
    {
        int n = Strands(l, p);
        for (int i = 0; i < n; i++)
        {
            float t = Repeat(p.Time * 3 + Noise(p.Seed, i), 1), a = i * 2.4f + t;
            Vector2 at = Shell(p, a, .91f - .45f * t);
            l.Line(at, Shell(p, a + .45f, .66f - .32f * t), .08f, ink.Lit, p.Phase * Sin(PI * t));
            l.Spot(at, .06f, ink.Core, p.Phase * (1 - t));
        }
    }

    /// <summary>离体的火星带短尾，随上升降温。</summary>
    internal static void Cinders(InkLines l, in InkPose p, in Pigment ink)
    {
        int n = Strands(l, p);
        for (int i = 0; i < n; i++)
        {
            float t = Repeat(p.Time * 2.4f + Noise(p.Seed, i), 1);
            Vector2 a = Shell(p, i * 2.4f, .73f) + Vector2.up * (.39f * t);
            l.Line(a, a + new Vector2(.07f * Sin(9 * t), .14f * t), .08f,
                t < .4f ? ink.Core : ink.Mid, p.Phase * (1 - t));
        }
    }

    /// <summary>薄刃从实线变成两道有间隙的回流，可接在任意折线上。</summary>
    internal static void Ribbon(InkLines l, in InkPose p, in Pigment ink)
    {
        float fade = 1 - p.Phase;
        Vector2 tip = p.At + p.X;
        Panel(l, p.At - p.Y * .72f, tip - p.Y, tip + p.Y, p.At + p.Y * .72f, ink.Base, .68f * fade, false);
        l.Line(p.At, tip, .12f, ink.Lit, fade);
        l.Line(p.At + p.Y * .65f, tip + p.Y * .65f, .084f, ink.Core, fade);
        if (l.Detail < .23f) return;
        for (int i = 0; i < 4; i++)
        {
            float t = Repeat(p.Time * 3f + i * .27f, 1);
            l.Line(p.Point(t, -1), p.Point(Min(t + .21f, 1), -.4f), .076f, ink.Fleck, Sin(PI * t) * fade);
        }
    }

    /// <summary>由触点向两侧剥开的短风痕。</summary>
    internal static void Gust(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase;
        for (int i = 0; i < 6; i++)
        {
            float a = i * PI / 3 + t;
            var pos = p.At + Ray(a) * ((.18f + EaseOut(t) * .7f) * p.Scale);
            l.Line(pos, pos + Ray(a + 1.8f) * (.47f * (1 - t)), .11f, ink.Lit, 1 - t);
        }
    }

    /// <summary>确实改变状态时沿受术者脚边短暂回旋。只记本次受术的位置。</summary>
    internal static void Bloom(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, r = .6f + .29f * Min(2, p.Scale);
        int count = 4 + (int)(l.Detail * 5);
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.4f + t * 1.9f;
            Vector2 lift = Vector2.up * ((.64f + Noise(p.Seed, i) * .43f) * t);
            Vector2 at = Shell(p, a, r) + lift;
            Vector2 next = Shell(p, a + .36f, r) + lift + Vector2.up * .1f;
            l.Line(at, next, .095f, ink.Mid, 1 - t, Sin(a) > 0);
            l.Spot(next, .072f, ink.Fleck, 1 - t, Sin(a) > 0);
        }
    }
}
