using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.CreatureCompositions.Components;
using Cultiway.Content.CreatureCompositions.Models;
using Cultiway.Content.CreatureCompositions.Services;
using Cultiway.Content.Semantics;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.CreatureCompositions.Visuals;

public static partial class CreatureAppearanceService
{
    /// <summary>仅带可见角冠的龙帧需要区分个体。共用的身体资料不写入伤势。</summary>
    private static int AppearanceCode(Actor actor, CompiledCreaturePhenotype compiled)
    {
        int rank = 0, damage = 0;
        foreach (var entry in compiled.VisualLayers)
        {
            damage |= OrganMaterial.Damage(actor, entry.SlotId, entry.OrganId);
            if (compiled.Morph.VisualRigId == "yao.rig.dragon" && entry.LayerIds.Contains("yao.layer.horn_thunder"))
                rank = entry.Rank;
        }
        return rank > 0 ? OrganMaterial.Code(actor, rank, damage) : damage << 16;
    }

    /// <summary>沿原版龙头的实色上边缘安装自己的角冠，同时给两个分枝各自的像素归属。</summary>
    private static void OverlayCrown(int code, Color32[] body, int width, int height, Color32[] output,
        byte[] alpha, int[] owners, List<string[]> groups, int stride, int minX, int minY)
    {
        int front = width, rear = 0;
        for (int i = 0; i < body.Length; i++)
        {
            if (body[i].a < 128) continue;
            front = Mathf.Min(front, i % width);
            rear = Mathf.Max(rear, i % width);
        }
        if (front == width) return;
        int span = rear - front + 1;
        int x = front + Mathf.Min(15, span / 3), y = height - 1;
        while (y > 0 && body[y * width + x].a < 128) y--;
        int size = Mathf.Clamp(span * 2 / 3, 12, 34);
        var view = new FormObservation(size);
        var model = NaturalModel.Crown(code, true);
        var pixels = model.SamplePixels(view);
        int first = groups.Count;
        groups.Add(["yao.layer.horn_thunder/horn.left"]);
        groups.Add(["yao.layer.horn_thunder/horn.right"]);
        for (int i = 0; i < pixels.Length; i++)
        {
            if (view.Owners[i] is not (1 or 2)) continue;
            int col = x + i % size - size / 3 - minX;
            int row = y + i / size - size / 4 - minY;
            if (col < 0 || col >= stride || row < 0 || row >= output.Length / stride) continue;
            int dest = col + row * stride;
            output[dest] = pixels[i];
            alpha[dest] = pixels[i].a;
            owners[dest] = first + view.Owners[i] - 1;
        }
    }

    /// <summary>将同拍世界触点逆投影到身体局部像素，仅选择最上方仍可见的实际器官。</summary>
    internal static bool TryContact(Actor actor, Vector3 contact, out CompiledCreatureVisualLayer organ, out int side)
    {
        organ = null;
        side = 0;
        if (!actor.TryGetExtend(out var owner) || !owner.E.TryGetComponent(out CreaturePhenotype body) ||
            !body.IsValid || !CreaturePhenotypeCompiler.TryGetCompiled(body.CompiledIndex, body.Signature, out var compiled)) return false;
        var sprite = actor.calculateMainSprite();
        if (!sprite) return false;
        var colored = actor.asset.need_colored_sprite ? actor.calculateColoredSprite(sprite) : sprite;
        if (ComposeActorFrame(actor, colored, sprite) is not { } image) return false;
        var local = Quaternion.Euler(0, 0, -actor.current_rotation.z) *
            new Vector3(contact.x - actor.current_position.x, contact.z - actor.position_height, 0);
        var frame = image.Sprite;
        int x = Mathf.FloorToInt(frame.pivot.x + (actor.flip ? -local.x : local.x) * frame.pixelsPerUnit / Mathf.Max(.001f, Mathf.Abs(actor.current_scale.x)));
        int y = Mathf.FloorToInt(frame.pivot.y + local.y * frame.pixelsPerUnit / Mathf.Max(.001f, Mathf.Abs(actor.current_scale.y)));
        if (x < 0 || y < 0 || x >= frame.rect.width || y >= frame.rect.height) return false;
        var layers = image.Layers[image.Owners[y * (int)frame.rect.width + x]];
        string name = layers.LastOrDefault();
        if (string.IsNullOrEmpty(name)) return false;
        string layer = name.Split('/')[0];
        organ = compiled.VisualLayers.FirstOrDefault(source => source.LayerIds.Contains(layer));
        side = name.EndsWith(".left") ? 1 : name.EndsWith(".right") ? 2 : x < frame.pivot.x ? 1 : 2;
        return organ != null;
    }
}
