using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RollingCobbleCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>不等宽的岩棱沿路翻转，近地暗足及短碎屑保留接触的重量。</summary>
internal sealed class RollingCobbleDrawing : IDisposable
{
    /// <summary>画布保持每格十六像素。巨相半边四十八格，容得下最大石体的屏幕投影。</summary>
    private const int Density = 16, CanvasSize = 48, GrandCanvasSize = 1536;
    /// <summary>滚动停止后的碎屑寿命。</summary>
    internal const float DebrisTime = .34f;

    /// <summary>固定石色中的暗根、落土和各档实色岩面。</summary>
    private const string Shade = "#352923", Dirt = "#90724E";
    private static readonly string[] Palette = ["#4D3A30", "#6B5141", "#8A6D53", "#AE8A65", "#CEAC80"];

    /// <summary>砾石的滚动剖面，宽顶和扁脚之间有几条不等长的棱。</summary>
    private static readonly Vector2[] Profile =
    [
        new(-.83f, -.18f), new(-.51f, -.75f), new(.24f, -.83f), new(.82f, -.32f),
        new(.75f, .37f), new(-.10f, .87f), new(-.70f, .55f)
    ];

    /// <summary>从左到右的阶梯岩肩。三项依次为横向位置、岩肩厚度及错开的岩面。</summary>
    private static readonly Vector3[] GrandSections =
    [
        new(-12.25f, .34f, -.04f), new(-10.2f, .66f, .10f), new(-6.8f, .70f, -.08f),
        new(-4.8f, .94f, .06f), new(0f, 1f, 0f), new(4.1f, .92f, -.09f),
        new(6.7f, .71f, .08f), new(10.1f, .63f, -.08f), new(12.7f, .34f, .02f)
    ];

    /// <summary>固定在世界上的光向，以石棱朝向变化决定受光。</summary>
    private static readonly Vector3 Light = new Vector3(-.47f, -.35f, .81f).normalized;

    /// <summary>中间和两端的错位石棱，以及画面上的投影坐标。</summary>
    private readonly Vector3[] corners = new Vector3[Profile.Length * GrandSections.Length];
    private readonly Vector2[] pixels = new Vector2[Profile.Length * GrandSections.Length];
    private readonly Vector2[] cap = new Vector2[Profile.Length];
    private readonly Vector2[] facet = new Vector2[4];
    private readonly Vector2[] vein = new Vector2[3];

    /// <summary>脚边的暗色画在人物后面，实体岩面和碎片另画。</summary>
    private readonly PixelWorldCanvas ground, solid;
    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, bool> dryAt;
    private readonly int seed;
    private Vector2 forward, stop;
    private Vector3 contact;
    private float travel, currentRadius;

    /// <summary>两张画布共用的世界像素原点。</summary>
    private Vector2 canvasCentre;

    /// <summary>巨相的实体高于贴地石芯，用较大的画布保留山脊和碎块。</summary>
    private int DrawingSize => appearance.Target > 1f ? GrandCanvasSize : CanvasSize;

    /// <summary>滚动的水平横轴。</summary>
    private Vector2 Side => new(-forward.y, forward.x);

    /// <summary>创建本次独占的地面和实体画布。</summary>
    internal RollingCobbleDrawing(Transform root, int seed, SpellAppearance appearance, Func<Vector2, bool> dryAt)
    {
        this.appearance = appearance;
        this.dryAt = dryAt;
        this.seed = unchecked(seed * 197);
        ground = new PixelWorldCanvas(root, "滚砾 · 暗足", RenderSortingLayerNames.Objects_4, -108,
            DrawingSize, DrawingSize, Density);
        solid = new PixelWorldCanvas(root, "滚砾 · 砾石", RenderSortingLayerNames.EffectsTop_5, 0,
            DrawingSize, DrawingSize, Density);
    }

    /// <summary>用同一实际动点摆放两张画布，到达触点后主体留住一拍并掉出碎屑。</summary>
    /// <param name="elapsed">本次施放已经经过的世界秒数。</param>
    internal void Draw(Vector3 foot, Vector2 direction, float radius, float distance, float fullRadius, float at,
        float age, Vector3 touch)
    {
        forward = direction;
        travel = distance;
        currentRadius = radius;
        stop = foot;
        contact = touch;
        bool rolling = age < 0f;
        canvasCentre = new Vector2(Mathf.Round(foot.x * Density), Mathf.Round((foot.y + foot.z) * Density)) / Density;
        ground.Place(canvasCentre, false);
        solid.Place(canvasCentre, false);
        ground.Clear();
        solid.Clear();

        float growth = appearance.Target > 1f
            ? Mathf.InverseLerp(1f, 4f, appearance.At(at - ReleaseAt, appearance.Seconds)) : 0f;
        float collapse = growth > 0f ? .09f + .13f * growth : .09f;
        if (rolling || age < collapse)
        {
            float press = rolling ? 0f : Mathf.InverseLerp(0f, collapse, age);
            DrawCobble(foot, radius, travel / fullRadius - .44f, press, growth);
        }
        if (growth > 0f && foot.z <= .06f)
            DrawRockTrail(rolling ? 1f : 1f - Mathf.Clamp01(age / DebrisTime), growth);
        if (!rolling && growth > 0f) DrawGrandRubble(age, growth);
        if (!rolling) DrawDebris(age, growth);

        ground.Publish();
        solid.Publish();
    }

    /// <summary>三个错开的石棱一起绕横轴滚，最低点在每拍支住整个形体。</summary>
    /// <param name="foot">砾心正下方真实地面。</param>
    /// <param name="radius">当前砾石大小。</param>
    /// <param name="angle">随行程增加的翻转角，单位为弧度。</param>
    /// <param name="press">停止后岩片向下压散的进度。</param>
    /// <param name="growth">纵向岩脊和两侧岩层已经长出的比例。</param>
    private void DrawCobble(Vector3 foot, float radius, float angle, float press, float growth)
    {
        if (radius * Density < .6f) return;
        int count = Profile.Length, lowest = 0;
        int sections = growth > 0f ? GrandSections.Length : 3;
        int activeCorners = sections * count;
        float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
        for (int section = 0; section < sections; section++)
        for (int index = 0; index < count; index++)
        {
            Vector2 edge = Profile[index];
            if (growth > 0f)
            {
                Vector3 stone = GrandSections[section];
                float across = Mathf.Lerp(stone.x < 0f ? -.54f : .47f, stone.x, growth);
                if (stone.x == 0f) across = 0f;
                float bulk = Mathf.Lerp(1f, stone.y, growth);
                corners[section * count + index] = Turn(edge * bulk + new Vector2(stone.z * growth, 0f), across);
            }
            else
            {
                corners[section * count + index] = section switch
                {
                    0 => Turn(edge * .76f + new Vector2(.10f, -.04f), -.54f),
                    1 => Turn(edge, 0f),
                    _ => Turn(edge * .78f + new Vector2(-.09f, .04f), .47f)
                };
            }
        }
        for (int index = 1; index < activeCorners; index++)
            if (corners[index].z < corners[lowest].z) lowest = index;

        Vector3 root = foot - Vector3.forward * corners[lowest].z;
        for (int index = 0; index < activeCorners; index++)
            pixels[index] = Screen(root + corners[index]);

        float size = radius * Density;
        float alpha = growth > 0f ? 1f - Mathf.InverseLerp(.40f, 1f, press) : 1f - press;
        ground.Disc(Screen((Vector2)foot), size * (1.03f + growth * 11.8f), size * (.63f + growth * 7.5f),
            Shade, .48f * alpha);
        Vector2 toe = Screen(root + corners[lowest]);
        ground.Disc(toe, size * .56f, size * .34f, Shade, .79f * alpha);

        Ring(0, -Side, alpha);
        Ring(count * (sections - 1), Side, alpha);
        for (int band = 0; band < sections - 1; band++)
        for (int index = 0; index < count; index++)
        {
            int first = band * count + index, next = band * count + (index + 1) % count;
            Vector3 normal = Vector3.Cross(corners[first + count] - corners[first], corners[next] - corners[first]).normalized;
            if (normal.z <= normal.y) continue;
            facet[0] = pixels[first];
            facet[1] = pixels[first + count];
            facet[2] = pixels[next + count];
            facet[3] = pixels[next];
            float layer = index == 2 ? -.65f : index == 5 ? .60f : 0f;
            if (growth > 0f) layer += (band % 2 == 0 ? -.60f : .46f) * growth;
            int color = StoneTone(normal, layer);
            solid.Poly(Palette[color], alpha, facet);
            if (growth > .12f)
            {
                float seam = .28f + .12f * Mathf.Abs(Mathf.Sin(index * 2.4f + band));
                Vector2 start = Vector2.Lerp(facet[0], facet[1], seam);
                Vector2 end = Vector2.Lerp(facet[3], facet[2], seam + .16f);
                solid.Poly(Palette[Mathf.Max(0, color - 1)], alpha,
                    start, Vector2.Lerp(facet[0], facet[1], seam + .09f), end,
                    Vector2.Lerp(facet[3], facet[2], seam + .1f));
                solid.Poly(Palette[Mathf.Min(color + 1, Palette.Length - 1)], alpha,
                    Vector2.Lerp(start, end, .22f), end, Vector2.Lerp(facet[3], facet[2], seam + .25f));
            }
        }

        Vector3 Turn(Vector2 edge, float across)
        {
            float length = (edge.x * cosine + edge.y * sine) * (1f + growth * 6.4f);
            float spine = 1f + growth * (8.1f - Mathf.Abs(across) * .42f);
            float height = (edge.y * cosine - edge.x * sine) * spine * Mathf.Lerp(1f, .16f, press);
            // 外肩向两边摊开。缩高的岩体先压住地面，再交给碎石收束。
            float width = 1f + growth * (.94f + .16f * press);
            float lift = 1f + growth * .43f;
            return (Vector3)(forward * length + Side * across) * (radius * width) +
                Vector3.forward * (height * radius * lift);
        }
    }

    /// <summary>撞停后从真实落脚点铺开碎岩滚痕，并由外到内收掉。</summary>
    /// <param name="age">撞停后经过的世界秒数。</param>
    /// <param name="growth">撞停时岩肩的生长比例。</param>
    private void DrawGrandRubble(float age, float growth)
    {
        float spread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.03f, .20f, age)) * growth;
        float fade = 1f - Mathf.InverseLerp(.21f, DebrisTime, age);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 across = new(-axis.y, axis.x);
        for (int row = 0; row < 3; row++)
        for (int column = -3; column <= 3; column++)
        {
            float outward = Mathf.Abs(column);
            float reach = spread * (row * .42f + .85f);
            Vector2 foot = stop - forward * (row * .76f + outward * .11f) + Side * (column * reach);
            if (!dryAt(foot)) continue;

            Vector2 point = Screen(foot);
            float alpha = spread * fade * (1f - .13f * outward);
            Vector2 rib = axis * (18f - 2f * row) * spread;
            Vector2 edge = across * (14f - 1.5f * outward) * spread;
            ground.Poly(Shade, alpha, point - rib, point + edge, point + rib * .7f, point - edge * .8f);
            ground.Poly(Palette[3], alpha, point - rib * .62f, point + edge * .76f, point + rib * .25f,
                point - edge * .52f);
        }
    }

    /// <summary>在石芯真实走过的干地上逐段留下短暂的暗压和石粒。</summary>
    /// <param name="at">滚动已经抵达的时点。</param>
    /// <param name="fade">停下后的地面余势。</param>
    /// <param name="growth">岩层已经长出的比例。</param>
    private void DrawRockTrail(float fade, float growth)
    {
        for (int index = 0; index < 7; index++)
        {
            float distance = .18f + index * .32f;
            if (distance > travel) break;
            Vector2 foot = stop - forward * distance;
            float alpha = fade * growth * (1f - index / 8f);
            for (int bank = -1; bank <= 1; bank++)
            {
                Vector2 ledge = foot + Side * (bank * (.36f + growth * (1.45f + .23f * index)));
                if (!dryAt(ledge)) continue;
                Vector2 point = Screen(ledge);
                Vector2 edge = new(forward.x, -forward.y);
                edge *= bank == 0 ? 8f : 5f;
                Vector2 across = new(-edge.y * .6f, edge.x * .6f);
                ground.Poly(Shade, .68f * alpha, point - edge, point + across, point + edge,
                    point - across);
                ground.Poly(Palette[3], alpha, point - edge * .7f, point + across * .65f, point + edge * .6f);
            }
        }
    }

    /// <summary>给可见的石片端面上一片偏色断面，纹理也随石头翻。</summary>
    /// <param name="start">该组石棱的起始编号。</param>
    /// <param name="outward">端面朝外的方向。</param>
    /// <param name="alpha">石片剩余的不透明度。</param>
    private void Ring(int start, Vector2 outward, float alpha)
    {
        if (outward.y >= 0f) return;
        for (int index = 0; index < cap.Length; index++) cap[index] = pixels[start + index];
        int shade = StoneTone(outward, 0f);
        solid.Poly(Palette[shade], alpha, cap);
        vein[0] = Vector2.Lerp(cap[0], cap[6], .42f);
        vein[1] = Vector2.Lerp(cap[2], cap[3], .64f);
        vein[2] = Vector2.Lerp(cap[1], cap[5], .66f);
        solid.Poly(Palette[Mathf.Min(shade + 1, Palette.Length - 1)], alpha, vein);
    }

    /// <summary>由固定光向和每块天然石面的本色选取颜色。</summary>
    /// <param name="normal">岩片朝外的方向。</param>
    /// <param name="grain">这片岩石本身的深浅差。</param>
    private static int StoneTone(Vector3 normal, float grain) =>
        Mathf.Clamp(Mathf.RoundToInt(.35f + Mathf.Max(0f, Vector3.Dot(normal, Light)) * 3.9f + grain),
            0, Palette.Length - 1);

    /// <summary>从实触点向来路掉下低而钝的碎屑，几粒小土先着地后淡出。</summary>
    /// <param name="age">从实际观察到停止起经过的世界秒数。</param>
    /// <param name="growth">停下时已翻起的岩层大小。</param>
    private void DrawDebris(float age, float growth)
    {
        float size = Mathf.Clamp01(currentRadius / Radius);
        Vector2 near = (Vector2)contact - forward * .04f;
        if (dryAt(near))
            ground.Disc(Screen(near - forward * (.06f + age * .55f)), 2.8f + 7f * age, 1.6f + 2.2f * age,
                Dirt, .62f * size * (1f - Mathf.InverseLerp(.04f, .19f, age)));

        for (int index = 0; index < 7; index++)
        {
            float turn = PixelMotion.Noise(seed, index * 3);
            float side = PixelMotion.Noise(seed, index * 3 + 1) - .5f;
            float weight = PixelMotion.Noise(seed, index * 3 + 2);
            float drop = .08f + .06f * weight;
            float t = age - .006f * index;
            if (t < 0f) continue;
            float progress = Mathf.Clamp01(t / drop);
            float drift = PixelMotion.EaseOut(Mathf.Clamp01(t / (drop + .055f)));
            Vector2 foot = near - forward * ((.12f + .36f * turn) * drift) +
                Side * (side * (.14f + (.60f + growth * 5.1f) * drift)) + Vector2.down * (.11f * drift);
            if (!dryAt(foot)) continue;

            float height = (Mathf.Min(.24f, contact.z) * .68f * (1f - progress) +
                Mathf.Sin(progress * Mathf.PI) * (.04f + .08f * turn)) * size;
            if (index < 3) height += growth * (1.5f + 1.2f * weight) * (1f - progress * progress);
            float fade = 1f - Mathf.InverseLerp(.15f + .045f * weight, DebrisTime - .01f, age);
            float half = (index < 3 ? 1.55f + weight + growth * 8.5f : .75f + .45f * weight) * size;
            Vector2 point = Screen((Vector3)foot + Vector3.forward * height);
            Vector2 edge = new Vector2(Mathf.Cos(turn * 6f + progress), Mathf.Sin(turn * 6f + progress)) * half;
            Vector2 flank = new Vector2(-edge.y, edge.x) * .66f;
            ground.Disc(Screen(foot), Mathf.Max(.7f, half), .70f, Shade, .5f * fade);
            solid.Poly(Palette[1], fade, point - edge, point - flank, point + edge, point + flank * .72f);
            solid.Poly(Palette[index < 3 ? 4 : 3], fade, point - edge, point - flank, point + edge * .72f);
        }
    }

    /// <summary>将真实地面位置和低矮高度投到原版俯视画面。</summary>
    /// <param name="point">含离地高度的世界位置。</param>
    private Vector2 Screen(Vector3 point) =>
        new(DrawingSize * .5f + (point.x - canvasCentre.x) * Density,
            DrawingSize * .5f - (point.y + point.z - canvasCentre.y) * Density);

    public void Dispose()
    {
        ground.Dispose();
        solid.Dispose();
    }
}
