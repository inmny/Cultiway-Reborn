using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Visuals;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx.Cultiway;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>从现有法宝租约取样，直接提交两种视角共用的像素画面。</summary>
internal static class ArtifactSpatialVisualRuntime
{
    /// <summary>由原有能力显示管理器拥有的租约及其短暂收尾。</summary>
    private static readonly List<Lease> entries = new();
    /// <summary>供实际覆盖检查使用的活动数量。</summary>
    internal static int Count => entries.Count;

    /// <summary>在已有管理器中建立一个可供两个视角读取的部件。</summary>
    /// <param name="cue">明确的已有部件类型。</param><param name="context">实际快照。</param>
    /// <param name="now">世界时间。</param><param name="duration">原有持续时间。</param>
    internal static IArtifactVisualLease Begin(IArtifactVisualCue cue, ArtifactAbilityVisualContext context, double now, float duration)
    {
        Lease lease = new(cue); lease.Refresh(context, now, duration); entries.Add(lease); return lease;
    }

    /// <summary>按原有部件类型采样；过期收尾仅在世界时间推进时消退。</summary>
    /// <param name="meshes">两个显示方式的共同快照。</param><param name="details">装饰预算。</param>
    internal static void Append(List<SpatialVisualMeshInstance> meshes, ref int details)
    {
        double now = World.world.getCurWorldTime();
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Lease entry = entries[i];
            float closing = entry.Closing < 0d ? 0f : (float)(now - entry.Closing) / .14f;
            if (closing >= 1f) { entries.RemoveAt(i); continue; }
            if (!entry.Context.artifact.IsAvailable()) { entries.RemoveAt(i); continue; }
            float age = (float)(now - entry.Started);
            float progress = entry.Duration > 0f ? Mathf.Clamp01(age / entry.Duration) : 0f;
            float fade = 1f - closing;
            int firstMesh = meshes.Count;
            switch (entry.Cue)
            {
                case ArtifactProjectionVisualCue cue: Projection(entry.Context, cue, age, progress, fade, meshes); break;
                case ArtifactOrbitProjectionVisualCue cue: Orbit(entry.Context, cue, age, fade, meshes, ref details); break;
                case ArtifactLocalVisualCue cue: Local(entry, cue, age, progress, fade, meshes); break;
                default: throw new InvalidOperationException("尚未接入空间显示的法宝部件：" + entry.Cue.GetType().Name);
            }
            if (entry.Context.asset.visual?.TryGetSignal(entry.Context.channel, out var signal) == true && signal.spatial_only)
                for (int mesh = firstMesh; mesh < meshes.Count; mesh++) meshes[mesh] = meshes[mesh].SpatialOnly();
        }
    }

    /// <summary>取得真实部位的空间位置；器身不再经过图片投影。</summary>
    /// <param name="context">实际快照。</param><param name="anchor">实际作用部位。</param><param name="offset">局部偏移。</param>
    /// <param name="matchScale">是否匹配人物尺度。</param><param name="position">空间位置。</param>
    internal static bool Resolve(ArtifactAbilityVisualContext context, ArtifactVisualAnchorRef anchor, Vector3 offset,
        bool matchScale, out Vector3 position)
    {
        position = context.position;
        if (anchor.use_body_anchor)
        {
            if (!ArtifactManifestationTools.TryResolveSpatialBodyAnchor(context.artifact, anchor.body_anchor, out position))
                return false;
        }
        else switch (anchor.kind)
        {
            case ArtifactVisualAnchorKind.Controller:
                if (context.controller.IsNull || !context.controller.HasComponent<ActorBinder>()) return false;
                Actor actor = context.controller.GetComponent<ActorBinder>().Actor;
                if (actor == null || !actor.isAlive()) return false;
                position = SpatialActorPose.Foot(actor) + Vector3.forward * SpatialActorPose.Height(actor) * .5f;
                break;
            case ArtifactVisualAnchorKind.Target:
                if (context.target == null || context.target.isRekt()) return false;
                position = context.target.GetSimPos(); break;
            case ArtifactVisualAnchorKind.ActiveExecution:
                if (context.runtime.active_execution.IsAvailable() && context.runtime.active_execution.HasComponent<Position>())
                { position = context.runtime.active_execution.GetComponent<Position>().value; break; }
                goto case ArtifactVisualAnchorKind.Artifact;
            case ArtifactVisualAnchorKind.DeploymentOrigin:
                if (context.artifact.TryGetComponent(out ArtifactDeployment deployment))
                    return Resolve(context, deployment.ResolveBodyAnchor(), offset, matchScale, out position);
                goto case ArtifactVisualAnchorKind.Artifact;
            case ArtifactVisualAnchorKind.Artifact:
                if (!ArtifactAppearanceRenderer.TryGetSpatialPose(context.artifact, out SpatialVisualMeshInstance artifact)) return false;
                position = artifact.Position; break;
            case ArtifactVisualAnchorKind.Point: break;
            default: throw new ArgumentOutOfRangeException(nameof(anchor));
        }
        position += offset * Scale(context, matchScale);
        return true;
    }

    /// <summary>沿用原有部件的体型约定。</summary>
    /// <param name="context">快照。</param><param name="enabled">是否匹配。</param>
    private static float Scale(ArtifactAbilityVisualContext context, bool enabled) => enabled ? ArtifactAbilityVisuals.ResolveActorScale(context) : 1f;

    /// <summary>沿用原有颜色与强度，不通过换色掩盖形式差别。</summary>
    /// <param name="context">快照。</param><param name="role">颜色角色。</param><param name="alpha">当前不透明度。</param>
    private static Color ColorOf(ArtifactAbilityVisualContext context, ArtifactVisualColorRole role, float alpha)
    { Color color = ArtifactVisualCueTools.ResolveColor(context.theme, role); color.a *= alpha; return color; }

    /// <summary>用原件的贴图绘制指定位置的器影。</summary>
    /// <param name="context">实际能力快照。</param>
    /// <param name="cue">已配置的显示部件。</param>
    /// <param name="age">经过的世界秒数。</param>
    /// <param name="progress">原管理器持续阶段的进度。</param>
    /// <param name="fade">短暂收尾的剩余比例。</param>
    /// <param name="meshes">本帧共用快照。</param>
    private static void Projection(ArtifactAbilityVisualContext context, ArtifactProjectionVisualCue cue, float age, float progress,
        float fade, List<SpatialVisualMeshInstance> meshes)
    {
        if (!Resolve(context, cue.anchor, cue.offset, cue.match_actor_scale, out Vector3 point) ||
            !ArtifactAppearanceRenderer.TryGetSpatialPose(context.artifact, out SpatialVisualMeshInstance pose)) return;
        float worldSize = cue.ResolveWorldSize?.Invoke(context) ?? context.artifact.GetComponent<ArtifactManifestation>().world_size;
        float ratio = worldSize / Mathf.Max(.01f, context.artifact.GetComponent<ArtifactManifestation>().world_size) * cue.scale *
            Mathf.Lerp(cue.start_scale, cue.end_scale, progress) * (1f + Mathf.Sin(age * cue.pulse_speed) * cue.pulse_amplitude);
        Color color = ColorOf(context, cue.color_role, cue.alpha * fade * (cue.fade_out ? 1f - progress : 1f));
        Quaternion rotation = pose.Rotation;
        if (!cue.follow_artifact_rotation)
            rotation = Quaternion.Inverse(Quaternion.Euler(0f, 0f, context.artifact.GetComponent<Rotation>().z)) * rotation;
        ProjectSprite(context.artifact, pose, point, Quaternion.Euler(0f, 0f, age * cue.rotation_speed) * rotation,
            ratio, color, meshes, point);
    }

    /// <summary>环绕的透明器影与实际攻击实体分开显示。</summary>
    /// <param name="context">实际能力快照。</param>
    /// <param name="cue">已配置的显示部件。</param>
    /// <param name="age">经过的世界秒数。</param>
    /// <param name="fade">短暂收尾的剩余比例。</param>
    /// <param name="meshes">本帧共用快照。</param>
    /// <param name="details">剩余装饰预算。</param>
    private static void Orbit(ArtifactAbilityVisualContext context, ArtifactOrbitProjectionVisualCue cue, float age, float fade,
        List<SpatialVisualMeshInstance> meshes, ref int details)
    {
        if (!Resolve(context, cue.anchor, cue.offset, cue.match_actor_scale, out Vector3 center) ||
            !ArtifactAppearanceRenderer.TryGetSpatialPose(context.artifact, out SpatialVisualMeshInstance pose)) return;
        int count = cue.ResolveCount?.Invoke(context) ?? cue.count;
        float scale = Scale(context, cue.match_actor_scale);
        float radius = (cue.ResolveRadius?.Invoke(context) ?? cue.radius) * scale;
        float worldSize = cue.ResolveWorldSize?.Invoke(context) ?? context.artifact.GetComponent<ArtifactManifestation>().world_size;
        float ratio = worldSize / Mathf.Max(.01f, context.artifact.GetComponent<ArtifactManifestation>().world_size) * (1f + Mathf.Sin(age * cue.pulse_speed) * cue.pulse_amplitude);
        Color color = ColorOf(context, cue.color_role, cue.alpha * fade);
        for (int i = 0; i < count && details > 0; i++, details--)
        {
            float angle = (age * cue.angular_speed + i * 360f / count) * Mathf.Deg2Rad;
            Vector3 point = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, Mathf.Sin(angle * 2f) * radius * cue.vertical_ratio + Mathf.Sin(age * cue.bob_speed + i) * cue.bob_amplitude * scale);
            Quaternion rotation = Quaternion.Euler(0f, 0f, cue.radial_facing ? angle * Mathf.Rad2Deg + cue.rotation_offset : 0f) * pose.Rotation;
            ProjectSprite(context.artifact, pose, point, rotation, ratio, color, meshes, center);
        }
    }

    private static void ProjectSprite(Entity artifact, in SpatialVisualMeshInstance pose, Vector3 point, Quaternion rotation,
        float ratio, Color color, List<SpatialVisualMeshInstance> output, Vector2 anchor)
    {
        Sprite sprite = ArtifactAppearanceRenderer.GetActiveWorldSprite(artifact);
        if (sprite == null) return;
        Vector3 dimensions = Vector3.Scale(pose.Model.Bounds.size, pose.Scale * ratio);
        float span = Mathf.Max(Mathf.Abs(dimensions.x), Mathf.Abs(dimensions.y), Mathf.Abs(dimensions.z));
        Vector2 size = sprite.rect.size;
        size *= span / Mathf.Max(size.x, size.y);
        Vector3 direction = rotation * Vector3.right;
        direction.z = 0f;
        if (direction.sqrMagnitude < .01f) direction = Vector3.right;
        point.z += (rotation * Vector3.Scale(pose.Model.Bounds.center, pose.Scale * ratio)).z;
        PixelFxCombatDraw.Sprite(sprite, point, direction.normalized * size.x, Vector3.forward * size.y, color, output, anchor);
    }

    /// <summary>在真实部位绘制火舌、根蔓、护持弧和强化纹，局部形式各不相同。</summary>
    /// <param name="entry">实际能力快照。</param>
    /// <param name="cue">已配置的显示部件。</param>
    /// <param name="age">经过的世界秒数。</param>
    /// <param name="progress">原管理器持续阶段的进度。</param>
    /// <param name="fade">短暂收尾的剩余比例。</param>
    /// <param name="meshes">本帧共用快照。</param>
    private static void Local(Lease entry, ArtifactLocalVisualCue cue, float age, float progress,
        float fade, List<SpatialVisualMeshInstance> meshes)
    {
        var context = entry.Context;
        if (!Resolve(context, cue.anchor, cue.offset, cue.match_actor_scale, out Vector3 point)) return;
        float size = cue.scale * 8f * Scale(context, cue.match_actor_scale) * (1f + Mathf.Sin(age * cue.scale_pulse_speed) * cue.scale_pulse_amplitude);
        Color color = ColorOf(context, cue.color_role, cue.alpha * fade * (cue.loop ? .65f : 1f - progress));
        if (cue.alpha_pulse_period > 0f)
            color.a *= Mathf.Lerp(cue.alpha_pulse_floor, 1f, .5f + .5f * Mathf.Sin(age * Mathf.PI * 2f / cue.alpha_pulse_period));
        switch (cue.kind)
        {
            case ArtifactLocalVisualKind.SoulGathering:
                if (!Resolve(context, ArtifactVisualAnchorKind.Artifact, Vector3.forward * .14f, false, out Vector3 banner)) return;
                float drawn = Mathf.SmoothStep(0f, 1f, progress);
                Vector3 spirit = Vector3.Lerp(point, banner, drawn) +
                    Vector3.forward * (Mathf.Sin(drawn * Mathf.PI) * size * .48f);
                float remnant = size * Mathf.Lerp(1f, .18f, drawn);
                ActorProjection.Append(meshes, entry.Soul, spirit, remnant, color, "artifact:soul",
                    entry.ControllerId, context.asset.id);
                break;
            case ArtifactLocalVisualKind.SpiritSilhouette:
                float rise = cue.loop ? .34f + Mathf.Sin(age * 2.6f) * .05f : Mathf.SmoothStep(0f, 1f, progress);
                float silhouette = size * Mathf.Lerp(.42f, 1f, rise);
                Vector3 lifted = point + Vector3.forward * (size * rise * .84f);
                var relations = context.artifact.GetRelations<ArtifactSpiritAvatarRelation>();
                ActorProjection.Pose view = default;
                for (int i = 0; i < relations.Length; i++)
                {
                    var avatar = relations[i].avatar;
                    if (!avatar.IsAvailable() || !avatar.TryGetComponent(out ActorBinder binder) || binder.Actor.isRekt()) continue;
                    view = ActorProjection.Read(binder.Actor);
                    break;
                }
                if (view.Body == null) view = new ActorProjection.Pose(ArtifactAppearanceRenderer.GetActiveWorldSprite(context.artifact), false);
                ActorProjection.Append(meshes, view, lifted, Mathf.Min(4f, silhouette), color, "artifact:spirit",
                    entry.ControllerId, context.asset.id);
                break;
        }
    }

    /// <summary>切换世界不保留法宝、运动历史或显示收尾。</summary>
    internal static void ClearWorldState() => entries.Clear();

    /// <summary>原有显示管理器拥有的生命周期，空间运行时仅读取它。</summary>
    private sealed class Lease : IArtifactVisualLease
    {
        /// <summary>明确的部件。</summary>
        internal readonly IArtifactVisualCue Cue;
        /// <summary>最近的真实快照。</summary>
        internal ArtifactAbilityVisualContext Context;
        /// <summary>建立、持续和收尾的世界时间。</summary>
        internal double Started, Closing = -1d;
        /// <summary>原管理器给出的持续时长。</summary>
        internal float Duration;
        internal ActorProjection.Pose Soul;
        internal long ControllerId => PixelFxExport.Recording && !Context.controller.IsNull &&
            Context.controller.TryGetComponent(out ActorBinder binder) ? binder.ID : 0;
        /// <summary>租约是否仍由已有管理器持有。</summary>
        public bool IsAlive => Closing < 0d;
        /// <summary>选择实际部件。</summary><param name="cue">部件。</param>
        internal Lease(IArtifactVisualCue cue) => Cue = cue;
        /// <summary>同一信号刷新不另造施法过程。</summary>
        /// <param name="context">快照。</param><param name="now">世界时间。</param><param name="duration">时长。</param>
        public void Refresh(ArtifactAbilityVisualContext context, double now, float duration)
        {
            Started = now;
            Duration = duration;
            Closing = -1d;
            if (Cue is ArtifactLocalVisualCue { kind: ArtifactLocalVisualKind.SoulGathering } && context.target is Actor victim)
                Soul = ActorProjection.Read(victim);
            Update(context, now);
        }
        /// <summary>同步实际投影载体。</summary>
        /// <param name="context">快照。</param><param name="now">世界时间。</param>
        public void Update(ArtifactAbilityVisualContext context, double now)
        {
            Context = context;
        }
        /// <summary>停止跟随，仅保留很短的世界时间收尾。</summary>
        public void End() { if (Closing < 0d) Closing = World.world.getCurWorldTime(); }
    }
}
