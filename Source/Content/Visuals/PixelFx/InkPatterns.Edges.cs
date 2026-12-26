using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>锋刃用实色切面，弧光随走过的刃尖收薄。只读取投影后的数值。</summary>
internal static partial class InkPatterns
{
    /// <summary>一侧亮、一侧背光的尖锋。余光沿刃脊收向尖端。</summary>
    /// <param name="l">本次采样的笔画。</param>
    /// <param name="p">锋尖、刃向、侧向和收势进度。</param>
    /// <param name="ink">刃面的色阶。</param>
    internal static void Edge(InkLines l, in InkPose p, in Pigment ink)
    {
        float life = 1 - p.Phase;
        Vector2 axis = p.X * (p.Scale * (.48f + .52f * life));
        Vector2 side = p.Y * (.148f * Sqrt(p.Scale) * life);
        Vector2 tip = p.At + axis * .12f, heel = p.At - axis;
        Vector2 ridge = p.At - axis * .36f;
        l.Face(heel, ridge + side * 1.44f, tip, ink.Edge, life);
        l.Face(heel, ridge - side * 1.55f, tip, ink.Edge, life);
        l.Face(heel + axis * .13f, ridge - side * 1.15f, tip, ink.Base, life);
        l.Face(heel + axis * .14f, ridge + side, tip, ink.Lit, life);
        l.Face(heel + axis * .31f, ridge - side * .76f, tip, ink.Mid, life);
        l.Face(heel + axis * .24f, ridge + side * .48f, tip, ink.Core, life);
        l.Line(ridge, tip, .08f, ink.Core, life);
        if (l.Detail < .22f) return;
        l.Face(heel - axis * .19f + side * 1.5f, ridge + side, heel + side, ink.Lit, .8f * life);
        l.Face(heel - side * 1.8f, heel + axis * .14f - side * 1.17f, tip - axis * .14f, ink.Fleck, .85f * life);
    }

    /// <summary>弧面沿两端真实刃向切出一条空心月牙。尾端先断开，握点一侧始终留空。</summary>
    /// <param name="l">本次采样的笔画。</param>
    /// <param name="p">旧锋尖、移动向量、旧刃向，厚度向量为新刃向。</param>
    /// <param name="ink">弧面的色阶。</param>
    internal static void EdgeSweep(InkLines l, in InkPose p, in Pigment ink)
    {
        float life = 1 - p.Phase;
        float width = p.Scale * (.11f + life * .32f);
        Vector2 a = p.At, b = a + p.X;
        Vector2 u = p.Y * width, v = p.Extrusion * width;
        Vector2 outer = a + u * .24f, point = b + v * .24f;
        l.Face(outer, a - u * .62f, point, ink.Base, .78f * life);
        l.Face(point, a - u * .62f, b - v, ink.Base, .78f * life);
        l.Face(a, a - u * .46f, b, ink.Mid, life);
        l.Face(b, a - u * .46f, b - v * .7f, ink.Mid, life);
        l.Line(outer, point, .18f * life, ink.Lit, life);
        if (life > .38f) l.Line(outer, point, .083f, ink.Core, life);
        if (l.Detail < .3f) return;
        l.Face(a - u * 1.22f, b - v * .92f, b - v * 1.31f, ink.Lit, .64f * life);
        l.Line(a + u * .66f, b + v * .66f, .08f, ink.Fleck, .77f * life);
    }

    /// <summary>直进的一段在前端收紧，破开的两道气痕沿来路分离。</summary>
    /// <param name="l">本次采样的笔画。</param>
    /// <param name="p">前后锋尖之差、横向和经过比例。</param>
    /// <param name="ink">锋线的色阶。</param>
    internal static void EdgeWake(InkLines l, in InkPose p, in Pigment ink)
    {
        float life = 1 - p.Phase;
        Vector2 a = p.At, b = a + p.X;
        float width = p.Scale * life;
        l.Line(a, b, .28f * width, ink.Base, .64f * life);
        l.Line(a, b, .16f * width, ink.Lit, life);
        if (l.Detail < .23f) return;
        Vector2 offset = p.Y * ((.19f + p.Phase * .32f) * p.Scale);
        l.Line(a + offset, b + offset * .78f, .09f, ink.Fleck, life);
        l.Line(a - offset, b - offset * .81f, .08f, ink.Mid, life);
    }

    /// <summary>切中时的刃光沿来势裂成两片，亮芯在第一拍后迅速收窄。</summary>
    /// <param name="l">本次采样的笔画。</param>
    /// <param name="p">真实触点、受力方向、横向和消散进度。</param>
    /// <param name="ink">碎光的色阶。</param>
    internal static void Cut(InkLines l, in InkPose p, in Pigment ink)
    {
        Contact(l, p, ink);
        float life = Saturate(1 - p.Phase * 1.65f);
        if (life <= 0) return;
        Vector2 across = (p.Y + p.X * .38f) * (p.Scale * (.42f + .42f * (1 - life)));
        Vector2 half = p.X * (.18f * p.Scale * life);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 tip = p.At + across * sign;
            l.Face(p.At - half, p.At + half, tip, ink.Mid, life);
            l.Line(p.At, tip, .115f * life, ink.Core, life);
        }
    }
}
