using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Compatibility.Worldfall;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Systems.Render;

/// <summary>
/// 从法器能力运行状态重建持续视觉，并在查询结束后消费短时信号。所有租约均为瞬时表现状态。
/// </summary>
public sealed class ArtifactAbilityVisualSystem :
    QuerySystem<ArtifactAbilitySet, ArtifactAbilityRuntime>,
    IWorldStateClearable
{
    private readonly Dictionary<ArtifactVisualKey, DesiredVisual> desiredLoops = new();
    private readonly Dictionary<ArtifactVisualKey, ActiveVisual> activeLoops = new();
    private readonly Dictionary<ArtifactVisualKey, ActiveVisual> transientVisuals = new();
    private readonly List<ArtifactVisualSignalRequest> signals = new();
    private readonly List<ArtifactVisualKey> staleKeys = new();
    private long signalSerial;

    public ArtifactAbilityVisualSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagUncompleted, TagRecycle>());
    }

    void IWorldStateClearable.ClearWorldState()
    {
        ClearWorldStateInternal();
        ArtifactAbilityVisuals.ClearWorldState();
    }

    private void ClearWorldStateInternal()
    {
        ArtifactAbilityVisuals.DrainSignals(signals);
        EndAll();
        staleKeys.Clear();
        signalSerial = 0;
    }

    protected override void OnUpdate()
    {
        double now = World.world.getCurWorldTime();
        if (!GeneralSettings.EnableArtifactSystems || (!MapBox.isRenderGameplay() || MapBox.isRenderMiniMap()) && !WorldfallVisualBridge.IsInstalled)
        {
            ArtifactAbilityVisuals.DrainSignals(signals);
            EndAll();
            return;
        }

        desiredLoops.Clear();
        Query.ForEachEntity((ref ArtifactAbilitySet abilitySet, ref ArtifactAbilityRuntime runtime, Entity artifact) =>
        {
            if (!runtime.attached || runtime.controller.IsNull) return;
            for (int i = 0; i < abilitySet.abilities.Length; i++)
            {
                ArtifactAbilityInstance ability = abilitySet.abilities[i];
                ArtifactAbilityAsset asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id);
                ArtifactAbilityVisualProfile profile = asset.visual;
                if (profile == null) continue;

                IReadOnlyList<ArtifactAbilityVisualLoop> loops = profile.Loops;
                for (int j = 0; j < loops.Count; j++)
                {
                    ArtifactAbilityVisualLoop loop = loops[j];
                    ArtifactAbilityVisualContext context = ArtifactAbilityVisuals.CreateLoopContext(
                        artifact,
                        asset,
                        ability,
                        runtime.abilities[i],
                        runtime,
                        loop.channel);
                    if (!CanShow(context) || !loop.IsActive(context)) continue;

                    float intensity = Math.Max(0f, loop.ResolveIntensity?.Invoke(context) ?? 1f);
                    AddDesiredLoop(loop, context.WithIntensity(intensity));
                }
            }
        });

        ReconcileLoops(now);
        ArtifactAbilityVisuals.DrainSignals(signals);
        for (int i = 0; i < signals.Count; i++) ProcessSignal(signals[i], now);
        UpdateTransients(now);
    }

    private void AddDesiredLoop(ArtifactAbilityVisualLoop loop, ArtifactAbilityVisualContext context)
    {
        ArtifactVisualKey key = ArtifactVisualKey.ForLoop(context, loop);
        DesiredVisual candidate = new(loop.cue, context);
        if (!desiredLoops.TryGetValue(key, out DesiredVisual existing))
        {
            desiredLoops.Add(key, candidate);
            return;
        }

        if (loop.stack_policy == ArtifactVisualStackPolicy.MergeIntensity)
        {
            float mergedIntensity = existing.context.intensity + context.intensity;
            ArtifactAbilityVisualContext representative = context.intensity > existing.context.intensity
                ? context
                : existing.context;
            desiredLoops[key] = new DesiredVisual(loop.cue, representative.WithIntensity(mergedIntensity));
        }
        else if (context.intensity > existing.context.intensity)
        {
            desiredLoops[key] = candidate;
        }
    }

    private void ReconcileLoops(double now)
    {
        staleKeys.Clear();
        foreach (KeyValuePair<ArtifactVisualKey, ActiveVisual> pair in activeLoops)
        {
            if (!desiredLoops.ContainsKey(pair.Key)) staleKeys.Add(pair.Key);
        }
        for (int i = 0; i < staleKeys.Count; i++) RemoveVisual(activeLoops, staleKeys[i]);

        foreach (KeyValuePair<ArtifactVisualKey, DesiredVisual> pair in desiredLoops)
        {
            DesiredVisual desired = pair.Value;
            if (activeLoops.TryGetValue(pair.Key, out ActiveVisual active) &&
                ReferenceEquals(active.cue, desired.cue) && active.lease.IsAlive)
            {
                active.context = desired.context;
                active.lease.Update(active.context, now);
                continue;
            }

            if (active != null) RemoveVisual(activeLoops, pair.Key);
            IArtifactVisualLease lease = desired.cue.Begin(desired.context, now, 0f);
            if (lease.IsAlive)
            {
                activeLoops[pair.Key] = new ActiveVisual(desired.cue, lease, desired.context, 0d);
            }
        }
    }

    private void ProcessSignal(ArtifactVisualSignalRequest request, double now)
    {
        PixelFxPresentation.ArtifactEvent(in request.context, now);
        if (!CanShow(request.context) || !HasCraftingProduct(request.crafting_product)) return;
        ArtifactAbilityVisualSignal signal = request.signal;
        ArtifactVisualKey key = ArtifactVisualKey.ForSignal(request.context, signal, ++signalSerial);
        if (transientVisuals.TryGetValue(key, out ActiveVisual active) &&
            ReferenceEquals(active.cue, signal.cue) && active.lease.IsAlive)
        {
            ArtifactAbilityVisualContext context = request.context;
            if (signal.stack_policy == ArtifactVisualStackPolicy.Strongest &&
                active.context.intensity > context.intensity) return;
            if (signal.stack_policy == ArtifactVisualStackPolicy.MergeIntensity)
            {
                float mergedIntensity = active.context.intensity + context.intensity;
                ArtifactAbilityVisualContext representative = context.intensity > active.context.intensity
                    ? context
                    : active.context;
                context = representative.WithIntensity(mergedIntensity);
            }

            active.context = context;
            active.expires_at = now + request.duration;
            active.crafting_product = request.crafting_product;
            active.lease.Refresh(context, now, request.duration);
            return;
        }

        if (active != null) RemoveVisual(transientVisuals, key);
        IArtifactVisualLease lease = signal.cue.Begin(request.context, now, request.duration);
        if (lease.IsAlive)
        {
            transientVisuals[key] = new ActiveVisual(
                signal.cue,
                lease,
                request.context,
                now + request.duration,
                request.crafting_product);
        }
    }

    private void UpdateTransients(double now)
    {
        staleKeys.Clear();
        foreach (KeyValuePair<ArtifactVisualKey, ActiveVisual> pair in transientVisuals)
        {
            ActiveVisual active = pair.Value;
            if (now >= active.expires_at || !active.lease.IsAlive ||
                !CanShow(active.context) || !HasCraftingProduct(active.crafting_product))
            {
                staleKeys.Add(pair.Key);
                continue;
            }
            active.lease.Update(active.context, now);
        }
        for (int i = 0; i < staleKeys.Count; i++) RemoveVisual(transientVisuals, staleKeys[i]);
    }

    private static bool HasCraftingProduct(Entity? item) =>
        !item.HasValue || !item.Value.IsNull && !item.Value.Tags.Has<TagRecycle>() && item.Value.HasComponent<CraftSession>();

    /// <summary>空间档案使用独立视角，其余档案仍按原版镜头和可见标记显示。</summary>
    /// <param name="context">当前显示上下文。</param>
    private static bool CanShow(ArtifactAbilityVisualContext context)
    {
        bool external = context.asset.visual.spatial && WorldfallVisualBridge.IsInstalled;
        if (!external && (!MapBox.isRenderGameplay() || MapBox.isRenderMiniMap())) return false;
        return ArtifactAbilityVisuals.IsVisible(context, external);
    }

    private void EndAll()
    {
        foreach (ActiveVisual active in activeLoops.Values) active.lease.End();
        foreach (ActiveVisual active in transientVisuals.Values) active.lease.End();
        activeLoops.Clear();
        transientVisuals.Clear();
        desiredLoops.Clear();
    }

    private static void RemoveVisual(
        Dictionary<ArtifactVisualKey, ActiveVisual> visuals,
        ArtifactVisualKey key)
    {
        if (!visuals.TryGetValue(key, out ActiveVisual active)) return;
        active.lease.End();
        visuals.Remove(key);
    }

    private readonly struct DesiredVisual
    {
        public readonly IArtifactVisualCue cue;
        public readonly ArtifactAbilityVisualContext context;

        public DesiredVisual(IArtifactVisualCue cue, ArtifactAbilityVisualContext context)
        {
            this.cue = cue;
            this.context = context;
        }
    }

    private sealed class ActiveVisual
    {
        public readonly IArtifactVisualCue cue;
        public readonly IArtifactVisualLease lease;
        public ArtifactAbilityVisualContext context;
        public double expires_at;
        public Entity? crafting_product;

        public ActiveVisual(
            IArtifactVisualCue cue,
            IArtifactVisualLease lease,
            ArtifactAbilityVisualContext context,
            double expiresAt,
            Entity? craftingProduct = null)
        {
            this.cue = cue;
            this.lease = lease;
            this.context = context;
            expires_at = expiresAt;
            crafting_product = craftingProduct;
        }
    }

    private readonly struct ArtifactVisualKey : IEquatable<ArtifactVisualKey>
    {
        private readonly Entity scope;
        private readonly Entity artifact;
        private readonly string group;
        private readonly string instance;
        private readonly long serial;

        private ArtifactVisualKey(Entity scope, Entity artifact, string group, string instance, long serial)
        {
            this.scope = scope;
            this.artifact = artifact;
            this.group = group;
            this.instance = instance;
            this.serial = serial;
        }

        public static ArtifactVisualKey ForLoop(
            ArtifactAbilityVisualContext context,
            ArtifactAbilityVisualLoop loop)
        {
            return loop.stack_policy == ArtifactVisualStackPolicy.Independent
                ? new ArtifactVisualKey(
                    context.artifact,
                    context.artifact,
                    loop.channel,
                    context.ability.instance_id,
                    0)
                : new ArtifactVisualKey(context.controller,
                    loop.stack_policy == ArtifactVisualStackPolicy.SinglePerArtifact ? context.artifact : default,
                    loop.stack_group, string.Empty, 0);
        }

        public static ArtifactVisualKey ForSignal(
            ArtifactAbilityVisualContext context,
            ArtifactAbilityVisualSignal signal,
            long nextSerial)
        {
            return signal.stack_policy == ArtifactVisualStackPolicy.Independent
                ? new ArtifactVisualKey(
                    context.artifact,
                    context.artifact,
                    signal.channel,
                    context.ability.instance_id,
                    nextSerial)
                : new ArtifactVisualKey(context.controller,
                    signal.stack_policy == ArtifactVisualStackPolicy.SinglePerArtifact ? context.artifact : default,
                    signal.stack_group, string.Empty, 0);
        }

        public bool Equals(ArtifactVisualKey other)
        {
            return scope == other.scope && artifact == other.artifact && group == other.group &&
                   instance == other.instance && serial == other.serial;
        }

        public override bool Equals(object obj)
        {
            return obj is ArtifactVisualKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = scope.GetHashCode();
                hash = hash * 397 ^ artifact.GetHashCode();
                hash = hash * 397 ^ (group?.GetHashCode() ?? 0);
                hash = hash * 397 ^ (instance?.GetHashCode() ?? 0);
                return hash * 397 ^ serial.GetHashCode();
            }
        }
    }
}
