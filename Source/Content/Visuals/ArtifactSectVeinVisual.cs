using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals;
using PixelFx.Cultiway;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>只为实际护持成员的原件绘制建筑前的地脉。</summary>
internal static class ArtifactSectVeinVisual
{
    internal static void Append(List<SpatialVisualMeshInstance> output, Vector2 foundation, float artifactX,
        float now, float phase)
    {
        float flow = .5f + .5f * Mathf.Sin(now * 2.7f + phase);
        float depth = 1.12f + .12f * flow;
        Vector3 center = new(artifactX, foundation.y - .42f - depth * .5f, .08f);
        Color jade = new(.55f, .88f, .70f, .64f + .18f * flow);
        PixelFxCombatDraw.Pose(OfficialEffects.SectVein, center, Vector3.down, new Vector3(2f, depth, 0f),
            jade, now, output, center);
    }
}
