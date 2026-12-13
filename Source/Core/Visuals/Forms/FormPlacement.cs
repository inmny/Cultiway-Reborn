using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>把部件自己的安装点对齐到父件插口。面、观察标记和战斗出口都使用相同的局部变换。</summary>
internal readonly struct FormPlacement(Vector3 anchor, Vector3 origin, Vector3 scale, Vector3 angles)
{
    /// <summary>从部件原模型到整体坐标。</summary>
    internal Vector3 Point(Vector3 local) => FormMath.RotateEuler(Vector3.Scale(local - anchor, scale), angles) + origin;

    /// <summary>非等比缩放时，表面法线按逆缩放调整。</summary>
    internal Vector3 Normal(Vector3 normal)
    {
        var n = new Vector3(Mathf.Abs(scale.x) > 1e-8f ? normal.x / scale.x : normal.x,
            Mathf.Abs(scale.y) > 1e-8f ? normal.y / scale.y : normal.y,
            Mathf.Abs(scale.z) > 1e-8f ? normal.z / scale.z : normal.z);
        var value = FormMath.RotateEuler(n, angles);
        return value.sqrMagnitude <= 1e-8f ? Vector3.forward : value.normalized;
    }

    /// <summary>把一片局部面安装到指定槽位。部件可来自预制模型、参数曲面或另一件物品。</summary>
    internal FormFace Apply(in FormLocalFace face, string slot, int order)
    {
        Vector3[] points = new Vector3[face.Points.Length];
        Vector3[] normals = new Vector3[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = Point(face.Points[i]);
            normals[i] = Normal(face.Normals.Length == points.Length ? face.Normals[i] : FormMath.FaceNormal(face.Points));
        }
        return new FormFace(points, normals, slot, face.Material, face.Surface, $"{slot}/{face.ObjectName}", order);
    }
}
