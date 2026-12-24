using System;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>主图的地表接入与本次采样。内景、演武、预估直接传入各自的高度场。</summary>
internal static class CombatTerrain
{
    /// <summary>只在主线程发布。批量预测沿用各自接收的快照。</summary>
    internal static AbilityHeightField BodyTerrain { get; set; }

    /// <summary>可选环境提供实际地表；未安装时保留原版零平面。</summary>
    internal static Func<Rect, AbilityHeightField> GroundProvider;

    /// <summary>可选实际模型阻挡，与本轮共同地表在主线程一起采集。</summary>
    internal static Action<Rect, AbilityHeightField> CaptureBodyObstacles;

    /// <summary>可选模型环境把普通站立桥面纳入世界脚下；地表高度由本轮采样提供，不重复创建地形。</summary>
    internal static Func<Actor, Vector3, float, Vector3> StandingFootProvider;

    /// <summary>可选三维环境提供原版墙格实际底面和顶面。</summary>
    internal static Func<WorldTile, Vector2?> BodyWallHeights;
}
