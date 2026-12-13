using Cultiway.Core.Visuals.Forms;
using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Libraries;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.PixelFx;
using Cultiway.Utils;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>在本场的像素画层里投影法相与浮器。图案和发射点共用同一份姿态。</summary>
internal sealed class LocalSpellModels
{
    internal readonly List<PixelDraw> Draws = new();
    internal Sprite Actor;
    private PixelImage body;
    private Vector2 outlet;
    private ArtifactBodyProfile profile;
    private bool enlarged;

    internal void Begin() => Draws.Clear();

    internal void Figure(Vector3 centre, float height, bool right, string tint, float opacity)
    {
        if (Actor == null) return;
        var art = PixelFxMeshView.SpriteImage(Actor);
        ColorUtility.TryParseHtmlString(tint, out Color color);
        float width = height * art.Width / art.Height;
        Add(art, centre, Vector3.right * (right ? -width : width), Vector3.forward * height, color, opacity);
    }

    /// <summary>入场时把原物品投影成局部画稿。重播复用像素和出手点，场内没有操作原物品的入口。</summary>
    internal void Snapshot(Actor performer)
    {
        var item = SpellSourceRuntime.FindItem(performer);
        if (item.IsNull || !ArtifactAppearanceRenderer.TryGetMesh(item, out var mesh)) return;
        var appearance = item.GetComponent<ArtifactAppearance>();
        Project(mesh, appearance, ArtifactAppearanceCatalogLoader.Current);
    }

    /// <summary>无装备的标准场用目录里的剑模。</summary>
    private void LoadStandardBody()
    {
        var library = ArtifactAppearanceCatalogLoader.Current;
        var template = library.Templates["sword_celestial_vertical"];
        var appearance = ArtifactComposer.ComposeAppearance(template, Array.Empty<ArtifactAtomSelection>(), "duel");
        Project(ArtifactAppearanceGeometry.Build(appearance, template, library), appearance, library);
    }

    internal bool Load(ArtifactAppearance appearance, ArtifactBodyAnchorRef anchor)
    {
        if (!ArtifactAppearanceRenderer.TryGetMesh(appearance, out var mesh)) return false;
        Project(mesh, appearance, ArtifactAppearanceCatalogLoader.Current, anchor);
        return true;
    }

    internal Vector3 Place(Vector3 centre, float height, float angle, float opacity, bool draw = true)
    {
        var rotation = Quaternion.Euler(0, 0, angle);
        Vector3 right = Axis(rotation * Vector3.right) * height;
        Vector3 up = Axis(rotation * Vector3.up) * height;
        if (draw) Add(body, centre, right, up, Color.white, opacity);
        return centre + right * outlet.x + up * outlet.y;
        static Vector3 Axis(Vector2 line) => new(line.x, 0f, line.y);
    }

    private void Project(ArtifactAppearanceMesh mesh, ArtifactAppearance appearance, ArtifactAppearanceCatalog library,
        ArtifactBodyAnchorRef? anchor = null)
    {
        const int size = 72;
        var template = library.Templates[appearance.template_key];
        var image = ArtifactAppearanceRasterizer.Inspect(mesh, appearance, template, library, size, 0f);
        var buffer = ArtifactAppearanceRenderer.ToUnityPixels(image.Composite, size);
        var pixels = new Rgba32[buffer.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 c = buffer[i];
            pixels[i] = new Rgba32(c.r, c.g, c.b, c.a);
        }
        body = new PixelImage(size, size, pixels);
        Vector3 tip = (mesh.Max + mesh.Min) * .5f;
        if (anchor is not { } source || source.fallback == ArtifactBodyAnchorKind.ForwardTip) tip.y = mesh.Max.y;
        if (anchor is { UsesAppearanceAnchor: true } named && ArtifactAppearanceGeometry.TryResolveAnchorPoint(
                appearance, template, library, named.slot, named.anchor, out var point)) tip = point;
        var view = image.Projection;
        outlet = FormMath.RotateEuler(tip - view.Target, view.Rotation) * (view.Scale / size);
    }

    internal Vector3 Artifact(Vector3 foot, bool expanded, float age, float since, float opacity, bool draw)
    {
        if (body == null) LoadStandardBody();
        if (profile == null || enlarged != expanded) profile = ArtifactBodyDrawing.BorrowedProfile(enlarged = expanded);
        var pose = profile.Motion.Sample(age, since);
        Vector3 centre = foot + Vector3.forward * pose.Height;
        float size = Mathf.Lerp(profile.OpeningHeight, profile.HeldHeight, Mathf.Clamp01(age));
        var rotation = Quaternion.Euler(0, 0, pose.Angle.z);
        Vector3 right = Axis(rotation * Vector3.right) * size;
        Vector3 up = Axis(rotation * Vector3.up) * size;
        if (draw) Add(body, centre, right, up, Color.white, opacity);
        return centre + right * outlet.x + up * outlet.y;
        static Vector3 Axis(Vector2 line) => new(line.x, 0f, line.y);
    }

    private void Add(PixelImage image, Vector3 centre, Vector3 right, Vector3 up, Color32 color, float alpha) =>
        Draws.Add(new PixelDraw(image, PixelFxMeshView.Shared(centre), PixelFxMeshView.Shared(right),
            PixelFxMeshView.Shared(up), PixelPlacement.Billboard,
            new Rgba32(color.r, color.g, color.b, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha)))));
}
