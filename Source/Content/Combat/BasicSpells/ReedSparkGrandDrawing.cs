using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>低飞的火籽先扯出芒须，点着实物后才沿原地抽成高低错落的火穗。</summary>
internal sealed class ReedSparkGrandDrawing : IDisposable
{
    /// <summary>每格像素数及两张画布的像素中心。</summary>
    private const int Size = 192, Density = 7;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>贴着实际地格的暗火根，以及离地的火籽和穗芒。</summary>
    private readonly PixelWorldCanvas ground, flame;

    /// <summary>把地面的根和空中的穗分层，留出原版植被的遮挡。</summary>
    /// <param name="root">本次施放的画层根。</param>
    internal ReedSparkGrandDrawing(Transform root)
    {
        ground = new PixelWorldCanvas(root, "芦火巨相 · 火根", RenderSortingLayerNames.Objects_4, -94, Size, Size, Density);
        flame = new PixelWorldCanvas(root, "芦火巨相 · 火穗", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
    }

    /// <summary>火籽从手边展开为带多支芒须的低翼，压地触物前再收拢。</summary>
    /// <param name="point">火籽实际经过的地图位置和离地高度。</param>
    /// <param name="direction">实际来向。</param>
    /// <param name="progress">飞行进度。</param>
    /// <param name="scale">当前生长倍率。</param>
    internal void Fly(Vector3 point, Vector2 direction, float progress, float scale)
    {
        Vector2 forward = new Vector2(direction.x, -direction.y).normalized;
        Vector2 side = new(-forward.y, forward.x);
        float sweep = Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.PI * progress)));
        float span = 3f + (17f + 5f * scale) * sweep;
        float length = 5f + (12f + 4f * scale) * sweep;
        Vector2 prow = Middle;
        Vector2 keel = Middle - forward * (length * .65f);
        ground.Place(point, false);
        ground.Clear();
        ground.Poly("#612b20", .76f, prow, keel - side * span * .67f, Middle - forward * length,
            keel + side * span * .67f);
        ground.Bar(Middle - forward * length, prow, 1.5f + sweep, "#b44a22", .82f);
        ground.Publish();

        flame.Place(new Vector2(point.x, point.y + point.z), false);
        flame.Clear();
        flame.Poly("#6e2c22", .96f, prow, keel - side * span, Middle - forward * length,
            keel + side * span);
        for (int i = -3; i <= 3; i++)
        {
            float spread = i / 3f;
            Vector2 heel = Middle - forward * length * (.88f - .23f * Mathf.Abs(spread)) + side * span * spread;
            Vector2 shoulder = Middle - forward * length * .22f + side * span * spread * .46f;
            float width = 1.6f + sweep * 3f;
            flame.Poly("#ca4a23", 1f, heel, shoulder - side * width, prow, shoulder + side * width);
            flame.Bar(heel, shoulder, .8f + sweep, "#f68c3e", .9f);
        }
        flame.Poly("#f2852e", 1f, keel, Middle - forward * length * .25f - side * (3f + sweep * 4f),
            prow, Middle - forward * length * .25f + side * (3f + sweep * 4f));
        flame.Bar(Middle - forward * length * .38f, prow, 1.55f + sweep * 1.6f, "#ffcf67");
        flame.Publish();
    }

    /// <summary>每支暗根向外铺开，再折上不同高度，最后由外侧先断芒。</summary>
    /// <param name="point">确实点着的植被格心。</param>
    /// <param name="direction">飞火进入植被时的朝向。</param>
    /// <param name="progress">火穗生长和收束的进度。</param>
    /// <param name="scale">当前生长倍率。</param>
    internal void Bloom(Vector2 point, Vector2 direction, float progress, float scale)
    {
        Vector2 facing = new(direction.x, -direction.y);
        Vector2 across = new(-facing.y, facing.x);
        Vector2 root = Middle + Vector2.up * (6f * Density);
        ground.Place(point, false);
        flame.Place(point + Vector2.up * 6f, false);
        ground.Clear();
        flame.Clear();

        float impact = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f, .22f, progress));
        if (impact > 0f)
            ground.Disc(Middle, 5f + 12f * (1f - impact), 3f + 7f * (1f - impact), "#e8843a", impact);

        for (int i = -4; i <= 4; i++)
        {
            float angle = (i + .5f) * Mathf.PI * 2f / 9f;
            float travel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f * (i + 4), .24f, progress));
            float ember = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, .98f, progress));
            if (ember <= 0f) continue;
            Vector2 ray = facing * Mathf.Cos(angle) + across * Mathf.Sin(angle);
            Vector2 rib = new(-ray.y, ray.x);
            Vector2 reach = ray * scale * (8.5f + Mathf.Cos(angle * 3f) * 1.7f) * travel;
            float breadth = (2f + scale * .62f) * travel * ember;
            Vector2 bend = Middle + reach * .52f + rib * breadth;
            ground.Poly("#673022", .90f * ember, Middle, bend - rib * breadth * 2f,
                Middle + reach, bend + rib * breadth);
            ground.Bar(Middle + reach * .15f, bend, 1.1f + breadth * .33f, "#eb7132", ember);
            ground.Bar(bend, Middle + reach * .88f, .75f + breadth * .24f, "#ba4523", ember);
        }

        for (int i = -4; i <= 4; i++)
        {
            float edge = Mathf.Abs(i) / 4f;
            float grow = Mathf.SmoothStep(.16f, 1f, Mathf.InverseLerp(edge * .10f, .30f + edge * .12f, progress));
            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.84f - edge * .22f, 1f - edge * .13f, progress));
            if (fade <= 0f) continue;

            float form = grow * Mathf.Sqrt(fade);
            Vector2 offset = (Vector2.right * (i * 2.9f) + across * (i % 2 * 1.6f) + facing * (1.5f + edge)) * scale * form;
            Vector2 heel = root + offset * .30f;
            float height = (11f + scale * (15.5f - edge * 8f)) * form;
            float turn = Mathf.Sin(progress * 18f + i * .86f);
            Vector2 shoulder = root + offset * .90f - Vector2.up * height * .50f;
            Vector2 neck = shoulder + Vector2.right * (turn * scale + offset.x * .18f) - Vector2.up * height * .28f;
            Vector2 tip = neck + new Vector2(offset.x * .13f, -height * .22f);
            Vector2 thick = Vector2.right * (3.5f + scale * 1.17f) * form;
            flame.Poly("#943021", fade, heel - thick, shoulder - thick, neck - thick * .42f,
                tip, neck + thick * .34f, shoulder + thick * .72f, heel + thick);
            flame.Poly("#ec6429", fade, heel, shoulder - thick * .54f, neck, tip,
                neck + thick * .16f, shoulder + thick * .42f);
            flame.Bar(Vector2.Lerp(heel, shoulder, .3f), neck, .9f + scale * .17f, "#ffbd54", fade);
            Vector2 ember = tip - Vector2.up * Mathf.Lerp(2f, 10f, progress) + Vector2.right * turn * 2f;
            flame.Box(ember.x, ember.y, 1f + scale * .3f, 1f + scale * .3f, "#ffc66e", fade * .8f);
        }

        ground.Publish();
        flame.Publish();
    }

    /// <summary>清掉落地火根和离地火穗两张画层。</summary>
    public void Dispose()
    {
        flame.Dispose();
        ground.Dispose();
    }
}
