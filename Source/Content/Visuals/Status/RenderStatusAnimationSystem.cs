using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using PixelFx.Cultiway;
using UnityEngine;

namespace Cultiway.Content.Visuals.Status;

/// <summary>按实际持有关系收集贴身画面，再为已结束的状态播放有限余势。</summary>
public sealed class RenderStatusAnimationSystem : QuerySystem<StatusComponent, StatusAnimationState>, IWorldStateClearable
{
    /// <summary>两个视角共用的状态画面。</summary>
    internal static readonly List<SpatialVisualMeshInstance> Meshes = new();
    private readonly List<PixelDraw> drawing = new();
    private readonly HashSet<long> controlled = new();
    private readonly HashSet<(long, string)> detached = new();
    private Dictionary<(long, string), Cue> current = new();
    private Dictionary<(long, string), Cue> previous = new();
    private readonly List<Release> releases = new();

    /// <summary>跳过尚未启用与已经回收的状态。</summary>
    public RenderStatusAnimationSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());
        StatusService.Detached += result => detached.Add((result.Target.id, result.Id));
    }

    /// <summary>各层照常独立运行，同类画面按持有者采样一次。</summary>
    protected override void OnUpdate()
    {
        Meshes.Clear();
        current.Clear();
        controlled.Clear();
        double now = World.world.getCurWorldTime();
        Query.ForEachEntity((ref StatusComponent status, ref StatusAnimationState state, Entity entity) =>
        {
            StatusSpatialSettings settings = status.Type.SpatialSettings;
            if (!status.Type.HasSpatialVisual || !StatusService.IsActive(entity)) return;
            foreach (Entity owner in entity.GetIncomingLinks<StatusRelation>().Entities)
            {
                if (!owner.TryGetComponent(out ActorBinder binder)) continue;
                Actor actor = binder.Actor;
                if (actor == null || !actor.isAlive()) continue;

                var key = (actor.id, status.id);
                double started = state.HasStart ? state.StartTime : now - StatusMotion.SettleTime;
                Vector2 direction = state.ContactDirection;
                Vector3 offset = state.ContactOffset;
                if (previous.TryGetValue(key, out Cue prior))
                {
                    started = prior.Started;
                    direction = prior.Direction;
                    offset = prior.Offset;
                }

                double until = now + StatusService.Remaining(entity);
                double pulse = state.PulseTime;
                float scale = state.ScaleMultiplier > 0f ? state.ScaleMultiplier : 1f;
                if (current.TryGetValue(key, out Cue other))
                {
                    started = System.Math.Min(started, other.Started);
                    until = System.Math.Max(until, other.Until);
                    pulse = System.Math.Max(pulse, other.Pulse);
                    scale = Mathf.Max(scale, other.Scale);
                }
                if (settings.Form is StatusSpatialForm.Bind or StatusSpatialForm.Freeze) controlled.Add(actor.id);
                current[key] = new Cue(actor, actor.id, settings, scale, started, until, direction, offset, pulse);
            }
        });

        foreach (var entry in current) Draw(entry.Value, now, -1f, false);
        foreach (var entry in previous)
        {
            Cue cue = entry.Value;
            if (!current.ContainsKey(entry.Key) && cue.HasActor)
                releases.Add(new Release(cue, now, detached.Contains(entry.Key)));
        }
        detached.Clear();
        for (int i = releases.Count - 1; i >= 0; i--)
        {
            Release release = releases[i];
            float age = (float)(now - release.Time);
            if (age >= StatusMotion.ReleaseTime || !release.Cue.HasActor) releases.RemoveAt(i);
            else Draw(release.Cue, release.Time, age, release.RemovedEarly);
        }
        (previous, current) = (current, previous);
        PoisonStatusDrawing.FinishFrame();
    }

    /// <summary>使用持有者实际位置、比例和离地高度提交画面。</summary>
    private void Draw(Cue cue, double now, float release, bool removedEarly)
    {
        Actor actor = cue.Actor;
        Vector3 foot = new(actor.current_position.x, actor.current_position.y, actor.position_height);
        float height = Mathf.Max(5f, actor.getAnimationFrameData()?.size_unit.y ?? 8f) * actor.actor_scale;
        float width = height * cue.Settings.RadiusRatio * cue.Scale * 2f;
        if (!SpatialVisualEffects.IsRelevant(foot, Mathf.Max(2f, width, height))) return;

        StatusSpatialForm form = cue.Settings.Form;
        Color color = cue.Settings.Color;
        if (form == StatusSpatialForm.Poison)
            color.a *= release < 0f
                ? Mathf.SmoothStep(.38f, 1f, Mathf.Clamp01((float)(cue.Until - now) / .65f))
                : Mathf.Lerp(.5f, 0f, release / StatusMotion.ReleaseTime);
        if (form is StatusSpatialForm.Guard or StatusSpatialForm.Reserve)
            color.a *= release < 0f
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(now - cue.Started) / StatusMotion.SettleTime))
                : 1f - release / StatusMotion.ReleaseTime;
        if (controlled.Contains(cue.ActorId) && form is not (StatusSpatialForm.Bind or StatusSpatialForm.Freeze)) color.a *= .7f;
        if (color.a <= 0f) return;

        Color32 colorBytes = color;
        float age = (float)System.Math.Max(0d, now - cue.Started);
        float pulse = cue.Pulse > 0d ? (float)(now - cue.Pulse) : float.PositiveInfinity;
        bool drawNativeMesh = true;
        if (form == StatusSpatialForm.Poison && PixelWorldBatch.SupportedShader() != null)
        {
            if (MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap())
                PoisonStatusDrawing.Draw(cue.ActorId, foot, width, height, color, age, now, release, pulse,
                    cue.Direction, cue.Offset);
            if (!SpatialVisualEffects.HasSpatialView) return;
            drawNativeMesh = false;
        }
        var tint = new Rgba32(colorBytes.r, colorBytes.g, colorBytes.b, colorBytes.a);
        var center = PixelFxMeshView.Shared(foot);
        var offset = PixelFxMeshView.Shared(cue.Offset);
        drawing.Clear();
        if (StatusMotion.Handles(form))
        {
            StatusMotion.Draw(drawing, form, center, width, height, age, release, pulse, tint,
                cue.Direction, offset, cue.ActorId, removedEarly);
        }
        else
        {
            string painter = form switch
            {
                StatusSpatialForm.Reserve => OfficialEffects.StatusReserve,
                StatusSpatialForm.Poison => OfficialEffects.StatusPoison,
                _ => OfficialEffects.StatusGuard
            };
            var pose = new EffectPose(center, default, new System.Numerics.Vector3(width, width, height), tint, 1f, now, true);
            PixelFxPresentation.TryPaint(painter, pose, drawing);
            if (form == StatusSpatialForm.Poison && release < 0f)
                StatusMotion.DrawPoisonAccent(drawing, center, offset, width, height, age, pulse, cue.Direction);
        }
        PixelFxMeshView.Append(drawing, null, Meshes, actor.current_position, actor, $"status:{form}", drawNativeMesh);
    }

    /// <summary>换世界后舍弃旧画面和对原持有者的引用。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        drawing.Clear();
        Meshes.Clear();
        current.Clear();
        previous.Clear();
        releases.Clear();
        controlled.Clear();
        detached.Clear();
        PoisonStatusDrawing.FinishFrame();
    }

    /// <summary>一名人物的一种状态画面。</summary>
    private readonly struct Cue(Actor actor, long actorId, StatusSpatialSettings settings, float scale,
        double started, double until, Vector2 direction, Vector3 offset, double pulse)
    {
        internal readonly Actor Actor = actor;
        internal readonly long ActorId = actorId;
        internal readonly StatusSpatialSettings Settings = settings;
        internal readonly float Scale = scale;
        internal readonly double Started = started, Until = until, Pulse = pulse;
        internal readonly Vector2 Direction = direction;
        internal readonly Vector3 Offset = offset;
        internal bool HasActor => Actor.data?.id == ActorId && Actor.isAlive();
    }

    /// <summary>状态已结束，只保留最后一段材质余势。</summary>
    private readonly struct Release(Cue cue, double time, bool removedEarly)
    {
        internal readonly Cue Cue = cue;
        internal readonly double Time = time;
        internal readonly bool RemovedEarly = removedEarly;
    }
}
