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
internal sealed class ArtifactFlightOpeningRing(Entity root, int count, bool together, float size, float radius, double started)
{
    internal Entity Root { get; } = root;
    internal float Size { get; } = size;
    private readonly List<Entity> projections = new(count - 1);
    private float strength;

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
        Age(now) >= SpellRingFormation.FirstRelease + (together ? 0f : slot * SpellRingFormation.BeatSeconds);

    internal Vector3 Position(Vector3 anchor, Vector3 from, float age, int slot, Vector2 forward)
    {
        float phase = Mathf.Atan2(forward.y, forward.x) + age * SpellRingFormation.AngularSpeed;
        Vector3 offset = SpellRingFormation.Radial(slot, count, phase) * radius;
        return SpellRingFormation.Form(anchor + from, anchor + offset, age);
    }

    internal void RestoreStrength(ref SkillContext context)
    {
        if (strength <= 0f || HasLiveProjections) return;
        context.Strength = strength;
        strength = 0f;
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
        var ring = new ArtifactFlightOpeningRing(root, count, request.opening_together, size, radius, World.world.getCurWorldTime());
        var motion = root.GetComponent<ArtifactSpatialAttackMotion>();
        motion.opening_ring = ring;
        root.GetComponent<ArtifactSpatialAttackMotion>() = motion;
        var context = root.GetComponent<SkillContext>();
        ring.strength = context.Strength;
        context.Strength /= count;
        root.GetComponent<SkillContext>() = context;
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
