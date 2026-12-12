using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Utils;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.UI;

/// <summary>选中一件法宝期间保留一张可重复写入的图。挂点和器身使用同一次观察角。</summary>
internal sealed class ArtifactInspection : IDisposable
{
    private const int Size = 112;
    private readonly ArtifactAppearance appearance;
    internal ArtifactAppearance Appearance => appearance;
    private readonly ArtifactAppearanceMesh mesh;
    private readonly ArtifactAppearanceTemplateDef template;
    private readonly List<Vector3> anchors = new();
    private readonly ArtifactAppearanceCatalog catalog = ArtifactAppearanceCatalogLoader.Current;
    private float turn;
    private bool showAnchors;
    internal readonly Texture2D Image = new(Size, Size, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
    internal bool HasAnchors => anchors.Count != 0;

    internal static ArtifactInspection TryCreate(Entity item) =>
        ArtifactAppearanceRenderer.TryGetMesh(item, out var mesh)
            ? new ArtifactInspection(item.GetComponent<ArtifactAppearance>(), mesh) : null;

    internal static ArtifactInspection TryCreate(ArtifactAppearance appearance) =>
        ArtifactAppearanceRenderer.TryGetMesh(appearance, out var mesh) ? new ArtifactInspection(appearance, mesh) : null;

    private ArtifactInspection(ArtifactAppearance appearance, ArtifactAppearanceMesh mesh)
    {
        this.appearance = appearance;
        this.mesh = mesh;
        template = catalog.Templates[appearance.template_key];
        foreach (var placement in template.Placements)
        {
            var part = ArtifactAppearanceGeometry.FindPart(appearance, placement);
            if (part == null || catalog.Modules[placement.Module].GetVariant(part.Value.variant) is not { } variant) continue;
            foreach (var anchor in variant.Anchors)
            {
                if (anchor.Key == "origin") continue;
                if (ArtifactAppearanceGeometry.TryResolveAnchorPoint(appearance, template, catalog,
                    placement.Slot, anchor.Key, out var position) && !anchors.Contains(position))
                    anchors.Add(position);
            }
        }
        Draw();
    }

    internal void Turn(float degrees)
    {
        turn = Mathf.Repeat(turn + degrees, 360);
        Draw();
    }

    internal void ToggleAnchors()
    {
        showAnchors = !showAnchors;
        Draw();
    }

    private void Draw()
    {
        var frame = ArtifactAppearanceRasterizer.Inspect(mesh, appearance, template, catalog, Size, turn);
        var pixels = ArtifactAppearanceRenderer.ToUnityPixels(frame.Composite, Size);
        if (showAnchors)
        {
            var pose = frame.Projection;
            foreach (var anchor in anchors)
            {
                Vector3 projected = ArtifactAppearanceMath.RotateEuler(anchor - pose.Target, pose.Rotation) * pose.Scale;
                int x = Mathf.RoundToInt(projected.x + (Size - 1) * .5f);
                int y = Mathf.RoundToInt(projected.y + (Size - 1) * .5f);
                if (x < 2 || x >= Size - 2 || y < 2 || y >= Size - 2) continue;
                for (int row = -2; row <= 2; row++)
                for (int column = -2; column <= 2; column++)
                {
                    int distance = Math.Abs(row) + Math.Abs(column);
                    if (distance <= 2) pixels[(y + row) * Size + x + column] = distance == 2
                        ? new Color32(21, 35, 44, 255) : new Color32(253, 236, 140, 255);
                }
            }
        }
        Image.SetPixels32(pixels);
        Image.Apply(false, false);
    }

    public void Dispose() => UnityEngine.Object.Destroy(Image);
}
