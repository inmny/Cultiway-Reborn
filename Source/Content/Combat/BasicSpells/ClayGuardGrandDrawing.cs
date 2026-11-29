using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把脚前的三片实盾映成逐段起脊、折落成垄的陶岭。</summary>
internal sealed partial class ClayGuardCast
{
    /// <summary>远景画布和每段陶脊的砖数。</summary>
    private const int GrandCanvasSize = 352, GrandDensity = 6, Courses = 3, Bricks = 5;

    /// <summary>沿用实盾色板，深土背面和浅陶顶面各保留独立画层。</summary>
    private PixelWorldCanvas grandGround, grandRise;

    /// <summary>远景检查记录每面陶岭完整起脊的时点。</summary>
    private bool grandFormed;

    /// <summary>只在巨相配方中建立较大的贴地及立面画布。</summary>
    private void CreateGrandDrawing()
    {
        grandGround = Own(new PixelWorldCanvas(Root, "陶盾巨相 · 土垄", RenderSortingLayerNames.Objects_4, -63,
            GrandCanvasSize, GrandCanvasSize, GrandDensity));
        grandRise = Own(new PixelWorldCanvas(Root, "陶盾巨相 · 陶脊", RenderSortingLayerNames.Objects_4, -61,
            GrandCanvasSize, GrandCanvasSize, GrandDensity));
    }

    /// <summary>从脚前递开三扇陶岭，挡中时亮出陶芯，退场时各段向外跌回原处。</summary>
    /// <param name="age">从真实成盾起经过的世界秒数。</param>
    private void DrawGrand(float age)
    {
        float formedAt = releasedAt < 0f ? age : releasedAt;
        float grown = appearance.At(formedAt, appearance.Seconds);
        float reach = Mathf.Clamp(grown, 1f, 17f);
        if (!grandFormed && formedAt >= Mathf.Max(.30f, appearance.Seconds))
        {
            grandFormed = true;
            Note("陶岭成形", EffectEventKind.Active, age, foot, value: reach);
        }
        Vector2 centre = foot;
        grandGround.Place(centre, false);
        grandRise.Place(centre, false);
        grandGround.Clear();
        grandRise.Clear();

        // 先铺岭根，再把有错缝的三层陶砖从根部翻起。
        for (int plate = 0; plate < Edges.Length - 1; plate++)
        {
            float left = Edges[plate] + .035f, right = Edges[plate + 1] - .035f;
            float middle = (left + right) * .5f;
            float lift = PixelMotion.EaseOut(Mathf.InverseLerp(Mathf.Abs(plate - 1) * .065f, .30f, formedAt));
            float fall = releasedAt < 0f ? 0f : Mathf.InverseLerp(plate * .025f, .22f + plate * .025f, age - releasedAt);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, fall);
            float baseRadius = reach + 1.45f * fall;
            float crest = reach * lift * (plate == 1 ? .83f : .65f);
            float pitch = Mathf.Lerp(1f, .07f, fall * fall);
            float bruise = 0f;
            foreach (ClayHit hit in hits)
            {
                float near = hit.Outward.sqrMagnitude < .01f ? 0f : Mathf.Max(0f,
                    Vector2.Dot(hit.Outward, new Vector2(Mathf.Sin(middle), -.62f * Mathf.Cos(middle)).normalized));
                bruise = Mathf.Max(bruise, near * (1f - Mathf.InverseLerp(.035f, ChipTime, age - hit.Time)));
            }

            for (int brick = 0; brick < Bricks; brick++)
            {
                float start = Mathf.Lerp(left, right, brick / (float)Bricks);
                float end = Mathf.Lerp(left, right, (brick + 1f) / Bricks);
                grandGround.Poly(Shadow, .64f * alpha,
                    GrandPoint(start, baseRadius - 1.3f, 0f), GrandPoint(end, baseRadius - 1.3f, 0f),
                    GrandPoint(end, baseRadius + 1.20f, 0f), GrandPoint(start, baseRadius + 1.20f, 0f));
            }

            for (int course = 0; course < Courses; course++)
            {
                float band = course / (float)Courses;
                float topBand = (course + 1f) / Courses;
                float rise = crest * pitch * band, top = crest * pitch * topBand;
                float radial = baseRadius + band * (2.5f * fall - .9f);
                float upperRadial = baseRadius + topBand * (2.5f * fall - .9f);
                int bricks = Bricks + course % 2;
                for (int brick = 0; brick < bricks; brick++)
                {
                    float start = Mathf.Lerp(left, right, brick / (float)bricks) + .009f;
                    float end = Mathf.Lerp(left, right, (brick + 1f) / bricks) - .009f;
                    float crown = Mathf.Sin((brick + .5f) / bricks * Mathf.PI);
                    float notch = course == Courses - 1 ? reach * (.035f + .10f * crown) : 0f;
                    Vector2 a = GrandPoint(start, radial, rise), b = GrandPoint(end, radial, rise);
                    Vector2 c = GrandPoint(end, upperRadial, top + notch), d = GrandPoint(start, upperRadial, top + notch);
                    grandRise.Poly(Dark, alpha, a, b, c, d);
                    grandRise.Poly((brick + plate) % 3 == 0 ? Sunlit : Clay, alpha,
                        Vector2.Lerp(a, b, .07f), Vector2.Lerp(b, a, .11f),
                        Vector2.Lerp(c, d, .13f), Vector2.Lerp(d, c, .05f));
                    grandRise.Poly(course == Courses - 1 ? Rim : Edge, alpha, d, c,
                        GrandPoint(end, upperRadial - .42f, top + notch + .24f),
                        GrandPoint(start, upperRadial - .42f, top + notch + .24f));
                    if (bruise > .1f && brick % 2 == course % 2)
                    {
                        Vector2 nick = Vector2.Lerp(d, b, .5f);
                        grandRise.Bar(Vector2.Lerp(d, c, .33f), nick, 1.6f, Chip, bruise * alpha);
                        grandRise.Bar(nick, Vector2.Lerp(a, b, .63f), 1.1f, Rim, bruise * alpha);
                    }
                }
            }
        }

        grandGround.Publish();
        grandRise.Publish();
    }

    /// <summary>把弧面的地图位置和可见高度转为巨相画布像素。</summary>
    /// <param name="angle">脚前弧上的角度。</param>
    /// <param name="radius">从脚点到陶面的距离。</param>
    /// <param name="height">陶面相对脚点的高度。</param>
    private Vector2 GrandPoint(float angle, float radius, float height) => new(
        GrandCanvasSize * .5f + Mathf.Sin(angle) * radius * GrandDensity,
        GrandCanvasSize * .5f + (.62f * Mathf.Cos(angle) * radius - foot.z - height) * GrandDensity);
}
