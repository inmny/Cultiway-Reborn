using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>承托在地面先就位。分瓣容器在主体出现时向两侧打开，表面沿用原投影材质。</summary>
    private static void Vessel(MapSpriteEffects floor, MapSpriteEffects air, ManifestForm model,
        Role duty, Vector2 foot, Vector2 center, float width, float time, float alpha, float age)
    {
        if (duty == Role.Foundation)
        {
            model.Draw(floor, foot, width, time, Fade(Color.white, alpha));
            return;
        }
        float open = SmoothStep(0, 1, (age - .47f) * 2.5f);
        float fade = alpha * (1 - SmoothStep(0, 1, (age - .69f) * 3.3f));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 at = center + Vector2.up * (width * side * (.177f + .24f * open));
            at.x += side * width * open * .41f;
            model.Draw(air, at, width * .78f, time, Fade(Color.white, fade), (side > 0 ? 0 : 180) - open * 54);
        }
    }

    /// <summary>以同一组空间端点传导。方向决定线的形态，境界只改变能量从何处来、往何处去。</summary>
    private static void Conduct(MapSpriteEffects air, Vector2 from, Vector2 to, Aspect kind,
        float t, int n, float width, Color ink, float alpha, bool near)
    {
        var axis = to - from;
        if (axis.sqrMagnitude < .01f || alpha <= .01f) return;
        if (kind == Aspect.Storm)
        {
            float pulse = Pow(Max(0, Sin(t * 37 + n * 3.11f)), 4);
            Fissure(air, (from + to) * .5f, axis.magnitude * .5f, Floor(15 * t) + n, ink,
                (.28f + .69f * pulse) * alpha, true, axis.normalized);
            return;
        }
        var across = new Vector2(-axis.y, axis.x).normalized;
        var a = from;
        int pieces = near ? 10 : 4;
        for (int j = 1; j <= pieces; j++)
        {
            float f = (float)j / pieces;
            float curve = kind switch
            {
                Aspect.Current or Aspect.Spirit => Sin(6 * f + t * 14 + n) * .24f,
                Aspect.Flame => Sin(13 * f - t * 31 + n) * .114f,
                Aspect.Growth => Sin(4 * f + n) * .21f,
                _ => 0
            };
            var p = from + axis * f + across * (width * curve * Sin(PI * f));
            float pulse = 1 - Abs(Repeat(f - t * 3 + n * .2f, 1) * 2 - 1);
            float size = width * (.009f + .013f * pulse);
            Filament(air, a, p, size * 2.4f, Fade(ink, .32f * alpha));
            Filament(air, a, p, size, Fade(Color.Lerp(ink, Color.white, pulse * .72f), alpha));
            if (near && kind == Aspect.Growth && j % 3 == 0)
                Filament(air, p, p + across * (width * .09f * (j % 2 == 1 ? 1 : -1)) + axis * .095f, size * 1.42f, Fade(ink, alpha));
            a = p;
        }
    }

    /// <summary>以主次两圈表现复合取向。阵列闭合、剑列朝心、火焰上冲、木石向地表扎根。</summary>
    private static void Channel(MapSpriteEffects air, ManifestForm model, Origin source, Figure part,
        Vector2 foot, Vector2 top, float span, float time, int layer, float alpha, int detail)
    {
        var kind = layer == 1 ? source.Direction : source.Secondary;
        bool foundation = source.Style == 0 && source.Rank == 1;
        bool outer = source.Rank >= 4;
        bool condense = source.Form == Icon.Pearl;
        float rise = SmoothStep(0, 1, (time - .075f) * 2.9f);
        float gather = SmoothStep(0, 1, (time - .24f) * 2.8f);
        float leave = SmoothStep(0, 1, (time - .70f) * 3.45f);
        float radius = span * (layer == 1 ? .79f : .54f) * (condense ? 1.2f - .49f * gather : .4f + .62f * rise);
        radius *= outer ? 1 + .71f * leave : 1 - .46f * leave;
        Vector2 center = foundation ? foot : top;
        var tint = ManifestForm.Tint(part.Surface);
        int count = part.Count;
        float width = part.Size * span * (.42f + .58f * rise);
        Vector2 first = default, previous = default;
        for (int j = 0; j < count; j++)
        {
            float x = count == 1 ? 0 : (float)j / (count - 1) * 2 - 1;
            float a = j * 2 * PI / count + layer * .35f;
            bool fixedBase = kind is Aspect.Stone or Aspect.Growth;
            float cycle = Repeat(time * 2.55f + .618f * j, 1);
            float turn = 0;
            if (!fixedBase) a += (layer == 1 ? 1 : -1) * time * (kind == Aspect.Current ? 5.1f : 1.64f);
            Vector2 delta = Orbit(a, radius, foundation ? .40f : .76f);
            if (part.Layout == Spread.Fan)
            {
                float theta = x * 1.48f;
                delta = new Vector2(Sin(theta), Cos(theta)) * radius;
                turn = -theta * Rad2Deg;
            }
            else if (part.Layout == Spread.Spiral)
            {
                delta *= .79f + .29f * Sin(a + time * 4);
                turn = a * Rad2Deg;
            }
            if (fixedBase)
            {
                delta = new Vector2(x * radius * 1.22f, span * (.12f + .18f * Abs(x)));
                center = foot;
            }
            if (kind == Aspect.Storm)
                delta = new Vector2(Sin(a) * radius * 1.19f, Cos(a) * radius);
            if (kind is Aspect.Body or Aspect.Forge)
            {
                float strike = Pow(Max(0, Sin(time * PI * 5)), 4);
                delta = new Vector2(x * radius * (1.1f - .25f * strike), radius * (.54f - strike * .52f));
                turn = x * Lerp(26, -54, strike);
            }
            if (kind == Aspect.Flame)
            {
                delta = new Vector2(x * radius, span * (.12f + cycle * .78f));
                turn = -x * 23;
            }
            var p = center + delta;
            if (kind == Aspect.Circle)
            {
                if (j == 0) first = p;
                else Conduct(air, previous, p, kind, time, j, span, tint, alpha, detail < 2);
                previous = p;
                if (j == count - 1) Conduct(air, p, first, kind, time, j, span, tint, alpha, detail < 2);
            }
            var target = Vector2.Lerp(center, p, kind == Aspect.Storm ? .11f : .31f);
            float opacity = alpha * (kind == Aspect.Flame ? Sin(PI * cycle) : 1);
            Conduct(air, condense ? p : target, condense ? target : p, kind, time, j, span, tint, opacity, detail < 2);
            float scale = (kind == Aspect.Flame ? 1.15f - cycle * .63f : .93f + .14f * Sin(a + time * 9));
            model.Draw(air, p, width * scale, time, Fade(Color.white, opacity), turn);
        }
    }
}
