using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把剑身、真实挡点和触地刃线分到离地与地面两层。</summary>
internal sealed class HangingBladeDrawing : IDisposable
{
    internal const float RecoverFor = .36f;
    private const int Density = 16, GroundWidth = 80, GroundHeight = 40, AirWidth = 72, AirHeight = 104;
    private static readonly Vector2 FootprintOrigin = new(GroundWidth * .5f, GroundHeight * .5f);
    private static readonly Vector2 BladeOrigin = new(AirWidth * .5f, 72f);
    private const float Span = HangingBladeCast.HalfSpan * Density;
    private const float Shoulder = HangingBladeCast.BladeHeight * Density;
    private const string Outline = "#222933", Side = "#3c4c61", Steel = "#899ea9", Edge = "#d4e7e8",
        Gold = "#c89e62", White = "#fff5dc", ColdWhite = "#e7faff", Dust = "#82644f";

    private readonly PixelWorldCanvas ground, air;
    private readonly int seed;

    internal HangingBladeDrawing(Transform root, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "悬剑 · 地影与落痕", RenderSortingLayerNames.Objects_4, -104,
            GroundWidth, GroundHeight, Density);
        air = new PixelWorldCanvas(root, "悬剑 · 铁刃", RenderSortingLayerNames.EffectsTop_5, 1,
            AirWidth, AirHeight, Density);
    }

    internal void Draw(Vector3 position, Vector3 size, float facing, float time, float fallSpeed, float age,
        Vector3 contact, bool blocked)
    {
        if (age >= RecoverFor)
        {
            ground.Hide();
            air.Hide();
            return;
        }

        Vector2 centre = position;
        ground.SetWorldScale(size.x, size.y);
        ground.Place(centre, false);
        air.SetWorldScale(size.x, size.z);
        float offset = (BladeOrigin.y - AirHeight * .5f) * size.z / Density;
        air.Place(centre + Vector2.up * (position.z + offset), false);
        ground.Clear();
        air.Clear();
        if (age < 0f)
        {
            float speed = InverseLerp(2f, 19f, fallSpeed);
            Shadow(PixelMotion.EaseOut(InverseLerp(0f, HangingBladeCast.FallAt, time)), speed);
            float form = PixelMotion.EaseOut(InverseLerp(.01f, HangingBladeCast.FallAt, time));
            if (speed > 0f) DrawFallTrails(speed, facing);
            if (form > 0f) Sword(form, facing, 0f, 1f, speed, 0f);
        }
        else
        {
            Vector3 delta = contact - position;
            Vector2 touch = BladeOrigin + new Vector2(delta.x / size.x, -(delta.y + delta.z) / size.z) * Density;
            float flash = 1f - InverseLerp(.026f, blocked ? .14f : .125f, age);
            float visible = 1f - InverseLerp(blocked ? .045f : .105f, .235f, age);
            float settle = blocked
                ? 4.5f * Sin(PI * InverseLerp(0f, .14f, age))
                : -1.5f * Sin(PI * InverseLerp(0f, .155f, age));
            if (visible > 0f) Sword(1f, facing, settle, visible, 0f, flash);
            if (!blocked)
            {
                Vector2 footprint = FootprintOrigin + new Vector2(delta.x / size.x, -delta.y / size.y) * Density;
                DrawCut(footprint, touch, age, flash);
            }
            DrawFragments(touch, age, flash, blocked);
        }
        ground.Publish();
        air.Publish();
    }

    private void Shadow(float form, float speed)
    {
        float depth = HangingBladeCast.HalfWidth * Density;
        Vector2 left = FootprintOrigin - Vector2.right * Span, right = FootprintOrigin + Vector2.right * Span;
        ground.Poly(Outline, form * Lerp(.34f, .86f, speed), left, left + new Vector2(2f, -depth),
            right + new Vector2(-2f, -depth), right, right + new Vector2(-2f, depth), left + new Vector2(2f, depth));
        ground.Bar(left + Vector2.right, right - Vector2.right, .65f, Gold, form * (.35f + .47f * speed));
    }

    /// <summary>速度纹在剑身后方拉长，始终跟随真实落速。</summary>
    private void DrawFallTrails(float speed, float facing)
    {
        for (int index = 0; index < 5; index++)
        {
            float side = index % 2 == 0 ? facing : -facing;
            float pattern = PixelMotion.Noise(seed, index + 101);
            Vector2 end = BladeOrigin + new Vector2(side * (Span + 2f + index * 2.45f), -5f - 19f * pattern);
            float length = Lerp(5f, 23f + 18f * pattern, speed);
            Vector2 top = end + new Vector2(side * 3f, -length);
            air.Poly(Side, speed * .69f, top, end + Vector2.left * 1.1f, end + Vector2.right * 1.1f);
            air.Bar(Vector2.Lerp(top, end, .24f), Vector2.Lerp(top, end, .90f), .65f, Edge, speed * .85f);
        }
    }

    /// <summary>斜刃和剑尖读出下落方向，宽护手把剑柄和冷钢剑身分开。</summary>
    private void Sword(float form, float facing, float lift, float opacity, float speed, float flash)
    {
        float width = Lerp(.34f, 1f, form);
        float shade = form * opacity;
        float seam = Lerp(-1.6f, 1.45f, form);
        float guard = Span * 1.46f;
        Vector2 Point(float x, float y) => BladeOrigin + new Vector2(x * width * facing, -y - lift);

        air.Poly(Outline, shade, Point(0f, 0f), Point(Span, 5f), Point(Span * .78f, Shoulder),
            Point(-Span * .73f, Shoulder), Point(-Span * .89f, 6f));
        air.Poly(Steel, shade, Point(0f, 1.8f), Point(Span - 1.25f, 5.9f),
            Point(Span * .66f, Shoulder - 1f), Point(-Span * .59f, Shoulder - 1f), Point(-Span + 2.35f, 6.65f));
        air.Poly(Side, shade, Point(0f, 1.8f), Point(seam, 6.6f), Point(seam * .56f, Shoulder - 1f),
            Point(-Span * .59f, Shoulder - 1f), Point(-Span + 2.35f, 6.65f));
        air.Poly(Edge, shade, Point(0f, 2.15f), Point(Span - 1.2f, 5.9f), Point(Span * .66f, Shoulder - 1f),
            Point(Span * .40f, Shoulder - 1f), Point(Span - 3.25f, 7.5f));
        air.Bar(Point(.15f, 2.45f), Point(seam, 7.4f), .58f, Edge, shade);
        air.Bar(Point(seam, 7.3f), Point(seam * .56f, Shoulder - 2f), .65f, Edge, shade * .87f);
        if (speed + flash > .03f)
        {
            float glint = Lerp(Shoulder - 4f, 7f, speed);
            air.Bar(Point(2f, glint + 1f), Point(Span - 2.3f, glint - 2.5f), 1f, White, shade * Max(speed, flash));
        }

        air.Poly(Outline, shade, Point(-guard, Shoulder + 4.2f), Point(-guard + 1.2f, Shoulder - .1f),
            Point(-3.7f, Shoulder - 2.2f), Point(3.7f, Shoulder - 2.2f), Point(guard - 1.2f, Shoulder - .1f),
            Point(guard, Shoulder + 4.2f), Point(4.2f, Shoulder + 1.8f), Point(-4.2f, Shoulder + 1.8f));
        air.Bar(Point(-guard + 1.2f, Shoulder + 2.3f), Point(-3.35f, Shoulder), .85f, Gold, shade);
        air.Bar(Point(3.35f, Shoulder), Point(guard - 1.2f, Shoulder + 2.3f), .85f, Gold, shade);
        air.Bar(Point(0f, Shoulder + .7f), Point(0f, Shoulder + 11.4f), 2.65f * width, Outline, shade);
        air.Bar(Point(0f, Shoulder + 1.3f), Point(0f, Shoulder + 9.8f), 1.42f * width, "#795442", shade);
        air.Bar(Point(-2.6f, Shoulder + 11.3f), Point(2.6f, Shoulder + 11.3f), 1.2f, Outline, shade);
        air.Bar(Point(-1.9f, Shoulder + 11.4f), Point(1.9f, Shoulder + 11.4f), .65f, Gold, shade);
    }

    /// <summary>着地时暗刃压住地皮，亮线和低尘沿刃口两端向外推。</summary>
    private void DrawCut(Vector2 footprint, Vector2 touch, float age, float flash)
    {
        float fade = 1f - InverseLerp(.12f, RecoverFor, age);
        float expand = PixelMotion.EaseOut(InverseLerp(0f, .24f, age));
        float reach = Lerp(Span, Span + 5.5f, expand);
        Vector2 left = footprint - Vector2.right * reach, right = footprint + Vector2.right * reach;
        ground.Poly(Outline, fade * .91f, left, footprint + new Vector2(-Span * .44f, -2.25f),
            right, footprint + new Vector2(Span * .24f, 2.7f));
        ground.Bar(left + Vector2.right, right - Vector2.right, Lerp(1.85f, .70f, expand), Dust, fade);
        if (flash > 0f)
        {
            ground.Bar(left, right, 1.15f, Gold, flash);
            air.Bar(touch - Vector2.right * Span, touch + Vector2.right * Span, .95f, White, flash);
        }
        for (int index = 0; index < 6; index++)
        {
            float side = index % 2 == 0 ? -1f : 1f;
            float pattern = PixelMotion.Noise(seed, index + 27);
            Vector2 start = footprint + new Vector2(side * (Span * .71f + expand * (4f + 15f * pattern)),
                (pattern - .5f) * (4f + 6f * expand));
            Vector2 end = start + new Vector2(side * (2f + 4f * (1f - pattern)), .6f * side);
            ground.Bar(start, end, Lerp(1.1f, 2.2f, expand), Dust, fade * .79f);
            ground.Bar(Vector2.Lerp(start, end, .45f), end, .70f, Gold, fade * .74f);
        }
    }

    /// <summary>挡剑的冷白断屑全从半空触点飞出，地面没有刃痕。</summary>
    private void DrawFragments(Vector2 touch, float age, float flash, bool blocked)
    {
        if (blocked && flash > 0f)
        {
            float split = Lerp(3.5f, 9.3f, PixelMotion.EaseOut(InverseLerp(0f, .12f, age)));
            Vector2 left = touch + new Vector2(-split, -2.4f), right = touch + new Vector2(split, -1.5f);
            air.Poly(Side, flash * .8f, left, touch + new Vector2(0f, -5.4f), right, touch + new Vector2(0f, 2.8f));
            air.Bar(left, touch, 1.05f, ColdWhite, flash);
            air.Bar(touch, right, .91f, Edge, flash);
            air.Bar(touch + new Vector2(1.7f, -6f), touch, .85f, ColdWhite, flash);
        }
        for (int index = 0; index < 9; index++)
        {
            float pattern = PixelMotion.Noise(seed, index + 10);
            float life = Lerp(.16f, .31f, pattern);
            float progress = (age - .008f * (index % 3)) / life;
            if (progress < 0f || progress >= 1f) continue;
            float away = index % 2 == 0 ? -1f : 1f;
            float spread = PixelMotion.EaseOut(progress) * Lerp(7f, 25f, pattern);
            float lift = (4f * progress * (1f - progress) + .19f) * Lerp(3f, 15f, pattern);
            float drop = blocked ? progress * progress * (4f + 12f * pattern) : 0f;
            Vector2 start = touch + new Vector2(away * spread, -lift + drop);
            Vector2 end = start + new Vector2(away * Lerp(1.6f, 3.9f, pattern), -1.6f + 3f * progress);
            float fade = 1f - InverseLerp(.32f, 1f, progress);
            string color = blocked ? (index % 3 == 0 ? ColdWhite : Edge) : (index % 3 == 0 ? White : Gold);
            air.Bar(start, end, Lerp(1.05f, .63f, progress), color, fade);
        }
    }

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
