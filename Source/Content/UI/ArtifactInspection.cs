using Cultiway.Core.Visuals.Forms;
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
    private const int Size = 160;
    private readonly ArtifactAppearance appearance;
    internal ArtifactAppearance Appearance => appearance;
    private readonly ArtifactAppearanceMesh mesh;
    private readonly ArtifactAppearanceTemplateDef template;
    private readonly List<(string Slot, Vector3 Point)> anchors = new();
    private readonly Dictionary<string, int> slots = new();
    private readonly Dictionary<string, Vector3> offsets = new();
    private ArtifactAppearanceMesh separated;
    private readonly ArtifactAppearanceCatalog catalog = ArtifactAppearanceCatalogLoader.Current;
    private readonly ArtifactAppearanceRasterizer.SemanticBuffer buffer = new(Size);
    private readonly FormObservation camera = new(Size);
    internal readonly Texture2D Image = new(Size, Size, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
    /// <summary>原位、挂点、拆分依次切换。换材时沿用上一次模式。</summary>
    internal enum Mode { Whole, Anchors, Separate }
    internal Mode Current { get; private set; }
    internal string NextLabel => Current switch
    {
        Mode.Whole => "Anchors",
        Mode.Anchors => "Separate",
        _ => "Assemble"
    };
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
            slots[part.Value.slot] = slots.Count + 1;
            foreach (var anchor in variant.Anchors)
            {
                if (anchor.Key == "origin") continue;
                if (ArtifactAppearanceGeometry.TryResolveAnchorPoint(appearance, template, catalog,
                    placement.Slot, anchor.Key, out var position) && !anchors.Contains((part.Value.slot, position)))
                    anchors.Add((part.Value.slot, position));
            }
        }
        Draw();
    }

    internal void Turn(float degrees, float elevation = 0)
    {
        camera.Turn(degrees, elevation);
        Draw();
    }

    internal void Pick(Vector2 uv)
    {
        camera.Pick(uv);
        Draw();
    }

    internal void ToggleAnchors() => SetMode(Current switch
    {
        Mode.Whole => Mode.Anchors,
        Mode.Anchors => Mode.Separate,
        _ => Mode.Whole
    });

    internal void SetMode(Mode mode)
    {
        if (mode == Current) return;
        Current = mode;
        camera.Opened = mode == Mode.Separate;
        Draw();
    }

    private void Draw()
    {
        var displayed = camera.Opened ? separated ??= new ArtifactAppearanceMesh(mesh.Separate(offsets)) : mesh;
        var frame = ArtifactAppearanceRasterizer.Inspect(displayed, appearance, template, catalog, Size,
            camera.Yaw, camera.Pitch, buffer);
        var pixels = ArtifactAppearanceRenderer.ToUnityPixels(frame.Composite, Size);
        for (int i = 0; i < buffer.Slots.Length; i++)
        {
            int target = (Size - 1 - i / Size) * Size + i % Size;
            camera.Owners[target] = buffer.Materials[i] != null && slots.TryGetValue(buffer.Slots[i], out var id) ? id : 0;
        }
        camera.Outline(pixels);
        if (Current != Mode.Whole)
        {
            var pose = frame.Projection;
            foreach (var anchor in anchors)
            {
                Vector3 shift = camera.Opened && offsets.TryGetValue(anchor.Slot, out var moved) ? moved : Vector3.zero;
                Vector3 projected = pose.Rotate(anchor.Point + shift - pose.Target) * pose.Scale;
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
