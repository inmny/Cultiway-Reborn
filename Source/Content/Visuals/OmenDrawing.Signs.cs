using System.Collections.Generic;
using Cultiway.Core.Visuals;
using Cultiway.Core.Performance;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>一场共用一套投影。所有挂接点按父先子后的次序更新，远景仅略去小部件。</summary>
    private sealed class SignView
    {
        internal readonly ManifestForm[] Models;
        internal readonly Vector2[] Centers;
        internal readonly Figure[] Plan;
        internal readonly Passage[] Timing;
        /// <summary>已有完整境界或流派画法时，无需再为通用剪影生成模型和挂点。</summary>
        internal readonly Ascent Rise;
        internal readonly ManifestForm Body;
        internal readonly SignTerrain Ground;
        internal int Wet, Leaves, Stone, Structures, Reached;
        private readonly int[] poses, work;
        private readonly System.Action<int> project;

        internal SignView(OpportunityWorld world, Sign sign, List<System.Action> jobs)
        {
            var plan = sign.Drawing;
            Timing = sign.Timeline;
            Ground = sign.Field;
            Plan = plan;
            var src = sign.Source;
            if (src.Level is >= 1 and <= 4 && Rite.Forms.TryGetValue(src.Path, out var row))
                Rise = row[src.Level - 1];
            else if (sign.Settlement == null && src.Level > 0)
                Rise = Ascent.Find(src.SystemId, src.Level);
            if (Rise != null) return;
            Models = new ManifestForm[plan.Length];
            Centers = new Vector2[plan.Length];
            poses = new int[plan.Length];
            work = new int[plan.Length];
            project = Project;
            for (int i = 0; i < plan.Length; i++)
            {
                var model = ManifestForm.Resolve(world, sign.Source, plan[i], i == 0, jobs);
                // 锁定方案可能在两处引用相同外观，不能共写姿态寄存器。
                if (System.Array.IndexOf(Models, model, 0, i) >= 0)
                    model = new ManifestForm(sign.Source, plan[i], i == 0, jobs);
                Models[i] = model;
            }
            Body = Models[0];
        }

        private void Project(int index)
        {
            int i = work[index];
            Models[i].Project(poses[i]);
        }

        /// <summary>只并发尚未生成的独立曲面。完成屏障后才求父子挂点，不跨帧占有游戏对象。</summary>
        internal void Sample(float phase)
        {
            int count = 0, catalog = 0;
            for (int i = 0; i < Models.Length; i++)
            {
                poses[i] = Models[i].Select(Timing[i], phase);
                if (poses[i] < 0) continue;
                if (Models[i].UsesCatalog) catalog++;
                else work[count++] = i;
            }
            if (count == 0 && catalog == 0) return;
            var pool = SimulationWorkerPool.Instance;
            if (catalog == 0)
            {
                if (count == 1) Project(0);
                else pool.RunIndexed(0, count, project);
                return;
            }
            var ticket = count > 0 ? pool.BeginIndexed(0, count, project) : default;
            try
            {
                for (int i = 0; i < Models.Length; i++)
                    if (poses[i] >= 0 && Models[i].UsesCatalog) Models[i].Project(poses[i]);
            }
            finally
            {
                if (count > 0) { pool.Wait(ticket); pool.Complete(ticket); }
            }
        }
    }

    private static void PrepareModels(List<System.Action> jobs)
    {
        if (jobs.Count == 1) jobs[0]();
        else if (jobs.Count > 1) SimulationWorkerPool.Instance.RunIndexed(0, jobs.Count, i => jobs[i]());
    }

    internal static void DrawSigns(MapSpriteEffects floor, MapSpriteEffects sky, WorldIllumination light,
        OpportunityWorld world, bool map)
    {
        if (world.Signs.Count == 0) return;
        var manager = ModClass.I.SubWorldManager;
        long focus = manager?.FocusedInstanceId ?? 0;
        double now = World.world.getCurWorldTime();
        Vector2 offset = default;
        SubWorldGrid grid = null;
        if (focus != 0)
        {
            bool found = false;
            foreach (var space in manager.Worlds)
                if (space.InstanceId == focus)
                {
                    found = true;
                    grid = space.Grid;
                    offset = manager.WorldBounds(focus).min;
                    now = space.Clock.LocalTime;
                    break;
                }
            if (!found) return;
        }
        // 只收集本镜头能看到的地点。玩法表总额固定，按原顺序落笔，避免在第二遍重复查相位和视野。
        bool showRise = BreakthroughVisualManager.Instance?.Enabled != false;
        List<System.Action> jobs = null;
        int count = 0;
        for (int index = 0; index < world.Signs.Count; index++)
        {
            var sign = world.Signs[index];
            if (sign.Source.Space != focus || !showRise && sign.Source.Reason == Change.Rise) continue;
            float phase = sign.Phase(now);
            if (phase <= 0 || phase >= 1) continue;
            var at = offset + new Vector2(sign.Source.X, sign.Source.Y);
            if (!SpatialVisualEffects.IsRelevant(at, sign.Reach, map)) continue;
            if (sign.Paint is not SignView known || known.Plan != sign.Drawing)
                sign.Paint = new SignView(world, sign, jobs ??= new());
            visible[count++] = (index, at, phase);
        }
        if (jobs != null) PrepareModels(jobs);
        for (int i = 0; i < count; i++)
        {
            var (index, at, phase) = visible[i];
            var sign = world.Signs[index];
            PaintSign(floor, sky, light, sign, (SignView)sign.Paint, at, phase, grid, map);
        }
    }

    /// <summary>主线程帧内复用的序号与数值，不保留世界对象。</summary>
    private static readonly (int index, Vector2 foot, float phase)[] visible = new (int, Vector2, float)[MaxSigns];

    private static void PaintSign(MapSpriteEffects floor, MapSpriteEffects sky, WorldIllumination light,
        Sign sign, SignView view, Vector2 foot, float t, SubWorldGrid grid, bool map)
    {
        float a = SmoothStep(0, 1, t * 7) * SmoothStep(0, 1, (1 - t) * 5);
        float span = sign.Span;
        var hue = ManifestForm.Tint(view.Plan.Length > 1 && view.Plan[0].Surface == Patina.Natural ? view.Plan[1].Surface : view.Plan[0].Surface);
        var glow = Color.Lerp(hue, Color.white, .5f);
        float height = span * view.Timing[0].Height(t);
        // 造物近景先留出掌上工序，成品异象从其上方展开。地表响应与交互仍按原相位结算。
        if (!map && sign.Source.Reason == Change.Create)
        {
            float age = t * sign.Duration;
            float open = SmoothStep(0, 1, (age - .85f) / 1.25f);
            a *= open;
            span *= Lerp(.27f, 1, open);
            height = Max(height, 2.36f + span * view.Plan[0].Size * .53f);
        }
        var top = foot + Vector2.up * height;
        if (view.Rise == null)
        {
            view.Sample(t);
            for (int i = 0; i < view.Plan.Length; i++)
            {
                var part = view.Plan[i];
                var beat = view.Timing[i];
                if (i == 0)
                {
                    view.Centers[i] = top;
                    continue;
                }
                var pivot = view.Centers[part.Parent];
                var parent = view.Plan[part.Parent];
                var axis = view.Models[part.Parent].Mount(part.Mount, i % 2 == 0 ? 1 : -1);
                view.Centers[i] = pivot + axis * (parent.Size * span);
            }
        }
        int detail = map && view.Rise != null ? 2 : FormDetail.Native(new Bounds(foot, Vector3.one * span), World.world.camera);
        float width0 = view.Plan[0].Size * span;
        var principal = view.Timing[0];
        float reveal = principal.Grow(t) * (1 - principal.Leave(t));
        if (sign.Source.Kin is { Length: > 0 } heirs && sign.Source.Space == 0 && reveal > 0)
            Lineage(floor, sky, heirs, foot, span, glow, t, reveal);
        GroundResponse(floor, sky, light, view, sign, grid, foot, top, t, hue, detail, map);
        // 远处的地鸣仍可能扫过镜头，但无需绘制视野外的主体与手指。
        if (view.Rise != null && !map && !SpatialVisualEffects.IsRelevant(foot, 15)) return;
        if (sign.Body != null)
        {
            if (sign.Body.Ended) return;
            Limbs(floor, sky, sign, foot, t, map);
        }
        if (view.Rise is { } rise)
        {
            if (rise.Array != null) Unfold(floor, sky, sign.Source, rise, foot, t, map);
            else Ascend(floor, sky, rise, foot, t, map);
            return;
        }
        if (sign.Grounded && !map) return;
        sky.Stamp(Shade, top, width0 * 1.48f, Fade(hue, a * .42f * reveal));
        for (int i = view.Plan.Length - 1; i >= 0; i--)
        {
            var part = view.Plan[i];
            var center = view.Centers[i];
            var beat = view.Timing[i];
            float u = Clamp01((t - beat.Begin) / (beat.End - beat.Begin));
            if (u <= 0 || u >= 1) continue;
            float open = SmoothStep(0, 1, beat.Grow(t)), dissolve = beat.Leave(t);
            if (part.Duty is Role.Shell or Role.Foundation)
            {
                Vessel(floor, sky, view.Models[i],part.Duty,foot,top,part.Size*span,t,a*open*(1-dissolve),u);
                continue;
            }
            if (part.Duty == Role.Conduit && sign.Source.Reason == Change.Rise)
            {
                Channel(sky,view.Models[i],sign.Source,part,foot,top,span,t,i,a*open*(1-dissolve)*.94f,detail);
                continue;
            }
            if (i == 0)
            {
                float close = SmoothStep(0, 1, dissolve);
                bool returns = beat.Exit is Departure.Return or Departure.Settle;
                float scale = returns ? 1 - close * (beat.Exit == Departure.Return ? .91f : .62f) : 1;
                if (view.Plan[view.Plan.Length - 1].Duty == Role.Shell)
                    scale *= SmoothStep(0,1,(t-.29f)*3.4f);
                if (sign.Source.Form == Icon.Pearl && sign.Source.Reason == Change.Rise)
                    scale *= .58f+.42f*SmoothStep(0,1,(t-.16f)*2.7f);
                float intact = beat.Exit == Departure.Collapse ? 1 : 1 - close * close;
                Color lightColor = beat.Exit == Departure.Dim ? Color.Lerp(Color.white, new Color(.25f,.28f,.32f), close) :
                    Color.Lerp(Color.white, glow, close * .48f);
                view.Body.Draw(sky, center, width0 * scale, t, Fade(lightColor, a * intact * .97f));
                if (dissolve > 0 && beat.Exit != Departure.Collapse && beat.Exit != Departure.Dim)
                    Afterglow(sky, top, foot, width0, glow, beat.Exit, dissolve, sign.Source.Seed, detail);
                Glint(sky, center + view.Body.Crown * width0, glow,
                    a * Pow(Max(0, 1 - Abs(t - beat.Ready) * 11), 2), width0 * .34f);
                continue;
            }
            float alpha = a * open * (1 - dissolve) * (i == 1 ? .91f : .71f);
            float width = part.Size * span * (.26f + .74f * open) * (1 - .6f * dissolve);
            if (detail == 2 && width * World.world.camera.pixelHeight / (2 * World.world.camera.orthographicSize) < 1) continue;
            float extent = part.Motion switch
            {
                Gesture.Open => .13f + .87f * open,
                Gesture.Gather => 1.5f - .67f * open,
                Gesture.Burst => .1f + .9f * (1 - Pow(1 - u, 11)) + .5f * dissolve,
                Gesture.Fade => 1 - .32f * u,
                _ => .67f + .33f * open
            };
            if (part.Link >= 0 && detail < 2)
                Filament(sky, view.Centers[part.Link], center, .067f, Fade(glow, alpha * .67f));
            int count = part.Count;
            float radius = span * extent * (.45f + .09f * (i % 4));
            for (int j = 0; j < count; j++)
            {
                float x = count == 1 ? 0 : j / (count - 1f) * 2 - 1;
                float angle = j * 2 * PI / count + i * .72f;
                if (part.Motion == Gesture.Open) angle *= .65f + .35f * open;
                if (part.Motion == Gesture.Gather) angle += .45f * (1 - open);
                var delta = part.Layout switch
                {
                    Spread.Fan => new Vector2(Sin(x * 1.72f), Cos(x * 1.72f) * .83f),
                    Spread.Crown => new Vector2(x, .83f - .41f * x * x),
                    Spread.Spiral => Orbit(angle + u * 1.4f, 1 + x * .31f, .64f),
                    Spread.Branch => new Vector2((j % 2 == 0 ? -1 : 1) * (.8f - .25f * x), x * .74f),
                    Spread.Ridge => new Vector2(x * 1.28f, -.46f + .18f * Sin(j * 5.3f)),
                    _ => Orbit(angle, 1, .53f)
                };
                if (part.Motion == Gesture.Descend) delta.y += 1 - open;
                if (part.Motion == Gesture.Rise) delta.y -= .52f * (1 - open);
                if (beat.Exit == Departure.Collapse) delta.y -= u * u * .57f;
                float sweep = .11f * Sin(u * 7 + j * .45f);
                float depth = Sin(u * PI * 2 + j * 2.4f);
                var p = center + delta * radius * (1 + sweep);
                if (part.Motion is Gesture.Open or Gesture.Burst)
                    p = Vector2.Lerp(center, p, open);
                if (beat.Exit is Departure.Return or Departure.Settle)
                    p = Vector2.Lerp(p, foot, dissolve * dissolve);
                float turn = part.Layout == Spread.Fan ? -x * 79 : part.Layout == Spread.Spiral ? angle * Rad2Deg - 90 : 0;
                float size = width * (.88f + .19f * Cos(j * 4.1f)) * Min(1, 9f / count);
                view.Models[i].Draw(sky, p, size, t, Fade(Color.white, alpha * (.8f + .18f * depth)), turn);
                if (detail < 2 && i == 1 && (open < 1 || dissolve > 0))
                {
                    var source = part.Motion == Gesture.Gather ? p : foot;
                    var target = part.Motion == Gesture.Gather ? top : p;
                    var m = Vector2.Lerp(source, target, open);
                    Filament(sky, m, Vector2.Lerp(source, target, Max(0, open - .17f)), .062f, Fade(glow, alpha));
                }
                if (part.Surface == Patina.Storm && j % 2 == 0)
                    Conduct(sky,Vector2.Lerp(top,p,.17f),p,Aspect.Storm,u,j,span,Silver,alpha,detail<2);
                if (detail < 2 && (j + i) % 3 == 0) Glint(sky, p, glow, .57f * alpha, size * .48f);
            }
        }
    }

    /// <summary>结构始终完整。余光归入实物、沿门楼散成云气，或随灵影上升。</summary>
    private static void Afterglow(MapSpriteEffects sky, Vector2 top, Vector2 foot, float span, Color hue,
        Departure exit, float t, int seed, int detail)
    {
        float pulse = Sin(t * PI);
        bool mist = exit == Departure.Mist;
        bool bind = exit is Departure.Return or Departure.Settle;
        int count = detail == 2 ? 7 : mist ? 19 : 28;
        for (int j = 0; j < count; j++)
        {
            float w = PixelMotion.Noise(seed, j + 1);
            float u = Clamp01((t - .28f * w) / .72f);
            float angle = j * 2.39996f + (bind ? u * 2 : u * .55f);
            var offset = Orbit(angle, span * (.22f + .31f * w), mist ? .32f : .77f);
            var p = bind ? Vector2.Lerp(top + offset, foot, u) :
                top + offset * (1 + .34f * u) + Vector2.up * (u - .36f) * span * (mist ? .72f : .44f);
            float alpha = Sin(PI * u) * (.45f + .42f * w);
            sky.Stamp(Shade, p, span * (mist ? .48f : .125f), Fade(hue, alpha * (mist ? .42f : .57f)));
            if (!mist || j % 3 == 0) sky.Stamp(Star, p, span * (.025f + .045f * w), Fade(Color.white, alpha));
        }
        if (bind) sky.Stamp(Shade, foot, span * (.55f + .4f * t), Fade(hue, pulse * .9f));
    }

    /// <summary>只连接当时在场且当前仍在同一世界的直系后人。远处仅表现传承方向。</summary>
    private static void Lineage(MapSpriteEffects floor, MapSpriteEffects sky, long[] heirs, Vector2 foot,
        float span, Color glow, float time, float alpha)
    {
        foreach (long id in heirs)
        {
            if (!EffectAnchor.Person(id).Project(0, default, out var end)) continue;
            var delta = (Vector2)end - foot;
            bool reaches = delta.sqrMagnitude < span * span * 4;
            var edge = foot + Vector2.ClampMagnitude(delta, span * 2);
            float phase = SmoothStep(0, 1, (time - .32f) * 3);
            var front = Vector2.Lerp(foot, edge, phase);
            Filament(floor, foot, front, .094f, Fade(glow, alpha * .63f));
            sky.Stamp(Star, front, span * .065f, Fade(glow, alpha));
            if (reaches && phase >= .98f)
                floor.Stamp(RealmSeal(2), edge, 3.4f, Fade(glow, alpha));
        }
    }
}
