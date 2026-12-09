using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Components;

/// <summary>剑影本轮真实姿态与来自原法宝的颜色。</summary>
public struct ArtifactSpatialProjection : IComponent
{
    /// <summary>物理刃面使用的实际位置与透明度。</summary>
    internal SpatialVisualMeshInstance Pose;
    /// <summary>实际法宝的主体颜色。</summary>
    internal Color Tint;
    /// <summary>这一拍的剑影正在真实扫掠，可以留下拖尾。</summary>
    internal bool LeavesWake;
}
