using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;
using static Cultiway.Content.Artifacts.ArtifactAppearanceRasterizer;

namespace Cultiway.Content.Artifacts;

/// <summary>按已有槽位色、材料和表面建立数值通道。原件与刀刃碰撞始终保留原装配面。</summary>
internal static class ArtifactAppearanceProjectionMesh
{
    private static readonly string[] Patterns = ["","brushed","patina","jade_cloud","crystal_facet",
        "silk_weave","stone_mottle","wood_grain","bone_grain"];

    internal static FormProjection Build(ArtifactAppearanceMesh mesh, ArtifactAppearance appearance, FormGrowth rig, int size)
    {
        int count = 0, triangles = 0;
        foreach (var f in mesh.Faces) { count += f.Points.Length; triangles += f.Points.Length - 2; }
        var result = new FormProjection(count, triangles);
        var channels = new Dictionary<(string, string, string), int>();
        var objects = new Dictionary<string, int>();
        var catalog = ArtifactAppearanceCatalogLoader.Current;
        int offset = 0, index = 0;
        for (int i = 0; i < mesh.Faces.Length; i++)
        {
            var face = mesh.Faces[i];
            var key = (face.Slot, face.Material, face.Surface);
            if (!channels.TryGetValue(key, out int channel))
            {
                var style = ResolveSurface(catalog, face.Surface);
                var thresholds = style.ShadeThresholds;
                if (thresholds?.Length != 5) thresholds = [.10f, .28f, .47f, .67f, .87f];
                int grain = System.Array.IndexOf(Patterns, style.Pattern);
                var ramp = ResolveMaterialRamp(appearance, catalog, face.Slot, face.Material);
                channel = result.Add(ramp, new Vector4(grain, Mathf.Max(.1f, style.PatternScale) * Mathf.PI * 2,
                    size < style.PatternMinSize ? 0 : style.PatternStrength, style.PixelRim ? 1 : 0),
                    new Vector4(style.Diffuse, style.SideShadow, style.Brightness, Mathf.Clamp(Mathf.RoundToInt(style.EmissionLayer * 3), 0, 3)),
                    new Vector4(style.Specular, style.SpecularPower, style.RimLight, thresholds[4]),
                    new Vector4(thresholds[0], thresholds[1], thresholds[2], thresholds[3]));
                channels.Add(key, channel);
            }
            string name = face.ObjectName ?? "mesh";
            if (!objects.TryGetValue(name, out int obj)) objects.Add(name, obj = objects.Count);
            float phase = (StableHash(name) & 65535) / 65535f * Mathf.PI * 2;
            var normal = FormMath.FaceNormal(face.Points);
            for (int j = 0; j < face.Points.Length; j++)
            {
                int k = offset + j;
                result.Points[k] = face.Points[j];
                result.Normals[k] = face.Normals.Length == face.Points.Length ? face.Normals[j] : normal;
                result.Attributes[k] = new Vector4(0, 0, rig.Owner(i), channel);
                result.Details[k] = new Vector3(phase, obj, face.Order);
                if (j < 2) continue;
                result.Indices[index++] = offset;
                result.Indices[index++] = k - 1;
                result.Indices[index++] = k;
            }
            offset += face.Points.Length;
        }
        return result;
    }
}
