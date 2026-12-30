using System.Collections.Generic;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>把实际挂点、当前尺寸和进度交给登记的像素画法。</summary>
internal static class PixelFxCombatDraw
{
    internal const string ArtifactProjection = "cultiway:artifact/projection";
    private static readonly List<PixelDraw> pixels = new();

    internal static bool Pose(string key, Vector3 point, Vector3 forward, Vector3 size, Color32 color,
        double time, List<SpatialVisualMeshInstance> output, Vector2? anchor = null, Actor actor = null, float build = 1f)
    {
        pixels.Clear();
        var pose = new EffectPose(PixelFxMeshView.Shared(point), PixelFxMeshView.Shared(forward),
            PixelFxMeshView.Shared(size), new Rgba32(color.r, color.g, color.b, color.a), build, time, true);
        if (!PixelFxPresentation.TryPaint(key, in pose, pixels)) return false;
        PixelFxExport.Pixels(actor?.data?.id ?? 0, 0, null, key, key, pixels);
        int first = output.Count;
        PixelFxMeshView.Append(pixels, null, output, anchor, actor, key, depthOwner: actor?.data?.id);
        return output.Count > first;
    }

    /// <summary>把原器物贴图放到器影的实际位置，两个视角读取同一片像素。</summary>
    internal static void Sprite(Sprite sprite, Vector3 center, Vector3 right, Vector3 up, Color32 color,
        List<SpatialVisualMeshInstance> output, Vector2 anchor)
    {
        pixels.Clear();
        pixels.Add(new PixelDraw(PixelFxMeshView.SpriteImage(sprite), PixelFxMeshView.Shared(center),
            PixelFxMeshView.Shared(right), PixelFxMeshView.Shared(up), PixelPlacement.Oriented,
            new Rgba32(color.r, color.g, color.b, color.a), relativeHeight: true));
        PixelFxMeshView.Append(pixels, null, output, anchor, effectId: ArtifactProjection);
    }
}
