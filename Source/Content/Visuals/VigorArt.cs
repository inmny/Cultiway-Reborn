using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.WorldEffects;
using Friflo.Engine.ECS.Systems;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content;

/// <summary>一次受理占一段可见时间。画面只读取本场真实脚点和高度，换界不带走旧翼和盾光。</summary>
internal sealed class VigorArt : BaseSystem, IWorldStateClearable
{
    /// <summary>只为有运气动作的在场者保留短时画层。</summary>
    private sealed class Trace
    {
        public Actor Owner;
        public SubWorldRuntime Space;
        public PixelWorldCanvas Layer;
        public double Start;
        public float Length, Side;
    }

    /// <summary>同一身体每种姿态最多一层，不给普通居民建画布。</summary>
    private static readonly Dictionary<(long Id, Vigor.Use Use), Trace> live = new();
    private readonly List<(long, Vigor.Use)> ended = new();

    /// <summary>动作受理只记时刻。真正可见时由主线程建立画布。</summary>
    internal static void Show(Actor owner, Vigor.Use use, float duration, float side = 0)
    {
        var key = (owner.id, use);
        if (!live.TryGetValue(key, out var trace))
        {
            if (live.Count >= 256) return;
            live.Add(key, trace = new Trace());
        }
        var worlds = ModClass.I.SubWorldManager;
        worlds.Locate(owner, out var space, out _);
        if (trace.Space != space) { trace.Layer?.Dispose(); trace.Layer = null; }
        trace.Space = space;
        trace.Owner = owner;
        trace.Start = worlds.TimeOf(owner);
        trace.Length = duration;
        trace.Side = side;
    }

    /// <summary>被击落或提前交还高度时收翼。</summary>
    internal static void Land(Actor owner)
    {
        if (owner?.data != null && live.TryGetValue((owner.id, Vigor.Use.Wings), out var trace))
            trace.Length = 0;
    }

    protected override void OnUpdateGroup()
    {
        Concord.Draw();
        if (live.Count == 0) return;
        var worlds = ModClass.I.SubWorldManager;
        foreach (var pair in live)
        {
            var trace = pair.Value;
            var a = trace.Owner;
            worlds.Locate(a, out var space, out var foot);
            float age = (float)(worlds.TimeOf(a) - trace.Start);
            if (a?.data?.id != pair.Key.Id || !a.isAlive() || space != trace.Space || age < 0 || age >= trace.Length)
            {
                trace.Layer?.Dispose();
                ended.Add(pair.Key);
                continue;
            }
            if (space == null ? !a.is_visible || !MapBox.isRenderGameplay() : worlds.FocusedInstanceId != space.InstanceId)
            {
                trace.Layer?.Hide();
                continue;
            }
            if (space == null) foot = Combat.SpatialActorPose.Foot(a);
            var root = space == null ? PixelWorldCast.WorldEffectRoot(World.world) : worlds.EffectOrigin(space.InstanceId);
            var layer = trace.Layer ??= new PixelWorldCanvas(root, "气脉", RenderSortingLayerNames.EffectsTop_5, 1, 128, 128, 16);
            layer.Place(new Vector2(foot.x, foot.y + foot.z), false);
            layer.Clear();
            float side = trace.Side == 0 ? (a.flip ? 1 : -1) : trace.Side;
            var centre = new Vector2(64, 64 - Combat.SpatialActorPose.Height(a) * 8);
            float t = age / trace.Length;
            if (pair.Key.Use == Vigor.Use.Wings) Wings(layer, centre, t, age);
            else Paint(layer, centre, pair.Key.Use, t, side);
            layer.Publish();
        }
        foreach (var id in ended) live.Remove(id);
        ended.Clear();
    }

    /// <summary>肩胛出力，外侧长羽先舒展，内侧短羽滞后。折返时保留暗边和羽间空隙。</summary>
    private static void Wings(PixelWorldCanvas art, Vector2 at, float t, float age)
    {
        float open = SmoothStep(0, 1, Clamp01(Min(t, 1-t) * 6));
        float beat = age * 9;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 root = at + new Vector2(sign * 3, -1);
            Vector2 elbow = root + new Vector2(sign * 13 * open, -open * (12 + 4 * Cos(beat)));
            for (int feather = 6; feather >= 0; feather--)
            {
                float u = feather / 6f;
                float sweep = Cos(beat - .6f - u);
                var hinge = Vector2.Lerp(elbow, root, u * .86f);
                Vector2 tip = hinge + new Vector2(sign * (25 - 11 * u), -13 + 29 * u - 10 * sweep) * open;
                Vector2 lower = hinge + new Vector2(sign * 1, 6 - u * 2) * open;
                art.Triangle(hinge, lower + Vector2.up, tip, "#71331D", .95f);
                art.Triangle(hinge, lower, Vector2.Lerp(hinge,tip,.91f), "#E68831", 1);
                art.Triangle(hinge, Vector2.Lerp(hinge, lower,.53f), tip, "#FFDB71", 1);
                art.Triangle(hinge, hinge + Vector2.up * 1.4f, Vector2.Lerp(hinge,tip,.7f), "#FFFBD0", 1);
                var spark = tip + new Vector2(sign * 2, 13 * Repeat(age * 2 + u, 1));
                art.Disc(spark, .85f, 1.35f, "#FFE586", open * .84f);
            }
            art.Triangle(root, elbow, elbow + Vector2.up * 5, "#EA923B", open);
            art.Triangle(root, elbow, elbow + Vector2.up * 2, "#FFFBD0", open);
        }
    }

    /// <summary>实际承力侧形成短弧。外放沿手臂方向收束，异色表示属性、偿还和掠夺。</summary>
    private static void Paint(PixelWorldCanvas art, Vector2 at, Vigor.Use use, float t, float side)
    {
        bool shield = use is Vigor.Use.Shell or Vigor.Use.Screen;
        string body = use switch
        {
            Vigor.Use.Fallen => "#AF305C", Vigor.Use.Restore => "#49DDA4",
            Vigor.Use.Aspect => "#FB6331", Vigor.Use.Screen => "#6CE4F8", _ => "#FFB038"
        };
        float fade = 1 - SmoothStep(0, 1, t);
        float radius = (shield ? 13 : 9) + 4 * t;
        for (int i = -7; i < 7; i++)
        {
            float angle = (i + .5f) * .18f;
            Vector2 normal = new(Cos(angle) * side, Sin(angle));
            Vector2 tangent = new(-normal.y, normal.x);
            Vector2 outer = at + normal * radius;
            Vector2 tail = outer - normal * (shield ? 5 : 3) - Vector2.right * side * (shield ? 0 : 6);
            art.Triangle(outer - tangent * 2, outer + tangent * 2, tail, body, fade);
            art.Disc(outer, 1.2f, 1.3f, "#FFF4BC", fade);
            if ((i & 1) == 0) art.Disc(outer + normal * (3 + t * 12), 1, 1, body, fade);
        }
        if (!shield)
        {
            Vector2 near = at + Vector2.right * side * 5, tip = at + Vector2.right * side * (17 + 9 * t);
            art.Triangle(near - Vector2.up * 3, near + Vector2.up * 3, tip, body, fade);
            art.Triangle(near - Vector2.up, near + Vector2.up, tip, "#FFFADB", fade);
        }
    }

    void IWorldStateClearable.ClearWorldState()
    {
        foreach (var trace in live.Values) trace.Layer?.Dispose();
        live.Clear();
        ended.Clear();
    }
}
