using System.Collections.Generic;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using PixelFx;
using PixelFx.Cultiway;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>把已有能力的空间取样交给像素画法，沿用原来的挂点和实际尺寸。</summary>
internal static class PixelFxCombatDraw
{
    private static readonly Dictionary<string, string> keys = new();
    private static readonly List<PixelDraw> pixels = new();

    /// <summary>只转换当前能力追加的画面，常驻器物由各自入口追加。</summary>
    internal static void ReplaceRange(List<SpatialVisualMeshInstance> output, int first)
    {
        int end = output.Count;
        double time = World.world.getCurWorldTime();
        for (int index = first; index < end; index++)
        {
            SpatialVisualMeshInstance sample = output[index];
            if (sample.Tint.a > 0 && (sample.PixelFx || !Paint(sample, time, output))) output.Add(sample);
        }

        output.RemoveRange(first, end - first);
    }

    /// <summary>直接绘制指定用途，适合已知实际区域和尺寸运动的部件。</summary>
    internal static bool Pose(string key, Vector3 point, Vector3 forward, Vector3 size, Color32 color,
        double time, List<SpatialVisualMeshInstance> output, Vector2? anchor = null, Actor actor = null, float build = 1f)
    {
        pixels.Clear();
        var pose = new EffectPose(PixelFxMeshView.Shared(point), PixelFxMeshView.Shared(forward),
            PixelFxMeshView.Shared(size), new Rgba32(color.r, color.g, color.b, color.a), build, time, true);
        if (!PixelFxPresentation.TryPaint(key, in pose, pixels)) return false;
        int first = output.Count;
        PixelFxMeshView.Append(pixels, null, output, anchor, actor);
        return output.Count > first;
    }

    private static bool Paint(in SpatialVisualMeshInstance sample, double time, List<SpatialVisualMeshInstance> output)
    {
        string name = sample.Model.Name;
        var bounds = sample.Model.Bounds;
        Vector3 point = sample.TransformPoint(bounds.center);
        Vector3 direction = sample.Rotation * Vector3.right;
        Vector3 size = Vector3.Scale(bounds.size, sample.Scale);
        bool rod = sample.Model == SpatialVisualGeometry.Rod;
        if (rod)
        {
            Vector3 end = sample.TransformPoint(Vector3.forward);
            point = (sample.Position + end) * .5f;
            direction = end - sample.Position;
            size = new Vector3(sample.Scale.x * 2, direction.magnitude, sample.Scale.x * 2);
        }
        else if (name == "energy_sword" || name.Contains("sword"))
        {
            direction = sample.Rotation * Vector3.forward;
        }

        if (!keys.TryGetValue(name, out string key))
        {
            string family = name switch
            {
                "spatial_pressure_wave" => "ring",
                "spatial_spark" => "spark",
                "energy_orb" or "energy_vortex" or "energy_helix" => "orbit",
                "energy_cloud" => "vapor",
                "energy_stream" => "wave",
                "energy_crescent" => "blade",
                "energy_avatar" or "avatar" => "colossus",
                "energy_limb" => "palm",
                "spatial_rod" => "beam",
                _ => null
            };
            if (name.StartsWith("energy_bolt_")) family = "lightning";
            key = family == null ? OfficialEffects.ShapeFor(name) : "cultiway:shape/" + family;
            keys.Add(name, key);
        }

        if (rod) key = "cultiway:shape/beam";
        else if (key == "cultiway:shape/sword")
        {
            float length = Mathf.Max(size.x, size.y, size.z);
            float width = Mathf.Max(.1f, Mathf.Min(size.x, size.y, size.z));
            size = new Vector3(width, length, width);
        }
        else size = new Vector3(size.y, size.x, size.z);
        return Pose(key, point, direction, size, sample.Tint, time, output, sample.GroundAnchor, sample.GroundActor);
    }
}
