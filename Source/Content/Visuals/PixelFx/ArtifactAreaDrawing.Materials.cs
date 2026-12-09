using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    private static readonly Vector2[] triangle = new Vector2[3];
    private static readonly Vector2[] panel = new Vector2[4];
    private static readonly ArtPalette Glass = new("#123044", "#377dab", "#7beffa", "#e2fffc");
    private static readonly ArtPalette Brass = new("#43312c", "#995234", "#f3a95d", "#fff1bd");
    private static readonly ArtPalette Jade = new("#213a32", "#378c67", "#83e2ae", "#e1ffb9");
    private static readonly ArtPalette Ash = new("#33252a", "#984037", "#ed7357", "#ffd88e");
    private static readonly ArtPalette Indigo = new("#272741", "#5754a4", "#a899fb", "#f0ddff");
    private static readonly ArtPalette Fire = new("#442321", "#ab492b", "#ff9a3d", "#fff2a0");

    /// <summary>由材料和轮廓选色，珠光取本轮实际材料的主色。</summary>
    private static ArtPalette Colors(ArtifactAreaLook look, ElementComposition element = default) => look switch
    {
        ArtifactAreaLook.Seal or ArtifactAreaLook.Canopy => Brass,
        ArtifactAreaLook.Furnace => Fire,
        ArtifactAreaLook.Inward => Jade,
        ArtifactAreaLook.Rampart => Ash,
        ArtifactAreaLook.Shadow or ArtifactAreaLook.Souls or ArtifactAreaLook.Veil => Indigo,
        ArtifactAreaLook.Banner => new("#492a24", "#b84136", "#ff8263", "#ffeeb3"),
        ArtifactAreaLook.Pearl when element.fire > Max(Max(element.water, element.wood), Max(element.earth, element.iron)) => Fire,
        ArtifactAreaLook.Pearl when element.earth > Max(Max(element.water, element.wood), element.iron) => Brass,
        ArtifactAreaLook.Pearl when element.wood > Max(element.water, element.iron) => Jade,
        _ => Glass
    };

    /// <summary>用一种底层和稀疏的轮廓部件表现实际圆面，材质决定部件怎样运动。</summary>
    private static void PaintField(PixelWorldCanvas ground, PixelWorldCanvas air, Area area, double now)
    {
        float age = (float)(now - area.Started);
        float end = area.Closing ? 1f - Clamp01((float)(now - area.Ended) / .28f) : 1f;
        float bloom = (1f - Clamp01((float)(now - area.LastPulse) / .32f)) * end;
        float opacity = SmoothStep(.16f, 1f, Clamp01(age / .22f)) * end;
        float radius = area.Radius;
        var colors = area.Palette;
        ground.Disc(Pixel(area.Center), radius * Density, radius * Density, colors.Dark, .17f * opacity);

        int count = Clamp(CeilToInt(radius * 2.6f), 11, 48);
        float step = PI * 2f / count;
        Vector3 anchor = area.AnchorPoint;
        Vector2 bearing = area.Center - (Vector2)anchor;
        float offset = bearing.sqrMagnitude > .01f ? Atan2(bearing.y, bearing.x) : 0f;
        PaintInterior(ground, air, area, anchor, offset, age, opacity, bloom);
        for (int index = 0; index < count; index++)
        {
            float theta = offset + index * step;
            float seed = PixelMotion.Noise(unchecked((int)area.Id), index);
            Vector2 radial = Polar(theta, 1f);
            Vector2 along = Vector2.Perpendicular(radial);
            Vector2 rim = area.Center + radial * (radius * .961f);
            float width = Clamp(radius * step * .42f, .28f, 1.52f);
            float shimmer = .62f + .38f * Sin(age * 3.8f - theta * 3f + seed * 4f);
            float alpha = opacity * (.54f + shimmer * .24f + bloom * .21f);
            Vector2 a = rim - along * width;
            Vector2 b = rim + along * width;
            Line(ground, a, b, .11f, colors.Dark, alpha * .79f);
            if (index % 2 == 0)
                Line(ground, a, Vector2.Lerp(a, b, .62f), .065f, colors.Mid, alpha * .72f);

            switch (area.Look)
            {
                case ArtifactAreaLook.Mirror:
                    if (index % 2 == 0)
                    {
                        Vector2 inner = area.Center + radial * (radius * (.48f + .22f * seed));
                        Triangle(ground, a, b, inner, colors.Mid, alpha * (.16f + bloom * .22f));
                        Line(ground, Vector2.Lerp(inner, a, .63f), a, .095f, colors.Bright, alpha * (.34f + shimmer * .44f));
                    }
                    break;
                case ArtifactAreaLook.Seal:
                case ArtifactAreaLook.Shadow:
                    Glyph(ground, rim - radial * .18f, along, -radial, width, colors, alpha);
                    if (index % 3 == 0)
                        Line(ground, rim - radial * (radius * .21f), rim - radial * .68f, .13f, colors.Mid,
                            alpha * (.27f + bloom * .48f));
                    break;
                case ArtifactAreaLook.Inward:
                    float run = Repeat(.35f * age + seed, 1f);
                    Vector2 curl = (Vector2)anchor;
                    Vector2 head = Vector2.Lerp(rim, curl, run) + along * (Sin(run * PI) * width * 1.1f);
                    Vector2 tail = Vector2.Lerp(head, rim, .18f) + along * width * .34f;
                    Line(ground, tail, head, .13f, colors.Mid, alpha * .74f);
                    Line(ground, Vector2.Lerp(tail, head, .59f), head, .075f, colors.Bright, alpha);
                    break;
                case ArtifactAreaLook.Furnace:
                    Vector3 root = a - radial * (.16f + seed * .25f);
                    Vector3 peak = root + (Vector3)(along * (.45f * width)) + Vector3.forward * (.22f + shimmer * .49f + bloom * .63f);
                    Triangle(air, root, b - radial * .12f, peak, colors.Mid, alpha * .75f);
                    Triangle(air, root, Vector2.Lerp(a, b, .55f), Vector3.Lerp(root, peak, .70f), colors.Bright, alpha * .94f);
                    if (bloom > .14f) Spark(air, peak + Vector3.forward * (.19f + seed * .42f), .10f, colors.Core, bloom);
                    break;
                case ArtifactAreaLook.Rampart:
                case ArtifactAreaLook.Canopy:
                    float h = area.Look == ArtifactAreaLook.Rampart ? 1.03f + seed * .93f : .51f + shimmer * .41f;
                    Panel(air, a, b, h * SmoothStep(.28f, 1f, opacity), colors, alpha * .79f);
                    if (area.Look == ArtifactAreaLook.Canopy && index % 2 == 0)
                        Line(air, (Vector3)a + Vector3.forward * (h + .22f), (Vector3)b + Vector3.forward * (h + .22f),
                            .068f, colors.Core, alpha * .77f);
                    break;
                case ArtifactAreaLook.Souls:
                case ArtifactAreaLook.Banner:
                    if (index % 2 == 0)
                    {
                        float lift = .66f + seed * .55f + .42f * shimmer;
                        Vector3 staff = (Vector3)a + Vector3.forward * (lift + .22f);
                        Line(air, a, staff, .073f, colors.Bright, alpha * .88f);
                        Triangle(air, staff, (Vector3)b + Vector3.forward * lift,
                            (Vector3)Vector2.Lerp(a, b, .65f) + Vector3.forward * (lift * .37f), colors.Mid, alpha * .83f);
                    }
                    break;
            }
        }
    }

    /// <summary>主材质在法域内部也有明确的方向，范围外缘留给读招。</summary>
    private static void PaintInterior(PixelWorldCanvas ground, PixelWorldCanvas air, Area area, Vector3 anchor,
        float bearing, float age, float opacity, float bloom)
    {
        float radius = area.Radius;
        var colors = area.Palette;
        Vector2 center = area.Center;
        switch (area.Look)
        {
            case ArtifactAreaLook.Mirror:
                Vector2 normal = Polar(bearing + .48f, 1f);
                Vector2 across = Vector2.Perpendicular(normal);
                float sweep = Repeat(age * .58f, 1f);
                for (int strip = 0; strip < 4; strip++)
                {
                    float near = Clamp(-.93f + 1.86f * sweep - strip * .12f, -.98f, .95f);
                    float far = Min(.97f, near + .16f - strip * .021f);
                    Vector2 back = center + normal * (near * radius);
                    Vector2 front = center + normal * (far * radius);
                    Vector2 backWidth = across * (Sqrt(1f - near * near) * radius * .96f);
                    Vector2 frontWidth = across * (Sqrt(1f - far * far) * radius * .96f);
                    float power = (1f - strip * .17f) * opacity;
                    Triangle(ground, back - backWidth, front - frontWidth, front + frontWidth, colors.Mid,
                        power * (.31f + .19f * bloom));
                    Triangle(ground, back - backWidth, back + backWidth, front + frontWidth, colors.Bright, power * .22f);
                    Line(ground, front - frontWidth * .93f, front + frontWidth * .76f, .13f,
                        colors.Bright, power * (.43f + .52f * bloom));
                }
                Spark(air, anchor + Vector3.forward * .20f, .55f + .22f * bloom, colors.Bright, opacity * .75f);
                break;
            case ArtifactAreaLook.Inward:
            case ArtifactAreaLook.Souls:
            case ArtifactAreaLook.Banner:
                bool inward = area.Look == ArtifactAreaLook.Inward;
                bool flying = area.Look == ArtifactAreaLook.Banner;
                for (int arm = 0; arm < 8; arm++)
                {
                    float theta = bearing + arm * (PI / 4f);
                    float seed = PixelMotion.Noise(unchecked((int)area.Id), arm);
                    float lane = Repeat(age * (inward ? -.71f : .54f) + seed, 1f);
                    for (int band = 0; band < 3; band++)
                    {
                        float near = .12f + Repeat(lane + band * .333f, 1f) * .70f;
                        float far = Min(.91f, near + .11f + seed * .085f);
                        Vector2 a = center + Polar(theta + near * (inward ? 1.39f : .47f), radius * near);
                        Vector2 b = center + Polar(theta + far * (inward ? 1.39f : .47f), radius * far);
                        Vector2 tip = Vector2.Lerp(a, b, inward ? .36f : .72f);
                        Vector2 cross = Vector2.Perpendicular((b - a).normalized) * (.27f + seed * .42f);
                        float power = opacity * (.56f + .39f * bloom);
                        if (flying)
                            Triangle(air, a, b, (Vector3)(tip + cross) + Vector3.forward * (.78f + seed * .47f),
                                colors.Bright, power * .75f);
                        else
                            Triangle(ground, a - cross, b + cross, tip, colors.Mid, power * .83f);
                        Line(ground, a, b, .16f, colors.Bright, power * .57f);
                    }
                }
                break;
            case ArtifactAreaLook.Furnace:
                for (int index = 0; index < 17; index++)
                {
                    float seed = PixelMotion.Noise(unchecked((int)area.Id), index);
                    float scatter = index == 0 ? 0f : radius * (.18f + seed * .67f);
                    Vector2 at = center + Polar(bearing + index * 2.39996f, scatter);
                    float leap = .24f + Pow(.5f + .5f * Sin(age * 5.2f + seed * 18f), 2f) * .76f;
                    float height = (.75f + leap * (1.25f + bloom * 1.15f)) * (index == 0 ? 1.42f : 1f);
                    Vector2 acrossFire = Polar(index * 3.17f, .39f + seed * .46f);
                    Vector3 top = (Vector3)(at + acrossFire * .45f) + Vector3.forward * height;
                    Triangle(air, at - acrossFire, at + acrossFire, top, colors.Mid, opacity * (.70f + .25f * bloom));
                    Triangle(air, at - acrossFire * .56f, at + acrossFire * .55f,
                        Vector3.Lerp(at, top, .66f), colors.Bright, opacity * (.64f + leap * .32f));
                    Spark(air, top + Vector3.forward * (.24f + seed * .38f), .087f, colors.Core, opacity * leap);
                }
                break;
            case ArtifactAreaLook.Seal:
            case ArtifactAreaLook.Shadow:
                for (int guard = 0; guard < 4; guard++)
                {
                    Vector2 axis = Polar(bearing + PI * (guard * .5f + .25f), 1f);
                    Vector2 cross = Vector2.Perpendicular(axis);
                    for (int part = 1; part <= 3; part++)
                        Glyph(ground, center + axis * (radius * part * .23f), cross, -axis,
                            .43f + radius * .082f, colors, opacity * (.50f + .41f * bloom));
                }
                break;
        }
    }

    /// <summary>离地的薄面有暗面和亮沿，沿地的纹样使用明确的转角。</summary>
    private static void Panel(PixelWorldCanvas canvas, Vector3 a, Vector3 b, float height, ArtPalette colors, float alpha)
    {
        Vector3 lift = Vector3.forward * height;
        panel[0] = Pixel(a);
        panel[1] = Pixel(b);
        panel[2] = Pixel(b + lift);
        panel[3] = Pixel(a + lift);
        canvas.Poly(colors.Mid, alpha * .76f, panel);
        Triangle(canvas, a, b + lift, a + lift, colors.Bright, alpha * .31f);
        Line(canvas, a + lift, b + lift, .085f, colors.Bright, alpha);
        Line(canvas, a, a + lift, .063f, colors.Dark, alpha);
    }

    private static void Glyph(PixelWorldCanvas canvas, Vector2 at, Vector2 along, Vector2 inward, float span,
        ArtPalette colors, float alpha)
    {
        Vector2 corner = at + inward * Min(.50f, span * .62f);
        Line(canvas, at - along * span * .58f, at + along * span * .60f, .09f, colors.Bright, alpha);
        Line(canvas, at, corner, .13f, colors.Mid, alpha);
        Line(canvas, corner - along * span * .37f, corner + along * span * .28f, .078f, colors.Bright, alpha * .71f);
    }

    private static void Triangle(PixelWorldCanvas canvas, Vector3 a, Vector3 b, Vector3 c, string color, float alpha)
    {
        triangle[0] = Pixel(a);
        triangle[1] = Pixel(b);
        triangle[2] = Pixel(c);
        canvas.Poly(color, alpha, triangle);
    }

    private static void Spark(PixelWorldCanvas canvas, Vector3 at, float radius, string color, float alpha) =>
        canvas.Disc(Pixel(at), radius * Density, radius * .68f * Density, color, alpha);

    /// <summary>人物、储量与撞点都从已确认的事件定位。</summary>
    private static void PaintFlash(PixelWorldCanvas ground, PixelWorldCanvas air, in Flash flash, float phase)
    {
        var result = flash.Result;
        var colors = flash.Palette;
        Vector3 point = result.Point;
        float fade = Pow(1f - phase, .68f);
        if (flash.Mark == ArtifactResultMark.Follow)
        {
            Stream(air, result.From ?? point, point, phase, colors, 4f);
            Spark(air, point, .26f * fade, colors.Core, fade);
            return;
        }
        if (flash.Mark == ArtifactResultMark.Store)
        {
            ShapesOnActor(air, point, Vector2.right, flash.Look, colors, phase, fade);
            Spark(air, point, .21f * fade, colors.Core, fade);
            return;
        }
        switch (result.Kind)
        {
            case SpellEventKind.Travelled:
            case SpellEventKind.ResourceDrained:
            case SpellEventKind.ResourceRestored:
            case SpellEventKind.Healed:
            case SpellEventKind.Reflected:
                Vector3 from = result.From ?? flash.Anchor;
                if (result.Kind == SpellEventKind.ResourceDrained && result.From == null) (from, point) = (point, from);
                Stream(air, from, point, phase, flash.Mark == ArtifactResultMark.Heal ? Jade : colors, result.Amount);
                break;
            case SpellEventKind.StatusApplied when flash.Mark is ArtifactResultMark.Bind or ArtifactResultMark.Ward:
                ShapesOnActor(air, point, result.DirectionOr(Vector2.right), flash.Look, colors, phase, fade);
                break;
            case SpellEventKind.StatusApplied when flash.Mark == ArtifactResultMark.Burn:
                Particles(air, point, Fire, flash.Seed, phase, 8, 1.2f, Vector3.forward * .70f);
                break;
            case SpellEventKind.StatusCleared:
                float rise = flash.Mark == ArtifactResultMark.Cleanse ? .84f : flash.Mark == ArtifactResultMark.Reveal ? .42f : .06f;
                ShapesOnActor(air, point, Vector2.right, flash.Look, colors, 1f - phase, fade * .66f);
                Particles(air, point, colors, flash.Seed, phase, 13, 1.12f, Vector3.forward * rise);
                break;
            case SpellEventKind.Pulse:
                float radius = flash.Radius;
                ground.Disc(Pixel(point), radius * Density, radius * Density, colors.Dark, .25f * fade);
                for (int index = 0; index < 12; index++)
                {
                    Vector2 vector = Polar(index * PI / 6, radius);
                    Vector3 tip = (Vector2)point + vector * (.45f + .52f * phase);
                    Vector3 start = (Vector2)point + vector * (.17f + .54f * phase);
                    Line(ground, start, tip, .15f, colors.Mid, fade * .8f);
                    Line(ground, Vector3.Lerp(start, tip, .46f), tip, .078f, colors.Bright, fade);
                }
                Spark(air, point + Vector3.forward * .55f, .45f * fade, colors.Core, fade);
                break;
            case SpellEventKind.Arrived:
            case SpellEventKind.Expired:
                ShapesOnActor(air, point, Vector2.right, flash.Look, colors,
                    result.Kind == SpellEventKind.Arrived ? phase : 1f - phase, fade);
                Particles(air, point, colors, flash.Seed, phase, 10, .90f, Vector3.forward * .64f);
                break;
            case SpellEventKind.Pulled:
                Vector3 catchPoint = point + (Vector3)result.Direction * .90f;
                Stream(air, (Vector2)point, catchPoint, phase, colors, result.Amount);
                break;
            case SpellEventKind.Intercepted:
            case SpellEventKind.Blocked:
                Vector2 edge = Vector2.Perpendicular(result.DirectionOr(Vector2.right)) * .73f;
                Panel(air, point - (Vector3)edge, point + (Vector3)edge, .63f * fade, colors, fade);
                Particles(air, point, colors, flash.Seed, phase, 11, 1.05f, edge * .28f);
                break;
            default:
                Particles(air, point, colors, flash.Seed, phase, 6, .66f, (Vector3)result.Direction * .43f);
                break;
        }
    }

    /// <summary>同一对可合拢的轮廓，调整到左右镜面、层扣、塔墙或衣褶。</summary>
    private static void ShapesOnActor(PixelWorldCanvas air, Vector3 point, Vector2 direction, ArtifactAreaLook look,
        ArtPalette colors, float phase, float alpha)
    {
        float spread = Lerp(1.01f, .33f, SmoothStep(0f, 1f, phase * 2f));
        Vector2 side = look == ArtifactAreaLook.Mirror ? Vector2.right : direction;
        float height = look switch
        {
            ArtifactAreaLook.Mirror => 1.13f,
            ArtifactAreaLook.Rampart => .94f,
            ArtifactAreaLook.Canopy or ArtifactAreaLook.Banner => .50f,
            _ => .83f
        };
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 a = point + (Vector3)(side * (sign * spread));
            Vector3 b = a + (Vector3)side * (sign * .38f) - Vector3.forward * .13f;
            Panel(air, a, b, height, colors, alpha * .88f);
        }
        if (look == ArtifactAreaLook.Seal)
        {
            for (int index = 0; index < 3; index++)
            {
                float lift = .20f + .25f * index + .61f * (1f - phase);
                Vector3 at = point + Vector3.forward * lift;
                Line(air, at - (Vector3)side * spread, at + (Vector3)side * spread, .075f, colors.Bright, alpha);
            }
        }
    }

    /// <summary>分束的流光逐段沿两端移动，强度取真实数额。</summary>
    private static void Stream(PixelWorldCanvas air, Vector3 from, Vector3 to, float phase, ArtPalette colors, float amount)
    {
        float weak = Clamp(.62f + .10f * Sqrt(Max(0f, amount)), .62f, 1f);
        float fade = 1f - phase;
        for (int index = 0; index < 5; index++)
        {
            float t = Clamp01(phase * 1.43f - index * .108f);
            if (t <= 0f) continue;
            Vector3 tip = Vector3.Lerp(from, to, t) + Vector3.forward * (Sin(t * PI) * (.29f + index * .12f));
            float prev = Max(0f, t - .135f);
            Vector3 tail = Vector3.Lerp(from, to, prev) + Vector3.forward * (Sin(prev * PI) * (.29f + index * .12f));
            Line(air, tail, tip, .08f * weak, colors.Bright, weak * fade);
            Spark(air, tip, .11f * weak, colors.Core, weak * fade);
        }
        Spark(air, to, .16f * weak, colors.Bright, weak * fade * SmoothStep(0f, 1f, phase * 2f));
    }

    private static void Particles(PixelWorldCanvas air, Vector3 origin, ArtPalette colors, long seed,
        float phase, int count, float reach, Vector3 drift)
    {
        float travel = PixelMotion.EaseOut(phase);
        for (int index = 0; index < count; index++)
        {
            float random = PixelMotion.Noise(unchecked((int)seed), index * 17 + 3);
            Vector3 point = origin + (Vector3)Polar(index * 2.4f + random, reach * (.32f + .54f * random) * travel);
            point += drift * travel + Vector3.forward * (Sin(phase * PI) * (.1f + .44f * random));
            Spark(air, point, .055f + .088f * (1f - phase) * random,
                index % 3 == 0 ? colors.Core : colors.Bright, (1f - phase) * (.50f + .48f * random));
        }
    }
}
