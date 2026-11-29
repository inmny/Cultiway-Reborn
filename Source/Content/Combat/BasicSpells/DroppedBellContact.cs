using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿铃身的短弧比较原版挡面、人物身体和实地的先后。</summary>
internal sealed partial class DroppedBellCast
{
    /// <summary>短弧分段取样的最长世界时间。</summary>
    private const float Step = .025f;

    /// <summary>前后两帧的实际身体范围和可复用的挡面查询结果。</summary>
    private Dictionary<long, AbilityCapsule> previousBodies = new(), currentBodies = new();
    private readonly List<int> faces = new();

    /// <summary>物理挡路与敌我无关，记录附近仍在地图上且实际有身体的人物。</summary>
    /// <param name="bodies">待写入本帧身体范围的字典。</param>
    private void ReadBodies(Dictionary<long, AbilityCapsule> bodies)
    {
        bodies.Clear();
        WorldTile tile = WallSparkContact.TileAt(Map, aim);
        foreach (Actor actor in Finder.getUnitsFromChunk(tile, 1))
        {
            if (actor == null || actor.id == sourceId || actor.isRekt() || !actor.isAlive() ||
                actor.isInsideSomething() || actor.isInMagnet()) continue;
            Vector3 foot = SpatialActorPose.Foot(actor);
            foot.z += Floor(foot);
            bodies[actor.id] = ActorHitBoundary.Create(foot, SpatialActorPose.Height(actor), Vector3.zero);
        }
    }

    /// <summary>按前后帧真实身体与铃心的同步行程寻找第一个触点。</summary>
    /// <param name="elapsed">当前世界帧在本次施放内的时点。</param>
    private void Travel(float elapsed)
    {
        ReadBodies(currentBodies);
        float end = Mathf.Min(elapsed, LandAt);
        for (float start = Mathf.Max(time, ReleaseAt); start < end && impactAt < 0f;)
        {
            float next = Mathf.Min(start + Step, end);
            Sweep(start, next, elapsed);
            start = next;
        }
        (previousBodies, currentBodies) = (currentBodies, previousBodies);
    }

    /// <summary>挡面截断了哪一小段，就把铃与事件一起停在该段的实际接触位置。</summary>
    /// <param name="start">本小段起始时点。</param>
    /// <param name="end">本小段结束时点。</param>
    /// <param name="elapsed">当前真实世界帧的时点。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        Vector3 from = bell, to = CentreAt(end);
        var before = new AbilityCapsule(0, from, from, BodyRadius, null);
        var after = new AbilityCapsule(0, to, to, BodyRadius, null);
        Bounds bounds = AbilityContactIndex.Swept(before, after);
        bounds.Expand(.00004f);
        float at = float.PositiveInfinity;
        long actorId = 0;
        string phase = null;
        Vector3 point = default;
        foreach (var obstacle in ConstructedAbilityService.CaptureBodyEnvironment(bounds, terrain))
        {
            var mesh = obstacle.Mesh;
            mesh.Query(bounds, faces);
            foreach (int face in faces)
            {
                int vertex = face * 3;
                Vector3 corner = mesh.Points[mesh.Triangles[vertex]];
                Vector3 along = mesh.Points[mesh.Triangles[vertex + 1]];
                Vector3 across = mesh.Points[mesh.Triangles[vertex + 2]];
                if (!AbilityTriangleSweep.Find(before, after, corner, along, across, corner, along, across,
                        out float hit, out Vector3 surface, out _) || hit >= at) continue;
                at = hit;
                point = surface;
                phase = "落铎撞墙";
            }
        }

        if (ConstructedAbilityService.TryClipLobStone(before, after, kingdom, sourceId,
                out float barrier, out Vector3 shield, out _) && barrier < at)
        {
            at = barrier;
            point = shield;
            phase = "落铎屏障挡";
        }

        float frameStart = Mathf.InverseLerp(time, elapsed, start), frameEnd = Mathf.InverseLerp(time, elapsed, end);
        foreach (var body in currentBodies)
        {
            if (!previousBodies.TryGetValue(body.Key, out var previous)) previous = body.Value;
            var first = previous.At(body.Value, frameStart);
            var last = previous.At(body.Value, frameEnd);
            if (!AbilityPairSweep.Find(before, after, first, last, out float hit, out Vector3 surface, out _) ||
                hit > at || hit == at && (actorId == 0 || body.Key >= actorId)) continue;
            at = hit;
            point = surface;
            actorId = body.Key;
            phase = "落铎撞人";
        }

        float clearance = to.z - BodyRadius - Floor(to);
        if (clearance <= .00001f || end >= LandAt)
        {
            float prior = from.z - BodyRadius - Floor(from);
            float ground = clearance < 0f ? Mathf.Clamp01(prior / (prior - clearance)) : 1f;
            if (ground < at)
            {
                at = ground;
                point = Vector3.Lerp(from, to, at);
                point.z = Floor(point);
                actorId = 0;
                landed = HangingBladeContact.IsOpenGround(Map, point) &&
                    order.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(Map, point)) != false;
                phase = landed ? "落铎触地" : "落铎落点失效";
            }
        }

        bell = float.IsPositiveInfinity(at) ? to : Vector3.Lerp(from, to, at);
        if (phase == null)
        {
            if (order.WorldScope == null) return;
            WorldTile tile = WallSparkContact.TileAt(Map, bell);
            if (tile != null && order.WorldScope.Allows(AbilityId, tile)) return;
            phase = "落铎越界";
            at = 1f;
            point = bell;
        }
        contact = point;
        impactAt = Mathf.Lerp(start, end, at);
        Note(phase, point, impactAt, landed ? EffectEventKind.Contact : EffectEventKind.Clash, actorId);
        if (!landed) return;
        ReportResult(SpellResultKind.GroundContact, contact, direction);
        Sound();
    }
}
