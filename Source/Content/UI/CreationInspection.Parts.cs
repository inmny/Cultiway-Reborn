using System.Collections.Generic;
using System.IO;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Visuals.Forms;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.UI;

internal sealed partial class CreationInspection
{
    /// <summary>只保留能改变成图的颜色和笔路，物品批号不参与缓存。</summary>
    private readonly struct Finish(Color32[] ramp, int signature)
    {
        internal readonly Color32[] Ramp = ramp;
        internal readonly int Signature = signature;
        internal bool[,] Ink => Signature == 0 ? null : TalismanVfxManager.Strokes(Signature);
        internal bool Plain => Ramp == null && Signature == 0;
    }

    private static readonly Dictionary<(Shape, int), FormAtlas> layers = new();
    private static readonly Dictionary<(Shape, int, Finish, int, float), Sprite> decorated = new();
    private readonly FormAtlas layer;
    private readonly int colorPart;
    private readonly Finish finish;
    private readonly Color32[] original;

    /// <summary>机架取实际承载部件。工作类型只决定肩部工具。</summary>
    private static Finish FrameMaterial(in InscribedDevice device) => device.Parts is { Length: > 0 }
        ? new Finish(NaturalModel.MaterialRamp(device.Parts[0]), 0) : default;

    /// <summary>实际加工物取原料色阶，混合成品取投入份额最大的有色原料。</summary>
    private static Finish Surface(Entity item, Shape shape)
    {
        if (item.TryGetComponent(out InscribedDevice device) && device.Mobile) return FrameMaterial(device);
        item.TryGetComponent(out MaterialLot material);
        if (item.TryGetComponent(out CraftIngredients input) && input.Inputs != null)
            foreach (var lot in input.Inputs)
                if (lot.NaturalCode != 0 && lot.Units > material.Units) material = lot;

        int signature = 0;
        if (shape == Shape.Seal && item.TryGetComponent(out Talisman seal) && !seal.SkillContainer.IsNull &&
            seal.SkillContainer.TryGetComponent(out SkillContainer spell))
            signature = TalismanVfxManager.Signature(spell.SkillEntityAssetID);
        if (shape == Shape.Horn && material.Supports(MaterialStructure.ThunderVein))
            return Horn(material.Rank);
        return new Finish(NaturalModel.MaterialRamp(material), signature);
    }

    /// <summary>已表达的雷角与其完整掉落物取同一阶的角质色。</summary>
    private static Finish Horn(int rank) => new(NaturalModel.HornRamp(rank), 0);

    internal static CreationInspection OpenDragon(int rank, out Sprite icon)
    {
        var shape = rank > 0 ? Shape.Dragon : Shape.Drake;
        var tint = rank > 0 ? Horn(rank) : default;
        icon = Decorate(GetIcon(shape), shape, 0, tint);
        return OpenParts(shape, 0, tint);
    }

    /// <summary>纹样归属跟随基础形状。旗面和不同工具各自有独立的遮挡。</summary>
    private static FormAtlas Parts(Shape shape, int style)
    {
        if (shape is not (Shape.Seal or Shape.Worker)) style = 0;
        var key = (shape, style);
        if (layers.TryGetValue(key, out var atlas)) return atlas;
        var path = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "CreationModels", "Parts",
            shape.ToString().ToLowerInvariant() + style + ".gz");
        atlas = File.Exists(path) ? new FormAtlas(path) : null;
        layers[key] = atlas;
        return atlas;
    }

    /// <summary>上传合成图，底图仅在当前页面持有，点选时不会叠加上一次的高亮。</summary>
    private void ApplyFinish()
    {
        var pixels = (Color32[])original.Clone();
        layer.Paint(pixels, finish.Ramp, finish.Ink, camera.Selected, colorPart: colorPart);
        sheet.SetPixels32(pixels);
        sheet.Apply(false, false);
    }

    private static Sprite Decorate(Sprite basis, Shape shape, int style, Finish tint, int small = 0)
    {
        if (tint.Plain || !basis) return basis;
        var key = (shape, style, tint, small, basis.pixelsPerUnit);
        if (decorated.TryGetValue(key, out var sprite)) return sprite;
        if (Parts(shape, style) is not { } parts) return basis;
        var rect = basis.rect;
        var image = NaturalPictures.Texture(32);
        var data = basis.texture.GetPixels((int)rect.x, (int)rect.y, 32, 32);
        var pixels = System.Array.ConvertAll(data, color => (Color32)color);
        parts.Paint(pixels, tint.Ramp, tint.Ink, small: small, colorPart: shape == Shape.Dragon ? 4 : 2);
        image.SetPixels32(pixels);
        image.Apply(false, true);
        sprite = Sprite.Create(image, new Rect(0, 0, 32, 32), basis.pivot / 32, basis.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        decorated.Add(key, sprite);
        return sprite;
    }
}
