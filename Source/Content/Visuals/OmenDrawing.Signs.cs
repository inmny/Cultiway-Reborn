using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>一场共用一套投影。所有挂接点按父先子后的次序更新，远景仅略去小部件。</summary>
    private sealed class SignView
    {
        internal readonly PixelImage[] Images;
        internal readonly Vector2[] Centers;
        internal readonly Figure[] Plan;

        internal SignView(Figure[] plan)
        {
            Plan = plan;
            Images = new PixelImage[plan.Length];
            Centers = new Vector2[plan.Length];
        }
    }

    internal static void DrawSigns(MapSpriteEffects floor, MapSpriteEffects sky, WorldIllumination light,
        OpportunityWorld world, bool map)
    {
        if (world.Signs.Count == 0) return;
        var manager = ModClass.I.SubWorldManager;
        long focus = manager?.FocusedInstanceId ?? 0;
        double now = World.world.getCurWorldTime();
        Vector2 offset = default;
        if (focus != 0)
        {
            bool found = false;
            foreach (var space in manager.Worlds)
                if (space.InstanceId == focus)
                {
                    found = true;
                    offset = manager.WorldBounds(focus).min;
                    now = space.Clock.LocalTime;
                    break;
                }
            if (!found) return;
        }
        foreach (var sign in world.Signs)
        {
            if (sign.Source.Space != focus || sign.Source.Reason == Change.Rise &&
                BreakthroughVisualManager.Instance?.Enabled == false) continue;
            var at = offset + new Vector2(sign.Source.X, sign.Source.Y);
            float t = sign.Phase(now);
            if (t <= 0 || t >= 1 || !SpatialVisualEffects.IsRelevant(at, sign.Radius * 3, map)) continue;
            if (sign.Paint is not SignView view || view.Plan != sign.Parts)
                sign.Paint = view = new SignView(sign.Parts);
            PaintSign(floor, sky, light, sign, view, at, t, map);
        }
    }

    private static void PaintSign(MapSpriteEffects floor, MapSpriteEffects sky, WorldIllumination light,
        Sign sign, SignView view, Vector2 foot, float t, bool map)
    {
        float a = SmoothStep(0, 1, t * 7) * SmoothStep(0, 1, (1 - t) * 5);
        float r = sign.Radius;
        float overview = SmoothStep(0, 1, InverseLerp(28, 98, World.world.camera.orthographicSize));
        float span = Lerp(r, Max(21, r * 1.36f), overview);
        var hue = SignArt.Tint(view.Plan.Length > 1 && view.Plan[0].Surface == Patina.Natural ? view.Plan[1].Surface : view.Plan[0].Surface);
        var glow = Color.Lerp(hue, Color.white, .5f);
        light.Add(foot, Vector2.right, r, r * .72f, Color.white * .76f + hue * .59f, a * .83f);
        floor.Add(Shade, foot, new Vector2(r * 1.4f, r * .56f), Fade(new Color(.08f, .045f, .13f), a * .7f), Quaternion.identity);
        float wave = 1 - Pow(1 - t, 5);
        for (int j = 0; j < 5; j++)
        {
            float start = j * 1.25664f;
            Arc(floor, foot, r * wave * .85f, .43f, start, 1.14f, 8, map ? .26f : .085f, Fade(glow, a * (1 - t) * .75f));
            if (!map) Arc(floor, foot, r * wave * .81f, .43f, start + .12f, .68f, 6, .045f, Fade(Gold, a * (1 - t)));
        }
        for (int i = 0; i < view.Plan.Length; i++)
        {
            var part = view.Plan[i];
            float u = Clamp01((t - part.Lag) / (1 - part.Lag));
            float open = SmoothStep(0, 1, u * 3);
            float lift = part.Motion switch
            {
                Gesture.Descend => 1.44f - .78f * open,
                Gesture.Burst => .66f + .16f * Sin(PI * Clamp01(u * 4)),
                Gesture.Fade => .73f - .45f * u * u,
                Gesture.Rise => .28f + .47f * SmoothStep(0, 1, u * 1.72f),
                _ => .65f
            };
            if (i == 0) view.Centers[i] = foot + Vector2.up * (span * lift);
            else
            {
                var parent = view.Plan[part.Parent];
                var pivot = view.Centers[part.Parent];
                var dir = part.Mount switch
                {
                    Port.Tip or Port.Crown => Vector2.up,
                    Port.Edge => i % 2 == 0 ? Vector2.right : Vector2.left,
                    Port.Outlet => Vector2.down,
                    _ => Vector2.zero
                };
                view.Centers[i] = pivot + dir * (parent.Size * span * .29f);
                if (part.Link >= 0 && !map && u > 0)
                    Filament(sky, view.Centers[part.Link], view.Centers[i], .06f, Fade(glow, a * .45f * open));
            }
        }
        Vector2 top = view.Centers[0];
        sky.Stamp(Shade, top, span * 1.76f, Fade(hue, a * .52f));
        for (int j = 0; j < 9; j++)
        {
            float s = Sin(j * 4.913f), k = Repeat(t * (1 + j % 3) + j * .341f, 1);
            var p = Vector2.Lerp(foot, top, k) + Vector2.right * (s * span * (.06f + .39f * Sin(k * PI)));
            Filament(sky, p, p + Vector2.up * span * .11f, map ? .21f : .06f, Fade(glow, a * .59f * Sin(k * PI)));
        }
        for (int i = view.Plan.Length - 1; i >= 0; i--)
        {
            var part = view.Plan[i];
            var center = view.Centers[i];
            float u = Clamp01((t - part.Lag) / (1 - part.Lag));
            if (u <= 0 || map && i > 2) continue;
            var image = view.Images[i] ??= SignArt.Make(sign.Source, part, i == 0);
            float open = SmoothStep(0, 1, u * 3.7f), dissolve = SmoothStep(0, 1, (u - .73f) * 3.71f);
            float extent = part.Motion switch
            {
                Gesture.Open => .17f + .83f * open,
                Gesture.Gather => 1.6f - .73f * open,
                Gesture.Burst => .1f + .9f * (1 - Pow(1 - u, 11)) + .5f * dissolve,
                Gesture.Fade => 1 - .32f * u,
                _ => .8f + .2f * open
            };
            float alpha = a * SmoothStep(0, 1, u * 7) * (i == 0 ? .93f : i == 1 ? .9f : .74f);
            float pulseScale = 1 + .026f * Sin(u * PI * 4);
            float width = part.Size * span * (.32f + .68f * open) * (1 - .2f * dissolve) * pulseScale;
            if (i == 0)
            {
                if (image.Width < 40) width *= .36f;
                if (part.Motion == Gesture.Fade)
                {
                    width *= 1 - .53f * u * u;
                    alpha *= 1 - u * .7f;
                }
                var gleam = SmoothStep(0, 1, 1 - Abs(u - .31f) * 6);
                // 边光透过物体外缘，主体只在原位吞吐，不参与环境漂移。
                sky.Stamp(Shade, center, width * 1.37f, Fade(new Color(.09f, .06f, .17f), alpha * .69f));
                sky.Stamp(image, center, width * 1.045f, Fade(hue, alpha * .52f));
                sky.Stamp(image, center, width, Fade(Color.white, alpha));
                float travel = part.Motion == Gesture.Gather ? 1 - u : u;
                if (part.Motion == Gesture.Fade) travel = u * u;
                for (int side = -1; side <= 1; side += 2)
                {
                    var start = center + Vector2.right * (side * width * .39f);
                    var prev = start;
                    for (int k = 1; k <= 22; k++)
                    {
                        float v = k / 22f;
                        var end = Vector2.Lerp(start, foot, v) + new Vector2(side * span * .27f * Sin(v * PI), 0);
                        float glimmer = Max(0, 1 - Abs(v - travel) * 6);
                        Filament(sky, prev, end, (.003f + .013f * glimmer) * span, Fade(glow, alpha * (.23f + glimmer * .72f)));
                        if (glimmer > .84f) sky.Stamp(Star, end, span * .09f, Fade(Gold, alpha));
                        prev = end;
                    }
                }
                Glint(sky, center + Vector2.up * width * .29f, glow, alpha * gleam, width * .44f);
                // 只沿轮廓逸散，不改变主体坐标。
                for (int k = 0; k < 14; k++)
                {
                    float age = Repeat(u * 2 + k * .38f, 1);
                    float theta = k * 2.39996f;
                    Vector2 start = center + Orbit(theta, width * .37f, .91f);
                    Vector2 end = start + new Vector2(Cos(theta) * .17f, part.Motion == Gesture.Fade ? -.43f : .31f) * span * age;
                    sky.Stamp(Star, end, span * .034f, Fade(glow, alpha * Sin(age * PI)));
                }
                continue;
            }
            int count = map ? Min(6, part.Count) : part.Count;
            float radius = span * extent * (.45f + .09f * (i % 4));
            for (int j = 0; j < count; j++)
            {
                float x = count == 1 ? 0 : j / (count - 1f) * 2 - 1;
                float angle = j * 2 * PI / count + i * .72f;
                if (part.Motion == Gesture.Open) angle *= .65f + .35f * open;
                if (part.Motion == Gesture.Gather) angle += .45f * (1 - open);
                var delta = part.Layout switch
                {
                    Spread.Fan => new Vector2(Sin(x * 1.72f), Cos(x * 1.72f) * .83f),
                    Spread.Crown => new Vector2(x, .83f - .41f * x * x),
                    Spread.Spiral => Orbit(angle + u * 1.4f, 1 + x * .31f, .64f),
                    Spread.Branch => new Vector2((j % 2 == 0 ? -1 : 1) * (.8f - .25f * x), x * .74f),
                    Spread.Ridge => new Vector2(x * 1.28f, -.46f + .18f * Sin(j * 5.3f)),
                    _ => Orbit(angle, 1, .53f)
                };
                if (part.Motion == Gesture.Descend) delta.y += 1 - open;
                if (part.Motion == Gesture.Rise) delta.y -= .52f * (1 - open);
                if (part.Motion == Gesture.Fade) delta.y -= u * u * .57f;
                float sweep = .11f * Sin(u * 7 + j * .45f);
                float depth = Sin(u * PI * 2 + j * 2.4f);
                var p = center + delta * radius * (1 + sweep);
                if (Vector2.Distance(p, top) < span * .36f)
                    p = top + (p - top).normalized * span * .36f;
                float turn = part.Layout == Spread.Fan ? -x * 79 : part.Layout == Spread.Spiral ? angle * Rad2Deg - 90 : 0;
                float size = width * (.88f + .19f * Cos(j * 4.1f)) * Min(1, 9f / count);
                sky.Stamp(image, p, size, Fade(Color.white, alpha * (.8f + .18f * depth)), turn);
                if (!map && i == 1)
                {
                    Vector2 root = foot + new Vector2((p.x - foot.x) * .64f, span * .04f);
                    Vector2 prev = root;
                    for (int k = 1; k <= 14; k++)
                    {
                        float v = k / 14f;
                        var next = Vector2.Lerp(root, p, v) + Vector2.right * (Sin(v * PI) * span * .07f * depth);
                        Filament(sky, prev, next, span * .004f, Fade(glow, alpha * (.28f + .52f * Pow(Max(0, Cos(v * 5 - u * 16)), 5))));
                        prev = next;
                    }
                }
                if (part.Surface == Patina.Storm && j % 2 == 0)
                {
                    var from = Vector2.Lerp(top, p, .17f);
                    float pulse = Pow(Max(0, Sin(u * 37 + j * 3.11f)), 4);
                    var side = new Vector2(-delta.y, delta.x);
                    for (int b = 1; b <= 8; b++)
                    {
                        var to = Vector2.Lerp(top, p, .17f + b * .10375f) +
                            side * (b == 8 ? 0 : span * .048f * Sin(140 * b + j + Floor(u * 14)));
                        Filament(sky, from, to, .17f, Fade(Silver, pulse * alpha));
                        Filament(sky, from, to, .058f, Fade(Color.white, pulse * alpha));
                        from = to;
                    }
                }
                if (!map && (j + i) % 3 == 0) Glint(sky, p, glow, .57f * alpha, size * .48f);
            }
        }
        if (map) return;
        for (int j = 0; j < 18 + sign.Strength * 7; j++)
        {
            float step = Repeat(t * 1.7f + j * .623f, 1), angle = j * 2.4f;
            var drift = Orbit(angle, span * (.36f + .5f * step), .42f);
            var point = foot + drift + Vector2.up * (span * step * 1.05f);
            sky.Stamp(Star, point, span * (.018f + .024f * Sin(j * 7.71f) * Sin(j * 7.71f)), Fade(j % 3 == 0 ? Gold : glow, a * Sin(PI * step)));
        }
    }
}
