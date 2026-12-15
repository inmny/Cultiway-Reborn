using System;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>整阵共用一次起势与收势。每份独立记录真实出口和出手反馈。</summary>
internal sealed partial class SpellSourceRuntime(WorldSpellCast world)
{
    private const float RiseTime = .45f, FadeTime = .72f;

    internal readonly struct Ink(string deep, string belly, string face, string ridge, string wisp, string flash)
    {
        internal readonly string Deep = deep, Belly = belly, Face = face, Ridge = ridge, Wisp = wisp, Flash = flash;
    }

    /// <summary>较薄的上沿及片状云丝，断面比主体小，便于出现和散去。</summary>
    private static readonly Vector2[] Curl =
    [
        new(-1f,.25f), new(-.79f,-.35f), new(-.40f,-.69f), new(.02f,-.84f),
        new(.44f,-.59f), new(.76f,-.46f), new(1f,.03f), new(.64f,-.05f),
        new(.27f,-.27f), new(.05f,-.12f), new(-.22f,-.27f), new(-.52f,.02f),
    ];

    /// <summary>翻开的云腹留下不规则暗口，亮面只从开口内部透出。</summary>
    private static readonly Vector2[] Mouth =
    [
        new(-1f,0f), new(-.72f,-.42f), new(-.32f,-.66f), new(.20f,-.67f),
        new(.48f,-.40f), new(.86f,-.28f), new(1f,.08f), new(.79f,.28f),
        new(.50f,.24f), new(.28f,.59f), new(-.26f,.68f), new(-.57f,.38f),
    ];

    private readonly Vector2[] small = new Vector2[Curl.Length];
    private readonly Dictionary<int, Outlet> outlets = new();
    private readonly List<Group> groups = new();

    /// <summary>一组已受理的阵位从预备到散去只画一次主体。</summary>
    private sealed class Group(float begins, bool withdrawOnInterrupt, string material, SpellSource source)
    {
        internal readonly float Begins = begins;
        internal readonly bool WithdrawOnInterrupt = withdrawOnInterrupt;
        internal readonly SpellSource Source = source;
        internal readonly string Material = material;
        internal readonly Ink Colors = Palette(material);
        internal readonly List<Beat> Beats = new();
        internal int Cursor, Pending;
        internal float End = -1f, LastDraw = -1f;
        internal Rect Body;
        /// <summary>整阵的原始施放意图及这一轮借用的模型。</summary>
        internal CastAim Aim;
        internal ArtifactBodyDrawing.Body Borrowed;
        /// <summary>同一批出口锁住同一个实际移动宿主。</summary>
        internal SpellStation Station;
        internal float FigureHeight;
        internal Color FigureTint;
        /// <summary>按起手时的整阵朝向显化，人物转身和分拍弹道不再翻动法相。</summary>
        internal bool FigureFacesRight;
        internal Vector3 Centre;
        /// <summary>本次显化的虚门出口，数量不超过该阵的实际份数。</summary>
        internal Vector3[] Gates;
        // 移动门只随仍在候发或收势的阵位显示，避免已放行的门残留在旧位置。
        internal float MovingGateScale;
        internal bool Invalid;
        internal Binding Binding;
        internal float Pulse = -1f;
    }

    /// <summary>齐发的几个口共享本拍云体的中心和宽度。</summary>
    private sealed class Beat(float due)
    {
        internal readonly List<Outlet> Ports = new();
        internal int Pending;
        internal readonly float Due = due;
        internal float FinishedAt;
    }

    /// <summary>单个出口保存位置与回执。</summary>
    private sealed class Outlet(Group group, Beat beat, in CastStep step, SpellSource source)
    {
        internal readonly Group Owner = group;
        internal readonly Beat Beat = beat;
        internal readonly int Index = step.Index;
        internal readonly int Slot = step.FormationIndex;
        internal readonly Vector3 OriginalAim = step.Aim, OriginalOrigin = step.Origin;
        internal BindingMark Mark;
        internal Actor Victim;
        internal long VictimId;

        internal Vector3 Point = source.Outlet(step);
        internal readonly bool Vertical = source.Delivery is SpellDelivery.Drop or SpellDelivery.Overhead;
        internal float Near, End = -1f;
        internal bool Released;
        internal bool Prepared;
        internal float Opened;
    }

    /// <summary>是否还要保留仍在起手、维持或收势的施法源。</summary>
    internal bool Active => groups.Count > 0;

    /// <summary>画落雷时由同一云口确定可用的纵向通路。</summary>
    internal float? Height(int slot) => outlets.TryGetValue(slot, out var outlet) ? outlet.Owner.Source.Height : null;

    /// <summary>从已经验准的阵位建立一份起手计划，首拍起手时即可连贯显示。</summary>
    internal bool Plan(IReadOnlyList<CastStep> steps, SpellRecipe recipe, in CastAim aim, SpellEffectContext? trigger)
    {
        CastStep first = steps[0];
        var group = new Group(first.Start - recipe.Preparation, !first.IsFollowUp,
            recipe.Material, recipe.Source) { Pending = steps.Count, Aim = aim };
        if (SpellStation.Mobile(recipe.Source.Kind))
        {
            if (world.Local != null) return false;
            group.Station = SpellStation.Bind(world.Caster, recipe.Source.Kind);
            if (group.Station == null) return false;
        }
        if (recipe.Source.Kind == SpellSourceKind.Avatar)
            group.FigureFacesRight = world.Local != null
                ? ActorActionDisplay.ResolveFacing(aim.Forward, world.FacingRight)
                : ActorActionDisplay.FacesRight(world.Caster, aim.Forward);
        if (recipe.Source.Kind == SpellSourceKind.Gate && (recipe.Companions != null ||
            recipe.Source.Delivery is not (SpellDelivery.Drop or SpellDelivery.Overhead)))
        {
            if (recipe.Swarm == null) group.Gates = GateLocations(group, steps.Count);
            else group.MovingGateScale = Mathf.Clamp(recipe.Swarm.Extent * .25f / steps.Count, .19f, .68f);
        }
        if (recipe.Source.Kind is SpellSourceKind.Imprint or SpellSourceKind.Borrow &&
            !Bind(group, steps.Count, recipe.FollowPermission, trigger)) return false;
        Beat beat = null;
        foreach (CastStep step in steps)
        {
            if (beat == null || step.Start != beat.Due)
            {
                beat = new Beat(step.Start);
                group.Beats.Add(beat);
            }
            var outlet = new Outlet(group, beat, step, recipe.MemberAt(step.FormationIndex).Source);
            outlets.Add(step.Index, outlet);
            beat.Ports.Add(outlet);
            beat.Pending++;
        }
        groups.Add(group);
        return true;
    }

    /// <summary>确认出手前，出口仍跟随这一份的实际位置及当地时钟。</summary>
    internal void Prepare(SpellInstance part, float now)
    {
        if (!outlets.TryGetValue(part.Step.Index, out var outlet) || outlet.End >= 0f || outlet.Owner.End >= 0f)
            return;
        if (!outlet.Prepared)
        {
            outlet.Opened = now;
            if (outlet.Owner.Station is { } station && part.Recipe.Swarm is { Returns: > 0 })
                part.Station = (out Vector3 point) => station.Sample(world.FormationTime, out point);
        }
        outlet.Prepared = true;
        ResolveOutlet(outlet, part, now);
        part.SourceOutlet = outlet.Point;
        outlet.Near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.23f, 0f, part.Step.Start - (now - part.PausedSeconds)));
    }

    /// <summary>收到实发回执才点亮出口，最后一拍结束后整个来源才开始散去。</summary>
    internal void Finish(int slot, float now, bool released)
    {
        if (!outlets.TryGetValue(slot, out var outlet) || outlet.End >= 0f) return;
        outlet.End = now;
        outlet.Released = released && outlet.Owner.End < 0f;
        if (outlet.Released)
        {
            outlet.Owner.Pulse = now;
            if (outlet.Mark != null) outlet.Mark.Pulse = now;
            outlet.Owner.Borrowed?.Pulse(World.world.getCurWorldTime());
        }
        if (--outlet.Beat.Pending == 0) outlet.Beat.FinishedAt = now;
        if (--outlet.Owner.Pending == 0 && outlet.Owner.End < 0f) Retire(outlet.Owner, now);
    }

    /// <summary>被打断的整阵在原处收束，已经确认的出手仍可留下短促的余光。</summary>
    internal void Withdraw(float now, bool sourceAlive)
    {
        foreach (Group group in groups)
            if (group.End < 0f && (!sourceAlive || group.WithdrawOnInterrupt)) Retire(group, now);
    }

    /// <summary>只画整阵的施法源，再把局部出手反馈画在前面。</summary>
    internal void Draw(PixelWorldCanvas canvas, Func<Vector3, Vector2> project, float density, int seed, float now)
    {
        for (int index = groups.Count - 1; index >= 0; index--)
        {
            Group group = groups[index];
            if (group.End >= 0f && now - group.End >= FadeTime)
            {
                foreach (Beat beat in group.Beats)
                    foreach (Outlet outlet in beat.Ports) outlets.Remove(outlet.Index);
                groups.RemoveAt(index);
                continue;
            }
            group.FigureHeight = 0;
            if (now < group.Begins) continue;
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(group.Begins, group.Begins + RiseTime,
                group.End < 0f ? now : group.End));
            float fade = group.End < 0f ? 0f : Mathf.SmoothStep(0f, 1f, (now - group.End) / FadeTime);
            if (rise * (1f - fade) <= .008f) continue;

            if (group.LastDraw < 0f) group.Body = Guide(group, now, project);
            else if (group.End < 0f)
            {
                float move = 1f - Mathf.Exp((group.LastDraw - now) * 15f);
                group.Body = Blend(group.Body, Guide(group, now, project), move);
            }
            group.LastDraw = now;
            if (group.Binding != null)
            {
                DrawBindings(canvas, project, density, group, now, rise, fade);
                continue;
            }
            if (world.Local != null && group.Source.Kind == SpellSourceKind.Artifact)
                world.Models.Artifact(group.Aim.Source, group.Source.Expanded, age: now - group.Begins,
                    group.Pulse < 0 ? -1f : now - group.Pulse, rise * (1f - fade), draw: true);
            if (group.Source.Kind != SpellSourceKind.Cloud)
            {
                var layer = group.Source.Kind == SpellSourceKind.Array ? world.Visuals.RearSurface : canvas;
                DrawSource(layer, project, density, group, now, rise, fade);
                continue;
            }
            DrawBank(canvas, group, now, density, rise, fade, seed);
            foreach (Beat beat in group.Beats)
                foreach (Outlet outlet in beat.Ports) DrawBreach(canvas, project, outlet, now, density, seed, rise * (1f - fade));
        }
    }

    /// <summary>在确认出手的阵位和下一拍之间连续移动。未收到回执时，最多移到当拍云口。</summary>
    private static Rect Guide(Group group, float now, Func<Vector3, Vector2> project)
    {
        while (group.Cursor + 1 < group.Beats.Count && group.Beats[group.Cursor].Pending == 0)
            group.Cursor++;
        Beat next = group.Beats[group.Cursor];
        Rect destination = Bounds(next, project);
        if (group.Cursor == 0) return destination;
        Beat previous = group.Beats[group.Cursor - 1];
        float progress = Mathf.InverseLerp(previous.FinishedAt, Mathf.Max(next.Due, previous.FinishedAt + .12f), now);
        return Blend(Bounds(previous, project), destination, progress);
    }

    /// <summary>只在齐发时拓宽主体，逐发时主体宽度保持稳定。</summary>
    private static Rect Bounds(Beat beat, Func<Vector3, Vector2> project)
    {
        Vector2 low = project(beat.Ports[0].Point), high = low;
        foreach (Outlet outlet in beat.Ports)
        {
            Vector2 point = project(outlet.Point);
            low = Vector2.Min(low, point);
            high = Vector2.Max(high, point);
        }
        return new Rect(low, high - low);
    }

    /// <summary>中心和宽度一起插值，云体不会在相邻阵位间跳变。</summary>
    private static Rect Blend(Rect first, Rect second, float progress) =>
        new(Vector2.Lerp(first.position, second.position, progress), Vector2.Lerp(first.size, second.size, progress));

    /// <summary>云口在云腹，向上堆积云冠。宽阵向两侧增生云峰，保留每朵卷云的自然弧度。</summary>
    private void DrawBank(PixelWorldCanvas canvas, Group group, float now, float density, float rise, float fade, int seed)
    {
        float roll = (now - group.Begins) * 1.55f;
        float opacity = rise * (1f - fade);
        float unit = density * (group.Source.Expanded ? 1.35f : 1f);
        float breadth = (unit * 2.72f + group.Body.width * .54f) * Mathf.Lerp(.53f, 1f, rise);
        float depth = group.Body.height * .5f;
        float lift = unit * Mathf.Lerp(.40f, 1f, rise);
        Vector2 centre = group.Body.center + new Vector2(.13f * Mathf.Sin(roll) + fade * .67f,
            -.59f - fade * .44f + .07f * Mathf.Cos(roll)) * lift;
        Ink ink = group.Colors;
        float pulse = group.Pulse < 0f ? 0f : Mathf.Clamp01(1f - (now - group.Pulse) / .24f);
        // 用连续的厚度连接前后排出口。退场时云絮散开，避免把整个轮廓压扁。
        float scale = lift * (1f - fade * .36f);
        canvas.Disc(centre, breadth * .86f, depth + scale * .71f, ink.Deep, opacity);
        float spacing = Mathf.Max(unit * 1.12f, breadth / 9f);
        int half = Mathf.Min(9, Mathf.CeilToInt(breadth / spacing));
        for (int row = 0; row < 2; row++)
        {
            for (int i = -half; i <= half; i++)
            {
                float x = i * spacing + (row == 0 ? -.23f : .26f) * unit;
                float rim = Mathf.Clamp01((breadth - Mathf.Abs(x)) / unit);
                if (rim < .03f) continue;
                float across = x / breadth;
                float dome = 1f - across * across;
                float noise = PixelMotion.Noise(seed, i + 29 + row * 53);
                float phase = roll + noise * 4.7f + i * 1.9f;
                float curl = Mathf.Sin(phase);
                float radius = scale * Mathf.Sqrt(rim) * (.86f + noise * .35f);
                float height = row == 0 ? .59f + dome * (.47f + .22f * curl) : .47f + .12f * curl;
                Vector2 p = centre + new Vector2(x * (1f + fade * .25f) + scale * .12f * Mathf.Cos(phase),
                    (row == 0 ? -.56f * dome : .27f) * scale + (row == 0 ? -depth : depth) * dome);
                float h = radius * height;
                radius *= spacing / (unit * 1.12f);
                canvas.Disc(p, radius, h, ink.Deep, opacity);
                var lit = p - new Vector2(radius * .055f, h * .14f);
                canvas.Disc(lit, radius * .93f, h * .83f, ink.Belly, opacity);
                var crown = lit - new Vector2(radius * .12f, h * .25f);
                canvas.Disc(crown, radius * .77f, h * .61f, ink.Face, opacity * (row == 0 ? 1f : .52f));
                Paint(canvas, Curl, crown, radius * .73f, h * .69f, ink.Ridge,
                    opacity * (row == 0 ? .89f : .35f + pulse * .45f), phase);
                // 成对的卷边打破等距的外轮廓，暗部仍然连续。
                var rimPoint = lit + new Vector2(radius * -.63f, h * (.03f + curl * .19f));
                canvas.Disc(rimPoint, radius * .43f, h * .42f, ink.Face, opacity * .91f);
                Paint(canvas, Curl, rimPoint, radius * .39f, h * .41f, ink.Ridge, opacity * .84f, phase);
            }
        }
        for (int i = 0; i < 5; i++)
        {
            float t = Mathf.Repeat(roll * .23f + i * .39f, 1f);
            float side = i % 2 == 0 ? 1f : -1f;
            Vector2 wisp = centre + new Vector2(side * (breadth * .73f + unit * (t + fade)),
                scale * (.42f + .17f * i - .55f * t) + depth * .45f);
            Paint(canvas, Curl, wisp, unit * (.38f + .67f * t), scale * .23f,
                ink.Ridge, opacity * Mathf.Sin(t * Mathf.PI) * .77f, roll + i);
        }
        DrawMaterial(canvas, group, centre, new Vector2(breadth, scale + depth), density, opacity, roll, seed);
    }

    /// <summary>把出手的光限制在当拍云口。卷开的暗面比闪光保留得更久。</summary>
    private void DrawBreach(PixelWorldCanvas canvas, Func<Vector3, Vector2> project, Outlet outlet,
        float now, float density, int seed, float opacity)
    {
        float age = outlet.End < 0f ? 0f : now - outlet.End;
        float after = outlet.Released ? 1f - Mathf.SmoothStep(0f, 1f, age / .34f) : 0f;
        float opening = outlet.End < 0f && outlet.Owner.End < 0f ? outlet.Near * .20f : after;
        if (opening <= .01f) return;

        Vector2 point = project(outlet.Point);
        Ink color = outlet.Owner.Colors;
        float width = density * (.35f + opening * .55f + after * age * 2.9f);
        float depth = density * (.10f + opening * .35f);
        Paint(canvas, Mouth, point, width, depth, color.Deep, opacity * opening * .96f);
        Paint(canvas, Curl, point, width * .70f, depth * .60f, color.Wisp, opacity * after * .82f);
        float shine = after * Mathf.Clamp01(1f - age / .12f);
        Paint(canvas, Curl, point, width * .40f, depth * .32f, color.Flash, opacity * shine * .68f);
        for (int index = 0; index < 3 && after > .05f; index++)
        {
            float sample = PixelMotion.Noise(seed + outlet.Index, index * 3 + 123);
            float side = (index & 1) == 0 ? -1f : 1f;
            var motion = new Vector2(side * (1.10f + sample), -.53f - sample * .52f);
            Vector2 tip = point + motion * (density * (.32f + age * 4f));
            Vector2 root = tip - motion * (density * (.11f + sample * .16f) * after);
            canvas.Bar(root, tip, .82f + sample * .78f, color.Wisp, opacity * after * .70f);
        }
    }

    /// <summary>重用点位缓冲，按云团的实际像素密度把轮廓交给原版画层。</summary>
    private void Paint(PixelWorldCanvas canvas, Vector2[] contour, Vector2 centre, float width, float height,
        string color, float alpha, float roll = 0f)
    {
        for (int index = 0; index < small.Length; index++)
        {
            Vector2 facet = contour[index];
            float fold = Mathf.Sin(roll - facet.x * 2.6f) * .10f;
            small[index] = centre + new Vector2(facet.x * width, (facet.y + fold) * height);
        }
        canvas.Poly(color, alpha, small);
    }
}
