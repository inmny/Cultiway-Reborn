using System.Collections.Generic;
using Cultiway.Core.Libraries;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Visuals.Status;

/// <summary>跟随状态阶段变化的像素画法。素材首次使用时生成，之后复用。</summary>
internal static class StatusMotion
{
    /// <summary>首段成形的世界秒数。</summary>
    internal const float SettleTime = .18f;
    /// <summary>解除后独立余势的世界秒数。</summary>
    internal const float ReleaseTime = .26f;

    private static readonly PixelImage[] Flames = { Flame(0), Flame(1), Flame(2), Flame(3) };
    private static readonly PixelImage Ice = Shard();
    private static readonly PixelImage Frost = GroundFrost();
    private static readonly PixelImage Band = Strap();
    private static readonly PixelImage Ember = Chip(new Rgba32(154, 64, 35, 255), new Rgba32(251, 153, 66, 255));
    private static readonly PixelImage IceChip = Chip(new Rgba32(53, 126, 157, 255), new Rgba32(162, 223, 239, 255));
    private static readonly PixelImage PoisonDrop = Chip(new Rgba32(44, 72, 43, 255), new Rgba32(157, 200, 86, 255));
    private static readonly PixelImage Chevron = Mark(10, 6, new(0, 1), new(5, 4), new(10, 1), new(10, 3), new(5, 6), new(0, 3));
    private static readonly PixelImage Glint = Mark(7, 9, new(3, 0), new(5, 3), new(7, 4), new(5, 6), new(3, 9), new(2, 6), new(0, 4), new(2, 3));
    private static readonly PixelImage Slash = Mark(10, 10, new(1, 1), new(6, 1), new(9, 9), new(5, 7), new(6, 5));
    private static readonly PixelImage Leaf = Mark(9, 7, new(0, 1), new(2, 5), new(8, 7), new(9, 4), new(6, 1));
    private static readonly PixelImage LockBar = Mark(9, 3, new(0, 1), new(2, 0), new(7, 0), new(9, 1), new(7, 3), new(2, 3));
    private static readonly PixelImage InvertedChevron = Flip(Chevron, vertical: true);
    private static readonly PixelImage MirroredSlash = Flip(Slash);
    private static readonly PixelImage MirroredLeaf = Flip(Leaf);

    /// <summary>护持、储备、毒斑仍复用像素效果库的画法。</summary>
    internal static bool Handles(StatusSpatialForm form) =>
        form is not (StatusSpatialForm.Guard or StatusSpatialForm.Reserve or StatusSpatialForm.Poison);

    /// <summary>按照身体空间、世界时间和状态阶段绘制本帧。</summary>
    internal static void Draw(List<PixelDraw> output, StatusSpatialForm form, Point foot, float width, float height,
        float age, float release, float pulse, Rgba32 tint, Vector2 direction, Point offset, long seed, bool removedEarly)
    {
        float settle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / SettleTime));
        float end = release < 0f ? 0f : Mathf.Clamp01(release / ReleaseTime);
        var faded = tint.WithAlpha((byte)(tint.A * (1f - end)));
        float instant = 1f - Mathf.Clamp01(pulse / .15f);
        switch (form)
        {
            case StatusSpatialForm.Burn:
                for (int i = 0; i < 3; i++)
                {
                    float side = direction.x > 0f ? -1f : 1f;
                    float strand = Mathf.Clamp01(settle * 1.5f - i * .25f);
                    float x = (i - 1) * .34f + (1f - settle) * side * .37f;
                    float size = height * (.36f - .045f * i) * Mathf.Lerp(.35f, 1f, strand);
                    var root = foot + new Point(width * x, (i % 2 == 0 ? .12f : -.12f) * width, height * (.35f + .08f * i));
                    if (direction != Vector2.zero && release < 0f)
                        root = Point.Lerp(foot + offset, root, settle);
                    if (release < 0f || !removedEarly && end < .42f)
                    {
                        int frame = ((int)(age * (12 + i * 2)) + i + (int)(seed & 3)) & 3;
                        float retreat = 1f - end * 1.9f;
                        DrawFacing(output, Flames[frame], root, width * (.31f + .05f * instant), size * retreat, faded);
                    }
                    if (release >= 0f || instant > 0f && i == 0)
                    {
                        float drift = release >= 0f ? end : 1f - instant;
                        DrawFacing(output, Ember, root + new Point(x * width * drift, 0f, height * (.21f - drift * .2f)),
                            width * .105f, height * .095f, faded);
                    }
                }
                break;
            case StatusSpatialForm.Freeze:
                output.Add(new PixelDraw(Frost, foot + Point.UnitZ * .024f, Point.UnitX * width * Mathf.Lerp(.3f, 1f, settle),
                    Point.UnitY * width * .69f, PixelPlacement.Ground, faded, relativeHeight: true));
                for (int i = 0; i < 3; i++)
                {
                    float x = (i - 1) * width * (.37f + end * .31f);
                    float rise = Mathf.SmoothStep(.15f, 1f, Mathf.Clamp01(settle * 1.64f - i * .29f));
                    float size = height * (.47f - .075f * i) * rise;
                    var root = foot + new Point(x, (i - 1) * width * .14f, size * (1f - end * end) * .47f + .03f);
                    DrawFacing(output, end > (removedEarly ? .12f : .46f) ? IceChip : Ice,
                        root, width * (.28f - .07f * end), size * (1f - end * .44f), faded);
                }
                break;
            case StatusSpatialForm.Bind:
                for (int i = 0; i < 3; i++)
                {
                    float angle = i * 2.094395f + .28f;
                    var outward = new Point(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    var tangent = new Point(-outward.Y, outward.X, 0f);
                    float close = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(settle * 1.45f - i * .22f));
                    float radius = width * (.34f + .35f * (1f - close) + .22f * end);
                    var center = foot + outward * radius + Point.UnitZ * (height * (.27f + .045f * i) * (1f - .7f * end));
                    output.Add(new PixelDraw(Band, center, (tangent - Point.UnitZ * (.38f * end)) * width * .64f,
                        Point.UnitZ * height * (.17f + .05f * (1f - close)), PixelPlacement.Oriented, faded, relativeHeight: true));
                }
                break;
            default:
                DrawMarker(output, form, foot, width, height, age, settle, end, instant, faded);
                break;
        }
    }

    private static void DrawMarker(List<PixelDraw> output, StatusSpatialForm form, Point foot, float width, float height,
        float age, float settle, float end, float pulse, Rgba32 tint)
    {
        float wave = .5f + .5f * Mathf.Sin(age * 7f);
        switch (form)
        {
            case StatusSpatialForm.Slow:
            case StatusSpatialForm.Haste:
                bool haste = form == StatusSpatialForm.Haste;
                for (int i = 0; i < 2; i++)
                {
                    float step = Mathf.Repeat(age * (haste ? 2.7f : .95f) + i * .5f, 1f);
                    var center = foot + new Point((i - .5f) * width * .68f, width * (step - .5f) * .4f, .03f);
                    float slide = width * (.29f + .17f * step) * settle;
                    output.Add(new PixelDraw(Chevron, center, Point.UnitX * slide,
                        Point.UnitY * (haste ? slide : -slide) * .55f, PixelPlacement.Ground,
                        tint.WithAlpha((byte)(tint.A * (1f - .66f * step))), relativeHeight: true));
                }
                break;
            case StatusSpatialForm.Daze:
                for (int i = 0; i < 2; i++)
                {
                    float angle = age * 6f + i * Mathf.PI;
                    var center = foot + new Point(Mathf.Cos(angle) * width * .37f * settle, 0f,
                        height * (1.03f + .09f * Mathf.Sin(angle) + .16f * end));
                    DrawFacing(output, Glint, center, width * .17f, height * .18f, tint);
                }
                break;
            case StatusSpatialForm.Silence:
                DrawFacing(output, LockBar, foot + Point.UnitZ * height * .79f,
                    width * (.26f + .18f * (1f - settle + end)), height * .11f, tint);
                break;
            case StatusSpatialForm.Fracture:
            case StatusSpatialForm.Weaken:
            case StatusSpatialForm.Battle:
                bool fracture = form == StatusSpatialForm.Fracture;
                bool rising = form == StatusSpatialForm.Battle;
                for (int i = -1; i <= 1; i += 2)
                {
                    float split = fracture ? .09f * (1f - settle) + .1f * end : 0f;
                    var center = foot + new Point(i * width * (.42f + split), 0f,
                        height * (.53f + (wave * .09f + end * .18f) * (rising ? 1f : -1f)));
                    PixelImage mark = fracture ? (i < 0 ? MirroredSlash : Slash) : rising ? Chevron : InvertedChevron;
                    DrawFacing(output, mark, center, width * .28f * settle, height * .21f, tint);
                }
                break;
            case StatusSpatialForm.Recovery:
                for (int i = -1; i <= 1; i += 2)
                {
                    var center = foot + new Point(i * width * (.31f + .07f * wave), 0f,
                        height * (.31f + .09f * wave + pulse * .24f + end * .31f));
                    DrawFacing(output, i < 0 ? MirroredLeaf : Leaf, center, width * (.22f + .11f * pulse) * settle,
                        height * (.15f + .09f * pulse), tint);
                }
                break;
            case StatusSpatialForm.Curse:
                for (int i = -1; i <= 1; i += 2)
                {
                    var center = foot + new Point(i * width * (.46f - .19f * Mathf.Max(wave, pulse) * settle),
                        0f, height * (.65f - end * .33f));
                    DrawFacing(output, i < 0 ? Slash : MirroredSlash, center, width * .28f, height * .27f, tint);
                }
                break;
            case StatusSpatialForm.Warning:
            case StatusSpatialForm.Rally:
                var signal = foot + Point.UnitZ * height * (1.12f + .1f * wave + .19f * end);
                DrawFacing(output, form == StatusSpatialForm.Warning ? Glint : Chevron, signal,
                    width * .34f * settle, height * .28f, tint);
                break;
        }
    }

    /// <summary>中毒或实际扣血时，让两块小毒斑在身侧短促鼓起回落。</summary>
    internal static void DrawPoisonAccent(List<PixelDraw> output, Point foot, Point offset, float width, float height,
        float age, float pulse, Vector2 direction)
    {
        float time = Mathf.Min(age, pulse);
        if (time >= SettleTime) return;
        float progress = Mathf.Clamp01(time / SettleTime);
        float side = direction.x > 0f ? -1f : 1f;
        var tint = new Rgba32(255, 255, 255, (byte)(225 * (1f - progress)));
        for (int i = 0; i < 2; i++)
        {
            var point = foot + new Point(side * width * (.18f + i * .18f), 0f, height * (.51f + progress * .28f));
            if (age < SettleTime && direction != Vector2.zero) point = Point.Lerp(foot + offset, point, progress);
            DrawFacing(output, PoisonDrop, point, width * (.15f - i * .04f), height * (.15f - i * .04f), tint);
        }
    }

    /// <summary>在同一个世界位置绘制面向镜头的贴片。</summary>
    private static void DrawFacing(List<PixelDraw> output, PixelImage image, Point center, float width, float height, Rgba32 color) =>
        output.Add(new PixelDraw(image, center, Point.UnitX * width, Point.UnitZ * height,
            PixelPlacement.Billboard, color, relativeHeight: true));

    /// <summary>四帧火舌用同一暗根和不同的明火尖形成错拍。</summary>
    private static PixelImage Flame(int phase)
    {
        var canvas = new PixelSurface(12, 18);
        int tip = 4 + (phase == 2 ? 3 : phase);
        int crown = 16 - (phase == 1 ? 2 : 0);
        canvas.Polygon(new Rgba32(95, 39, 38, 255), new(2, 0), new(0, 5), new(2, 11), new(4, 7),
            new(tip, crown + 1), new(10, 13), new(9, 9), new(12, 6), new(10, 1));
        canvas.Polygon(new Rgba32(217, 72, 39, 255), new(3, 1), new(2, 6), new(4, 10), new(5, 7),
            new(tip + 1, crown - 1), new(9, 11), new(8, 7), new(11, 5), new(9, 2));
        canvas.Polygon(new Rgba32(251, 147, 51, 255), new(4, 2), new(4, 7), new(6, 5),
            new(tip + 1, 11), new(9, 6), new(7, 3));
        canvas.Set(6, 4 + phase % 2, new Rgba32(255, 215, 108, 255));
        return canvas.Capture();
    }

    /// <summary>冰棱保留较宽的暗面、主面和少量棱边亮色。</summary>
    private static PixelImage Shard()
    {
        var canvas = new PixelSurface(12, 18);
        canvas.Polygon(new Rgba32(38, 81, 111, 255), new(1, 1), new(1, 7), new(5, 17), new(9, 13), new(12, 3), new(7, 0));
        canvas.Polygon(new Rgba32(89, 165, 187, 255), new(3, 2), new(3, 7), new(5, 16), new(7, 11), new(7, 1));
        canvas.Polygon(new Rgba32(159, 222, 232, 255), new(5, 16), new(8, 13), new(9, 6), new(7, 9));
        canvas.Set(5, 12, new Rgba32(217, 243, 238, 255));
        return canvas.Capture();
    }

    /// <summary>贴脚的薄霜用破碎的冷色边缘露出地面。</summary>
    private static PixelImage GroundFrost()
    {
        var canvas = new PixelSurface(16, 12);
        canvas.Polygon(new Rgba32(68, 122, 139, 151), new(1, 5), new(4, 2), new(10, 1), new(15, 5), new(13, 9), new(5, 10));
        canvas.Polygon(new Rgba32(146, 202, 213, 185), new(2, 5), new(5, 3), new(8, 3), new(6, 5), new(9, 6), new(4, 7));
        canvas.Polygon(new Rgba32(146, 202, 213, 185), new(9, 2), new(13, 4), new(14, 6), new(12, 7), new(11, 5));
        return canvas.Capture();
    }

    /// <summary>有厚边和扣点的束带，每段各自收紧和下垂。</summary>
    private static PixelImage Strap()
    {
        var canvas = new PixelSurface(18, 7);
        canvas.Polygon(new Rgba32(58, 36, 77, 255), new(0, 3), new(3, 1), new(8, 0), new(14, 1), new(18, 3), new(17, 6), new(1, 6));
        canvas.Polygon(new Rgba32(132, 86, 168, 255), new(1, 3), new(7, 1), new(13, 2), new(17, 4), new(16, 5), new(2, 5));
        canvas.Fill(new PixelRect(7, 2, 4, 4), new Rgba32(196, 159, 207, 255));
        canvas.Fill(new PixelRect(8, 3, 2, 2), new Rgba32(62, 40, 79, 255));
        return canvas.Capture();
    }

    /// <summary>一小块掉落的材料。</summary>
    private static PixelImage Chip(Rgba32 edge, Rgba32 face)
    {
        var canvas = new PixelSurface(5, 5);
        canvas.Polygon(edge, new(0, 1), new(2, 0), new(5, 2), new(4, 5), new(1, 4));
        canvas.Fill(new PixelRect(2, 2, 2, 2), face);
        return canvas.Capture();
    }

    private static PixelImage Mark(int width, int height, params System.Numerics.Vector2[] outline)
    {
        var canvas = new PixelSurface(width, height);
        canvas.Polygon(new Rgba32(255, 255, 255, 255), outline);
        return canvas.Capture();
    }

    private static PixelImage Flip(PixelImage image, bool vertical = false)
    {
        var canvas = new PixelSurface(image.Width, image.Height);
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
            canvas.Set(x, y, vertical ? image.Get(x, image.Height - y - 1) : image.Get(image.Width - x - 1, y));
        return canvas.Capture();
    }
}
