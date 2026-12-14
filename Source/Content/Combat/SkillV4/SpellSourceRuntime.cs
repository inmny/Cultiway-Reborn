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

    /// <summary>从云脊顶部开始顺时针围住下沉的云腹。每层的边缘错开以留出暗面。</summary>
    private static readonly Vector2[] Silhouette =
    [
        new(-1f,.05f), new(-.88f,-.37f), new(-.67f,-.52f), new(-.49f,-.88f),
        new(-.18f,-1f), new(.10f,-.85f), new(.31f,-.99f), new(.57f,-.78f),
        new(.69f,-.55f), new(.93f,-.36f), new(1f,.02f), new(.78f,.40f),
        new(.58f,.43f), new(.28f,.68f), new(-.09f,.60f), new(-.26f,.45f),
        new(-.62f,.48f), new(-.89f,.26f),
    ];

    /// <summary>内部受光面在右下角断开，露出向前翻卷的暗面。</summary>
    private static readonly Vector2[] Face =
    [
        new(-.91f,-.04f), new(-.69f,-.38f), new(-.52f,-.37f), new(-.43f,-.78f),
        new(-.13f,-.88f), new(.10f,-.63f), new(.32f,-.84f), new(.53f,-.67f),
        new(.64f,-.32f), new(.85f,-.19f), new(.80f,.04f), new(.60f,.19f),
        new(.43f,.08f), new(.24f,.30f), new(-.02f,.38f), new(-.20f,.22f),
        new(-.54f,.29f), new(-.67f,.12f),
    ];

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

    /// <summary>宽云上缘和下缘的采样数，云脊的波长仍用世界格衡量。</summary>
    private const int BankSamples = 41;
    private readonly Vector2[] bankBody = new Vector2[BankSamples * 2], bankFace = new Vector2[BankSamples * 2];
    private readonly Vector2[] large = new Vector2[Silhouette.Length], small = new Vector2[Curl.Length];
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
    private sealed class Outlet(Group group, Beat beat, in CastStep step)
    {
        internal readonly Group Owner = group;
        internal readonly Beat Beat = beat;
        internal readonly int Index = step.Index;
        internal readonly int Slot = step.FormationIndex;
        internal readonly Vector3 OriginalAim = step.Aim, OriginalOrigin = step.Origin;
        internal BindingMark Mark;
        internal Actor Victim;
        internal long VictimId;

        internal Vector3 Point = group.Source.Outlet(step);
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
        if (recipe.Source.Kind == SpellSourceKind.Avatar)
            group.FigureFacesRight = world.Local != null
                ? ActorActionDisplay.ResolveFacing(aim.Forward, world.FacingRight)
                : ActorActionDisplay.FacesRight(world.Caster, aim.Forward);
        if (recipe.Source.Kind == SpellSourceKind.Gate &&
            recipe.Source.Delivery is not (SpellDelivery.Drop or SpellDelivery.Overhead))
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
            var outlet = new Outlet(group, beat, step);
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
        if (!outlet.Prepared) outlet.Opened = now;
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

    /// <summary>画一次完整轮廓，云脊和薄云丝以连续时钟沿同一块云面滑动。</summary>
    private void DrawBank(PixelWorldCanvas canvas, Group group, float now, float density, float rise, float fade, int seed)
    {
        float roll = (now - group.Begins) * 2.35f;
        float opacity = rise * (1f - fade);
        float width = (density * (group.Source.Expanded ? 3.4f : 2.38f) + group.Body.width * .62f) * Mathf.Lerp(.58f, 1f, rise) * (1f + fade * .14f);
        float height = (density * (group.Source.Expanded ? 1.56f : 1.15f) + group.Body.height * .68f) * Mathf.Lerp(.49f, 1f, rise) * (1f - fade * .43f);
        Vector2 centre = group.Body.center + density * new Vector2(.16f * Mathf.Sin(roll) + fade * .70f,
            -.53f - fade * .42f + .09f * Mathf.Cos(roll * .72f));
        Ink color = group.Colors;
        if (group.Body.width >= density)
        {
            height += density * Mathf.Min(group.Body.width / density * .14f, .95f) * (1f - fade * .60f);
            DrawWideBank(canvas, centre, new Vector2(width, height), density, color, opacity, roll);
        }
        else DrawCompactBank(canvas, centre, width, height, color, opacity, roll, fade);
        DrawMaterial(canvas, group, centre, new Vector2(width, height), density, opacity, roll, seed);
    }

    /// <summary>逐拍移行时云脊在一团云内翻卷。</summary>
    private void DrawCompactBank(PixelWorldCanvas canvas, Vector2 centre, float width, float height,
        Ink color, float opacity, float roll, float fade)
    {
        Paint(canvas, Silhouette, centre, width, height, color.Deep, opacity * .98f, roll);
        Paint(canvas, Face, centre, width * .93f, height * .94f, color.Belly, opacity, roll);
        Paint(canvas, Face, centre + new Vector2(width * -.09f, height * -.24f), width * .75f, height * .67f,
            color.Face, opacity * .92f, roll + .25f);

        float flow = Mathf.Sin(roll * .65f);
        Paint(canvas, Curl, centre + new Vector2(width * (-.25f + .09f * flow), height * -.45f),
            width * .53f, height * .45f, color.Ridge, opacity * .69f, roll);
        Paint(canvas, Curl, centre + new Vector2(width * (.25f + .07f * flow), height * .09f),
            width * .57f, height * .40f, color.Face, opacity * .73f, roll);
        Paint(canvas, Curl, centre + new Vector2(width * (.75f + .08f * flow), height * (.17f - .29f * fade)),
            width * (.33f + fade * .12f), height * .26f, color.Ridge, opacity * .48f, roll);
    }

    /// <summary>宽阵沿整段云腹生长云脊，轮廓和亮面一起采样，保留圆肩和厚度。</summary>
    private void DrawWideBank(PixelWorldCanvas canvas, Vector2 centre, Vector2 size, float density, Ink color,
        float opacity, float roll)
    {
        for (int index = 0; index < BankSamples; index++)
        {
            float across = 2f * index / (BankSamples - 1) - 1f;
            float x = across * size.x;
            float worldX = x / density;
            // 两侧在约一格的距离内圆拢。阵位拉开时，中段增加云脊，边缘弧度仍接近普通云。
            float rim = Mathf.Clamp01((size.x - Mathf.Abs(x)) / (density * 1.20f));
            float shoulder = Mathf.Sqrt(rim * (2f - rim));
            float crest = Mathf.Cos(worldX * 1.85f + Mathf.Sin(worldX * .72f) * .63f - roll * .24f);
            float spine = Mathf.SmoothStep(0f, 1f, .5f + crest * .5f);
            float bodyRoll = Mathf.Sin(worldX * .91f + .65f + roll * .19f);
            float top = size.y * shoulder * (.62f + spine * (.34f + bodyRoll * .14f) + bodyRoll * .14f);
            float bottom = size.y * shoulder * (.48f + Mathf.Cos(worldX * 1.35f + roll * .23f) * .10f);
            float y = centre.y + density * Mathf.Sin(worldX * .88f - roll * .23f) * .12f;
            int opposite = bankBody.Length - 1 - index;
            bankBody[index] = new Vector2(centre.x + x, y - top);
            bankBody[opposite] = new Vector2(centre.x + x, y + bottom);
            bankFace[index] = new Vector2(centre.x + x * .95f, y - top * .91f);
            bankFace[opposite] = new Vector2(centre.x + x * .95f, y + bottom * (.30f + spine * .32f));
        }
        canvas.Poly(color.Deep, opacity * .98f, bankBody);
        canvas.Poly(color.Belly, opacity, bankFace);

        // 每片受光面的宽度由云脊决定。齐发时可以看见多个起伏连成一道云墙。
        int crests = Mathf.Clamp(Mathf.CeilToInt(size.x / (density * 1.28f)), 3, 11);
        for (int index = 0; index < crests; index++)
        {
            float along = (index + .5f) / crests;
            int sample = Mathf.RoundToInt(Mathf.Lerp(.06f, .94f, along) * (BankSamples - 1));
            Vector2 ridge = Vector2.Lerp(bankFace[sample], bankFace[bankFace.Length - 1 - sample], .46f);
            float lift = .80f + Mathf.Sin(index * 2.27f + roll * .58f) * .20f;
            Paint(canvas, Face, ridge, density * (.85f + .55f * lift), size.y * .50f * lift,
                color.Face, opacity * .81f, roll + index * .75f);
            float highlight = Mathf.InverseLerp(.67f, 1f, lift);
            Paint(canvas, Curl, ridge - Vector2.up * (size.y * .16f), density * (.48f + .35f * lift), size.y * .18f,
                color.Ridge, opacity * .49f * highlight, roll + index * .75f);
        }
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
        Vector2[] points = contour.Length == large.Length ? large : small;
        for (int index = 0; index < points.Length; index++)
        {
            Vector2 facet = contour[index];
            float fold = Mathf.Sin(roll - facet.x * 2.6f) * .10f;
            points[index] = centre + new Vector2(facet.x * width, (facet.y + fold) * height);
        }
        canvas.Poly(color, alpha, points);
    }
}
