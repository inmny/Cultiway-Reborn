using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MetalSweepCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用原版整身动作、俯视棱面和接触火星表现同一次横斩。</summary>
internal sealed class MetalSweepDrawing : IDisposable
{
    /// <summary>每格绘制十二个整像素。</summary>
    private const float Density = 12f;

    /// <summary>按实际刃长和火星留白计算的画布边长。</summary>
    private int canvasSize;

    /// <summary>铺在人物背后和前方的两张原版画布。</summary>
    private PixelWorldCanvas back, front;
    private readonly long id;
    private readonly float bladeRange, bladeScale;
    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, bool> allows;
    private Vector3 foot, pivot;
    private Vector2 forward;
    private float turnSide;
    private float EndAt => appearance.Target > 1f ? GrandEnd : FinishAt;

    /// <summary>地面投影和两个高度的顶点，每帧从实际刃体覆盖原来的点。</summary>
    private readonly Vector2[] shadow = new Vector2[Outline.Length];
    private readonly Vector2[] upper = new Vector2[Outline.Length];
    private readonly Vector2[] lower = new Vector2[Outline.Length];

    /// <summary>两层固定在脚下，随本次施放一同回收。</summary>
    internal MetalSweepDrawing(Transform root, long id, float bladeRange, float bladeScale, SpellAppearance appearance,
        Func<Vector2, bool> allows)
    {
        this.id = id;
        this.bladeRange = bladeRange;
        this.bladeScale = bladeScale;
        this.appearance = appearance;
        this.allows = allows;
        canvasSize = Mathf.Max(96, 2 * Mathf.CeilToInt((bladeRange + RidgeHeight(appearance.Target) + 1.4f) * Density));
        back = new PixelWorldCanvas(root, "金棱 · 地面与背刃", RenderSortingLayerNames.Objects_4, -96,
            canvasSize, canvasSize, Density);
        front = new PixelWorldCanvas(root, "金棱 · 前刃与火星", RenderSortingLayerNames.EffectsTop_5, 1,
            canvasSize, canvasSize, Density);
    }

    internal void Place(Vector3 foot, Vector3 pivot, Vector2 forward, float turnSide)
    {
        this.foot = foot;
        this.pivot = pivot;
        this.forward = forward;
        this.turnSide = turnSide;
        back.Place(foot, false);
        front.Place(foot, false);
    }

    private AbilityCapsule BladeAt(float at) => MetalSweepCast.BladeAt(at, pivot, forward, turnSide, bladeRange, bladeScale);
    private Vector2 Tangent(Vector2 axis) => MetalSweepCast.Tangent(axis, turnSide);

    /// <summary>原版整身围绕固定的脚下后收、送肩、接住余势后回正。</summary>
    /// <param name="actor">原版当前要画的人物。</param>
    /// <param name="renderer">原版整张人物贴图。</param>
    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, float turnSide, float age)
    {
        if (renderer.sprite == null || age >= BreakAt) return false;

        float load = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, ReleaseAt, age)) *
            (1f - Mathf.InverseLerp(ReleaseAt, DriveAt, age));
        float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReleaseAt, (DriveAt + FollowAt) * .5f, age)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FollowAt, BreakAt, age)));
        Vector2 shift = forward * (.24f * drive - .14f * load) +
            MetalSweepCast.Tangent(forward, turnSide) * (.095f * drive - .085f * load);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -.10f * load - .045f * drive),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: turnSide > 0f);
        return true;
    }

    /// <summary>按世界时间重画。先是地面的读招标记，再是对应高度的刃面和火星。</summary>
    /// <param name="age">施放已经经过的秒数。</param>
    internal void Draw(float age, IReadOnlyList<Contact> sparks)
    {
        back.Clear();
        front.Clear();
        if (appearance.Target > 1f) DrawGrandGround(age);
        if (age < ReleaseAt) DrawWarning(age);
        if (age >= .025f && age < BreakAt) DrawBlade(BladeAt(age), age);
        if (age >= BreakAt && age < EndAt) DrawFragments(age);
        foreach (Contact spark in sparks) DrawContact(spark, age);
        back.Publish();
        front.Publish();
    }

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }

    /// <summary>蓄势沿两翼铺出，出斩后只留下已经扫过的地面棱纹。</summary>
    /// <param name="age">施放已经经过的世界秒数。</param>
    private void DrawGrandGround(float age)
    {
        Vector2 centre = PixelAt(foot);
        bool winding = age < ReleaseAt;
        float tail = 1f - Mathf.InverseLerp(RecoverAt, EndAt, age);
        float spread = Mathf.SmoothStep(.25f, 1f, Mathf.InverseLerp(0f, ReleaseAt, age));
        const int sections = 12;
        Vector2 a = GrandGroundTip(0f, winding, age, spread);
        for (int index = 0; index < sections; index++)
        {
            float part = (index + 1f) / sections;
            Vector2 b = GrandGroundTip(part, winding, age, spread);
            float opacity = winding ? .70f * spread : tail * Mathf.Lerp(.50f, .96f, part);
            Vector2 innerA = Vector2.Lerp(centre, a, .41f);
            Vector2 innerB = Vector2.Lerp(centre, b, .41f);
            back.Poly("#452e37", opacity, innerA, a, b, innerB);
            back.Poly("#e6ad63", opacity, Vector2.Lerp(centre, a, .80f), a, b, Vector2.Lerp(centre, b, .80f));
            if (index % 2 == 0)
                back.Poly("#a8724e", opacity, innerA, Vector2.Lerp(centre, a, .76f),
                    Vector2.Lerp(centre, b, .70f), innerB);
            if (index % 3 == 0)
                back.Bar(Vector2.Lerp(centre, a, .54f), a, 2.8f, "#fff0bd", opacity);
            a = b;
        }
    }

    /// <summary>地纹外缘与预告角度或已经走过的实际刃尖共用位置。</summary>
    /// <param name="part">扇带上从开始角度到结束角度的比例。</param>
    /// <param name="winding">刃体是否还在蓄势。</param>
    /// <param name="age">本拍的世界时间。</param>
    /// <param name="spread">蓄势时地纹向外展开的比例。</param>
    private Vector2 GrandGroundTip(float part, bool winding, float age, float spread)
    {
        if (!winding)
            return PixelAt(BladeAt(Mathf.Lerp(ReleaseAt, Mathf.Min(age, RecoverAt), part)).Prism.Pose.Vertex(3));
        float angle = Mathf.Lerp(SweepMotion[0].Angle, SweepMotion[SweepMotion.Length - 1].Angle, part);
        Vector2 axis = Quaternion.AngleAxis(angle * turnSide, Vector3.forward) * (Vector3)forward;
        return PixelAt((Vector2)foot + bladeRange * spread * axis);
    }

    /// <summary>预告的五处短线从真正有效的外缘取点，亮度低于凝出的刃面。</summary>
    /// <param name="age">决定地面短线的显现进度。</param>
    private void DrawWarning(float age)
    {
        float opacity = .57f * Mathf.InverseLerp(.015f, .105f, age);
        for (int index = 0; index < 5; index++)
        {
            float angle = Mathf.Lerp(SweepMotion[0].Angle, SweepMotion[SweepMotion.Length - 1].Angle, index / 4f);
            Vector2 axis = Quaternion.AngleAxis(angle * turnSide, Vector3.forward) * (Vector3)forward;
            Vector2 point = (Vector2)foot + axis * bladeRange;
            if (!allows(point)) continue;
            Vector2 pixel = PixelAt(point), along = Tangent(axis) * (index == 2 ? 2.25f : 1.5f);
            back.Bar(pixel - along, pixel + along, .95f, "#42312e", opacity);
            back.Bar(pixel - along * .65f, pixel + along * .65f, .48f, "#d4ad69", opacity);
            if (appearance.Target <= 1f) continue;
            Vector2 inward = -axis * (Density * .8f);
            back.Poly("#654532", opacity, pixel - along * 1.6f, pixel + along * 1.6f, pixel + inward);
            back.Bar(pixel, pixel + inward * .68f, 1.8f, "#edc780", opacity);
        }
    }

    /// <summary>先画地面反光和投影，再从真实棱角画薄壁、暗背和窄刃。</summary>
    /// <param name="blade">接触判定使用的同一时点的刃体。</param>
    /// <param name="age">控制凝成、反光与收势。</param>
    private void DrawBlade(in AbilityCapsule blade, float age)
    {
        var prism = blade.Prism.Pose;
        int count = Outline.Length;
        for (int index = 0; index < count; index++)
        {
            Vector3 bottom = prism.Vertex(index);
            lower[index] = Project(bottom);
            upper[index] = Project(prism.Vertex(count + index));
            shadow[index] = PixelAt(bottom);
        }

        float alpha = Mathf.InverseLerp(.025f, .072f, age) *
            (1f - .72f * Mathf.InverseLerp(RecoverAt + .018f, BreakAt, age));
        DrawSweepReflection(shadow[3], age);
        back.Poly("#342826", .30f * alpha, shadow);
        PixelWorldCanvas layer = blade.A.y >= foot.y ? back : front;
        if (appearance.Target > 1f) DrawRaisedEdge(layer, alpha, age);
        for (int index = 0; index < count; index++)
        {
            int next = (index + 1) % count;
            if ((upper[next].x - upper[index].x) * turnSide >= 0f) continue;
            layer.Poly(index is 3 or 4 or 5 ? "#704c36" : "#47353a", alpha,
                lower[index], lower[next], upper[next], upper[index]);
        }

        Vector2 heel = Vector2.Lerp(upper[0], upper[6], .48f);
        Vector2 ridge = Vector2.Lerp(upper[2], upper[4], .35f);
        Vector2 bevelShoulder = Vector2.Lerp(upper[2], upper[4], .79f);
        Vector2 bevelHeel = Vector2.Lerp(upper[5], heel, .34f);
        layer.Poly("#302831", alpha, upper);
        layer.Poly("#4e4652", alpha, Vector2.Lerp(upper[0], upper[1], .29f), upper[1], upper[2], upper[3], ridge, heel);
        layer.Poly("#987347", alpha, heel, ridge, upper[3], bevelShoulder, bevelHeel, upper[6]);
        layer.Poly("#d4a862", alpha, upper[6], bevelHeel, bevelShoulder, upper[3], upper[4], upper[5]);

        float shine = Mathf.InverseLerp(ReleaseAt, DriveAt, age) *
            (1f - Mathf.InverseLerp(DriveAt + .02f, FollowAt + .02f, age));
        layer.Poly("#ffe1a3", alpha * (.62f + .38f * shine),
            Vector2.Lerp(upper[5], upper[4], Mathf.Lerp(.82f, .31f, shine)), upper[4], upper[3],
            Vector2.Lerp(upper[3], upper[2], Mathf.Lerp(.23f, .68f, shine)),
            Vector2.Lerp(upper[3], ridge, .42f), Vector2.Lerp(upper[4], bevelShoulder, .56f));
    }

    /// <summary>以原刃为根立起分段的金棱，上窄下宽，收势时由刃尖向根折回。</summary>
    /// <param name="layer">刃体正处在人物的前层或背层。</param>
    /// <param name="alpha">本拍棱面的可见度。</param>
    /// <param name="age">从起手经过的世界时间。</param>
    private void DrawRaisedEdge(PixelWorldCanvas layer, float alpha, float age)
    {
        float rise = RidgeHeight(appearance.At(age, appearance.Seconds)) * Density;
        float fold = Mathf.InverseLerp(RecoverAt, BreakAt, age);
        Vector2 root = Vector2.Lerp(upper[0], upper[6], .5f);
        Vector2 tip = upper[3];
        Vector2 backRim = upper[2];
        Vector2 frontRim = upper[4];
        Vector2 shoulder = Vector2.Lerp(root, Vector2.Lerp(upper[1], upper[5], .5f), .9f);
        Vector2 highRoot = root - Vector2.up * (rise * .28f * (1f - fold));
        Vector2 highShoulder = shoulder - Vector2.up * (rise * (1f - fold * fold));
        Vector2 highRim = Vector2.Lerp(backRim, frontRim, .25f) -
            Vector2.up * (rise * .76f * (1f - Mathf.Sqrt(fold)));
        Vector2 highFront = Vector2.Lerp(frontRim, upper[5], .27f) -
            Vector2.up * (rise * .63f * (1f - Mathf.Sqrt(fold)));
        Vector2 highTip = tip - Vector2.up * (rise * .33f * (1f - Mathf.Sqrt(fold)));
        layer.Poly("#352833", alpha, root, highRoot, highShoulder, highRim, highTip, tip, frontRim, upper[5]);
        layer.Poly("#805734", alpha, highRoot, highShoulder, highRim, highTip, frontRim, upper[5]);
        layer.Poly("#d1a061", alpha, highShoulder, highRim, highTip, highFront);
        layer.Poly("#aa7444", alpha, highFront, highTip, frontRim, upper[5]);
        layer.Poly("#f5d391", alpha, highRim, highTip, tip, frontRim, Vector2.Lerp(highRim, frontRim, .48f));
        for (int index = 1; index <= 4; index++)
        {
            float part = index / 5f;
            Vector2 ridge = Vector2.Lerp(highShoulder, highRim, part);
            Vector2 seam = Vector2.Lerp(upper[5], frontRim, Mathf.Clamp01(part + .18f));
            layer.Poly("#4e3a39", .65f * alpha, ridge, seam,
                Vector2.Lerp(seam, frontRim, .12f), Vector2.Lerp(ridge, highRim, .07f));
        }
    }

    /// <summary>巨相的高度随词条增长，上限约为一个完整的长棱。</summary>
    /// <param name="scale">当前的外观倍率。</param>
    private static float RidgeHeight(float scale) => Mathf.Min((scale - 1f) * .9f, 6f);

    /// <summary>沿真实刃尖刚扫过的位置画窄扇带，尾端变细，底下透出地面。</summary>
    /// <param name="currentTip">当前刃尖落在地面上的像素。</param>
    /// <param name="age">取样刚过去的一小段扫动。</param>
    private void DrawSweepReflection(Vector2 currentTip, float age)
    {
        float end = Mathf.Min(age, RecoverAt);
        float start = Mathf.Max(ReleaseAt, end - .052f);
        float opacity = Mathf.InverseLerp(ReleaseAt, DriveAt, end) *
            (1f - Mathf.InverseLerp(FollowAt + .015f, RecoverAt + .035f, age));
        if (start >= end || opacity <= 0f) return;

        Vector2 origin = PixelAt(pivot);
        Vector2 head = age <= RecoverAt ? currentTip : PixelAt(BladeAt(end).Prism.Pose.Vertex(3));
        for (int index = 0; index < 3; index++)
        {
            float part = index / 3f, next = (index + 1) / 3f;
            Vector2 tail = PixelAt(BladeAt(Mathf.Lerp(end, start, next)).Prism.Pose.Vertex(3));
            float strength = opacity * (1f - .85f * part);
            back.Poly("#9b6f48", .28f * strength,
                head, tail, Vector2.Lerp(origin, tail, Mathf.Lerp(.73f, .99f, next)),
                Vector2.Lerp(origin, head, Mathf.Lerp(.73f, .99f, part)));
            back.Poly("#ebbf78", .48f * strength,
                head, tail, Vector2.Lerp(origin, tail, Mathf.Lerp(.91f, 1f, next)),
                Vector2.Lerp(origin, head, Mathf.Lerp(.91f, 1f, part)));
            head = tail;
        }
    }

    /// <summary>只在真实接触的高度亮起短促棱闪，随后火星顺扫向分开、下落和退暗。</summary>
    /// <param name="contact">真实接触位置、方向和时间。</param>
    /// <param name="age">施放经过的秒数。</param>
    private void DrawContact(Contact contact, float age)
    {
        float since = age - contact.Time;
        if (since < 0f || since >= .18f) return;
        Vector2 start = Project(contact.Point);
        Vector2 along = new Vector2(contact.Direction.x, -contact.Direction.y) * Density;
        Vector2 side = new(-along.y, along.x);
        int seed = unchecked((int)(id + contact.Target));
        for (int index = 0; index < 5; index++)
        {
            float grain = PixelMotion.Noise(seed, index);
            float progress = since / Mathf.Lerp(.11f, .18f, grain);
            if (progress >= 1f) continue;
            Vector2 travel = along * Mathf.Lerp(.39f, 1.04f, grain) + side * ((index - 2) * .18f);
            float lift = (Mathf.Lerp(.65f, 1.14f, grain) - 1.29f * progress) * progress;
            Vector2 point = start + travel * PixelMotion.EaseOut(progress) -
                Vector2.up * (Mathf.Max(foot.z - contact.Point.z, lift) * Density);
            front.Bar(point - travel.normalized * Mathf.Lerp(3.4f, 1.25f, progress), point, .58f,
                progress < .32f ? "#ebbd73" : "#a56b40", 1f - progress);
        }

        float flare = 1f - Mathf.InverseLerp(.021f, .060f, since);
        if (flare <= 0f) return;
        front.Poly("#c78343", flare, start - along * .22f, start - along * .05f - side * .09f,
            start - side * .25f, start + along * .13f - side * .08f, start + along * .56f,
            start + along * .14f + side * .08f, start + side * .20f, start - along * .07f + side * .09f);
        front.Poly("#fff1c6", flare, start - along * .17f, start - side * .15f,
            start + along * .41f, start + side * .13f);
    }

    /// <summary>大刃先收短，末端几片暗金沿最后一次扫动向下落散。</summary>
    /// <param name="age">施放经过的秒数。</param>
    private void DrawFragments(float age)
    {
        float progress = Mathf.InverseLerp(BreakAt, EndAt, age);
        AbilityCapsule blade = BladeAt(BreakAt);
        var end = blade.Prism.Pose;
        var layer = blade.A.y >= foot.y ? back : front;
        if (appearance.Target > 1f)
        {
            Vector2 root = Project(end.Vertex(Outline.Length));
            Vector2 tip = Project(end.Vertex(Outline.Length + 3));
            Vector2 drift = new(Tangent(forward).x, -Tangent(forward).y);
            for (int index = 0; index < 7; index++)
            {
                float place = (index + 1f) / 8f;
                float fall = Mathf.InverseLerp(0f, .7f + place * .3f, progress);
                Vector2 shard = Vector2.Lerp(root, tip, place) + drift * (place * fall * 16f) -
                    Vector2.up * ((1f - fall * fall) * Mathf.Sin(place * Mathf.PI) * 15f);
                layer.Poly("#936341", 1f - fall, shard, shard + drift * 7f, shard + Vector2.up * 8f);
                layer.Bar(shard, shard + Vector2.up * 6f, 1.45f, "#ffe0a1", 1f - fall);
            }
        }
        for (int index = 0; index < 3; index++)
        {
            Vector3 point = end.Vertex(Outline.Length + 2 + index);
            Vector2 away = Tangent(((Vector2)(point - pivot)).normalized);
            float variation = PixelMotion.Noise(unchecked((int)id), index);
            point += (Vector3)(away * ((.19f + .31f * variation) * progress));
            point.z -= .36f * progress * progress;
            Vector2 pixel = Project(point);
            Vector2 streak = new(away.x, -away.y);
            layer.Bar(pixel - streak * (3.1f - 1.5f * progress), pixel, .66f,
                index == 1 ? "#d0a269" : "#88613e", .73f * (1f - progress));
        }
    }

    /// <summary>原版镜头把离地高度加到屏幕纵向，地面投影仍留在脚下平面。</summary>
    /// <param name="point">真实世界坐标和离地高度。</param>
    private Vector2 Project(Vector3 point) => PixelAt(new Vector2(point.x, point.y + point.z));

    /// <summary>将实际世界点换成自上向下的整像素画布坐标。</summary>
    /// <param name="point">待换算的实际地面点或已投影点。</param>
    private Vector2 PixelAt(Vector2 point)
    {
        Vector2 offset = (point - (Vector2)foot) * Density;
        return new Vector2(canvasSize * .5f + offset.x, canvasSize * .5f - offset.y);
    }
}
