using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用飞雷和铁面回闪画出一次击铜。巨相的电带从实际触点展开再收回。</summary>
internal sealed class WallSparkDrawing : IDisposable
{
    /// <summary>沿用地图附近的像素尺度，局部画布随雷头移动。</summary>
    private const int Density = 12;
    /// <summary>巨相发力时的外观倍率上限，保证电带留在画布内。</summary>
    private const float MaxForm = 8f;

    /// <summary>雷光从深蓝外缘、实色侧面过渡到浅青与白芯。</summary>
    private const string Dark = "#272D70", Blue = "#5267DB", Light = "#8DDBFE", Core = "#F1FCFF";
    /// <summary>巨相电带的浅蓝本色，透过它仍能看见地形。</summary>
    private const string Ribbon = "#B5DEFF";

    /// <summary>当前画层、图案种子和画布在地图上的投影中心。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly int seed;
    private readonly int size;
    private readonly SpellAppearance appearance;
    private Vector2 centre;

    /// <summary>一条回闪在画布上的折点，按从墙面向外的顺序排列。</summary>
    private readonly Vector2[] wallPath = new Vector2[7];

    /// <summary>创建原版地图上方的透明像素层。</summary>
    /// <param name="root">施放的游戏画层根。</param>
    /// <param name="seed">这次施放的图案编号。</param>
    /// <param name="appearance">墙闪的大小与增长时长。</param>
    internal WallSparkDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        size = appearance.Target > 1f ? 360 : 56;
        canvas = new PixelWorldCanvas(root, "击铜 · 飞雷与墙闪", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
    }

    /// <summary>按真实出手方向画原来的整身收力、前倾和回正。</summary>
    /// <param name="actor">画姿态的施术者。</param>
    /// <param name="renderer">施术者的原版整身贴图。</param>
    /// <param name="forward">出手方向。</param>
    /// <param name="time">这一份法术的局部时间。</param>
    /// <param name="windup">蓄势到出手的秒数。</param>
    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, float windup)
    {
        if (time < 0f || time >= windup + .18f || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, windup, time) * (1f - Mathf.InverseLerp(windup, windup + .05f, time));
        float drive = Mathf.InverseLerp(windup - .025f, windup + .04f, time) *
            (1f - Mathf.InverseLerp(windup + .04f, windup + .18f, time));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)forward * (.18f * drive - .1f * pull),
            renderer.sprite.bounds.size.y * scale * .58f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(forward.x) > .02f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>起手时，身前两截冷光逐渐合成一粒硬亮芯。</summary>
    /// <param name="point">人物身前的初始发射点。</param>
    /// <param name="forward">地图上的出手方向。</param>
    /// <param name="progress">离手前经过的比例。</param>
    internal void Gather(Vector3 point, Vector2 forward, float progress)
    {
        Begin(point);
        Vector2 axis = new(forward.x, -forward.y), pixel = Screen(point);
        Vector2 side = new(-axis.y, axis.x);
        float gap = Mathf.Lerp(3f, 1f, progress);
        if (appearance.Target > 1f)
            DrawApproach(pixel, axis, Mathf.Lerp(3f, 10f, progress), 0f, .38f + progress * .37f);
        Stroke(pixel - axis * 2f + side * gap, pixel + axis * 1.2f, 1f, .58f, .42f + progress * .58f, progress);
        canvas.Box(pixel.x - side.x * gap, pixel.y - side.y * gap, 1f, 1f, Blue, .54f + progress * .46f);
        canvas.Publish();
    }

    /// <summary>始终以真实前沿画出不断线的亮头，让压折留在尾部。</summary>
    /// <param name="launch">真正离手的位置。</param>
    /// <param name="tip">本帧雷头前沿。</param>
    /// <param name="forward">出手方向。</param>
    /// <param name="age">离手后的世界秒数。</param>
    /// <param name="windup">实际蓄势的世界秒数。</param>
    internal void Travel(Vector3 launch, Vector3 tip, Vector2 forward, float age, float windup = WallSparkCast.ReleaseAt)
    {
        Begin(tip);
        float length = Mathf.Min(Vector2.Distance(launch, tip) + .08f, .95f + .13f * Mathf.Sin(age * 21f));
        if (appearance.Target > 1f)
        {
            Vector2 axis = new(forward.x, -forward.y);
            float span = Mathf.Min(Vector2.Distance(launch, tip), .8f + .42f * FormAt(age + windup));
            DrawApproach(Screen(tip), axis, span * Density, age, .94f);
        }
        DrawHead(tip, forward, length, age, 1f);
        canvas.Publish();
    }

    /// <summary>在真实停点收线。只有确实触到原铁墙时才从墙面回闪。</summary>
    /// <param name="launch">原雷头发射点，用于重描已经飞过的路径。</param>
    /// <param name="head">雷头停止时的中心。</param>
    /// <param name="point">真实停止或触到的表面位置。</param>
    /// <param name="forward">雷头来向。</param>
    /// <param name="away">墙面朝外方向。</param>
    /// <param name="discharged">实际碰到选中的铁墙并出力。</param>
    /// <param name="middle">墙外主枝的真实端点。</param>
    /// <param name="left">左侧短枝的端点。</param>
    /// <param name="right">右侧短枝的端点。</param>
    /// <param name="progress">停住后退光的比例。</param>
    /// <param name="elapsed">从起手起经过的世界秒数。</param>
    internal void Finish(Vector3 launch, Vector3 head, Vector3 point, Vector2 forward, Vector2 away, bool discharged,
        Vector3 middle, Vector3 left, Vector3 right, float progress, float elapsed)
    {
        Begin(point);
        float wake = 1f - Mathf.SmoothStep(0f, 1f, progress / (discharged ? .32f : .5f));
        if (wake > 0f)
        {
            Vector3 tip = discharged ? point : head;
            float length = Mathf.Lerp(.19f, .77f, wake);
            if (appearance.Target > 1f)
                length = Mathf.Min(length, Vector2.Distance(launch, tip) + .08f);
            DrawHead(tip, forward, length, .19f + progress, wake);
        }
        if (discharged)
        {
            Vector3 foot = new(point.x, point.y, .045f);
            if (appearance.Target > 1f)
            {
                DrawGrand(point, foot, middle, forward, away, progress, FormAt(elapsed));
            }
            else
            {
                DrawBranch(foot, left, progress, .07f, -.84f, .86f);
                DrawBranch(foot, right, progress, .13f, .71f, .72f);
                DrawBranch(foot, middle, progress, 0f, .92f, 1.32f);
                float hot = 1f - Mathf.SmoothStep(0f, 1f, progress / .39f);
                Vector2 face = Screen(point), basePixel = Screen(foot);
                Vector2 tangent = new(away.y, away.x);
                if (hot > 0f)
                {
                    Stroke(face, basePixel, 1.65f, .88f, hot, hot);
                    Stroke(face - tangent * 2.4f, face + tangent * 2.8f, 1.55f, .84f, hot, hot);
                    canvas.Disc(face, 2.1f, 1.8f, Core, hot);
                }
            }
        }
        canvas.Publish();
    }

    /// <summary>将外观增长换成电带的铺开程度。</summary>
    /// <param name="elapsed">本次击铜经过的世界秒数。</param>
    private float FormAt(float elapsed) => Mathf.Sqrt(Mathf.Min(MaxForm, appearance.At(elapsed, appearance.Seconds)));

    /// <summary>沿入射路线画一截电尾，越靠近实际雷头越亮。</summary>
    /// <param name="tip">雷头在画布上的前沿。</param>
    /// <param name="axis">在画布上的前进方向。</param>
    /// <param name="span">电尾的像素长度。</param>
    /// <param name="age">用于尾部偏折的世界秒数。</param>
    /// <param name="alpha">电尾的整体亮度。</param>
    private void DrawApproach(Vector2 tip, Vector2 axis, float span, float age, float alpha)
    {
        Vector2 side = new(-axis.y, axis.x);
        float bend = Mathf.Sin(age * 38f + PixelMotion.Noise(seed, 5) * 6f) * Mathf.Min(span * .11f, 3f);
        Vector2 tail = tip - axis * span;
        Vector2 knee = tip - axis * (span * .58f) + side * bend;
        Vector2 neck = tip - axis * (span * .26f) - side * (bend * .42f);
        DrawRibbon(tail, knee, 1.15f, alpha * .42f);
        DrawRibbon(knee, neck, 1.8f, alpha * .73f);
        DrawRibbon(neck, tip, 2.45f, alpha);
    }

    /// <summary>先在墙面铺受光，再画回折和贴地短闪，最后压亮实际触点。</summary>
    /// <param name="point">雷头实际撞到墙面的点。</param>
    /// <param name="foot">撞点的贴地位置。</param>
    /// <param name="middle">主枝实际到达的地面端点。</param>
    /// <param name="forward">出手时的地图方向。</param>
    /// <param name="away">墙面朝外的方向。</param>
    /// <param name="progress">触墙后的经过比例。</param>
    /// <param name="form">巨相当前铺开的尺度。</param>
    private void DrawGrand(Vector3 point, Vector3 foot, Vector3 middle, Vector2 forward, Vector2 away, float progress,
        float form)
    {
        float contact = 1f - Mathf.SmoothStep(0f, 1f, progress / .24f);
        if (contact > 0f) DrawWallLight(point, away, progress, contact);
        DrawWallArc(point, middle, forward, away, progress, form);

        float ground = 1f - Mathf.SmoothStep(0f, 1f, progress / .32f);
        if (ground > 0f)
        {
            Vector2 start = Screen(foot), end = Screen(middle), face = Screen(point);
            Vector2 knee = Vector2.Lerp(start, end, .43f) + Vector2.up * Mathf.Min(1.8f, (end - start).magnitude * .18f);
            DrawRibbon(face, start, 1.45f, ground * .75f);
            DrawRibbon(start, knee, 1.5f, ground * .76f);
            DrawRibbon(knee, end, 1.05f, ground * .6f);
            canvas.Disc(face, 3.5f + .36f * form, 2.55f, Light, ground * .92f);
            canvas.Disc(face, 1.95f + .25f * form, 1.6f, Core, contact);
        }
    }

    /// <summary>让受光沿碰到的铁面短暂铺开，并收在这一墙格内。</summary>
    /// <param name="point">墙格边缘的实际撞点。</param>
    /// <param name="away">墙面朝外的方向。</param>
    /// <param name="progress">触墙后的经过比例。</param>
    /// <param name="contact">撞点余光。</param>
    private void DrawWallLight(Vector3 point, Vector2 away, float progress, float contact)
    {
        bool vertical = Mathf.Abs(away.x) >= Mathf.Abs(away.y);
        Vector3 along = vertical ? Vector3.up : Vector3.right;
        float hit = vertical ? point.y : point.x;
        float cell = Mathf.Floor(hit - (vertical ? away.y : away.x) * .08f);
        float reach = Mathf.Lerp(.24f, .83f, Mathf.SmoothStep(0f, 1f, progress / .13f));
        Vector3 face = point - (Vector3)away * .08f;
        Vector2 start = Screen(face + along * (Mathf.Max(cell, hit - reach) - hit));
        Vector2 end = Screen(face + along * (Mathf.Min(cell + 1f, hit + reach) - hit));
        canvas.Bar(start, end, 3.6f, Blue, contact * .39f);
        canvas.Bar(start, end, 2.3f, Light, contact * .67f);
    }

    /// <summary>从撞点沿墙抬起亮弧，在高处折向实际回闪，再从远端逐段收光。</summary>
    /// <param name="point">雷头实际撞到墙面的点。</param>
    /// <param name="middle">贴地回闪实际到达的端点。</param>
    /// <param name="forward">雷头的入射方向。</param>
    /// <param name="away">墙面朝外的方向。</param>
    /// <param name="progress">触墙后的经过比例。</param>
    /// <param name="form">巨相当前铺开的尺度。</param>
    private void DrawWallArc(Vector3 point, Vector3 middle, Vector2 forward, Vector2 away, float progress, float form)
    {
        float retreat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.39f, .87f, progress));
        if (retreat >= 1f) return;

        Vector2 tangent = new(-away.y, away.x);
        float swing = Vector2.Dot(forward, tangent);
        float corner = Mathf.Abs(away.x * away.y);
        float turn = swing;
        if (Mathf.Abs(turn) < .08f)
            turn = Mathf.Abs(away.x) >= Mathf.Abs(away.y) ? tangent.x * away.x : tangent.y * away.y;
        if (Mathf.Abs(turn) < .08f)
            turn = PixelMotion.Noise(seed, 6) < .5f ? -1f : 1f;
        tangent *= Mathf.Sign(turn);

        float span = .8f + .94f * form;
        float run = Mathf.Lerp(.38f, .94f, Mathf.Clamp01((Mathf.Abs(swing) + corner) * 3f));
        Vector3 wall = (Vector3)tangent * (span * run);
        Vector3 back = (Vector3)away * span;
        Vector2 discharge = (Vector2)(middle - point);
        Vector3 reflected = discharge.sqrMagnitude > .001f ? (Vector3)discharge.normalized * span : back;
        Vector3 lift = Vector3.forward * (span * Mathf.Lerp(1.65f, 1.95f, Mathf.Max(0f, -tangent.y)));
        Vector3 crest = point + wall + back * .21f;
        wallPath[0] = Screen(point);
        wallPath[1] = Screen(point + wall * .24f + back * .16f + lift * .08f);
        wallPath[2] = Screen(point + wall * .59f + back * .25f + lift * .41f);
        wallPath[3] = Screen(crest + lift * .82f);
        wallPath[4] = Screen(crest - wall * .26f + reflected * .46f + lift);
        wallPath[5] = Screen(crest - wall * .20f + reflected * .75f + lift * .66f);
        wallPath[6] = Screen(crest - wall * .47f + reflected * 1.03f + lift * .28f);

        float runOut = Mathf.SmoothStep(0f, 1f, progress / .21f);
        float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .37f, progress));
        float tip = (Mathf.Lerp(.26f, 3f, runOut) + 3f * fold) * (1f - retreat);
        float body = 1f - .82f * retreat;
        float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.34f, .59f, progress));
        float surge = Mathf.SmoothStep(0f, 1f, progress / .14f) * core;
        for (int segment = 0; segment < wallPath.Length - 1 && segment < tip; segment++)
        {
            float end = Mathf.Clamp01(tip - segment);
            Vector2 start = wallPath[segment], next = wallPath[segment + 1];
            Vector2 front = Vector2.Lerp(start, next, end);
            float energy = surge * (1f - Mathf.Clamp01(Mathf.Abs(segment - 2.8f) * .35f));
            float width = (1.7f + .69f * form) * Mathf.Lerp(1f, .56f, segment / 5f) * (1f - .62f * retreat);
            width += 2.85f * energy;
            float newest = 1f - Mathf.Clamp01((tip - segment - end) * .37f);
            float alpha = body * Mathf.Lerp(.63f, .95f, newest);
            canvas.Bar(start, front, width + 1.75f + 3.35f * energy, Light, alpha * (.23f + .40f * energy));
            canvas.Bar(start, front, width, Ribbon, alpha * (.86f + .14f * energy));
            if (segment > 0) canvas.Disc(start, width, width, Ribbon, alpha * .62f);

            float brightFrom = Mathf.Clamp01(tip - segment - Mathf.Lerp(.68f, 2.05f, surge));
            if (core > 0f && brightFrom < end)
                canvas.Bar(Vector2.Lerp(start, next, brightFrom), front, width * .39f, Core, core * .96f);
        }

        float drift = Mathf.InverseLerp(.31f, .81f, progress);
        if (drift > 0f && drift < 1f)
        {
            Vector2 release = (wallPath[4] - wallPath[3]).normalized;
            Vector2 direction = (wallPath[5] - wallPath[4]).normalized;
            Vector2 trail = Vector2.Lerp(wallPath[4], wallPath[5], drift * .83f) + release * (2f + 4f * drift);
            float alpha = Mathf.SmoothStep(0f, 1f, drift / .24f) * (1f - drift);
            DrawRibbon(trail, trail + direction * (8f * (1f - drift)), 1.35f - .7f * drift, alpha * .61f);
        }
    }

    /// <summary>画连续浅色电带和透光的外缘，白色亮芯由实际前沿另外补上。</summary>
    /// <param name="from">本段起点像素。</param>
    /// <param name="to">本段终点像素。</param>
    /// <param name="half">电带的半宽。</param>
    /// <param name="alpha">本段电带的亮度。</param>
    private void DrawRibbon(Vector2 from, Vector2 to, float half, float alpha)
    {
        if ((to - from).sqrMagnitude < .04f) return;
        canvas.Bar(from, to, half + 1.75f, Blue, alpha * .26f);
        canvas.Bar(from, to, half, Ribbon, alpha * .86f);
    }

    /// <summary>厚实的前尖带一块内亮面，后半段随行进扭出两个折点。</summary>
    /// <param name="tip">前沿实际地图位置和离地高度。</param>
    /// <param name="forward">来向的地面投影。</param>
    /// <param name="length">可见尾巴长度。</param>
    /// <param name="age">控制尾部形变的时间。</param>
    /// <param name="opacity">整段还剩的亮度。</param>
    private void DrawHead(Vector3 tip, Vector2 forward, float length, float age, float opacity)
    {
        Vector2 pixel = Screen(tip), axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        float bend = Mathf.Sin(age * 24f + PixelMotion.Noise(seed, 2) * 6f);
        float span = length * Density;
        Vector2 shoulder = pixel - axis * (span * .21f) + side * bend * .55f;
        Vector2 elbow = pixel - axis * (span * .55f) + side * (bend * 1.25f + .8f);
        Vector2 tail = pixel - axis * span + side * (bend * .65f - .8f);
        Stroke(tail, elbow, .5f, 1.2f, opacity * .83f, .36f * opacity);
        Stroke(elbow, shoulder, 1.2f, 1.55f, opacity, .77f * opacity);
        Stroke(shoulder, pixel, 1.65f, .75f, opacity, opacity);
        canvas.Disc(shoulder, 1.42f, 1.28f, Light, opacity);
        Vector2 shine = Vector2.Lerp(shoulder, pixel, .61f);
        canvas.Box(shine.x - .4f, shine.y - .5f, 1.4f, 1.2f, Core, opacity);
    }

    /// <summary>短枝先压亮再让根部退暗，细小余电留在靠外的后半截。</summary>
    /// <param name="start">贴地的真实出力点。</param>
    /// <param name="end">截断后的实际端点。</param>
    /// <param name="progress">整体退光进度。</param>
    /// <param name="delay">这支光晚于主亮点展开的时间比例。</param>
    /// <param name="bend">折枝的横向弯曲。</param>
    /// <param name="width">靠根的粗细。</param>
    private void DrawBranch(Vector3 start, Vector3 end, float progress, float delay, float bend, float width)
    {
        Vector2 from = Screen(start), to = Screen(end);
        float age = Mathf.InverseLerp(delay, 1f, progress);
        Vector2 delta = to - from;
        if (progress < delay || delta.sqrMagnitude < 1f) return;

        float flare = 1f - Mathf.SmoothStep(0f, 1f, age / .47f);
        float alpha = 1f - Mathf.SmoothStep(.16f, 1f, age);
        float spread = Mathf.Lerp(.61f, 1f, Mathf.SmoothStep(0f, 1f, age / .18f));
        Vector2 cross = new Vector2(-delta.y, delta.x).normalized * (bend * Mathf.Min(1.55f, delta.magnitude * .15f));
        Vector2 first = from + delta * (.31f * spread) + cross * (.55f + flare * .45f);
        Vector2 elbow = from + delta * (.63f * spread) - cross * .7f;
        Vector2 tip = from + delta * spread;
        if (age < .57f)
            Stroke(from, first, width * (.55f + .45f * flare), .86f, alpha * (1f - age), flare);
        Stroke(first, elbow, .95f, .74f, alpha, flare * .78f);
        Stroke(elbow, tip, .74f, .44f, alpha, flare * .45f);
        Vector2 fork = Vector2.Lerp(elbow, tip, .76f) - cross * (1.25f + age);
        Stroke(elbow, fork, .67f, .43f, alpha * .84f, flare * .46f);
        if (age > .31f)
            canvas.Box(tip.x, tip.y, 1f, 1f, Blue, alpha);
    }

    /// <summary>画有深边和实色内层的短折边，让亮芯只集中在发力部分。</summary>
    /// <param name="from">起点像素。</param>
    /// <param name="to">终点像素。</param>
    /// <param name="wide">起点半宽。</param>
    /// <param name="narrow">终点半宽。</param>
    /// <param name="alpha">该短边的亮度。</param>
    /// <param name="hot">亮芯保留程度。</param>
    private void Stroke(Vector2 from, Vector2 to, float wide, float narrow, float alpha, float hot)
    {
        Vector2 delta = to - from;
        if (delta.sqrMagnitude < .04f) return;
        Vector2 side = new Vector2(-delta.y, delta.x).normalized;
        canvas.Poly(Dark, alpha, from + side * (wide + .64f), to + side * (narrow + .57f),
            to - side * (narrow + .57f), from - side * (wide + .64f));
        canvas.Poly(Blue, alpha, from + side * wide, to + side * narrow,
            to - side * narrow, from - side * wide);
        canvas.Bar(from, to, Mathf.Max(.48f, (wide + narrow) * .32f), Light, alpha * (.46f + .54f * hot));
        if (hot > .23f) canvas.Bar(Vector2.Lerp(from, to, .18f), to, .48f, Core, alpha * hot);
    }

    /// <summary>以实际地图位置和原版离地投影移动画布。</summary>
    /// <param name="point">当前帧的画布中心。</param>
    private void Begin(Vector3 point)
    {
        centre = new Vector2(point.x, point.y + point.z);
        canvas.Place(centre, false);
        canvas.Clear();
    }

    /// <summary>将地图点换成从画布左上起算的像素。</summary>
    /// <param name="point">实际地图位置和离地高度。</param>
    private Vector2 Screen(Vector3 point) =>
        new(size * .5f + (point.x - centre.x) * Density, size * .5f - (point.y + point.z - centre.y) * Density);

    /// <summary>释放本次已结束的透明画层。</summary>
    public void Dispose() => canvas.Dispose();
}
