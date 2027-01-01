using System;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把剑身、真实挡点和落地冲击分到离地与地面两层。</summary>
internal sealed class HangingBladeDrawing : IDisposable
{
    internal const float RecoverFor = .36f;
    private const int Density = 16, GroundWidth = 64, GroundHeight = 64, AirWidth = 72, AirHeight = 104;
    private static readonly Vector2 FootprintOrigin = new(GroundWidth * .5f, GroundHeight * .5f);
    private static readonly Vector2 BladeOrigin = new(AirWidth * .5f, 72f);
    private const float Span = HangingBladeCast.HalfSpan * Density;
    private const string Outline = "#222933", Side = "#3c4c61", Edge = "#d4e7e8",
        Gold = "#c89e62", White = "#fff5dc", ColdWhite = "#e7faff";

    private readonly PixelWorldCanvas ground, air;
    private readonly int seed, detail;

    internal HangingBladeDrawing(Transform root, int seed, int detail)
    {
        this.seed = seed;
        this.detail = detail;
        ground = new PixelWorldCanvas(root, "悬剑 · 地影与落痕", RenderSortingLayerNames.Objects_4, -104,
            GroundWidth * detail, GroundHeight * detail, Density * detail);
        air = new PixelWorldCanvas(root, "悬剑 · 玉脊", RenderSortingLayerNames.EffectsTop_5, 1,
            AirWidth * detail, AirHeight * detail, Density * detail);
    }

    internal void Draw(Vector3 position, Vector3 size, float radius, SpellGroundFootprint? warning,
        float facing, float time, float fallSpeed, float age,
        Vector3 contact, bool blocked)
    {
        if (age >= RecoverFor)
        {
            ground.Hide();
            air.Hide();
            return;
        }

        Vector2 centre = position;
        ground.SetWorldScale(radius / HangingBladeCast.ImpactRadius);
        ground.Place(warning?.Source ?? centre, false);
        air.SetWorldScale(size.x, size.z);
        float offset = (BladeOrigin.y - AirHeight * .5f) * size.z / Density;
        air.Place(centre + Vector2.up * (position.z + offset), false);
        ground.Clear();
        air.Clear();
        if (age < 0f)
        {
            float speed = InverseLerp(2f, 19f, fallSpeed);
            Shadow(PixelMotion.EaseOut(InverseLerp(0f, HangingBladeCast.FallAt, time)), speed, warning.Value);
            float form = PixelMotion.EaseOut(InverseLerp(.01f, HangingBladeCast.FallAt, time));
            if (speed > 0f) DrawFallTrails(speed, facing);
            if (form > 0f) Sword(form, facing, 0f, 1f, speed, 0f, time);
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
            if (visible > 0f) Sword(1f, facing, settle, visible, 0f, flash, time);
            if (blocked) DrawFragments(touch * detail, age, flash);
        }
        ground.Publish();
        air.Publish();
    }

    private void Shadow(float form, float speed, in SpellGroundFootprint area)
    {
        float radius = HangingBladeCast.ImpactRadius * Density * detail;
        var origin = FootprintOrigin * detail;
        float shade = form * (.41f + .43f * speed);
        ground.Disc(origin, radius * .13f, radius * .13f, Outline, shade);
        int steps = 32 * detail;
        for (int i = 0; i < steps; i++)
        {
            if ((i + 1) % (8 * detail) == 0) continue;
            float angle = (i + .5f) * (PI * 2f / steps);
            var radial = new Vector2(Cos(angle), Sin(angle));
            var sample = area.Source + new Vector2(radial.x, -radial.y) * area.Volume.Half.x;
            if (!WorldSpellEffects.IncludesGround(area, sample)) continue;
            Vector2 tangent = Vector2.Perpendicular(radial) * (radius * PI / steps);
            Vector2 edge = origin + radial * radius;
            ground.Bar(edge - tangent, edge + tangent, 1.11f, Outline, shade);
            ground.Bar(edge - tangent, edge + tangent, .50f, Gold, shade);
            if (i % (4 * detail) != 0) continue;
            Vector2 notch = edge - radial * (radius * Lerp(.25f, .09f, speed));
            ground.Bar(notch, edge, .68f, ColdWhite, shade);
        }
    }

    /// <summary>速度纹在剑身后方拉长，始终跟随真实落速。</summary>
    private void DrawFallTrails(float speed, float facing)
    {
        for (int index = 0; index < 5; index++)
        {
            float side = index % 2 == 0 ? facing : -facing;
            float pattern = PixelMotion.Noise(seed, index + 101);
            Vector2 end = (BladeOrigin + new Vector2(side * (Span + 2f + index * 2.45f), -5f - 19f * pattern)) * detail;
            float length = Lerp(5f, 23f + 18f * pattern, speed);
            Vector2 top = end + new Vector2(side * 3f, -length) * detail;
            air.Poly(Side, speed * .69f, top, end + Vector2.left * 1.1f, end + Vector2.right * 1.1f);
            air.Bar(Vector2.Lerp(top, end, .24f), Vector2.Lerp(top, end, .90f), .65f, Edge, speed * .85f);
        }
    }

    /// <summary>剑尖固定在真实触点。两侧薄光标明刃气的扫掠宽度，放大时仍沿用同一把剑。</summary>
    private void Sword(float form, float facing, float lift, float opacity, float speed, float flash, float time)
    {
        float width = Lerp(.32f, 1f, form);
        float shade = form * opacity;
        float shine = Max(speed, flash);
        Vector2 P(float x, float y) => (BladeOrigin + new Vector2(x * width * facing, -y - lift)) * detail;
        const string ink = "#10243f", blue = "#16558a", jade = "#33dedd", brass = "#a55c2c";
        float sway = Sin(time * 6f + seed % 17) * 3f;
        Vector2 knot = P(0, 44), bend = P(4 + sway, 47 + speed * 3), tail = P(9 + sway, 43 + speed * 11);
        air.Bar(knot, bend, .93f * detail, brass, shade);
        air.Poly("#b82f36", shade, bend, tail, tail + new Vector2(-1, 4) * detail, P(4 + sway, 45 + speed * 3));
        air.Bar(bend, tail, .65f * detail, "#ff8961", shade);
        for (int side = -1; side <= 1; side += 2)
        {
            air.Poly("#38ceff", (.23f + .3f * shine) * shade, P(0, 0), P(side * Span, 13),
                P(side * 5, 32), P(0, 36));
            air.Poly(jade, .69f * shade, P(0, 0), P(side * 6.7f, 17), P(side * 4, 28));
        }
        air.Poly(ink, shade, P(0, 0), P(-3.2f, 10), P(-4.4f, 31), P(4.4f, 31), P(3.2f, 10));
        air.Poly(ColdWhite, shade, P(0, 1), P(-2.6f, 11), P(-3.45f, 31), P(3.45f, 31), P(2.6f, 11));
        air.Poly(blue, shade, P(0, 4), P(-2.25f, 13), P(-2.6f, 31), P(0, 31));
        air.Poly("#71d6fa", shade, P(0, 4), P(1.7f, 13), P(2.45f, 31), P(0, 31));
        air.Poly(ink, shade, P(0, 12), P(-1.2f, 27), P(0, 30), P(1.2f, 27));
        air.Bar(P(0, 19), P(0, 26), .53f * detail, jade, shade);
        if (detail > 1)
        {
            for (int i = 0; i < 3; i++)
            {
                float y = 14f + 4f * i;
                air.Bar(P(-1.45f, y + 2), P(0, y), .72f, ColdWhite, shade);
                air.Bar(P(0, y), P(1.45f, y + 2), .72f, ColdWhite, shade);
            }
        }
        float glint = Lerp(29f, 5f, Max(speed, 1f - form));
        air.Bar(P(-2, glint - 2), P(2, glint + 1), 1.2f * detail, White, shade * Max(.4f, shine));
        air.Bar(P(0, 32), P(0, 44), 2.2f * width * detail, ink, shade);
        air.Bar(P(0, 33), P(0, 42), 1.2f * width * detail, blue, shade);
        for (int i = 35; i < 42; i += 3) air.Bar(P(-1.15f, i), P(1.15f, i + 1), .6f * detail, Gold, shade);
        air.Bar(P(-2, 43), P(2, 43), 1.25f * detail, brass, shade);
        air.Bar(P(-2, 44), P(2, 44), .68f * detail, White, shade);
        for (int side = -1; side <= 1; side += 2)
        {
            // 两侧坠绳先垂，随后被剑身加速扬起。
            var start=P(side*8,33);
            var end=P(side*(11+1.92f*Sin(time*6+side)),12+speed*28);
            Brushwork.Tendril(air,start,end,1.37f*detail,3.8f*detail,time*9+side,Pigment.Flame,shade);
            air.Picture(ArtTiles.BrassJoint,end,new Vector2(5,7)*detail,side*.29f,shade);
            air.Poly(ink, shade, P(0, 33), P(side * 6, 34), P(side * 11, 37), P(side * 9, 31),
                P(side * 4, 29), P(0, 26));
            air.Poly(brass, shade, P(0, 32), P(side * 9.5f, 35), P(side * 8, 31.5f), P(0, 28));
            air.Bar(P(side * 2, 31), P(side * 9, 34), .85f * detail, "#ffdf83", shade);
            air.Bar(P(side * 2, 30), P(side * 5, 27), .68f * detail, Gold, shade);
        }
        air.Poly(Gold, shade, P(0, 26), P(-3.6f, 31), P(0, 35), P(3.6f, 31));
        air.Poly(ink, shade, P(0, 27), P(-2.6f, 31), P(0, 34), P(2.6f, 31));
        air.Bar(P(0, 30), P(0, 32), 1.17f * detail, jade, shade);
        air.Bar(P(-1, 32), P(1, 32), .55f * detail, White, shade);
    }

    /// <summary>挡剑的冷白断屑全从半空触点飞出，地面没有刃痕。</summary>
    private void DrawFragments(Vector2 touch, float age, float flash)
    {
        if (flash > 0f)
        {
            float split = Lerp(3.5f, 9.3f, PixelMotion.EaseOut(InverseLerp(0f, .12f, age)));
            Vector2 left = touch + new Vector2(-split, -2.4f) * detail, right = touch + new Vector2(split, -1.5f) * detail;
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
            float drop = progress * progress * (4f + 12f * pattern);
            Vector2 start = touch + new Vector2(away * spread, -lift + drop) * detail;
            Vector2 end = start + new Vector2(away * Lerp(1.6f, 3.9f, pattern), -1.6f + 3f * progress);
            float fade = 1f - InverseLerp(.32f, 1f, progress);
            string color = index % 3 == 0 ? ColdWhite : Edge;
            air.Bar(start, end, Lerp(1.05f, .63f, progress), color, fade);
        }
    }

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
