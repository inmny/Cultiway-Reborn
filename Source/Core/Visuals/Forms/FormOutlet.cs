using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>同一挂点在世界和原版画面里的位置。显示抬升和放大只影响画面。</summary>
internal readonly struct FormOutlet(Vector3 world, Vector3 visible, Vector3 normal)
{
    /// <summary>原始作用位置。</summary>
    internal readonly Vector3 World = world;
    /// <summary>投影前已经考虑器身姿态的位置。</summary>
    internal readonly Vector3 Visible = visible;
    /// <summary>从安装面指向出口的显示方向。</summary>
    internal readonly Vector3 Normal = normal;

    /// <summary>从真实根部与尖端求出画面上的射出方向。</summary>
    internal static FormOutlet Project(in SpatialVisualMeshInstance pose, Vector3 tip, Vector3? root, Vector3 forward)
    {
        var point = pose.ProjectNative(tip);
        if (root.HasValue && (root.Value - tip).sqrMagnitude > .0001f)
            forward = (point - pose.ProjectNative(root.Value)).normalized;
        return new FormOutlet(tip, point, forward);
    }
}
