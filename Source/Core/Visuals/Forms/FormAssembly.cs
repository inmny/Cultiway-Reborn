using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>组合模型的固定几何。部件分离只作用于查看副本，原表面可继续用于实战。</summary>
internal class FormAssembly
{
    public readonly FormFace[] Faces;
    public readonly Vector3 Min;
    public readonly Vector3 Max;
    internal FormAssembly(FormFace[] faces)
    {
        Faces = faces;
        Vector3 min = faces[0].Points[0];
        Vector3 max = min;
        for (int i = 0; i < faces.Length; i++)
        {
            for (int pointIndex = 0; pointIndex < faces[i].Points.Length; pointIndex++)
            {
                min = Vector3.Min(min, faces[i].Points[pointIndex]);
                max = Vector3.Max(max, faces[i].Points[pointIndex]);
            }
        }
        Min = min;
        Max = max;
    }

    /// <summary>只在查看页构建一次分件副本，实战网格保持原始局部坐标。</summary>
    internal FormFace[] Separate(Dictionary<string, Vector3> offsets)
    {
        var middle = (Min + Max) * .5f;
        float span = (Max - Min).magnitude;
        foreach (var group in Faces.GroupBy(face => face.Slot))
        {
            var bounds = new Bounds(group.First().Points[0], Vector3.zero);
            foreach (var face in group)
            foreach (var point in face.Points) bounds.Encapsulate(point);
            var direction = (bounds.center - middle).normalized;
            offsets[group.Key] = (bounds.center - middle) * .32f + direction * (.06f * span);
        }
        return Faces.Select(face => new FormFace(
            face.Points.Select(point => point + offsets[face.Slot]).ToArray(), face.Normals,
            face.Slot, face.Material, face.Surface, face.ObjectName, face.Order)).ToArray();
    }
}
