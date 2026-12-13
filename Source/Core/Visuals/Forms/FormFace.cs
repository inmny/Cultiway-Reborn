using System.Linq;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>安装前的原始面，持有局部顶点、材质和纹饰分区。</summary>
internal readonly struct FormLocalFace
{
    public readonly Vector3[] Points;
    public readonly Vector3[] Normals;
    public readonly string Material;
    public readonly string Surface;
    public readonly string ObjectName;

    public FormLocalFace(Vector3[] points, string material, string surface)
        : this(
            points,
            Enumerable.Repeat(FormMath.FaceNormal(points), points.Length).ToArray(),
            material,
            surface,
            "primitive")
    {
    }

    public FormLocalFace(
        Vector3[] points,
        Vector3[] normals,
        string material,
        string surface,
        string objectName)
    {
        Points = points;
        Normals = normals;
        Material = material;
        Surface = surface;
        ObjectName = objectName;
    }
}

/// <summary>已经转换到整体坐标的面，保留所在部件和绘制层级。</summary>
internal readonly struct FormFace
{
    public readonly Vector3[] Points;
    public readonly Vector3[] Normals;
    public readonly string Slot;
    public readonly string Material;
    public readonly string Surface;
    public readonly string ObjectName;
    public readonly int Order;

    public FormFace(
        Vector3[] points,
        Vector3[] normals,
        string slot,
        string material,
        string surface,
        string objectName,
        int order)
    {
        Points = points;
        Normals = normals;
        Slot = slot;
        Material = material;
        Surface = surface;
        ObjectName = objectName;
        Order = order;
    }
}
