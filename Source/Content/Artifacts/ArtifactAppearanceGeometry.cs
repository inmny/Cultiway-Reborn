using Cultiway.Core.Visuals.Forms;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.Skills;
using Cultiway.Utils;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>一个 ArtifactAppearance Instance 完整组合后的确定性模型。</summary>
internal sealed class ArtifactAppearanceMesh : FormAssembly
{
    private AbilityMeshSurface blade;

    internal AbilityMeshSurface Blade => blade ??= new AbilityMeshSurface(
        Faces.Where(face => face.Slot == "blade").Select(face => face.Points));

    public ArtifactAppearanceMesh(FormFace[] faces) : base(faces) { }
}

/// <summary>将模板放置、Instance variant 与模型源统一解析为世界逻辑方向下的模型。</summary>
internal static class ArtifactAppearanceGeometry
{
    internal static ArtifactAppearanceMesh Build(
        ArtifactAppearance appearance,
        ArtifactAppearanceTemplateDef template,
        ArtifactAppearanceCatalog catalog)
    {
        List<FormFace> faces = new();
        ArtifactAppearancePlacementDef[] placements = template.Placements
            .OrderBy(placement => placement.Z)
            .ToArray();
        for (int placementIndex = 0; placementIndex < placements.Length; placementIndex++)
        {
            ArtifactAppearancePlacementDef placement = placements[placementIndex];
            ArtifactAppearancePart? part = FindPart(appearance, placement);
            if (!part.HasValue) continue;
            ArtifactAppearanceVariantDef variant = catalog.Modules[placement.Module]
                .GetVariant(part.Value.variant);
            if (variant == null) continue;

            Vector3 anchor = FormMath.Vec3(
                variant.GetAnchor(placement.Anchor).Position,
                Vector3.zero);
            if (!TryGetOrigin(appearance, catalog, placement, out var position)) continue;
            Vector3 rotation = FormMath.Vec3(placement.Rotation, Vector3.zero);
            Vector3 scale = FormMath.Vec3(placement.Scale, Vector3.one);
            var mount = new FormPlacement(anchor, position, scale, rotation);
            foreach (var localFace in ReadMountedFaces(variant, part.Value.natural_code))
                faces.Add(mount.Apply(localFace, part.Value.slot, placement.Z));
        }
        return faces.Count == 0 ? null : new ArtifactAppearanceMesh(faces.ToArray());
    }

    internal static bool TryResolveAnchorPoint(
        ArtifactAppearance appearance,
        ArtifactAppearanceTemplateDef template,
        ArtifactAppearanceCatalog catalog,
        string slotKey,
        string anchorKey,
        out Vector3 point)
    {
        point = default;
        if (template.AnchorBindings.Count > 0 &&
            template.AnchorBindings.TryGetValue($"{slotKey}.{anchorKey}", out var binding))
        {
            slotKey = binding.Slot;
            anchorKey = binding.Anchor;
        }

        ArtifactAppearancePlacementDef placement = null;
        for (int i = 0; i < template.Placements.Length; i++)
        {
            if (template.Placements[i].Slot != slotKey) continue;
            placement = template.Placements[i];
            break;
        }
        if (placement == null) return false;

        return TryGetAnchor(appearance, catalog, placement, anchorKey, out point);
    }

    private static bool TryGetOrigin(ArtifactAppearance appearance, ArtifactAppearanceCatalog catalog,
        ArtifactAppearancePlacementDef placement, out Vector3 position)
    {
        position = FormMath.Vec3(placement.Position, Vector3.zero);
        if (placement.AttachTo == null) return true;
        if (placement.Parent == null || !TryGetAnchor(appearance, catalog, placement.Parent,
                placement.AttachTo.Anchor, out var socket)) return false;
        position += socket;
        return true;
    }

    private static bool TryGetAnchor(ArtifactAppearance appearance, ArtifactAppearanceCatalog catalog,
        ArtifactAppearancePlacementDef placement, string anchorKey, out Vector3 point)
    {
        point = default;
        ArtifactAppearancePart? part = FindPart(appearance, placement);
        if (!part.HasValue) return false;
        ArtifactAppearanceVariantDef variant = catalog.Modules[placement.Module]
            .GetVariant(part.Value.variant);
        ArtifactAppearanceAnchorDef placementAnchor = variant?.GetAnchor(placement.Anchor);
        ArtifactAppearanceAnchorDef requestedAnchor = variant?.GetAnchor(anchorKey);
        if (placementAnchor == null || requestedAnchor == null) return false;

        if (!TryGetOrigin(appearance, catalog, placement, out var origin)) return false;
        var mount = new FormPlacement(FormMath.Vec3(placementAnchor.Position, Vector3.zero), origin,
            FormMath.Vec3(placement.Scale, Vector3.one), FormMath.Vec3(placement.Rotation, Vector3.zero));
        point = mount.Point(FormMath.Vec3(requestedAnchor.Position, Vector3.zero));
        return true;
    }

    internal static ArtifactAppearancePart? FindPart(
        ArtifactAppearance appearance,
        ArtifactAppearancePlacementDef placement)
    {
        for (int i = 0; i < appearance.parts.Length; i++)
        {
            ArtifactAppearancePart part = appearance.parts[i];
            if (part.slot == placement.Slot && part.module == placement.Module) return part;
        }
        for (int i = 0; i < appearance.parts.Length; i++)
        {
            if (appearance.parts[i].slot == placement.Slot) return appearance.parts[i];
        }
        return null;
    }

    /// <summary>同一插座随原部件变换，预览和战斗均保留原物的分面与伴晶。</summary>
    private static IEnumerable<FormLocalFace> ReadMountedFaces(ArtifactAppearanceVariantDef variant, int code)
    {
        foreach (var face in ReadVariantFaces(variant)) yield return face;
        var source = new NaturalForm(code);
        if (variant.Inlay is not { } mount) yield break;
        bool horn = code >> 26 == 2;
        if (!horn && (!source.Valid || !source.Ore)) yield break;
        var insert = horn ? NaturalModel.Crown(code, true) : new NaturalModel(source, NaturalView.Produce, false);
        var pivot = new Vector3(mount[0], mount[1], mount[2]);
        foreach (var face in insert.Mount(pivot, mount[3], horn ? "horn" : "crystal", "inlay")) yield return face;
    }

    private static IEnumerable<FormLocalFace> ReadVariantFaces(
        ArtifactAppearanceVariantDef variant)
    {
        if (variant.ModelData != null)
        {
            for (int i = 0; i < variant.ModelData.Faces.Length; i++)
            {
                ArtifactAppearanceModelFace face = variant.ModelData.Faces[i];
                yield return new FormLocalFace(
                    face.Points,
                    face.Normals,
                    face.Material,
                    variant.ResolveSurface(face.Material, face.Surface),
                    face.ObjectName);
            }
            yield break;
        }

        for (int partIndex = 0; partIndex < variant.Parts.Length; partIndex++)
        {
            foreach (FormLocalFace face in
                     FormPrimitives.Build(variant.Parts[partIndex]))
            {
                yield return face;
            }
        }
    }
}
