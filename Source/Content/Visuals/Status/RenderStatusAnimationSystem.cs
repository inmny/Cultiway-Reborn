using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.Status;

/// <summary>按实际持有关系收集贴身画面，再为已结束的状态播放有限余势。</summary>
public sealed partial class RenderStatusAnimationSystem : QuerySystem<StatusComponent, StatusAnimationState>, IWorldStateClearable
{
    /// <summary>两个视角共用的状态画面。</summary>
    internal static readonly List<SpatialVisualMeshInstance> Meshes = new();
    /// <summary>只访问已经实际积蓄灵气的人物。</summary>
    private readonly ArchetypeQuery<ActorBinder, FormationSpiritReserve> formationReserves;
    private readonly List<PixelDraw> drawing = new();
    private readonly HashSet<long> controlled = new();
    private readonly HashSet<(long, string)> detached = new();
    private Dictionary<(long, string), Cue> current = new();
    private Dictionary<(long, string), Cue> previous = new();
    private readonly List<Release> releases = new();
    private readonly Dictionary<(long, string), NativeCue> native = new();
    private readonly Dictionary<(long, string), Cue> results = new();
    private readonly List<(long, string)> ended = new();

    /// <summary>跳过尚未启用与已经回收的状态。</summary>
    public RenderStatusAnimationSystem()
    {
        var inactive = Tags.Get<TagPrefab, TagInactive, TagRecycle>();
        Filter.WithoutAnyTags(inactive);
        formationReserves = ModClass.I.W.Query<ActorBinder, FormationSpiritReserve>().WithoutAnyTags(inactive);
        StatusService.VisualChanged += Receive;
    }

    /// <summary>接收原版挂载、实际解除和能够独立播完的生效余势。</summary>
    private void Receive(StatusVisualChange change)
    {
        Actor actor = change.Receipt.Target;
        var key = (actor.id, change.Receipt.Id);
        double now = CombatControl.LocalTime(actor);
        if (change.Phase == StatusVisualPhase.Applied && change.Native != null)
            native[key] = new NativeCue(actor, change.Native, change.Settings, now);
        if (change.Phase == StatusVisualPhase.Removed && change.Early && change.Settings.ShowWhileActive)
            detached.Add(key);
        if (change.Phase == StatusVisualPhase.Pulse && change.Settings.ResultDuration > 0f)
        {
            float scale = !change.Receipt.Instance.IsNull &&
                change.Receipt.Instance.TryGetComponent(out StatusAnimationState view) && view.ScaleMultiplier > 0f
                ? view.ScaleMultiplier : change.Scale;
            results[key] = new Cue(actor, key.Item1, change.Settings, scale, now, now + change.Settings.ResultDuration,
                default, default, now);
        }
        if (PixelFxExport.Recording)
        {
            var fact = new EffectEvent(EffectEventKind.WorldResult, now, PixelFxMeshView.Shared(Foot(actor)),
                default, change.Amount, -1, 0, 0, actor.id, $"状态 · {change.Phase}");
            PixelFxExport.Note(change.Receipt.Id, 0, fact);
        }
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
            if (!status.Type.HasSpatialVisual || !settings.ShowWhileActive || !StatusService.IsActive(entity)) return;
            foreach (Entity owner in entity.GetIncomingLinks<StatusRelation>().Entities)
            {
                if (!owner.TryGetComponent(out ActorBinder binder)) continue;
                Actor actor = binder.Actor;
                if (actor == null || !actor.isAlive()) continue;

                var key = (actor.id, status.id);
                double localTime = CombatControl.LocalTime(actor);
                double started = state.HasStart ? state.StartTime : localTime - StatusMotion.SettleTime;
                Vector2 direction = state.ContactDirection;
                Vector3 offset = state.ContactOffset;
                if (previous.TryGetValue(key, out Cue prior) && prior.SameWorld)
                {
                    started = prior.Started;
                    if (prior.Pulse >= state.PulseTime) direction = prior.Direction;
                    offset = prior.Offset;
                }

                double until = localTime + StatusService.Remaining(entity);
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
                int phase = settings.Form == StatusSpatialForm.PhaseProjection && entity.TryGetComponent(out CoreFormationPhase element)
                    ? Mathf.Clamp(element.Element, 0, phases.Length - 1) : 0;
                current[key] = new Cue(actor, actor.id, settings, scale, started, until, direction, offset, pulse, phase, status.id);
            }
        });

        foreach (var entry in native)
        {
            NativeCue cue = entry.Value;
            double remaining = cue.Status.getRemainingTime();
            if (cue.Actor.data?.id != entry.Key.Item1 || !cue.Actor.isAlive() ||
                cue.Status.is_finished || cue.Status.sim_object != cue.Actor || remaining <= 0)
            {
                ended.Add(entry.Key);
                continue;
            }
            current[entry.Key] = new Cue(cue.Actor, entry.Key.Item1, cue.Settings, 1f, cue.Started, now + remaining,
                default, default, 0d);
        }
        foreach (var key in ended) native.Remove(key);
        ended.Clear();

        CollectFormationReserves(now);
        foreach (var entry in current) Draw(entry.Value, entry.Value.Time, -1f, false);
        foreach (var entry in previous)
        {
            Cue cue = entry.Value;
            if (!current.ContainsKey(entry.Key) && cue.HasActor && cue.SameWorld && !results.ContainsKey(entry.Key))
                releases.Add(new Release(cue, cue.Time, detached.Contains(entry.Key)));
        }
        detached.Clear();
        for (int i = releases.Count - 1; i >= 0; i--)
        {
            Release release = releases[i];
            float age = (float)(release.Cue.Time - release.Time);
            if (age >= StatusMotion.ReleaseTime || !release.Cue.HasActor || !release.Cue.SameWorld) releases.RemoveAt(i);
            else Draw(release.Cue, release.Time, age, release.RemovedEarly);
        }
        (previous, current) = (current, previous);
        foreach (var entry in results)
        {
            Cue cue = entry.Value;
            if (!cue.HasActor || !cue.SameWorld || cue.Time >= cue.Until) ended.Add(entry.Key);
            else Draw(cue, cue.Time, -1f, false, entry.Key.Item2);
        }
        foreach (var key in ended) results.Remove(key);
        ended.Clear();
    }

    private static Vector3 Foot(Actor actor) => ModClass.I.SubWorldManager?.TryProject(actor, out var foot) == true
        ? foot : SpatialActorPose.Foot(actor);

    /// <summary>使用持有者实际位置、比例和离地高度提交画面。</summary>
    private void Draw(Cue cue, double now, float release, bool removedEarly, string resultId = null)
    {
        Actor actor = cue.Actor;
        Vector3 foot = Foot(actor);
        float height = Mathf.Max(5f, actor.getAnimationFrameData()?.size_unit.y ?? 8f) * actor.actor_scale;
        float width = height * cue.Settings.RadiusRatio * cue.Scale * 2f;
        if (!SpatialVisualEffects.IsRelevant(foot, Mathf.Max(2f, width, height))) return;

        StatusSpatialForm form = cue.Settings.Form;
        Color color = cue.Settings.Color;
        if (controlled.Contains(cue.ActorId) && form is not (StatusSpatialForm.Bind or StatusSpatialForm.Freeze)) color.a *= .7f;
        if (color.a <= 0f) return;

        Color32 colorBytes = color;
        float age = (float)System.Math.Max(0d, now - cue.Started);
        float pulse = cue.Pulse > 0d ? (float)(now - cue.Pulse) : float.PositiveInfinity;
        var tint = new Rgba32(colorBytes.r, colorBytes.g, colorBytes.b, colorBytes.a);
        var center = PixelFxMeshView.Shared(foot);
        drawing.Clear();
        if (resultId == null && Project(cue, foot, age, release, pulse)) return;
        if (resultId == null)
            StatusMotion.Draw(drawing, form, center, width, height, age, (float)(cue.Until - now),
                release, pulse, tint, cue.Direction, PixelFxMeshView.Shared(cue.Offset), cue.ActorId, removedEarly, now);
        else
            StatusMotion.DrawResult(drawing, form, center, width, height, age / cue.Settings.ResultDuration, tint);
        PixelFxMeshView.Append(drawing, null, Meshes, foot, cue.GroundActor,
            resultId == null ? $"status:{form}" : $"status-result:{resultId}", depthOwner: cue.ActorId);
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
        native.Clear();
        results.Clear();
        ended.Clear();
    }

    /// <summary>旁观原版状态的有效时间，不另起一个时钟。</summary>
    private readonly struct NativeCue(Actor actor, global::Status status, StatusSpatialSettings settings, double started)
    {
        internal readonly Actor Actor = actor;
        internal readonly global::Status Status = status;
        internal readonly StatusSpatialSettings Settings = settings;
        internal readonly double Started = started;
    }

    /// <summary>一名人物的一种状态画面。</summary>
    private readonly struct Cue(Actor actor, long actorId, StatusSpatialSettings settings, float scale,
        double started, double until, Vector2 direction, Vector3 offset, double pulse, int phase = 0, string statusId = null)
    {
        internal readonly Actor Actor = actor;
        internal readonly long ActorId = actorId;
        internal readonly int Phase = phase;
        internal readonly string StatusId = statusId;
        internal readonly StatusSpatialSettings Settings = settings;
        internal readonly float Scale = scale;
        internal readonly double Started = started, Until = until, Pulse = pulse;
        internal readonly Vector2 Direction = direction;
        internal readonly Vector3 Offset = offset;
        private readonly long worldId = Space(actorId);
        private static long Space(long id) => ModClass.I.SubWorldManager?.TryGetVisitor(id, out var world, out _) == true ? world : 0;
        internal bool SameWorld => Space(ActorId) == worldId;
        internal double Time => CombatControl.LocalTime(Actor);
        internal Actor GroundActor => worldId == 0 ? Actor : null;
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
