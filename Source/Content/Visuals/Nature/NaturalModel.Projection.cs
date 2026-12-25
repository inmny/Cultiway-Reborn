using System.Collections.Generic;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>使用与背包光栅器完全相同的面和色板，不按三角形中心代采纹理。</summary>
    internal FormProjection Projection(FormGrowth rig)
    {
        var model = new FormProjection(vertices.Count, faces.Count);
        var channels = new Dictionary<(Color32[], Pattern), int>();
        int Channel(Color32[] paint, Pattern kind)
        {
            if (!channels.TryGetValue((paint, kind), out int index))
                channels.Add((paint, kind), index = model.Add(paint, new Vector4((int)kind, 0, 0, 0)));
            return index;
        }
        model.Extra = new Vector4(Channel(Gold, Pattern.Plain), Channel(Wood, Pattern.Plain),
            form.Latest > 0 ? Channel(Jewels[form.Latest - 1], Pattern.Plain) : -1, grit);
        int cursor = 0, material = 0;
        Color32[] last = null;
        Pattern pattern = default;
        foreach (var face in faces)
        {
            if (last != face.Paint || pattern != face.Texture)
                material = Channel(last = face.Paint, pattern = face.Texture);
            Put(face.A); Put(face.B); Put(face.C);
        }
        return model;

        void Put(int id)
        {
            model.Indices[cursor++] = id;
            var v = vertices[id];
            model.Points[id] = v.Position;
            model.Normals[id] = v.Normal;
            model.Attributes[id] = new Vector4(v.Uv.x, v.Uv.y, rig.Owner(id), material);
        }
    }

    /// <summary>世界投影与静态观察共用原有的取景角度与包围球。</summary>
    internal FormLens Lens(int width, float yaw) => new(center,
        Quaternion.AngleAxis(tilt, Vector3.right) * Quaternion.AngleAxis(bearing + yaw, Vector3.up),
        (width - 3f) / (width * 2 * radius), .35f / radius, diameter: 2 * radius);
}
