using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MetalNeedlesCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从聚齐、齐发到锐光退净，画面沿三支针的实际位置和方向推进。</summary>
internal sealed partial class MetalNeedlesDrawing : IDisposable
{
    /// <summary>每格的画布像素数、画布边长和短尾迹的寿命。</summary>
    private const int Density = 12, CanvasSize = 144;
    private const float WakeTime = .125f;

    /// <summary>暗铜针缘、金色针身、受光面和短促的近白反光。</summary>
    private const string Rim = "#3D2B25", Bronze = "#915C34", Brass = "#D99F53",
        Edge = "#F7D685", Glint = "#FFF4D0";

    /// <summary>地面影子和预示线，以及按人物前后放置的针身和锐光。</summary>
    private PixelWorldCanvas ground, back, front;
    private Vector2 groundCentre, airCentre;
    private Vector3 origin;
    private Vector2 forward;
    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, bool> Allows;

    /// <summary>建立由本次施放统一回收的画布。</summary>
    internal MetalNeedlesDrawing(Transform root, SpellAppearance appearance, Func<Vector2, bool> allows)
    {
        this.appearance = appearance;
        Allows = allows;
        ground = new PixelWorldCanvas(root, "金针 · 地面", RenderSortingLayerNames.Objects_4, -108,
            CanvasSize, CanvasSize, Density);
        back = new PixelWorldCanvas(root, "金针 · 后层", RenderSortingLayerNames.Objects_4, -62,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(root, "金针 · 前层", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
        if (appearance.NeedsScaleDrawing) CreateGrandDrawing(root);
    }

    /// <summary>用原版整张人物贴图表现短收、快送和回正。</summary>
    /// <param name="actor">当前绘制的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        if (renderer.sprite == null || time >= RecoverAt) return false;
        float pull = PixelMotion.EaseOut(Mathf.InverseLerp(.02f, .16f, time)) *
            (1f - Mathf.InverseLerp(.17f, ReleaseAt, time));
        float push = Mathf.InverseLerp(.19f, ReleaseAt, time) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(.30f, RecoverAt, time)));
        Vector3 shift = (Vector3)forward * (.20f * push - .15f * pull);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position,
            scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>几片金属向掌前收拢，在齐发时与各自实际飞行起点接上。</summary>
    /// <param name="needle">聚锋时所在的位置。</param>
    /// <param name="at">聚锋阶段经过的世界秒数。</param>
    private Vector3 ChargeTip(Needle needle, float at) => ChargeTip(origin, forward, needle, at);

    internal static Vector3 ChargeTip(Vector3 origin, Vector2 forward, Needle needle, float at)
    {
        float open = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.02f, ReleaseAt, at));
        Vector2 side = new(-forward.y, forward.x);
        return TipAt(origin, needle, ReleaseAt) + (Vector3)((side * (.47f * needle.Lane) -
            forward * (.51f - .12f * Mathf.Abs(needle.Lane))) * open) +
            Vector3.forward * (.25f * needle.Lane * open);
    }

    private Vector3 TipAt(Needle needle, float at) => TipAt(origin, needle, at);

    private static Vector3 TipAt(Vector3 origin, Needle needle, float at) =>
        needle.Route?.Invoke(at) ?? origin + (Vector3)(needle.Direction * (LaunchLead + (at - ReleaseAt) * Speed));

    /// <summary>依次画出地面方向、针身和实际停止处的短促反馈，再提交到原版相机。</summary>
    /// <param name="at">施放以来经过的世界秒数。</param>
    internal void Draw(Vector3 releasePoint, Vector2 guide, float at, bool released, IReadOnlyList<Needle> needles, bool rack)
    {
        origin = releasePoint;
        forward = guide;
        groundCentre = (Vector2)origin + forward * (MetalNeedlesCast.Range * .46f);
        airCentre = groundCentre + Vector2.up * origin.z;
        ground.Place(groundCentre, false);
        back.Place(airCentre, false);
        front.Place(airCentre, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        foreach (Needle needle in needles)
        {
            if (!released) DrawGather(needle, at);
            else DrawFlight(needle, at);
        }

        float flash = 1f - Mathf.InverseLerp(ReleaseAt, ReleaseAt + .055f, at);
        if (released && flash > 0f && rack)
        {
            var layer = forward.y > .25f ? back : front;
            Vector2 point = AirPixel(TipAt(needles[needles.Count / 2], ReleaseAt));
            Vector2 axis = PixelDirection(forward) * Density;
            PaintFlare(layer, point, axis, .52f, flash, .10f);
        }

        ground.Publish();
        back.Publish();
        front.Publish();
        if (appearance.NeedsScaleDrawing) DrawGrand(at, released, needles, rack);
    }

    /// <summary>三段细金属先从两侧合拢，脚下的短划线指向各自将走的直线。</summary>
    /// <param name="needle">正在聚锋的这一支针。</param>
    /// <param name="at">当前世界时点。</param>
    private void DrawGather(Needle needle, float at)
    {
        float show = Mathf.InverseLerp(0f, .09f, at);
        float settled = Mathf.InverseLerp(.06f, .21f, at);
        Vector3 tip = ChargeTip(needle, at);
        Vector2 axis = PixelDirection(needle.Direction) * Density;
        var layer = needle.Direction.y > .25f ? back : front;
        DrawNeedle(layer, AirPixel(tip), axis, Mathf.Lerp(.34f, Length, settled), show, settled * .72f);
        if (show <= 0f) return;

        for (float distance = 2.25f; distance < MetalNeedlesCast.Range - .4f; distance += 1.34f)
        {
            Vector2 point = TipAt(needle, ReleaseAt + (distance - LaunchLead) / Speed);
            if (!Allows(point)) continue;
            Vector2 pixel = GroundPixel(point);
            ground.Bar(pixel, pixel + axis * .22f, .8f, Rim, .58f * show);
            ground.Bar(pixel, pixel + axis * .19f, .43f, Brass, .78f * show);
        }
    }

    /// <summary>针身保持细利，最亮的反光沿窄亮面滑向尖端。</summary>
    /// <param name="layer">放置针身的画层。</param>
    /// <param name="tip">画布上的针尖。</param>
    /// <param name="axis">按每格像素数换算的针轴。</param>
    /// <param name="length">这一帧的针身长度，单位为地块。</param>
    /// <param name="opacity">针身亮度。</param>
    /// <param name="shine">窄反光从针尾走到针尖的进度。</param>
    private static void DrawNeedle(PixelWorldCanvas layer, Vector2 tip, Vector2 axis,
        float length, float opacity, float shine)
    {
        Vector2 side = LitSide(axis) * HalfWidth;
        Vector2 heel = tip - axis * length;
        Vector2 shoulder = Vector2.Lerp(heel, tip, .30f);
        layer.Poly(Rim, opacity, heel, shoulder + side, tip, shoulder - side * .94f);
        layer.Poly(Bronze, opacity, heel + axis * .09f, shoulder - side * .62f,
            tip - axis * .06f, shoulder + side * .63f);
        layer.Poly(Brass, opacity, heel + axis * .12f, shoulder + side * .66f,
            tip - axis * .045f, shoulder - side * .16f);
        Vector2 edge = Vector2.Lerp(heel, tip, .29f) + side * .43f;
        Vector2 glint = Vector2.Lerp(edge, tip, shine);
        layer.Bar(edge, Vector2.Lerp(heel, tip, .84f), .48f, Edge, opacity);
        layer.Bar(glint - axis * (.08f + .05f * shine), glint + axis * .04f, .58f, Glint, opacity);
    }

    /// <summary>飞行中绘制针身、短尾迹与地面影子，停止时只让已发生的余势退净。</summary>
    /// <param name="needle">实际飞行或已经停止的金针。</param>
    /// <param name="at">当前世界时点。</param>
    private void DrawFlight(Needle needle, float at)
    {
        bool flying = needle.EndAt < 0f;
        float trailEnd = flying ? at - Length / Speed : needle.EndAt;
        float trailStart = Mathf.Max(ReleaseAt, at - WakeTime);
        Vector2 axis = PixelDirection(needle.Direction) * Density;
        PixelWorldCanvas layer = needle.Direction.y > .25f && at < ReleaseAt + .075f ? back : front;
        if (trailStart < trailEnd)
        {
            Vector2 start = AirPixel(TipAt(needle, trailStart));
            Vector2 end = AirPixel(TipAt(needle, trailEnd));
            float opacity = flying ? 1f : 1f - Mathf.InverseLerp(needle.EndAt, needle.EndAt + WakeTime, at);
            layer.Bar(start, Vector2.Lerp(start, end, .26f), .57f, Bronze, .75f * opacity);
            layer.Poly(Brass, .78f * opacity, Vector2.Lerp(start, end, .32f),
                end + LitSide(axis) * .062f, end - LitSide(axis) * .062f);
            if (flying)
                layer.Bar(Vector2.Lerp(start, end, .66f), end, .46f, Edge, .70f);
        }

        if (flying)
        {
            Vector3 tip = TipAt(needle, at);
            float glint = PixelMotion.EaseOut(Mathf.InverseLerp(ReleaseAt, ReleaseAt + .15f, at));
            DrawNeedle(layer, AirPixel(tip), axis, Length, 1f, glint);
            Vector2 shadow = GroundPixel(tip);
            ground.Bar(shadow - axis * Length, shadow, .73f, Rim, .30f);
        }
        else if (needle.Target != 0)
            DrawContact(needle, at - needle.EndAt, axis);
    }

    /// <summary>在针的真实触点画一记窄而短的棱闪，其后二点铜屑顺针向退暗。</summary>
    /// <param name="needle">已经实际接触敌人的金针。</param>
    /// <param name="age">距离接触过去的世界秒数。</param>
    /// <param name="axis">按每格像素数换算的入射方向。</param>
    private void DrawContact(Needle needle, float age, Vector2 axis)
    {
        if (age >= FadeTime) return;
        Vector2 point = AirPixel(needle.EndPoint);
        Vector2 side = LitSide(axis);
        float flash = 1f - Mathf.InverseLerp(.018f, .066f, age);
        if (flash > 0f) PaintFlare(front, point, axis, .49f, flash, .20f);
        float progress = Mathf.InverseLerp(.020f, FadeTime, age);
        float spread = PixelMotion.EaseOut(progress);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 chip = point + (axis * (.11f + sign * .05f) + side * (sign * .20f)) * spread;
            front.Bar(chip - axis * Mathf.Lerp(.17f, .075f, spread), chip, .52f,
                progress < .35f ? Brass : Bronze, (1f - progress) * .92f);
        }
    }

    /// <summary>只在出手和接触处画顺针伸出的短锐光。</summary>
    /// <param name="layer">锐光所在的画层。</param>
    /// <param name="point">锐光的实际中心。</param>
    /// <param name="axis">作用的方向。</param>
    /// <param name="length">向前伸出的长度。</param>
    /// <param name="strength">当帧的亮度。</param>
    /// <param name="width">锐光两边伸出的宽度。</param>
    private static void PaintFlare(PixelWorldCanvas layer, Vector2 point, Vector2 axis,
        float length, float strength, float width)
    {
        Vector2 side = LitSide(axis) * width;
        layer.Poly(Brass, strength, point - axis * .25f, point + side, point + axis * length, point - side);
        layer.Poly(Glint, strength, point - axis * .16f, point + side * .57f,
            point + axis * (length * .73f), point - side * .46f);
    }

    /// <summary>按原版画布的行方向换算地面射向。</summary>
    /// <param name="direction">已确定的世界射向。</param>
    private static Vector2 PixelDirection(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>选取屏幕上方的亮面边，使相反射向仍由同一边受光。</summary>
    /// <param name="axis">画布中的针轴。</param>
    private static Vector2 LitSide(Vector2 axis)
    {
        Vector2 side = new(-axis.y, axis.x);
        return side.y > 0f || side.y == 0f && side.x > 0f ? -side : side;
    }

    /// <summary>从实际世界位置换算针身与锐光在原版镜头中的位置。</summary>
    /// <param name="point">真实地面点和离地高度。</param>
    private Vector2 AirPixel(Vector3 point) =>
        Vector2.one * (CanvasSize * .5f) + Density * PixelDirection((Vector2)point + Vector2.up * point.z - airCentre);

    /// <summary>换算真实地面位置供预示线和影子使用。</summary>
    /// <param name="point">实际地面坐标。</param>
    private Vector2 GroundPixel(Vector2 point) =>
        Vector2.one * (CanvasSize * .5f) + Density * PixelDirection(point - groundCentre);

    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
        grandGround?.Dispose();
        grandAir?.Dispose();
    }
}
