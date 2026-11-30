using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.EmberSickleShape;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>俯视下的同一片弯火，带薄落影、暗腹、翻亮的厚火面以及逐片脱落的余焰。</summary>
internal sealed class EmberSickleDrawing : IDisposable
{
    /// <summary>原版地图每格的绘制像素与局部画布尺寸。</summary>
    private const int Density = 12, Size = 104;

    /// <summary>画在暗底上的实色，从压暗的火腹到局部最亮的火芯。</summary>
    private const string Shadow = "#392021", Red = "#872623", Vermilion = "#C94322",
        Orange = "#F97826", Gold = "#FFC153", Core = "#FFF0A8";

    /// <summary>原版人物脚后、近侧遮挡与地表投影分别提交。</summary>
    private readonly PixelWorldCanvas ground, back, front;

    /// <summary>绘制使用和接触相同的世界起点及地图基轴。</summary>
    private Vector3 root;
    private Vector2 forward, side;
    private float airOffset;
    private readonly int seed;
    private readonly Vector2[] quad = new Vector2[4];
    /// <summary>相邻火脊共享的冠骨及贴地回卷边。</summary>
    private readonly Vector3[] crown = new Vector3[RibCount], hem = new Vector3[RibCount];

    /// <summary>画布边长和由阵位决定的火冠生长参数。</summary>
    private readonly int size;
    private readonly SpellAppearance appearance;
    /// <summary>巨相回扫经过的真实起刃姿态。</summary>
    private readonly FlamePose launch;

    /// <summary>建立一次施放中一直复用的三层原版画布。</summary>
    /// <param name="parent">专属施放的共同画布根。</param>
    /// <param name="root">带离地基准的实际出手位置。</param>
    /// <param name="forward">地图前送方向。</param>
    /// <param name="side">弧面展开方向。</param>
    /// <param name="seed">供本次碎片复现的稳定种子。</param>
    /// <param name="scale">实际火弧的平面倍率。</param>
    /// <param name="appearance">上卷火冠的倍率和成形时间。</param>
    internal EmberSickleDrawing(Transform parent, Vector3 root, Vector2 forward, Vector2 side, int seed,
        float scale, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        launch = EmberSickleShape.Motion[0].Spread(scale);
        size = Size + Mathf.CeilToInt(2f * Density * (8f * Mathf.Max(0f, scale - 1f) +
            1.25f * Mathf.Min(8f, Mathf.Max(0f, appearance.Target - 1f))));
        ground = new PixelWorldCanvas(parent, "火镰 · 脚边影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        back = new PixelWorldCanvas(parent, "火镰 · 火腹", RenderSortingLayerNames.Objects_4, -62, size, size, Density);
        front = new PixelWorldCanvas(parent, "火镰 · 近侧火缘", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        Place(root, forward, side);
    }

    internal void Place(Vector3 origin, Vector2 direction, Vector2 across)
    {
        root = origin;
        forward = direction;
        side = across;
        airOffset = Mathf.Max(0f, root.z - 1.5f);
        ground.Place(root, false);
        Vector2 air = (Vector2)root + Vector2.up * airOffset;
        back.Place(air, false);
        front.Place(air, false);
    }

    /// <summary>重绘起势、实物和退场，并从实际接触点画出一闪。</summary>
    /// <param name="pose">当前实际火弧或被截住的最后一拍。</param>
    /// <param name="at">本帧的世界秒数。</param>
    /// <param name="ended">接触窗口是否已经关闭。</param>
    /// <param name="fade">退场持续的秒数。</param>
    /// <param name="wall">若被阻挡，实际触面的来向。</param>
    /// <param name="touches">已发生的人物及挡面触点。</param>
    internal void Draw(FlamePose pose, float at, bool ended, float fade, Vector3 wall, IReadOnlyList<EmberSickleCast.Touch> touches)
    {
        ground.Clear();
        back.Clear();
        front.Clear();
        bool grand = appearance.Target > 3f;

        if (at < ReleaseAt)
        {
            float load = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.018f, ReleaseAt, at));
            pose = new FlamePose(at, Mathf.Lerp(.12f, pose.Lead, load), pose.Span * Mathf.Lerp(.32f, 1f, load),
                pose.Swell * Mathf.Lerp(.48f, 1f, load), pose.Roll * load, pose.Drift - .13f * (1f - load));
            if (grand)
            {
                PaintSweptFloor(pose, load * .8f, 0f);
                PaintCrests(pose, at, 0f, false);
                PaintPreparatoryHeel(load);
            }
            if (load > 0f) PaintFlame(pose, .78f * load, 0f);
        }
        else
        {
            float cool = ended ? Mathf.Clamp01((at - pose.Time) / fade) : 0f;
            bool blocked = wall.sqrMagnitude > .0001f;
            float swallow = grand ? .94f : .68f;
            if (cool < swallow)
            {
                float fold = Mathf.InverseLerp(grand && !blocked ? .27f : 0f, swallow, cool);
                float pull = Mathf.SmoothStep(0f, 1f, fold);
                FlamePose thinning = grand
                    ? new(at, Mathf.Lerp(pose.Lead, launch.Lead, pull), Mathf.Lerp(pose.Span, launch.Span, pull),
                        Mathf.Lerp(pose.Swell, launch.Swell * .42f, pull), pose.Roll * (1f - pull),
                        Mathf.Lerp(pose.Drift, launch.Drift, pull))
                    : new(at, pose.Lead + (blocked ? -.25f : .20f) * fold,
                        pose.Span * (1f - .19f * fold), pose.Swell * (1f - .88f * fold),
                        pose.Roll * (1f + .20f * fold), pose.Drift + (blocked ? 0f : .10f * fold));
                if (grand) PaintSweptFloor(thinning, 1f - pull, fold);
                PaintFlame(thinning, 1f - fold * .90f, fold);
                if (appearance.Target > 1f) PaintCrests(thinning, at, fold, blocked);
                if (grand && !ended)
                    PaintPreparatoryHeel(1f - Mathf.InverseLerp(ReleaseAt + .02f, ReachAt - .02f, at));
            }
            if (ended) PaintPeel(pose, cool, wall);
        }

        foreach (var touch in touches)
        {
            PaintTouch(touch, at - touch.Time);
            if (grand) PaintContactWake(touch, at - touch.Time);
        }
        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>贴着起刃处扬出刀跟，等真正的刃面跨过它再散去。</summary>
    /// <param name="amount">起势张开的程度或出刀后仍可见的余量。</param>
    private void PaintPreparatoryHeel(float amount)
    {
        for (int rib = 0; rib < RibCount - 1; rib++)
        {
            Vector3 edge = Point(rib, launch, root, forward, side, 1f, .55f);
            Vector3 next = Point(rib + 1, launch, root, forward, side, 1f, .55f);
            Vector3 turn = (Vector3)(-forward * .66f) + Vector3.forward * 1.48f;
            Panel(edge, next, next + turn, edge + turn, Red, amount * .92f);
            Panel(edge + turn * .58f, next + turn * .48f, next + turn, edge + turn, Gold, amount * .86f);
        }
    }

    /// <summary>沿已走过的弧腹压出暗地面，断焰时由同一刃口把暗纹卷回。</summary>
    /// <param name="pose">出手中的位置或向起刃处收拢的姿态。</param>
    /// <param name="alpha">地面暗面当前可见程度。</param>
    /// <param name="fold">回扫进度。</param>
    private void PaintSweptFloor(FlamePose pose, float alpha, float fold)
    {
        for (int rib = 0; rib < RibCount - 1; rib++)
        {
            Vector3 edge = Point(rib, pose, root, forward, side, 1f);
            Vector3 next = Point(rib + 1, pose, root, forward, side, 1f);
            Vector3 tail = Point(rib, launch, root, forward, side, -1f);
            Vector3 nextTail = Point(rib + 1, launch, root, forward, side, -1f);
            quad[0] = Project(tail, true);
            quad[1] = Project(edge, true);
            quad[2] = Project(next, true);
            quad[3] = Project(nextTail, true);
            ground.Poly(Shadow, alpha * .96f, quad);
            quad[0] = Project(Vector3.Lerp(edge, tail, .45f + .24f * fold), true);
            quad[3] = Project(Vector3.Lerp(next, nextTail, .45f + .24f * fold), true);
            ground.Poly(Red, alpha * .62f, quad);
            ground.Bar(Project(Vector3.Lerp(edge, tail, .36f), true), Project(Vector3.Lerp(next, nextTail, .36f), true),
                1.5f, Orange, alpha * (rib % 2 == 0 ? .76f : .42f));
        }
    }

    /// <summary>从真实迎风边错时掀起折叠火片，收势时让火冠贴回弧腹。</summary>
    /// <param name="pose">火弧当前的真实脊和近地刃口。</param>
    /// <param name="at">用于读取火冠的生长时间。</param>
    /// <param name="fold">当前的收折程度。</param>
    /// <param name="blocked">挡面截住时让片尖折回，不越过挡面。</param>
    private void PaintCrests(FlamePose pose, float at, float fold, bool blocked)
    {
        float rise = Mathf.Min(8f, appearance.At(at, appearance.Seconds) - 1f) * (1f - fold * fold);
        float travel = Mathf.InverseLerp(ReleaseAt, ReachAt, at);
        if (at < ReleaseAt && appearance.Target > 3f)
            travel = Mathf.InverseLerp(.02f, ReleaseAt, at) * .47f;
        if (appearance.Target > 3f)
        {
            PaintCrownSheet(pose, at, fold, blocked, rise, travel);
            return;
        }
        for (int rib = RibCount - 2; rib >= 0; rib--)
        {
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(travel * 2.2f - rib * .12f));
            float height = rise * open * (.48f + .13f * rib) *
                (.8f + .2f * Mathf.Sin(at * 32f - rib * .9f));
            if (height < .03f) continue;
            Vector3 edge = Point(rib, pose, root, forward, side, .9f, 1f);
            Vector3 next = Point(rib + 1, pose, root, forward, side, .9f, 1f);
            Vector3 baseMid = Vector3.Lerp(edge, next, .62f);
            float flare = (rib - 2.5f) * .15f * height;
            Vector3 tip = baseMid + (Vector3)(-forward * (height * (blocked ? .44f : .29f)) + side * flare) +
                Vector3.forward * height;
            Vector3 bend = Vector3.Lerp(edge, tip, .57f) + (Vector3)(-forward * (height * .40f) -
                side * (height * .12f));
            quad[0] = Project(edge);
            quad[1] = Project(bend);
            quad[2] = Project(tip);
            quad[3] = Project(next);
            float alpha = 1f - fold * .8f;
            back.Poly(Red, alpha, quad);
            // 火腹翻起时，低处连成整片，中间的折痕保留高低落差。
            quad[1] = Project(edge + Vector3.forward * (height * .40f) - (Vector3)(forward * (height * .30f)));
            quad[2] = Project(next + Vector3.forward * (height * .46f) - (Vector3)(forward * (height * .35f)));
            back.Poly(Vermilion, alpha, quad);
            quad[0] = Project(Vector3.Lerp(edge, next, .17f));
            quad[1] = Project(Vector3.Lerp(baseMid, bend, .89f));
            quad[2] = Project(tip);
            quad[3] = Project(Vector3.Lerp(baseMid, next, .35f));
            back.Poly(Orange, alpha, quad);
            quad[0] = Project(baseMid);
            quad[1] = Project(Vector3.Lerp(bend, tip, .64f));
            quad[2] = Project(Vector3.Lerp(tip, baseMid, .15f));
            quad[3] = Project(Vector3.Lerp(baseMid, tip, .43f));
            back.Poly(Gold, alpha * open, quad);
        }
    }

    /// <summary>从共用刃口翻开连续火面，各脊依次抬起，回扫时沿同一面收拢。</summary>
    /// <param name="pose">真刃或收回途中的形体。</param>
    /// <param name="at">经过的时间。</param>
    /// <param name="fold">收回进度。</param>
    /// <param name="blocked">是否被真实障碍截断。</param>
    /// <param name="rise">高度上限。</param>
    /// <param name="travel">展开进度。</param>
    private void PaintCrownSheet(FlamePose pose, float at, float fold, bool blocked, float rise, float travel)
    {
        float sweepDepth = Mathf.Max(0f, pose.Lead - launch.Lead);
        for (int rib = 0; rib < RibCount; rib++)
        {
            float across = (2f * rib / (RibCount - 1)) - 1f;
            float spread = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(travel * 1.9f - rib * .075f));
            float lift = rise * spread * (.38f + .38f * Mathf.Abs(across) + .14f * (1f - across) +
                .09f * Mathf.Sin(rib * 2.1f - at * 21f));
            Vector3 edge = Point(rib, pose, root, forward, side, 1f, 1f);
            Vector3 swept = Point(rib, launch, root, forward, side, -1f, -1f);
            crown[rib] = edge + (Vector3)(-forward * (lift * (blocked ? .54f : .17f + .26f * (1f - Mathf.Abs(across)))) +
                side * (across * lift * .35f)) + Vector3.forward * lift;
            hem[rib] = Vector3.Lerp(edge, swept, Mathf.Lerp(.85f, .21f, Mathf.Abs(across))) + Vector3.forward *
                (spread * (.15f * lift + .09f * sweepDepth));
        }

        float alpha = Mathf.Clamp01(travel * 2.5f) * (1f - fold);
        for (int rib = RibCount - 2; rib >= 0; rib--)
        {
            int next = rib + 1;
            Vector3 edge = Point(rib, pose, root, forward, side, 1f, 1f);
            Vector3 nextEdge = Point(next, pose, root, forward, side, 1f, 1f);
            Panel(hem[rib], hem[next], crown[next], crown[rib], Shadow, alpha);
            Panel(hem[rib], hem[next], Vector3.Lerp(nextEdge, crown[next], .48f),
                Vector3.Lerp(edge, crown[rib], .58f), Red, alpha * .94f);
            Panel(edge, nextEdge, crown[next], crown[rib], rib % 2 == 0 ? Vermilion : Red, alpha);
            Panel(Vector3.Lerp(edge, crown[rib], .36f), Vector3.Lerp(nextEdge, crown[next], .50f),
                crown[next], crown[rib], Orange, alpha);
            Panel(Vector3.Lerp(edge, crown[rib], .76f), Vector3.Lerp(nextEdge, crown[next], .86f),
                crown[next], crown[rib], Gold, alpha * .89f);
            Vector2 notch = Project(Vector3.Lerp(hem[rib], crown[rib], .65f));
            back.Bar(notch, Project(Vector3.Lerp(edge, crown[rib], .83f)), 2.5f,
                rib % 2 == 0 ? Orange : Gold, alpha * .7f);
            Vector3 seam = Vector3.Lerp(Vector3.Lerp(hem[rib], hem[next], .26f), crown[rib], .66f);
            Vector3 seamEnd = Vector3.Lerp(Vector3.Lerp(edge, nextEdge, .43f), crown[rib], .82f);
            back.Bar(Project(seam), Project(seamEnd), 2f, Shadow, alpha * .62f);
            back.Bar(Project(Vector3.Lerp(seam, seamEnd, .55f)), Project(seamEnd), 1.5f, Core, alpha * .73f);
        }
    }

    /// <summary>从真实触点倒卷一小截焰尾，提示刃已碰到目标。</summary>
    /// <param name="touch">已确认的触点。</param>
    /// <param name="age">距触点出现的秒数。</param>
    private void PaintContactWake(EmberSickleCast.Touch touch, float age)
    {
        if (age < 0f || age >= .31f) return;
        float progress = age / .31f;
        float alpha = 1f - progress;
        Vector2 contact = Project(touch.Point);
        Vector3 retreat = touch.Point - (Vector3)(forward * (.23f + progress * 1.25f));
        Vector3 bend = retreat + Vector3.forward * (.22f + progress * .48f);
        front.Bar(contact, Project(retreat), Mathf.Lerp(5f, 1f, progress), Red, alpha);
        front.Bar(contact, Project(bend), Mathf.Lerp(3f, 1f, progress), Orange, alpha);
        front.Bar(contact, Project(Vector3.Lerp(touch.Point, bend, .4f)), 2f, Gold, alpha);
    }

    /// <summary>把火冠相邻两根脊之间的四个角画成实色。</summary>
    /// <param name="first">近侧内角。</param>
    /// <param name="second">远侧内角。</param>
    /// <param name="third">远侧外角。</param>
    /// <param name="fourth">近侧外角。</param>
    /// <param name="color">火面的颜色。</param>
    /// <param name="alpha">火面的可见程度。</param>
    private void Panel(Vector3 first, Vector3 second, Vector3 third, Vector3 fourth, string color, float alpha)
    {
        quad[0] = Project(first);
        quad[1] = Project(second);
        quad[2] = Project(third);
        quad[3] = Project(fourth);
        back.Poly(color, alpha, quad);
    }

    /// <summary>由远缘画到近缘。上面从朱砂色翻亮，暗腹随厚度和退场露出来。</summary>
    /// <param name="pose">此帧抽到的火弧形体。</param>
    /// <param name="alpha">火体可见程度。</param>
    /// <param name="fold">退场时向内卷掉的程度。</param>
    private void PaintFlame(FlamePose pose, float alpha, float fold)
    {
        float thrust = Mathf.InverseLerp(ReleaseAt, ReachAt, pose.Time);
        for (int index = RibCount - 2; index >= 0; index--)
        {
            Vector3 near = Point(index, pose, root, forward, side);
            Vector3 far = Point(index + 1, pose, root, forward, side);
            float belly = 1f - Mathf.Abs(index - 2.5f) / 3f;
            Band(ground, index, pose, -1f, 1f, -1f, -1f, Shadow, alpha * (.12f + .16f * belly), true);
            Band(back, index, pose, -1f, 1f, -.86f, -.86f, Red, alpha);
            Band(back, index, pose, -1f, -1f, -1f, 1f, Red, alpha);
            Band(back, index, pose, -1f, 1f, 1f, 1f, Vermilion, alpha);

            float seam = -.30f + .30f * Mathf.Sin(index * 1.72f + 4.8f * thrust) + fold * .57f;
            float nextSeam = -.30f + .30f * Mathf.Sin((index + 1) * 1.72f + 4.8f * thrust) + fold * .57f;
            Band(back, index, pose, seam, 1f, 1f, 1f, Orange, alpha, nextLow: nextSeam);
            if (index is >= 1 and <= 4)
            {
                float bevel = Mathf.Clamp01(.38f + .29f * thrust - .28f * fold);
                float crest = bevel + .18f * Mathf.Sin((index + 1) * 2.1f - 5.4f * thrust);
                Band(back, index, pose, crest - belly * (.68f - .32f * fold), crest + .19f, 1f, 1f, Gold,
                    alpha * (1f - .44f * fold), nextLow: bevel - belly * .36f, nextHigh: bevel + .04f);
                if (index is 2 or 3 && fold < .36f)
                    Band(back, index, pose, crest - .26f, crest + .02f, 1f, 1f, Core, alpha * (1f - 2f * fold),
                        nextLow: bevel - .11f, nextHigh: bevel - .02f);
            }

            if ((near.y + far.y) * .5f <= root.y + .12f && index <= 3)
            {
                Band(front, index, pose, 1f, 1f, -1f, 1f, Red, alpha * (1f - .44f * fold));
                Band(front, index, pose, 1f, 1f, -.20f, 1f, index == 0 ? Vermilion : Orange,
                    alpha * (1f - .60f * fold));
                if (index is 2 or 3)
                    Band(front, index, pose, .72f, 1f, 1f, 1f, Orange, alpha * (1f - fold));
            }
        }
    }

    /// <summary>按同一对脊取一段轮廓。画地表时保留它正下方的位置。</summary>
    /// <param name="layer">当前画层。</param>
    /// <param name="index">较早的一根脊。</param>
    /// <param name="pose">当前火弧形体。</param>
    /// <param name="low">内侧边的位置。</param>
    /// <param name="high">外侧边的位置。</param>
    /// <param name="lowerFace">内边的高度。</param>
    /// <param name="upperFace">外边的高度。</param>
    /// <param name="color">当前可见面颜色。</param>
    /// <param name="alpha">当前可见程度。</param>
    /// <param name="floor">是否去掉高度以画地表投影。</param>
    /// <param name="nextLow">下一根脊的内边位置，缺省则保持同宽。</param>
    /// <param name="nextHigh">下一根脊的外边位置，缺省则保持同宽。</param>
    private void Band(PixelWorldCanvas layer, int index, FlamePose pose, float low, float high, float lowerFace, float upperFace,
        string color, float alpha, bool floor = false, float? nextLow = null, float? nextHigh = null)
    {
        quad[0] = Project(Point(index, pose, root, forward, side, low, lowerFace), floor);
        quad[1] = Project(Point(index, pose, root, forward, side, high, upperFace), floor);
        quad[2] = Project(Point(index + 1, pose, root, forward, side, nextHigh ?? high, upperFace), floor);
        quad[3] = Project(Point(index + 1, pose, root, forward, side, nextLow ?? low, lowerFace), floor);
        layer.Poly(color, alpha, quad);
    }

    /// <summary>从弧的真实翘边错时撕出薄火片，遇阻时朝来路散。</summary>
    /// <param name="pose">最后仍有接触的弧形。</param>
    /// <param name="cool">从断焰到散尽的进度。</param>
    /// <param name="wall">若有挡面，表示从火弧指向挡面的方向。</param>
    private void PaintPeel(FlamePose pose, float cool, Vector3 wall)
    {
        Vector2 retreat = (Vector2)wall;
        bool blocked = retreat.sqrMagnitude > .0001f;
        if (blocked) retreat.Normalize();
        for (int chip = 0; chip < 5; chip++)
        {
            int rib = chip + 1;
            float lag = .045f * ((chip + 1) % 3);
            float age = Mathf.InverseLerp(lag, .72f + .053f * chip, cool);
            if (age <= 0f || age >= 1f) continue;

            Vector3 start = Point(rib, pose, root, forward, side, .7f, .64f);
            Vector2 drift = forward * (.21f + .28f * PixelMotion.Noise(seed, chip)) + side * ((chip - 2) * .13f);
            if (blocked) drift -= retreat * (Mathf.Max(0f, Vector2.Dot(drift, retreat)) + .34f);
            Vector3 position = start + (Vector3)(drift * age) + Vector3.forward * (.48f * age - .16f * age * age);
            Vector2 sheet = side * (chip < 2 ? -.19f : .19f) + forward * .15f;
            Vector2 head = Project(position), tail = Project(position - (Vector3)(sheet * (1f - age)));
            float alpha = 1f - age;
            front.Bar(tail, head, Mathf.Lerp(1.2f, .35f, age), age < .42f ? Orange : Red, alpha);
            if (age < .32f) front.Box(head.x, head.y, 1f, 1f, Gold, alpha);
        }
    }

    /// <summary>只在真实碰点上亮一小块，短火屑沿接触方向散开。</summary>
    /// <param name="touch">引擎确认的触点和法线。</param>
    /// <param name="age">距该次接触过去的世界秒数。</param>
    private void PaintTouch(EmberSickleCast.Touch touch, float age)
    {
        if (age < 0f || age >= .125f) return;
        Vector2 direction = ((Vector2)touch.Normal).normalized;
        if (direction == Vector2.zero) direction = forward;
        bool blocked = touch.Target == 0;
        Vector2 tangent = new(-direction.y, direction.x);
        Vector2 at = Project(touch.Point);
        float fade = 1f - age / .125f;
        if (age < .052f)
        {
            front.Disc(at, 2.25f, 1.55f, Orange, fade);
            front.Disc(at, 1.23f, .84f, Core, fade);
        }
        for (int spark = -1; spark <= 1; spark++)
        {
            Vector2 shift = (direction * (blocked ? -1.6f : .8f) + tangent * (spark * 2.7f)) * age;
            Vector2 pixel = Project(touch.Point + (Vector3)shift + Vector3.forward * (1.8f * age));
            front.Box(pixel.x, pixel.y, 1f, 1f, spark == 0 ? Gold : Orange, fade);
        }
    }

    /// <summary>原版镜头以屏幕向上表示离地高度，影子仍停在地表。</summary>
    /// <param name="point">真实世界点及离地高度。</param>
    /// <param name="floor">是否投到地表。</param>
    private Vector2 Project(Vector3 point, bool floor = false) => new(size * .5f + (point.x - root.x) * Density,
        size * .5f - (point.y - root.y + (floor ? 0f : point.z - airOffset)) * Density);

    /// <summary>结束时收回三层画布。</summary>
    public void Dispose()
    {
        front.Dispose();
        back.Dispose();
        ground.Dispose();
    }
}
