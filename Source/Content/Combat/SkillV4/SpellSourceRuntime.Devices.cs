using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>由阵网逻辑提供可达位和各节点的实际来路。只在可见的阵眼上绘制完整星纹。</summary>
    internal static void DrawDevice(PixelWorldCanvas ground, Rect bounds, InscribedDevice device, float now)
    {
        var ink = Palette(device.Material);
        float energy = Mathf.Clamp01(device.Charge / Mathf.Max(.01f, device.Cost));
        for (int i = 0; i < device.Nodes.Length; i++)
        {
            Vector2 at = InscribedDevices.Center(device.Nodes[i]);
            if (!bounds.Contains(at)) continue;
            bool linked = (device.Connected & (1 << i)) != 0;
            Vector2 pixel = ArtifactCombatDrawing.Pixel(at);
            float strength = linked ? .55f + .4f * energy : .19f;
            if (device.Broken(i))
            {
                ground.Disc(pixel, 10, 5, ink.Deep, .65f);
                ground.Bar(pixel + new Vector2(-9, 3), pixel + new Vector2(-2, -2), 2, ink.Ridge, .8f);
                ground.Bar(pixel + new Vector2(3, 1), pixel + new Vector2(9, -3), 2, ink.Ridge, .8f);
                continue;
            }
            if (i == 0 && !device.Mobile)
            {
                Seal(ground, pixel, 24, .76f, now, strength, ink, energy);
                continue;
            }
            if (linked && i > 0 && device.Parents != null)
            {
                Vector2 parent = ArtifactCombatDrawing.Pixel(InscribedDevices.Center(device.Nodes[device.Parents[i]]));
                ground.Bar(parent, pixel, 1.6f, ink.Deep, strength);
                ground.Bar(parent, pixel, .64f, ink.Face, strength);
                var current = Vector2.Lerp(parent, pixel, Mathf.Repeat(now * .6f, 1));
                if (device.LastSupply > 0 && Core.Performance.SimulationTime.Now - device.LastSupply < .75)
                    ground.Disc(current, 1.9f, 1.9f, ink.Flash, strength);
                Vector2 peak = pixel + Vector2.down * 33;
                ground.Bar(pixel, peak, 1.8f, ink.Deep, .95f);
                ground.Bar(pixel, peak, .8f, ink.Ridge, .95f);
                ground.Disc(peak, 1.7f, 1.7f, ink.Flash, strength);
                for (int x = 1; x <= 17; x++)
                {
                    float wave = Mathf.Sin(now * 3 - x * .34f) * x * .14f;
                    Vector2 edge = peak + new Vector2(x, wave + 2);
                    float length = 19 - Mathf.Max(0, x - 12) * 1.65f;
                    ground.Bar(edge, edge + Vector2.up * length, 1.35f, ink.Deep, .88f);
                    ground.Bar(edge + Vector2.up, edge + Vector2.up * (length - 1), 1.1f,
                        x % 7 < 3 ? ink.Ridge : ink.Face, strength);
                    ground.Disc(edge, .85f, .85f, ink.Flash, strength);
                }
                // 所有布褶完成后再叠铜线，避免相邻的旗面盖住符纹。
                if (device.Inscription != null)
                {
                    for (int x = 0; x < 10; x++)
                    {
                        float wave = Mathf.Sin(now * 3 - (x + 4) * .34f) * (x + 4) * .14f;
                        for (int y = 0; y < 14; y++)
                        {
                            if (!device.Inscription[x, y]) continue;
                            var stroke = peak + new Vector2(x + 4, wave + y + 5);
                            ground.Bar(stroke, stroke + Vector2.up, .68f, ink.Flash, strength);
                        }
                    }
                }
            }
            ground.Disc(pixel, 10, 6, ink.Deep, .85f);
            for (int j = 0; j < 4; j++)
            {
                Vector2 a = Radial(j * Mathf.PI / 2, .65f);
                Vector2 b = Radial((j + 1) * Mathf.PI / 2, .65f);
                ground.Bar(pixel + a * 11, pixel + b * 11, 1.2f, ink.Ridge, strength);
                ground.Bar(pixel + a * 7, pixel + b * 7, .8f, ink.Face, strength);
            }
            ground.Disc(pixel, 3, 2, ink.Flash, strength);
        }
    }
}
