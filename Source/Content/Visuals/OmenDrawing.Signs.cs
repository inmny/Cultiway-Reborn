using Cultiway.Core.Visuals;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.Forms;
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
        internal readonly Passage[] Timing;
        internal readonly SignAssembly Body;
        internal readonly SignTerrain Ground;

        internal SignView(Sign sign)
        {
            var plan = sign.Parts;
            Timing = Passage.Compile(plan);
            Ground = new SignTerrain(sign);
            Plan = plan;
            Images = new PixelImage[plan.Length];
            Centers = new Vector2[plan.Length];
            Images[0] = SignArt.Make(sign.Source, plan[0], true, out var owners);
            Body = new SignAssembly(Images[0], owners, sign.Source, plan[0]);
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
        SubWorldGrid grid = null;
        if (focus != 0)
        {
            bool found = false;
            foreach (var space in manager.Worlds)
                if (space.InstanceId == focus)
                {
                    found = true;
                    grid = space.Grid;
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
            if (t <= 0 || t >= 1 || !SpatialVisualEffects.IsRelevant(at, sign.Reach, map)) continue;
            if (sign.Paint is not SignView view || view.Plan != sign.Parts)
                sign.Paint = view = new SignView(sign);
            PaintSign(floor, sky, light, sign, view, at, t, grid);
        }
    }

    private static void PaintSign(MapSpriteEffects floor, MapSpriteEffects sky, WorldIllumination light,
        Sign sign, SignView view, Vector2 foot, float t, SubWorldGrid grid)
    {
        float a = SmoothStep(0, 1, t * 7) * SmoothStep(0, 1, (1 - t) * 5);
        float span = sign.Span;
        var hue = SignArt.Tint(view.Plan.Length > 1 && view.Plan[0].Surface == Patina.Natural ? view.Plan[1].Surface : view.Plan[0].Surface);
        var glow = Color.Lerp(hue, Color.white, .5f);
        for (int i = 0; i < view.Plan.Length; i++)
        {
            var part = view.Plan[i];
            var beat = view.Timing[i];
            if (i == 0)
            {
                view.Centers[i] = foot + Vector2.up * (span * beat.Height(t));
                continue;
            }
            var pivot = view.Centers[part.Parent];
            var parent = view.Plan[part.Parent];
            var axis = part.Parent == 0 ? view.Body.Mount(part.Mount, i % 2 == 0 ? 1 : -1) :
                part.Mount is Port.Tip or Port.Crown ? Vector2.up * .4f : Vector2.zero;
            float built = view.Timing[part.Parent].Grow(t);
            view.Centers[i] = pivot + axis * (parent.Size * span * built);
        }
        var top = view.Centers[0];
        int detail = FormDetail.Native(new Bounds(foot, Vector3.one * span), World.world.camera);
        float width0 = view.Plan[0].Size * span;
        var principal = view.Timing[0];
        float reveal = principal.Grow(t) * (1 - principal.Leave(t));
        GroundResponse(floor, sky, light, view, sign, grid, foot, top, t, hue, detail);
        sky.Stamp(Shade, top, width0 * 1.48f, Fade(hue, a * .42f * reveal));
        for (int i = view.Plan.Length - 1; i >= 0; i--)
        {
            var part = view.Plan[i];
            var center = view.Centers[i];
            var beat = view.Timing[i];
            float u = Clamp01((t - beat.Begin) / (beat.End - beat.Begin));
            if (u <= 0 || u >= 1) continue;
            float open = SmoothStep(0, 1, beat.Grow(t)), dissolve = beat.Leave(t);
            if (i == 0)
            {
                view.Body.Draw(sky, center, foot, width0, beat, t, glow, a * .97f, detail < 2);
                Glint(sky, center + view.Body.Crown * width0, glow,
                    a * Pow(Max(0, 1 - Abs(t - beat.Ready) * 11), 2), width0 * .34f);
                continue;
            }
            float alpha = a * open * (1 - dissolve) * (i == 1 ? .91f : .71f);
            float width = part.Size * span * (.26f + .74f * open) * (1 - .6f * dissolve);
            if (detail == 2 && width * World.world.camera.pixelHeight / (2 * World.world.camera.orthographicSize) < 1) continue;
            var image = view.Images[i] ??= SignArt.Make(sign.Source, part, false, out _);
            float extent = part.Motion switch
            {
                Gesture.Open => .13f + .87f * open,
                Gesture.Gather => 1.5f - .67f * open,
                Gesture.Burst => .1f + .9f * (1 - Pow(1 - u, 11)) + .5f * dissolve,
                Gesture.Fade => 1 - .32f * u,
                _ => .67f + .33f * open
            };
            if (part.Link >= 0 && detail < 2)
                Filament(sky, view.Centers[part.Link], center, .067f, Fade(glow, alpha * .67f));
            int count = part.Count;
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
                if (part.Motion is Gesture.Open or Gesture.Burst)
                    p = Vector2.Lerp(center, p, open);
                if (part.Motion != Gesture.Fade && part.Motion != Gesture.Burst)
                    p = Vector2.Lerp(p, foot, dissolve * dissolve);
                float turn = part.Layout == Spread.Fan ? -x * 79 : part.Layout == Spread.Spiral ? angle * Rad2Deg - 90 : 0;
                float size = width * (.88f + .19f * Cos(j * 4.1f)) * Min(1, 9f / count);
                sky.Stamp(image, p, size, Fade(Color.white, alpha * (.8f + .18f * depth)), turn);
                if (detail < 2 && i == 1 && (open < 1 || dissolve > 0))
                {
                    var source = part.Motion == Gesture.Gather ? p : foot;
                    var target = part.Motion == Gesture.Gather ? top : p;
                    var m = Vector2.Lerp(source, target, open);
                    Filament(sky, m, Vector2.Lerp(source, target, Max(0, open - .17f)), .062f, Fade(glow, alpha));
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
                if (detail < 2 && (j + i) % 3 == 0) Glint(sky, p, glow, .57f * alpha, size * .48f);
            }
        }
    }
}
