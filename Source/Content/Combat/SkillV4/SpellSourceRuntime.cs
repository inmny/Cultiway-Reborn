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

        /// <summary>出口和法体画笔共用施法源的明暗层次。</summary>
        internal Pigment Pigment => new(Deep, Belly, Face, Ridge, Flash, Wisp);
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

    private static readonly Vector2[] small = new Vector2[Curl.Length];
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
        /// <summary>直接以各个出口的地图坐标跟随，云口高度不同也不会拉偏地影。</summary>
        internal Vector2 Foot;
        internal Vector2 CloudCentre;
        internal float CloudWidth;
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
    private sealed class Outlet(Group group, Beat beat, in CastStep step, SpellRecipe member)
    {
        internal readonly Group Owner = group;
        internal readonly Beat Beat = beat;
        internal readonly int Index = step.Index;
        internal readonly int Slot = step.FormationIndex;
        internal readonly string Material = member.Material;
        internal readonly Vector3 OriginalAim = step.Aim, OriginalOrigin = step.Origin;
        internal BindingMark Mark;
        internal Actor Victim;
        internal long VictimId;

        internal Vector3 Point = member.Source.Outlet(step);
        internal readonly bool Vertical = member.Source.Delivery is SpellDelivery.Drop or SpellDelivery.Overhead;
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
            group.Station = SpellStation.Bind(world.LocalCaster?.Person ?? world.Caster, recipe.Source.Kind, world.Local);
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
            var outlet = new Outlet(group, beat, step, recipe.MemberAt(step.FormationIndex));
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

            if (group.LastDraw < 0f || group.End < 0f)
            {
                float move = group.LastDraw < 0f ? 1f : 1f - Mathf.Exp((group.LastDraw - now) * 15f);
                group.Body = Blend(group.Body, Guide(group, now, project), move);
                if (group.Source.Kind is SpellSourceKind.Cloud or SpellSourceKind.Array)
                    group.Foot = Vector2.Lerp(group.Foot, Guide(group, now, static point => point).center, move);
            }
            group.LastDraw = now;
            if (group.Binding != null)
            {
                DrawBindings(canvas, project, density, group, now, rise, fade);
                continue;
            }
            if (world.Local != null && group.Source.Kind == SpellSourceKind.Artifact)
                world.Models.Artifact(group.Aim.Source, group.Source.Expanded, age: now - group.Begins,
                    group.Pulse < 0 ? -1f : now - group.Pulse, rise * (1f - fade), world.Visuals.Shade);
            if (group.Source.Kind != SpellSourceKind.Cloud)
            {
                var layer = group.Source.Kind == SpellSourceKind.Array ? world.Visuals.RearSurface : canvas;
                DrawSource(layer, project, density, group, now, rise, fade);
                continue;
            }
            var sky = world.Visuals.RearSurface;
            DrawBank(sky, group, now, density, rise, fade, seed);
            foreach (Beat beat in group.Beats)
                foreach (Outlet outlet in beat.Ports) DrawBreach(sky, project, outlet, now, density, seed, rise * (1f - fade));
        }
    }

    /// <summary>在确认出手的阵位和下一拍之间连续移动。未收到回执时，最多移到当拍云口。</summary>
    private static Rect Guide(Group group, float now, Func<Vector3, Vector2> project)
    {
        while (group.Cursor + 1 < group.Beats.Count && group.Beats[group.Cursor].Pending == 0)
            group.Cursor++;
        Beat next = group.Beats[group.Cursor];
        Rect destination = Envelope(group, group.Cursor, project);
        if (group.Cursor == 0) return destination;
        Beat previous = group.Beats[group.Cursor - 1];
        float progress = Mathf.InverseLerp(previous.FinishedAt, Mathf.Max(next.Due, previous.FinishedAt + .12f), now);
        return Blend(Envelope(group, group.Cursor - 1, project), destination, progress);
    }

    /// <summary>相隔很近的几拍共用云冠，较远的下一拍仍按出手回执引导整团云移动。</summary>
    private static Rect Envelope(Group group, int index, Func<Vector3, Vector2> project)
    {
        Beat current = group.Beats[index];
        Rect anchor = Bounds(current, project);
        if (group.Source.Kind != SpellSourceKind.Cloud) return anchor;
        Vector2 low = anchor.min, high = anchor.max;
        for (int direction = -1; direction <= 1; direction += 2)
        {
            for (int i = index + direction; i >= 0 && i < group.Beats.Count; i += direction)
            {
                Beat neighbour = group.Beats[i];
                float gap = Mathf.Abs(neighbour.Due - current.Due);
                if (gap >= .55f) break;
                float weight = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.16f, .55f, gap));
                Rect bounds = Bounds(neighbour, project);
                low = Vector2.Min(low, Vector2.Lerp(anchor.min, bounds.min, weight));
                high = Vector2.Max(high, Vector2.Lerp(anchor.max, bounds.max, weight));
            }
        }
        return new Rect(low, high - low);
    }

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

    /// <summary>云冠沿横向长出，前后排之间的距离只影响云底位置。远端云口用流雾连接。</summary>
    private void DrawBank(PixelWorldCanvas canvas, Group group, float now, float density, float rise, float fade, int seed)
    {
        float roll = (now - group.Begins) * 1.55f;
        float opacity = rise * (1f - fade);
        float unit = density * (group.Source.Expanded ? 1.35f : 1f);
        float breadth = (unit * 2.52f + group.Body.width * .5f) * Mathf.Lerp(.53f, 1f, rise);
        float scale = unit * Mathf.Lerp(.44f, 1.13f, rise) * (1f - fade * .34f);
        Vector2 centre = group.Body.center + new Vector2(.13f * Mathf.Sin(roll) + fade * .67f,
            -.46f - fade * .44f + .06f * Mathf.Cos(roll)) * scale;
        centre.y -= group.Body.height * .27f;
        group.CloudCentre = centre;
        group.CloudWidth = breadth;
        Vector3 shade = (Vector3)group.Foot + Vector3.forward * group.Source.Height;
        world.Visuals.Shade.Shadow(shade, breadth / density, scale / density + group.Body.height * .22f / density,
            .65f * opacity, outline: PixelShadow.Outline.Cloud);
        Ink ink = group.Colors;
        float pulse = group.Pulse < 0f ? 0f : Mathf.Clamp01(1f - (now - group.Pulse) / .24f);
        CloudMass(canvas, centre, breadth, scale, unit, roll, ink, opacity, pulse, fade, seed);
        DrawMaterial(canvas, group, centre, new Vector2(breadth, scale), density, opacity, roll, seed);
    }

    /// <summary>主线程共用云腹、云峰与卷须画稿。画布提交时立刻复制轮廓。</summary>
    private static void CloudMass(PixelWorldCanvas canvas, Vector2 centre, float breadth, float scale, float unit,
        float roll, Ink ink, float opacity, float pulse, float fade, int seed)
    {
        // 叠画连续的暗沿、背光面、受光面。三层取同一条起伏曲线，避免退场时只剩一圈亮点。
        CloudBand(canvas, centre, breadth, scale, roll, ink.Deep, .82f * opacity, 0f);
        CloudBand(canvas, centre, breadth, scale, roll, ink.Belly, opacity, .14f);
        CloudBand(canvas, centre, breadth, scale, roll, ink.Face, opacity, .43f);
        // 从中心向外添云峰。云层变宽时，原来的峰保留各自的相位和形状。
        float span = Mathf.Max(1.27f * unit, breadth / 10f);
        int half = Mathf.CeilToInt(breadth / span);
        for (int i = -half; i <= half; i++)
        {
            float noise = PixelMotion.Noise(seed, i + 29);
            float phase = roll + noise * 4.7f + i * 1.9f;
            float x = (i + .14f * Mathf.Cos(phase)) * span;
            float rim = Mathf.SmoothStep(0f, 1f, (breadth - Mathf.Abs(x)) / span);
            if (rim < .01f) continue;
            float dome = Mathf.Sqrt(Mathf.Clamp01(1f - x * x / (breadth * breadth)));
            float radius = span * rim * (.64f + .34f * noise);
            float height = scale * dome * rim * (.71f + .58f * noise + .12f * Mathf.Sin(phase));
            Vector2 crown = centre + new Vector2(x, -scale * dome * (.49f + .52f * noise));
            CloudFold(canvas, crown, radius, height, ink, opacity, phase, pulse);
            Vector2 shoulder = crown + new Vector2(-.57f * radius, height * (.25f + .28f * noise));
            CloudFold(canvas, shoulder, radius * .63f, height * .53f, ink, opacity, phase + 1f, pulse);
        }
        for (int i = 0; i < 5; i++)
        {
            float t = Mathf.Repeat(roll * .23f + i * .39f, 1f);
            float side = i % 2 == 0 ? 1f : -1f;
            Vector2 wisp = centre + new Vector2(side * (breadth * .73f + unit * (t + fade)),
                scale * (.42f + .12f * i - .55f * t));
            Paint(canvas, Curl, wisp, unit * (.38f + .67f * t), scale * .23f,
                ink.Ridge, opacity * Mathf.Sin(t * Mathf.PI) * .77f, roll + i);
        }
    }

    /// <summary>亮沿只铺在迎光的半边，另一半留给后面的云峰。</summary>
    private static void CloudFold(PixelWorldCanvas canvas, Vector2 point, float radius, float height,
        Ink ink, float opacity, float phase, float pulse)
    {
        canvas.Disc(point, radius, height, ink.Belly, opacity);
        Vector2 light = point - new Vector2(radius * .065f, height * .17f);
        canvas.Disc(light, radius * .94f, height * .85f, ink.Face, opacity);
        Vector2 lip = light - new Vector2(radius * .07f, height * .16f);
        canvas.Disc(lip, radius * .81f, height * .70f, ink.Ridge, opacity * .86f);
        canvas.Disc(light + new Vector2(radius * .06f, height * .11f),
            radius * .85f, height * .64f, ink.Face, opacity);
        Vector2 curl = lip - new Vector2(.24f * radius, .29f * height);
        Paint(canvas, Curl, curl, radius * .52f, height * .35f, ink.Wisp, opacity * (.46f + .38f * pulse), phase);
    }

    private static readonly Vector2[] bank = new Vector2[50];
    private readonly Vector2[] mistBand = new Vector2[18];

    /// <summary>沿同一云层的上下沿闭合轮廓。受光面在云腹留下随风起伏的阴影。</summary>
    private static void CloudBand(PixelWorldCanvas canvas, Vector2 centre, float width, float height, float roll,
        string color, float opacity, float inset)
    {
        int samples = bank.Length / 2;
        for (int i = 0; i < samples; i++)
        {
            float t = 2f * i / (samples - 1) - 1f;
            float dome = Mathf.Sqrt(1f - t * t);
            float x = t * (width - inset * height);
            float wave = Mathf.Sin(roll + t * 9f) * .12f + Mathf.Sin(t * 19f - roll) * .08f;
            bank[i] = centre + new Vector2(x, height * dome * (-1.21f + wave + inset * .31f));
            bank[bank.Length - 1 - i] = centre + new Vector2(x, height * dome * (.70f + wave - inset * 1.54f));
        }
        canvas.Poly(color, opacity, bank);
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
        Ink color = Palette(outlet.Material);
        Group group = outlet.Owner;
        Vector2 start = group.CloudCentre;
        start.x += Mathf.Clamp(point.x - start.x, -group.CloudWidth * .8f, group.CloudWidth * .8f);
        float length = Vector2.Distance(point, start) / density;
        if (length > .85f)
        {
            // 远端云口引出逐渐收细的雾带，端点始终落在实际出口。
            float phase = now * 4f + outlet.Index;
            Vector2 side = Vector2.Perpendicular(point - start).normalized;
            for (int i = 0; i < mistBand.Length / 2; i++)
            {
                float t = (float)i / (mistBand.Length / 2 - 1);
                float curl = Mathf.Sin(t * 6f + phase) * Mathf.Sin(t * Mathf.PI);
                Vector2 mist = Vector2.Lerp(start, point, t) + side * (density * .39f * curl);
                Vector2 edge = side * (density * (.09f + .54f * (1f - t) * (1f - t)));
                mistBand[i] = mist - edge;
                mistBand[mistBand.Length - 1 - i] = mist + edge;
            }
            canvas.Poly(color.Face, opacity * opening * .32f, mistBand);
        }
        float width = density * (.35f + opening * .55f + after * age * 2.9f);
        float depth = density * (.10f + opening * .35f);
        Paint(canvas, Mouth, point, width, depth, color.Belly, opacity * opening * .64f);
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
    private static void Paint(PixelWorldCanvas canvas, Vector2[] contour, Vector2 centre, float width, float height,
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
