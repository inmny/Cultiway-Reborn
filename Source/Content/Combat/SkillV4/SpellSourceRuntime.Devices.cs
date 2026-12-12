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
            if (i == 0 && !device.Mobile)
            {
                Seal(ground, pixel, 24, .76f, now, strength, ink, energy);
                continue;
            }
            if (linked && i > 0)
            {
                Vector2 parent = ArtifactCombatDrawing.Pixel(InscribedDevices.Center(device.Nodes[device.Parents[i]]));
                ground.Bar(parent, pixel, 1.6f, ink.Deep, strength);
                ground.Bar(parent, pixel, .64f, ink.Face, strength);
                var current = Vector2.Lerp(parent, pixel, Mathf.Repeat(now * .6f, 1));
                ground.Disc(current, 1.9f, 1.9f, ink.Flash, strength);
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
