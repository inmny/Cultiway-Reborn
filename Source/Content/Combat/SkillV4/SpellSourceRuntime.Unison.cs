using Cultiway.Content.Combat.BasicSpells.Lightning;
using Cultiway.Content.Crafting;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using Art = Cultiway.Content.Visuals.PixelFx.ArtifactAreaDrawing;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>法术主线程逐道提交。普通落雷与合阵共用同一条主干、岔路与余闪画法。</summary>
    private static readonly Vector2[] channel = new Vector2[LightningDrawing.JointCount];

    /// <summary>多目标术式在蓄势时聚云，每次雷击沿用普通落雷的画法。</summary>
    private static void DrawUnison(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, double now, float clock)
    {
        var f = d.Field;
        float load = d.Remaining > 0 ? Clamp01((float)(now - d.BeginAt) / Max(.01f, d.Pattern.Prepare)) : 0;
        float age = d.Released > 0 ? (float)(now - d.LastRelease) : 10;
        float flash = 0;
        foreach (var echo in f.Echoes)
            if (echo.Burst) flash = Clamp01((float)((echo.End - now) / (echo.End - echo.Begin)));
        if (d.Material != Lightning || d.Pattern.Targets == 0) return;
        float rise = Max(load, Max(Clamp01(1 - age * 2), SmoothStep(0, 1, flash * 2)));
        if (rise <= 0) return;

        // 云层按实际阵域铺开，地影跟随云腹，短闪之间保留较暗的空隙。
        var eye = SkyEye(f);
        float span = f.Extent * Density * (.24f + .82f * rise);
        var cloud = Palette(Lightning);
        float pulse = Clamp01(1 - age * 6);
        for (int i = -3; i <= 3; i++)
        {
            var shadow = Pixel(f.Points[0]) + new Vector2(span * i * .23f, -span * (.31f + .09f * Sin(i * 5 + clock)));
            floor.Disc(shadow, span * .42f, span * (.46f - .06f * Abs(i)), cloud.Deep, .12f * rise);
        }
        CloudMass(sky, eye, span, 36 * rise, 21, clock * 1.9f, cloud, rise, pulse, 1 - rise, 19);
        for (int i = 0; i < 6; i++)
        {
            float t = Repeat(clock * .64f + i * .17f, 1);
            var mouth = eye + new Vector2((i - 2.5f) * span * .28f, 6 + 5 * Sin(clock * 3 + i));
            sky.Disc(mouth, span * .23f, 9, cloud.Deep, .56f * rise);
            if (t < .32f) Fork(sky, mouth, mouth + new Vector2(.26f * span, -14), rise * Sin(t * PI / .32f), i);
        }
        if (age < .25f && flash <= 0)
            LightningDrawing.DrawChannel(sky, channel, float.MaxValue, Pixel(d.AimPoint), eye, 3.2f, age, 1, d.Released, false);
    }

    /// <summary>云口与雷击一同取阵眼上方的世界位置。</summary>
    private static Vector2 SkyEye(ArrayField field) =>
        Pixel(field.Points[0]) + Vector2.down * Clamp(field.Extent * Density * .68f, 94, 205);

    /// <summary>光先收向实际落点，再分成各旗材质的翻卷和碎屑。地面另由共用的触地画法处理。</summary>
    private static void DrawBurst(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d,
        ArrayEcho echo, float t, float fade)
    {
        var f = d.Field;
        var p = Pixel(echo.Point);
        float age = t * (float)(echo.End - echo.Begin);
        float heat = 1 - SmoothStep(0, 1, Clamp01(age * 3.1f));
        bool thunder = echo.Material == Lightning;
        if (thunder)
        {
            var crown = SkyEye(f);
            for (int i = -1; i <= 1; i++)
            {
                float since = age - (i == 0 ? 0 : i < 0 ? .1f : .18f);
                if (since is < 0 or > .27f) continue;
                var origin = crown + Vector2.right * (i * f.Extent * Density * .49f);
                LightningDrawing.DrawChannel(sky, channel, float.MaxValue, p, origin, i == 0 ? 9 : 4,
                    since, 1, d.Released * 31 + i, true);
            }
        }
        foreach (int i in f.Ring)
        {
            if ((f.Sources & 1 << i) == 0) continue;
            var color = Pigment(NodeInk(d, i));
            if (thunder && heat > 0) Fork(floor, Pixel(f.Points[i]), p, heat, i);
            var along = (f.Points[i] - echo.Point).normalized;
            var across = Vector2.Perpendicular(along);
            // 扬起的雾随冲击向外翻，脚下的尘屑留给地形决定。
            for (int j = 0; j < 5; j++)
            {
                float grain = PixelMotion.Noise(i * 17, j);
                float u = Clamp01((t - grain * .14f) * 1.25f);
                float surge = 1 - Pow(1 - u, 4);
                float width = echo.Radius * (.11f + .11f * grain);
                float lift = echo.Radius * (.51f + .62f * grain) * Sin(Sqrt(u) * PI);
                Vector2 shift = (along * (.26f + grain * .51f) + across * ((j - 2) * .1f)) * (echo.Radius * surge);
                Vector3 point = (Vector3)(echo.Point + shift) + Vector3.forward * lift;
                float opacity = Sin(PI * Sqrt(u)) * fade;
                Art.Mist(sky, point, (Vector3)along + Vector3.forward * (2 - 3 * u),
                    width * 1.6f, width, age + i + j, color, opacity * 1.26f);
                Vector2 tip = Pixel(point);
                sky.Box(tip.x, tip.y, 3 + grain * 4, 4 + grain * 5, color.Core, opacity);
            }
        }
        if (heat <= 0) return;
        var ink = Palette(echo.Material);
        float size = echo.Radius * Density * heat;
        sky.Disc(p, size * .52f, size * .35f, ink.Wisp, .46f * heat);
        sky.Disc(p, size * .22f, size * .16f, ink.Flash, heat);
        Shard(sky, p, Vector2.right * size, Vector2.down * 6, ink.Flash, heat);
    }

    /// <summary>沿稳定的折点传导，白芯先退，细段稍晚熄灭。</summary>
    private static void Fork(PixelWorldCanvas canvas, Vector2 from, Vector2 to, float opacity, int seed)
    {
        var axis = to - from;
        var normal = Vector2.Perpendicular(axis.normalized);
        float span = Min(23, axis.magnitude * .19f);
        Vector2 last = from;
        for (int n = 1; n <= 15; n++)
        {
            float u = n / 15f;
            float noise = PixelMotion.Noise(seed, n);
            var p = Vector2.Lerp(from, to, u) + normal * ((noise - .5f) * span * Sin(u * PI));
            float width = (.85f + 2.3f * noise) * opacity;
            LightningDrawing.AirArc(canvas, last, p, width, width * .68f, opacity, opacity * .86f, .6f);
            last = p;
        }
    }
}
