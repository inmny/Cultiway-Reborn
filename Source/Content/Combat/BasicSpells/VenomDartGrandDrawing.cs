using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VenomDartCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class VenomDartDrawing
{
    /// <summary>巨矢的空中节片和贴地轨迹从真实终点收拢的时间。</summary>
    internal const float GrandFade = .64f;

    /// <summary>远景羽片使用每格八像素，画布留足长尾与高脊的空间。</summary>
    private const int GrandDensity = 8, GrandCanvas = 224;

    /// <summary>分开贴地羽影与高起的矢脊。</summary>
    private PixelWorldCanvas grandGround, grandBody;

    /// <summary>矢尖始终沿原碰撞轨迹，九节羽片依次向后、向上撑开，触点固定后从尾端逐节散尽。</summary>
    /// <param name="at">施放已经过去的世界时间。</param>
    /// <param name="centre">本帧实际矢头或接触点。</param>
    /// <param name="flying">本矢是否仍在凝锋或行进。</param>
    private void DrawGrandDart(float at, Vector3 centre, bool flying)
    {
        grandGround ??= new PixelWorldCanvas(root, "毒矢 · 地羽", RenderSortingLayerNames.Objects_4,
            -102, GrandCanvas, GrandCanvas, GrandDensity);
        grandBody ??= new PixelWorldCanvas(root, "毒矢 · 九节羽脊", RenderSortingLayerNames.EffectsTop_5,
            0, GrandCanvas, GrandCanvas, GrandDensity);
        grandGround.Place(centre, false);
        grandBody.Place(centre, false);
        grandGround.Clear();
        grandBody.Clear();

        float clock = flying ? at : endAt;
        float growth = Mathf.Clamp(appearance.At(clock, appearance.Seconds), 1f, 10f) - 1f;
        float fade = flying ? 0f : Mathf.Clamp01((at - endAt) / GrandFade);
        Vector2 origin = Vector2.one * (GrandCanvas * .5f);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        Vector2 up = Vector2.down;
        Vector2 tip = origin + up * (centre.z * GrandDensity);
        float trail = released ? Mathf.Max(0f, Vector2.Dot((Vector2)(centre - launch), forward)) : 0f;
        float opacity = Mathf.InverseLerp(.02f, ReleaseAt, at);
        float tail = Mathf.Min(1.1f + growth * .92f, .9f + trail);
        for (int i = 2; i >= 0; i--)
        {
            float reach = trail * GrandDensity * (1f - fade * (.6f + .2f * i));
            float spread = growth * GrandDensity * (.22f + i * .20f) * (1f - fade);
            if (reach <= 0f) break;
            Vector2 heel = origin - axis * reach;
            Vector2 bend = Vector2.Lerp(origin, heel, .39f);
            grandGround.Poly(i == 2 ? Ink : i == 1 ? Plum : Leaf, opacity * (1f - fade) * .66f,
                origin, bend + side * spread, heel, bend - side * spread);
        }
        if (trail > .1f && fade < 1f)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 shoulder = Vector2.Lerp(origin, origin - axis * (trail * GrandDensity), .35f);
                Vector2 wing = shoulder + side * (i * growth * 4.7f * (1f - fade));
                grandGround.Bar(origin, wing, 1.2f, Lilac, opacity * (1f - fade) * .74f);
                grandGround.Bar(wing, shoulder - axis * (trail * GrandDensity * .36f), 1.4f, Leaf,
                    opacity * (1f - fade) * .82f);
            }
        }

        for (int i = 8; i >= 0; i--)
        {
            float step = i / 8f;
            float open = Mathf.Clamp01(growth / 5f - step * .45f);
            float visible = opacity * (1f - Mathf.InverseLerp(.18f - step * .16f, 1f - step * .51f, fade));
            if (open <= 0f || visible <= 0f) continue;

            float back = (.25f + step * tail) * GrandDensity;
            float width = (.14f + (.22f + step * .62f) * growth * open) * GrandDensity;
            float height = (.18f + Mathf.Sin(step * 2.3f) * growth * .94f) * open * GrandDensity;
            Vector2 root = tip - axis * back;
            float stem = (.22f + growth * Mathf.Sin(step * Mathf.PI) * .20f) * GrandDensity;
            grandBody.Bar(tip, root + up * stem, 1.65f, Lilac, visible * .72f);
            Vector2 crest = root + up * height - axis * (width * .25f);
            Vector2 port = root + side * width * .68f - axis * (width * .48f) + up * (height * .28f);
            Vector2 starboard = root - side * width - axis * (width * .55f) + up * (height * .40f);
            Vector2 point = root + axis * (width * .45f);
            grandBody.Poly(Ink, visible, point, port, crest, starboard, root - axis * (width * .21f));
            grandBody.Poly(Plum, visible, point, port, crest, root);
            grandBody.Poly(Moss, visible, root, crest, starboard, Vector2.Lerp(point, starboard, .49f));
            grandBody.Poly(Leaf, visible * .9f, crest, Vector2.Lerp(crest, starboard, .62f),
                Vector2.Lerp(root, starboard, .58f), Vector2.Lerp(root, crest, .58f));
            grandBody.Bar(Vector2.Lerp(point, crest, .3f), crest, 1f, Lilac, visible);
            grandBody.Bar(Vector2.Lerp(crest, starboard, .19f), Vector2.Lerp(crest, starboard, .73f),
                1.25f, i % 3 == 0 ? Lime : Leaf, visible);

            if (back > trail * GrandDensity) continue;
            Vector2 ground = origin - axis * back;
            grandGround.Poly(Ink, visible * .6f, ground + axis * (width * .5f),
                ground + side * width, ground - axis * (width * .28f), ground - side * width);
            grandGround.Bar(ground - side * width * .84f, ground + side * width * .84f,
                .86f, Leaf, visible * .53f);
        }

        if (!flying && ending == FlightEnd.Enemy && fade < .48f)
        {
            float burst = Mathf.InverseLerp(0f, .33f, fade);
            float light = 1f - Mathf.InverseLerp(.12f, .48f, fade);
            float reach = Mathf.Lerp(1f, 2.7f, burst) * GrandDensity;
            Vector2 baseLeft = tip - side * (reach * .4f);
            Vector2 baseRight = tip + side * (reach * .4f);
            grandBody.Poly(Leaf, light, tip - axis * (reach * .48f), baseLeft,
                tip + up * reach, baseRight, tip);
            grandBody.Poly(Lime, light, tip, tip + up * (reach * .73f), baseRight);
        }

        grandGround.Publish();
        grandBody.Publish();
    }
}
