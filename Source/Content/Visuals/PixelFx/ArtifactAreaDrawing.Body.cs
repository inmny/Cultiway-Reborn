using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    /// <summary>地表与雾色退去后，器身由共用姿态继续收回。</summary>
    private const float FieldTail = .28f;
    private static readonly Vector2[] apertureOutline = new Vector2[16];

    /// <summary>暗口和两段口沿贴在已打开的模型表面，留出能看到入口的暗面。</summary>
    private static void PaintAperture(PixelWorldCanvas front, Area area, float age, float opacity, float catchLight)
    {
        var profile = area.BodyProfile;
        if (profile == null || !area.Frame.Sampled || profile.Aperture <= 0f || age < .075f) return;
        Vector3 normal = area.Frame.Normal;
        Vector2 direction = new Vector2(normal.x, normal.y + normal.z).normalized;
        if (direction.sqrMagnitude < .01f) direction = Vector2.up;
        Vector2 across = Vector2.Perpendicular(direction);
        float width = area.Frame.Height * profile.Aperture;
        float depth = width * .54f;
        Vector3 center = area.Frame.Anchor;
        float strength = opacity * SmoothStep(0f, 1f, InverseLerp(.075f, .16f, age));
        for (int i = 0; i < apertureOutline.Length; i++)
        {
            float angle = i * (2f * PI / apertureOutline.Length);
            apertureOutline[i] = Pixel(center + (Vector3)(across * (Cos(angle) * width) + direction * (Sin(angle) * depth)));
        }
        front.Poly("#182529", strength * .97f, apertureOutline);
        for (int i = 0; i < apertureOutline.Length; i++)
        {
            Vector2 a = apertureOutline[i], b = apertureOutline[(i + 1) % apertureOutline.Length];
            bool raised = i < 7;
            float alpha = strength * (raised ? .73f + .24f * catchLight : .45f);
            front.Bar(a, b, (raised ? .066f : .039f) * Density, raised ? area.Palette.Core : area.Palette.Mid, alpha);
        }
    }

}
