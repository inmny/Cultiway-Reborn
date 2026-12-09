using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.Forms;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>一次扇面释放的器口姿态、实际可到达的落区和共同结算时点。</summary>
internal sealed class ArtifactAreaSector
{
    internal const float Strike = .10f;
    internal const float SwingScale = 1.38f;
    internal readonly Vector3 Mouth;
    internal readonly Vector2 Direction;
    internal readonly float Radius, Angle;
    internal readonly GroundCoverageV4.Field Coverage;
    internal readonly ArtifactSectorDrawing Drawing;
    private bool released;
    private Mesh spatialView;

    private ArtifactAreaSector(Entity item, string ability, long source, in SpatialVisualMeshInstance pose,
        Vector3 mouth, Vector3 pivot, Quaternion turn, bool swings, Vector2 direction, float radius, float angle,
        ArtifactSectorMaterial material, ConstructionWorldScope scope)
    {
        Mouth = mouth;
        Direction = direction;
        Angle = Mathf.Clamp(angle, 0f, 360f);
        Radius = radius;
        Coverage = new GroundCoverageV4.Field(SpellGroundFootprint.Sector(mouth, radius, direction, Angle),
            tile => scope?.Allows(ability, tile) != false, material.StopsAtWalls
                ? GroundCoverageV4.Surface.OpenAir : GroundCoverageV4.Surface.ThroughWalls);
        Drawing = new ArtifactSectorDrawing(this, item, ability, source, pose, pivot, turn, swings, material);
    }

    /// <summary>从实际模型读取出口。有转轴的器形先把挥动后的转轴至外缘对准瞄点。</summary>
    internal static ArtifactAreaSector Prepare(Entity item, string ability, long source, Vector2 target,
        float radius, float angle, ArtifactSectorMaterial material, ConstructionWorldScope scope,
        string slot, string outlet, string pivotAnchor = null, string alternateOutlet = null)
    {
        if (!ArtifactAppearanceRenderer.TryGetSpatialPose(item, out var pose) ||
            !ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, slot, outlet, pose, out Vector3 edge) &&
            (alternateOutlet == null || !ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, slot,
                alternateOutlet, pose, out edge))) return null;
        Vector3 pivot = pose.Position;
        Quaternion turn = Quaternion.identity;
        bool swings = pivotAnchor != null;
        if (swings)
        {
            if (!ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, slot, pivotAnchor, pose, out pivot)) return null;
            Quaternion tilt = Quaternion.AngleAxis(27f, pose.Rotation * Vector3.right);
            Vector3 span = tilt * (edge - pivot);
            Vector2 aim = target - (Vector2)pivot;
            float yaw = aim.sqrMagnitude > .0001f ? Vector2.SignedAngle(span, aim) : 0f;
            turn = Quaternion.AngleAxis(yaw, Vector3.forward) * tilt;
            edge = pivot + turn * (edge - pivot) * SwingScale;
        }
        Vector2 offset = target - (Vector2)edge;
        if (offset.sqrMagnitude < .0001f) offset = edge - pivot;
        Vector2 direction = offset.sqrMagnitude > .0001f ? offset.normalized : Vector2.up;
        return new ArtifactAreaSector(item, ability, source, pose, edge, pivot, turn, swings, direction,
            radius, angle, material, scope);
    }

    internal bool Contains(Vector2 point)
    {
        return (point - (Vector2)Mouth).sqrMagnitude <= Radius * Radius && Coverage.WithinArc(point) &&
               Coverage.HasCellAt(point);
    }

    internal void Release(double time)
    {
        if (released) return;
        released = true;
        Coverage.Refresh(traceStops: Drawing.Material.StopsAtWalls);
        Drawing.Release(time);
    }

    /// <summary>空间视角也使用实际格子。原版以同一地面区域裁切像素稿。</summary>
    internal void AppendSpatialView(in FormVisualInstance volume, float age, float lifetime, List<FormVisualInstance> views)
    {
        if (!released || Coverage.Active.Count == 0) return;
        spatialView ??= CreateSpatialMesh(volume.Terrain);
        float alpha = Mathf.Clamp01((lifetime - age) / .25f);
        Color tint = Drawing.Material.SpatialColor;
        tint.a *= alpha;
        views.Add(new FormVisualInstance(volume.Resource, spatialView, Matrix4x4.identity, tint, volume.Terrain,
            Drawing.Material.Surface, pixelPainter: ArtifactCombatDrawing.ExternalGroundPainter));
    }

    private Mesh CreateSpatialMesh(AbilityHeightField terrain)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        // 逐格保留实际轮廓。相邻地格的采样点一致，墙后不生成形体。
        const int divisions = 2;
        foreach (var site in Coverage.Active)
        {
            for (int row = 0; row < divisions; row++)
            for (int column = 0; column < divisions; column++)
            {
                Vector2 lower = (Vector2)site.Cell + new Vector2(column, row) / divisions;
                Vector2 middle = lower + Vector2.one * (.5f / divisions);
                if (!Contains(middle)) continue;
                int first = vertices.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 point = lower + new Vector2(corner & 1, corner >> 1) / divisions;
                    float phase = Vector2.Distance(Mouth, point) / Radius;
                    float height = (terrain?.Sample(point.x, point.y) ?? 0f) + .035f;
                    height += Mathf.Max(0f, 1f - phase) * .22f;
                    vertices.Add(new Vector3(point.x, point.y, height));
                }
                triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                triangles.Add(first + 2); triangles.Add(first + 1); triangles.Add(first + 3);
            }
        }
        var mesh = new Mesh { name = "Cultiway Artifact Sector", hideFlags = HideFlags.DontSave };
        if (vertices.Count > ushort.MaxValue) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    internal void Dispose()
    {
        Drawing.Dispose();
        if (spatialView != null) Object.Destroy(spatialView);
    }
}

public sealed partial class ConstructedAbilityService
{
    private void AppendArtifactAreaVisuals(RunningCast running)
    {
        int first = visuals.Count;
        running.Cast.AppendVisuals(visuals);
        if (running.ArtifactArea?.Sector is not { } sector) return;
        if (running.Replaced || running.Cast.Phase == AbilityCastPhase.Interrupted) sector.Drawing.Hide();
        else sector.Drawing.Draw(running.Cast.Age, running.Cast.Plan.Lifetime);
        if (first == visuals.Count) return;
        var volume = visuals[first];
        visuals.RemoveAt(first);
        if (running.Cast.Phase != AbilityCastPhase.Interrupted && !running.Replaced)
            sector.AppendSpatialView(volume, running.Cast.Age, running.Cast.Plan.Lifetime, visuals);
    }
}
