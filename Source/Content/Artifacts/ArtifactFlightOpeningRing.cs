using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>一次普通运器的共用起手。原器身占一个阵位，其余刃影沿同一飞行与接触流程出手。</summary>
internal sealed class ArtifactFlightOpeningRing(Entity root, int count, bool together, float size, float radius, double started, Vector2 forward)
{
    internal Entity Root { get; } = root;
    internal float Size { get; } = size;
    private readonly List<Entity> projections = new(count - 1);
    private readonly SpellRingFormation formation = new(count, radius, SpellRingFormation.Phase(forward));
    private readonly SpellReleaseCadence cadence = new(started + SpellRingFormation.FirstRelease);
    private readonly ArtifactSpatialTargeting targeting = new();
    private double searchedAt = double.NegativeInfinity;

    internal bool HasLiveProjections
    {
        get
        {
            foreach (Entity shot in projections)
                if (!shot.IsNull && !shot.GetComponent<SkillExecution>().end_requested) return true;
            return false;
        }
    }

    internal float Age(double now) => (float)(now - started);
    internal bool Due(int slot, double now) =>
        cadence.Due(now, SpellReleaseCadence.SlotDelay(slot, together, SpellRingFormation.MinimumBeat) * .001f);

    internal SpellLaunchPose Sample(Vector3 anchor, Vector3 from, float age, int slot) =>
        formation.Sample(anchor, anchor + from, slot, age);

    internal BaseSimObject Retarget(Actor owner, Vector2 position, Kingdom kingdom,
        in ArtifactSpatialAttackMotion motion, double now)
    {
        if (searchedAt != now)
        {
            targeting.CollectCandidates(owner, motion.control_range, kingdom);
            searchedAt = now;
        }
        return targeting.BestCandidate(position, in motion);
    }

    internal bool RecallProjections()
    {
        bool recalled = false;
        foreach (Entity shot in projections)
            if (!shot.IsNull) recalled |= ArtifactSpatialAttackExecution.TryRecall(shot);
        return recalled;
    }

    internal static bool TryCreate(Entity root, Actor owner, Entity item, in ArtifactSpatialAttackLaunchRequest request,
        in ArtifactFlightGeometry geometry, Vector3 origin)
    {
        int count = request.opening_count;
        float size = Mathf.Clamp(ArtifactManifestationTools.ResolveActiveWorldSize(item, owner), 1.15f, 1.65f);
        float radius = SpellRingFormation.Radius(count, 2.25f, size * 1.08f);
        var motion = root.GetComponent<ArtifactSpatialAttackMotion>();
        var ring = new ArtifactFlightOpeningRing(root, count, request.opening_together, size, radius,
            World.world.getCurWorldTime(), motion.opening_forward);
        motion.opening_ring = ring;
        root.GetComponent<ArtifactSpatialAttackMotion>() = motion;
        var context = root.GetComponent<SkillContext>();
        // 临时投影分用同一份额，原剑本身的功力与投影何时回收无关。
        context.Strength /= count;
        for (int i = 1; i < count; i++)
        {
            Entity shot = ArtifactSkillExecutions.FlyingSword.NewEntity();
            if (!SkillExecutionLifecycle.TryBindSpawnedBody(root, shot, "opening"))
            {
                SkillExecutionLifecycle.RequestEnd(shot);
                return false;
            }
            ring.projections.Add(shot);
            shot.GetComponent<SkillContext>() = context;
            shot.GetComponent<Position>().value = origin;
            shot.GetComponent<Rotation>() = root.GetComponent<Rotation>();
            shot.GetComponent<ColliderConfig>().Enabled = false;
            shot.RemoveComponent<AnimAfterimage>();
            motion.ring_slot = i;
            motion.mode = ArtifactSpatialAttackMode.StrikeAndReturn;
            motion.hit_target_keys = new HashSet<long>();
            shot.AddComponent(motion);
            var pose = ArtifactAppearanceRenderer.Project(in geometry, origin, motion.opening_forward, 0f, size, 0f);
            shot.AddComponent(new ArtifactSpatialProjection { Pose = pose, Tint = request.trail_tint });
            shot.AddComponent(geometry.Contact(pose));
        }
        return true;
    }
}
