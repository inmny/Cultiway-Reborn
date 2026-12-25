using Cultiway.Content.Crafting;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;
using Art = Cultiway.Content.Visuals.PixelFx.ArtifactAreaDrawing;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>用阵旗本身的材质给法宝共用的碎屑和卷雾上色。</summary>
    private static Art.ArtPalette Pigment(Ink ink) => new(ink.Deep, ink.Belly, ink.Ridge, ink.Flash);

    /// <summary>沿实际供能支路吸入。雾头先起，尘屑随后加速，收进阵眼后才抬起回流。</summary>
    private static void DrawInflow(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, double now, float clock)
    {
        float age = (float)(now - d.LastSupply);
        if (age < 0 || age >= 1.8f || d.SupplyPath == 0) return;
        var f = d.Field;
        var origin = f.Points[0];
        float start = SmoothStep(0, 1, Clamp01((float)(now - d.OpensAt)));
        float power = start * (1 - SmoothStep(0, 1, InverseLerp(1.29f, 1.8f, age)));
        foreach (int i in f.Ring)
        {
            if ((f.Sources & 1 << i) == 0 || (d.SupplyPath & d.Edge(i)) == 0) continue;
            var root = f.Points[d.Parents[i]];
            var foot = f.Points[i];
            DrawLane(floor, sky, foot, root, i, age, clock);
        }
        DrawIntakeCore(sky, origin, Min(f.Extent * .32f, 5.5f), power, clock);
    }

    private static void DrawLane(PixelWorldCanvas floor, PixelWorldCanvas sky, Vector2 foot, Vector2 root,
        int i, float age, float clock)
    {
        var jade = Art.Jade;
        float width = Clamp((root - foot).magnitude * .095f, .54f, 1.65f);
        for (int j = 0; j < 4; j++)
        {
            int seed = i * 107 + j * 13;
            float t = (age - j * .14f - PixelMotion.Noise(seed, 2) * .09f) * .91f;
            if (t < 0 || t >= 1.16f) continue;
            Art.IntakeLane(floor, sky, foot, root, width * (1 - .12f * j), t, clock, seed, jade, 1);
        }
    }

    private static void DrawIntakeCore(PixelWorldCanvas sky, Vector2 origin, float reach, float power, float clock)
    {
        var jade = Art.Jade;
        for (int i = 0; i < 18; i++)
        {
            float grain = PixelMotion.Noise(31, i);
            float t = Repeat(clock * .58f + i * .618f, 1);
            var dir = Radial(i * 2.4f - t * 3.5f);
            var away = (Vector3)dir;
            float size = reach * (.17f + .19f * grain);
            float fade = power * Sin(PI * t);
            Vector3 point = (Vector3)origin + away * (reach * (.22f + .86f * Pow(1 - t, 2))) +
                Vector3.forward * (t * reach * (1 + grain));
            var drift = (Vector3)Vector2.Perpendicular(-dir) + Vector3.forward * (.4f + 2 * t);
            Art.Mist(sky, point, drift, size, size * .64f, clock + i, jade, fade * 1.22f);
            Vector2 head = Pixel(point);
            var tail = Pixel(point - drift * (.25f + grain * .31f));
            sky.Bar(tail, head, 2 * fade, jade.Bright, fade);
            sky.Box(head.x, head.y, 3, 3, jade.Core, fade);
        }
    }

    /// <summary>沿真实护面分出错落的暗部、透光层和泡沫状薄沿。承压时只有当前受力一段翻亮。</summary>
    private static void DrawCurtain(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, double now, float clock)
    {
        var f = d.Field;
        float rise = SmoothStep(0, 1, Clamp01((float)(now - d.OpensAt) * 1.8f));
        float energy = Clamp01(d.Charge / Max(.01f, d.Capacity));
        foreach (int i in f.Ring)
        {
            if (f.Next[i] == 0) continue;
            float shock = d.BlockUntil == null ? 0 : Clamp01((float)(d.BlockUntil[i] - now) * 2);
            if (shock <= 0 && energy <= 0) continue;
            var a = f.Points[i];
            var b = f.Points[f.Next[i]];
            var axis = b - a;
            float height = d.Pattern.Height * rise;
            float power = rise * (.39f + .61f * energy);
            float contact = shock > 0 && d.Contact is { } hit && d.Outlet == i
                ? Clamp01(Vector2.Dot((Vector2)hit - a, axis) / Max(.01f, axis.sqrMagnitude)) : .5f;
            DrawPane(floor, sky, a, b, height, power, contact, shock, i, clock);
        }
    }

    /// <summary>按真实受力点在同一片护面上掀起波纹。</summary>
    private static void DrawPane(PixelWorldCanvas floor, PixelWorldCanvas sky, Vector2 a, Vector2 b,
        float height, float power, float contact, float shock, int i, float clock)
    {
        var ink = Art.Glass;
        var axis = b - a;
        int count = Clamp(CeilToInt(axis.magnitude * 1.5f), 12, 44);
        Vector2 prior = default, ridge = default, lip = default;
        for (int j = 0; j <= count; j++)
        {
            float t = j / (float)count;
            float grain = PixelMotion.Noise(43 * i, j);
            float phase = t * 12 + clock * 1.63f + i;
            float crest = .74f + .11f * Sin(phase) + .07f * Cos(phase * 2.25f) + .08f * grain;
            float wave = Clamp01(1 - Abs(Abs(t - contact) - .66f * (1 - shock)) * 5) * Sqrt(shock);
            var foot = Vector2.Lerp(a, b, t);
            Vector2 root = Pixel(foot);
            var top = (Vector3)foot + Vector3.forward * (height * Lerp(crest, 1, wave));
            Vector2 peak = Pixel(top);
            Vector2 mid = Vector2.Lerp(root, peak, .29f + .41f * grain);
            if (j > 0)
            {
                // 空间受力面仍是整段，常态用逐片变薄的背光交代透明度。
                floor.Poly(ink.Dark, (.27f + .29f * wave) * power, prior, root, peak, lip);
                floor.Poly(ink.Mid, (.31f + .23f * grain) * power, prior, root, mid, ridge);
                floor.Poly(ink.Bright, (.14f + .43f * wave) * power, lip, peak,
                    Vector2.Lerp(peak, mid, .28f + .6f * grain), Vector2.Lerp(lip, ridge, .33f));
                floor.Bar(lip, peak, 1.5f + grain * 2, ink.Dark, power);
                floor.Bar(lip, peak, .8f + wave, ink.Core, (.26f + .46f * grain + .28f * wave) * power);
                if (wave > 0)
                {
                    sky.Poly(ink.Bright, wave * .56f, prior, root, peak, lip);
                    sky.Bar(mid, peak, 1.2f, ink.Core, wave);
                }
                if (j % 3 == 1)
                {
                    float roll = Repeat(clock * .63f + grain * 5, 1);
                    Art.Mist(sky, top, axis, 1.45f + grain, .51f + wave, clock + j,
                        ink, power * (.36f + wave));
                    var spray = Pixel(top + Vector3.forward * (roll * (1.2f + shock)));
                    sky.Box(spray.x, spray.y, 2 + 2 * grain, 3 + wave * 4, ink.Core, power * (1 - roll));
                }
            }
            prior = root;
            lip = peak;
            ridge = mid;
        }
    }
}
