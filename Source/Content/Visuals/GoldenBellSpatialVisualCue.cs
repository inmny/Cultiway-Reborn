using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>原钟和像素罩面共用实际护持时钟。受击与破碎直接读取吸收回执。</summary>
internal static class GoldenBellSpatialVisualCue
{
    private const float BreakLife = .46f;
    private const float ClosingLife = .30f;
    private static readonly Dictionary<Entity, Entry> entries = new();
    private static readonly List<Entity> expired = new();
    private static long nextId;

    /// <summary>保留每个独立挡点，容量耗尽保存单独的最后一击。</summary>
    internal static void Confirm(Entity item, Actor carrier, double started, in ShieldImpactReceipt receipt)
    {
        if (!TryEntry(item, carrier, started, out Entry entry)) return;
        entry.Confirm(receipt);
        Note(entry, receipt.Broken ? EffectEventKind.Clash : EffectEventKind.Contact,
            receipt.Broken ? "金钟护罩 破碎" : receipt.Point.HasValue ? "金钟护罩 挡实" : "金钟护罩 护体吸收",
            receipt.Point ?? receipt.Centre, receipt.Normal, receipt.Absorbed, receipt.Time);
        entry.Sound = Mathf.Max(entry.Sound, receipt.Broken ? .90f : .40f);
    }

    /// <summary>主动结束只收拢仍完整的罩面，已破断的面片继续各自消散。</summary>
    internal static void Close(Entity item, double now)
    {
        if (!entries.TryGetValue(item, out Entry entry) || entry.Break.HasValue || entry.EndedAt >= 0d) return;
        entry.EndedAt = now;
        Note(entry, EffectEventKind.Active, "金钟护罩 收回", entry.Centre, Vector3.zero, 0f, now);
    }

    /// <summary>固定轮廓和时间以原活动为准，读档也能从正在护持的法宝重新取得。</summary>
    private static bool TryEntry(Entity item, Actor carrier, double started, out Entry entry)
    {
        if (entries.TryGetValue(item, out entry) && entry.Started == started && entry.Carrier == carrier) return true;
        if (carrier == null || carrier.isRekt() || !ArtifactBellWard.TryShape(item, out var shape)) return false;
        entry?.Dispose();
        entries[item] = entry = new Entry(carrier, started, shape, ++nextId);
        return true;
    }

    /// <summary>把当前活动和有限的收尾提交到两个视角共用的空间批次。</summary>
    internal static void AppendMeshes(List<SpatialVisualMeshInstance> meshes, double now)
    {
        foreach (Entity item in ArtifactBellWard.Active)
        {
            if (!ArtifactBellWard.TryRead(item, out var context, out var ability, out var runtime, out _) ||
                runtime.GetNumber(ArtifactAbilities.ShieldCurrent) <= 0f ||
                !TryEntry(item, context.ResolveCarrierActor(), runtime.activity_started_at, out Entry entry)) continue;
            entry.SeenAt = now;
            float remaining = runtime.GetNumber(ArtifactAbilities.ShieldCurrent);
            float initial = ability.GetNumber(ArtifactAbilities.ShieldCapacity) * context.effect_scale;
            entry.Capacity = Mathf.Clamp01(remaining / Mathf.Max(.001f, initial));
            // 角度与体型保持和实际挡面的这一帧相同。
            if (ArtifactBellWard.TryShape(item, out var shape)) entry.Shape = shape;
            entry.Centre = SpatialActorPose.Foot(entry.Carrier);
            entry.Scale = entry.Shape.Scale(SpatialActorPose.Height(entry.Carrier), now - entry.Started);
            if (entry.Opened) continue;
            entry.Opened = true;
            if (now - entry.Started <= .20d)
            {
                Note(entry, EffectEventKind.Released, "金钟护罩 展开", entry.Centre, Vector3.zero, 0f, entry.Started);
                CombatVisualAudio.PlayBell(entry.Centre, .63f);
            }
        }

        expired.Clear();
        foreach (var pair in entries)
        {
            Entry entry = pair.Value;
            if (entry.Break is { } broken)
            {
                if (now - broken.Time >= BreakLife) { expired.Add(pair.Key); continue; }
            }
            else if (entry.SeenAt != now)
            {
                Close(pair.Key, now);
                if (now - entry.EndedAt >= ClosingLife) { expired.Add(pair.Key); continue; }
            }
            if (entry.Sound > 0f)
            {
                CombatVisualAudio.PlayBell(entry.Centre, entry.Sound);
                entry.Sound = 0f;
            }
            if (!SpatialVisualEffects.IsRelevant(entry.Centre, 4f)) { entry.Drawing?.Hide(); continue; }
            entry.Draw(meshes, now);
        }
        foreach (Entity item in expired)
        {
            entries[item].Dispose();
            entries.Remove(item);
        }
    }

    /// <summary>只在原模型的最终画面上施加悬停、压钟与一次短震，不挪动物件。</summary>
    internal static SpatialVisualMeshInstance PaintBody(Entity item, in SpatialVisualMeshInstance live, double now)
    {
        if (!entries.TryGetValue(item, out Entry entry)) return live;
        float age = (float)(now - entry.Started);
        float blend = Mathf.SmoothStep(0f, 1f, age / .11f);
        if (entry.Break is { } broken) blend *= 1f - Mathf.SmoothStep(0f, 1f, (float)(now - broken.Time) / .22f);
        else if (entry.EndedAt >= 0d) blend *= 1f - Mathf.SmoothStep(0f, 1f, (float)(now - entry.EndedAt) / ClosingLife);
        if (blend <= 0f) return live;
        float opening = Mathf.Clamp01(age / .19f);
        float drop = Mathf.Sin(opening * Mathf.PI) * .72f;
        Vector3 bump = Vector3.zero;
        foreach (var hit in entry.Hits)
        {
            float phase = Mathf.Clamp01((float)(now - hit.Time) / .14f);
            bump -= hit.Normal * (.24f * Mathf.Sin(phase * 2f * Mathf.PI) * (1f - phase));
        }
        Vector3 mouth = live.Position;
        if (ArtifactAppearanceRenderer.TryResolveSpatialAnchor(item, "mouth", "focus", live, out var actual)) mouth = actual;
        Vector3 perch = entry.Centre + Vector3.forward * (entry.Shape.Bounds.size.z * entry.Scale + .30f + drop) + bump;
        float size = Mathf.Lerp(1f, 1.46f, blend);
        Quaternion tilt = Quaternion.AngleAxis((-16f * Mathf.Sin(Mathf.PI * opening)) + bump.x * 55f, Vector3.forward);
        Vector3 fromMouth = live.Position - mouth;
        var body = new SpatialVisualMeshInstance(live.Model,
            Vector3.Lerp(live.Position, perch + tilt * fromMouth * size, blend),
            Quaternion.Slerp(live.Rotation, tilt * live.Rotation, blend), live.Scale * size,
            live.Tint, live.DrawNative, groundAnchor: Vector2.Lerp(live.GroundAnchor, entry.Centre, blend),
            groundActor: live.GroundActor);
        return body.WithPixelBody(new SpatialPixelBody(new Color(1f, .81f, .36f, .66f * blend)));
    }

    internal static void ClearWorldState()
    {
        foreach (var entry in entries.Values) entry.Dispose();
        entries.Clear();
        expired.Clear();
    }

    private static void Note(Entry entry, EffectEventKind kind, string marker, Vector3 point, Vector3 normal, float amount, double now)
    {
        if (!PixelFxExport.Recording) return;
        var value = new EffectEvent(kind, now, PixelFxMeshView.Shared(point), PixelFxMeshView.Shared(normal),
            amount, -1, ++entry.Sequence, entry.CarrierId, entry.CarrierId, marker);
        PixelFxExport.Note(ArtifactAbilities.GoldenBellBarrier.id, entry.Id, in value);
    }

    private sealed class Entry
    {
        private const int MaxHits = 6;
        internal readonly Actor Carrier;
        internal readonly long CarrierId;
        internal readonly double Started;
        internal readonly long Id;
        internal readonly List<ShieldImpactReceipt> Hits = new(MaxHits);
        internal ShieldImpactReceipt? Break;
        internal ArtifactBellWard.Shape Shape;
        internal float Scale, Sound, Capacity = 1f;
        internal Vector3 Centre;
        internal int Sequence;
        internal double SeenAt = -1d, EndedAt = -1d;
        internal bool Opened;
        internal WardSurfaceDrawing Drawing;

        internal Entry(Actor carrier, double start, ArtifactBellWard.Shape shape, long id)
        {
            Carrier = carrier;
            CarrierId = carrier.id;
            Centre = SpatialActorPose.Foot(carrier);
            Started = start;
            Shape = shape;
            Id = id;
            Scale = shape.Scale(SpatialActorPose.Height(carrier), 0f);
        }

        internal void Confirm(in ShieldImpactReceipt hit)
        {
            if (Hits.Count == MaxHits) Hits.RemoveAt(0);
            Hits.Add(hit);
            if (!hit.Broken) return;
            Break = hit;
            Centre = hit.Centre;
            Scale = hit.SurfaceScale > 0f ? hit.SurfaceScale : Shape.Scale(SpatialActorPose.Height(Carrier), hit.Time - Started);
        }

        internal void Draw(List<SpatialVisualMeshInstance> meshes, double now)
        {
            for (int index = Hits.Count - 1; index >= 0; index--)
                if (now - Hits[index].Time > .29d) Hits.RemoveAt(index);
            Drawing ??= new WardSurfaceDrawing();
            float closing = EndedAt >= 0d ? Mathf.Clamp01((float)(now - EndedAt) / ClosingLife) : 0f;
            float scale = Scale * Mathf.Lerp(1f, .18f, closing * closing);
            Drawing.Draw(meshes, Shape.Pose(Centre, scale, Color.white), Carrier, Centre, (float)(now - Started),
                Mathf.Clamp01(Capacity), closing, Hits, Break, now, BreakLife);
        }

        internal void Dispose() => Drawing?.Dispose();
    }
}
