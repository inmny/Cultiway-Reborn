using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    private const int FlowPoints = 9;
    private static readonly Vector3[] flow = new Vector3[FlowPoints];
    private static readonly Vector2[] fold = new Vector2[2 * FlowPoints];

    /// <summary>用同一条有宽度的轨迹画暗褶和偏在一侧的亮面。</summary>
    private static void FlowFold(PixelWorldCanvas canvas, float width, string color, float opacity, float side = 0f)
    {
        for (int sample = 0; sample < FlowPoints; sample++)
        {
            float at = sample / (FlowPoints - 1f);
            var drift = flow[Min(sample + 1, FlowPoints - 1)] - flow[Max(0, sample - 1)];
            Vector2 cross = Vector2.Perpendicular((Vector2)drift).normalized;
            float profile = (.075f + Pow(Sin(at * PI), .73f) * .925f) * Lerp(.54f, 1.14f, at);
            Vector3 from = flow[sample] + (Vector3)(cross * (profile * width * (side - 1f)));
            Vector3 to = flow[sample] + (Vector3)(cross * (profile * width * (side + 1f)));
            fold[sample] = Pixel(from);
            fold[fold.Length - 1 - sample] = Pixel(to);
        }
        canvas.Poly(color, opacity, fold);
    }

    /// <summary>外缘的风团先贴地绕行，接近真实器口才收细抬高。</summary>
    private static void PaintIntake(PixelWorldCanvas ground, PixelWorldCanvas air, Area area, Vector3 anchor,
        float age, float opacity, float beat)
    {
        float radius = area.Radius;
        var colors = area.Palette;
        float open = SmoothStep(.18f, 1f, Clamp01(age / .48f));
        var destination = Vector2.MoveTowards(area.Center, anchor, radius * .8f);
        int lanes = Clamp(CeilToInt(radius * 1.2f), 7, 14);
        for (int index = 0; index < lanes; index++)
        {
            float seed = PixelMotion.Noise((int)area.Id, index);
            float phase = Repeat(age * (.69f + seed * .22f) + (float)index / lanes, 1f);
            float strength = Sin(phase * PI) * opacity;
            float angle = (index + seed * .65f) * PI * 2f / lanes;
            for (int sample = 0; sample < FlowPoints; sample++)
            {
                float trail = sample / (FlowPoints - 1f);
                float progress = Clamp01(phase - (1f - trail) * .23f);
                float distance = open * radius * Lerp(.92f, .028f, progress);
                Vector2 start = Vector2.Lerp(area.Center, destination, progress);
                flow[sample] = start + Polar(angle + (1f - Pow(1f - progress, 1.8f)) * 1.72f, distance);
            }
            float width = Min(1.34f, radius * .16f) * Lerp(1f, .21f, phase);
            Mist(ground, flow[4], flow[7] - flow[1], width * 1.05f, width * .74f,
                age + seed * 13f, colors, strength * .84f);
            FlowFold(ground, width * .72f, colors.Dark, strength * .37f);
            FlowFold(ground, width * .69f, colors.Mid, strength * .59f, .27f);
            FlowFold(ground, width * .31f, colors.Bright, strength * (.57f + beat * .42f), .50f);
            Spark(ground, flow[5] + Vector3.right * (width * .4f), .10f + .11f * seed, colors.Core, strength * .78f);
        }
        float lift = Clamp(anchor.z, .40f, 2.4f);
        for (int arm = 0; arm < 3; arm++)
        {
            float angle = age * 5.5f + arm * PI * (2f / 3f);
            for (int sample = 0; sample < FlowPoints; sample++)
            {
                float up = sample / (FlowPoints - 1f);
                flow[sample] = (Vector3)destination + (Vector3)Polar(angle + up * 1.97f, (1f - up) * .87f);
                flow[sample].z = lift * up;
            }
            FlowFold(air, .32f, colors.Dark, opacity * .85f);
            FlowFold(air, .19f, colors.Bright, opacity * (.57f + beat * .39f), .32f);
        }
        Spark(air, anchor, .22f + .16f * beat, colors.Core, opacity * (.52f + beat * .44f));
    }

    /// <summary>用炎柱已有的逐像素火体画矮炉火，火心和回落的炭块各有自己的时点。</summary>
    private static void PaintFurnace(PixelWorldCanvas ground, PixelWorldCanvas air, Area area, Vector3 anchor,
        float age, float opacity, float beat)
    {
        float radius = area.Radius;
        float open = SmoothStep(.15f, 1f, Clamp01(age / .39f));
        int beds = Clamp(CeilToInt(radius * 1.35f), 7, 20);
        for (int index = 0; index < beds; index++)
        {
            float seed = PixelMotion.Noise((int)area.Id, index);
            Vector2 foot = area.Center + Polar(index * 2.399963f, radius * .84f * Sqrt((index + .4f) / beds) * open);
            float scale = Min(1.4f, radius * .29f) * Lerp(.54f, 1.14f, seed);
            float lift = .4f + .6f * Pow(.5f + .5f * Sin(age * 5.8f + seed * 23f), 1.7f);
            float heat = lift * (.59f + beat * .41f);
            float grow = SmoothStep(0f, 1f, Clamp01((age - index * .008f) / .28f)) * opacity;
            float coal = scale * (.72f + .25f * heat);
            Spark(ground, foot, coal, "#432420", grow * .76f);
            Spark(ground, (Vector3)foot + Vector3.left * (coal * .16f), coal * .71f, "#893e28", grow * .83f);
            for (int ember = 0; ember < 5; ember++)
            {
                float grain = PixelMotion.Noise(index * 173, ember);
                Vector2 spot = foot + Polar(ember * 2.4f + seed, coal * (.24f + grain * .53f));
                Spark(ground, spot, .059f + grain * .095f, ember % 2 == 0 ? Fire.Bright : Fire.Mid,
                    grow * (.35f + grain * .53f) * lift);
            }
            for (int tongue = 0; tongue < 3; tongue++)
            {
                Vector3 root = foot + Polar(seed * 5f + tongue * 2.4f, .37f * scale);
                float crown = scale * (.68f + .72f * heat) * Lerp(.56f, 1.15f, (tongue + 1) / 3f);
                Flame(air, root, scale * (.22f + .055f * tongue) * grow, crown * grow,
                    Sin(age * 3.7f + seed * 8f + tongue) * scale * .44f, age + seed, heat);
            }
            float rising = Repeat(age * .67f + seed, 1f);
            Vector3 mote = foot + Polar(seed * PI * 2f, rising * .88f);
            mote.z = scale * (.64f + rising * 1.68f);
            if (index % 3 == 0)
                Mist(air, mote, new Vector3(.42f, 0f, .80f), scale * .91f, scale * .56f,
                    age + seed * 11f, Ash, grow * (.36f + rising * .14f));
            Spark(air, mote, .061f + seed * .076f, Fire.Core, grow * (1f - rising));
        }
        Flame(air, anchor, .63f * open * opacity, (1.05f + 1.25f * beat) * open * opacity,
            Sin(age * 5f) * .51f, age, .57f + beat * .43f);
    }

    /// <summary>让贴地与离地的云都复用触地扬尘的翻卷层次。</summary>
    private static void Mist(PixelWorldCanvas canvas, Vector3 center, Vector3 direction, float length,
        float width, float age, ArtPalette palette, float opacity)
    {
        if (opacity < .015f || length < .055f || width < .055f) return;
        Vector2 point = Pixel(center);
        Vector2 axis = (Pixel(center + direction) - point).normalized;
        if (axis.sqrMagnitude < .01f) axis = Vector2.right;
        Vector2 along = axis * (Density * length);
        Vector2 across = Vector2.Perpendicular(axis) * (Density * width);
        float curl = .5f + .5f * Sin(age * 3.7f);
        PixelMistFold.Draw(canvas, point, along, across, along * .24f, palette.Dark, palette.Mid,
            palette.Bright, opacity, curl);
        PixelMistFold.Draw(canvas, point - along * .37f + across * .50f, along * .53f, across * -.74f,
            along * .12f, palette.Dark, palette.Bright, palette.Core, opacity * .60f, 1f - curl);
    }

    private static void Flame(PixelWorldCanvas canvas, Vector3 root, float halfWidth, float height,
        float lean, float age, float heat)
    {
        if (height < .11f || halfWidth < .05f) return;
        Vector2 point = Pixel(root);
        float reach = (halfWidth * 2.1f + Abs(lean)) * Density + 2f;
        float pixels = height * Density;
        canvas.SpellInk(PixelSpellInk.PillarBody, new Rect(point.x - reach, point.y - pixels,
            reach * 2f, pixels + 1.5f), new Vector4(point.x, point.y, pixels, halfWidth * Density),
            new Vector4(lean * Density, .5f - heat * .4f, heat * .53f, age));
    }
}
