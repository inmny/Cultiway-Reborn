using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.PixelFx;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.WorldEffects;
using Friflo.Engine.ECS.Systems;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>已结算结果的短时画稿。主线程取两处锚点，现有法术工作池只算笔画。</summary>
internal sealed class ResultArt : BaseSystem, IWorldStateClearable, IInkTarget
{
    /// <summary>主形与可省的细节可以单独组合。时长按当地秒数。</summary>
    internal sealed class Cue(string name, float seconds, Pigment ink, InkPattern shape, InkPattern detail = null)
    {
        internal readonly string Name = name;
        internal readonly float Seconds = seconds;
        internal readonly Pigment Ink = ink;
        internal readonly InkPattern Shape = shape, Detail = detail;
    }

    /// <summary>起点可以是离体遗留、动作起脚处或另一位仍在场的人。</summary>
    private readonly struct Trace(Cue cue, double start, long owner, long sender, Vector2 origin)
    {
        internal readonly Cue Cue = cue;
        internal readonly double Start = start;
        internal readonly long Owner = owner, Sender = sender;
        internal readonly Vector2 Origin = origin;
    }

    private const int Capacity = 64, Density = 16, Half = 512;
    private static readonly Dictionary<long, List<Trace>> scenes = new();
    private readonly List<long> empty = new();
    private readonly SpellInkBatch batch = new();
    private PixelWorldCanvas front, back;
    private Transform root, current;
    private Vector2 offset, corner;
    private bool prepared;

    /// <summary>只有可追溯到实人的结果才入队。不同世界不争用名额，不保存人物引用。</summary>
    internal static void Show(Cue cue, Actor owner, Actor sender = null,
        (long Space, Vector2 Point, long Source)? start = null)
    {
        if (cue == null || RealmVisualManager.Instance?.VisualEnabled != true ||
            !FormationSpace.Together(owner, sender ?? owner, out var room, out var at, out var from)) return;
        long space = room?.InstanceId ?? 0;
        if (start.HasValue && start.Value.Space != space) return;
        if (room == null) at = SpatialActorPose.Foot(owner);
        var origin = start?.Point ?? InkPose.Project(at);
        double now = room?.Clock.LocalTime ?? World.world.getCurWorldTime();
        if (!scenes.TryGetValue(space, out var list)) scenes.Add(space, list = new(8));
        long source = sender?.id ?? 0;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var prev = list[i];
            if (prev.Owner != owner.id || prev.Cue != cue || prev.Sender != source) continue;
            if (now - prev.Start < .15) return;
            list.RemoveAt(i);
            break;
        }
        if (list.Count == Capacity) list.RemoveAt(0);
        list.Add(new Trace(cue, now, owner.id, source, origin));
        if (!PixelFxExport.Recording) return;
        var fact = new EffectEvent(EffectEventKind.WorldResult, now, PixelFxMeshView.Shared(at),
            PixelFxMeshView.Shared(at - (sender != null ? from : (Vector3)origin)), 1, -1, 0,
            start?.Source ?? source, owner.id, cue.Name);
        PixelFxExport.Note(cue.Name, 0, fact);
    }

    /// <summary>城册、失效访客和刚换界的人都不能借用原来的坐标。</summary>
    private static bool Resolve(long id, SubWorldRuntime room, out Vector2 point)
    {
        point = default;
        var actor = World.world.units.get(id);
        if (actor?.data?.id != id || !actor.isAlive()) return false;
        var worlds = ModClass.I.SubWorldManager;
        if (room == null)
        {
            if (worlds.IsAway(actor)) return false;
            point = InkPose.Project(SpatialActorPose.Foot(actor));
        }
        else
        {
            if (!worlds.Locate(actor, out var actual, out var foot) || room != actual) return false;
            point = InkPose.Project(foot);
        }
        return true;
    }

    protected override void OnUpdateGroup()
    {
        if (scenes.Count == 0 && front == null) return;
        var worlds = ModClass.I.SubWorldManager;
        long focus = worlds.FocusedInstanceId ?? 0;
        bool visible = RealmVisualManager.Instance?.VisualEnabled == true &&
            (focus != 0 || MapBox.isRenderGameplay() && !MapBox.isRenderMiniMap());
        try
        {
            foreach (var pair in scenes)
            {
                SubWorldRuntime room = null;
                if (pair.Key != 0 && !worlds.TryGet(pair.Key, out room)) { empty.Add(pair.Key); continue; }
                bool draw = visible && pair.Key == focus;
                if (draw)
                {
                    current = room == null ? PixelWorldCast.WorldEffectRoot(World.world) : worlds.EffectOrigin(pair.Key);
                    offset = current.position;
                }
                Collect(pair.Value, room, draw);
                if (pair.Value.Count == 0) empty.Add(pair.Key);
            }
            foreach (long id in empty) scenes.Remove(id);
            batch.Draw();
            if (batch.LastMarks > 0) { back.Publish(); front.Publish(); }
            else Release();
        }
        finally { prepared = false; current = null; empty.Clear(); batch.Reset(); }
    }

    /// <summary>同区只显示最近的几次动作。过远的连线随双方分离收回，绝不横穿地图。</summary>
    private void Collect(List<Trace> list, SubWorldRuntime room, bool draw)
    {
        double now = room?.Clock.LocalTime ?? World.world.getCurWorldTime();
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            float age = (float)(now - t.Start);
            var cue = t.Cue;
            var from = t.Origin;
            if (age < 0 || age >= cue.Seconds || !Resolve(t.Owner, room, out var at) ||
                t.Sender != 0 && !Resolve(t.Sender, room, out from))
            {
                list.RemoveAt(i);
                continue;
            }
            if (!draw) continue;
            var span = at - from;
            if (span.sqrMagnitude > 144) span = default;
            var pose = new InkPose(at + Vector2.up * .52f, span, Vector2.up, age, age / cue.Seconds, 1, (int)t.Owner);
            if (!batch.Crowded(at, 3) && batch.Add(this, cue.Shape, pose, cue.Ink, 4, false) && cue.Detail != null)
                batch.Add(this, cue.Detail, pose, cue.Ink, 4, true);
        }
    }

    /// <summary>整幅画共用前后两层。画布只存笔画，随取景整格平移。</summary>
    private void Prepare()
    {
        if (root != current) Release();
        root = current;
        Vector2 center = Vector2Int.RoundToInt((Vector2)World.world.camera.transform.position - offset);
        corner = center + new Vector2(-Half, Half);
        const int size = 2 * Half * Density;
        back ??= new PixelWorldCanvas(root, "余势·地", RenderSortingLayerNames.Objects_4, -90, size, size, Density);
        front ??= new PixelWorldCanvas(root, "余势·身", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        back.Place(center, false);
        front.Place(center, false);
        back.Clear();
        front.Clear();
    }

    bool IInkTarget.Visible(SpellInkBatch group, in InkPose pose, float margin, out float detail) =>
        group.InView(pose, offset, margin, out detail) && detail > .02f;

    void IInkTarget.Apply(InkLines lines)
    {
        if (lines.Marks.Count == 0) return;
        if (!prepared)
        {
            Prepare();
            prepared = true;
        }
        foreach (var mark in lines.Marks) mark.Draw(mark.Rear ? back : front, corner, Density);
    }

    private void Release()
    {
        back?.Dispose();
        front?.Dispose();
        back = front = null;
        root = null;
    }

    void IWorldStateClearable.ClearWorldState()
    {
        scenes.Clear();
        empty.Clear();
        batch.Reset(true);
        Release();
    }
}
