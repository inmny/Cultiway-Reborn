using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>分别画出贴地小影、暖金珠体、飞过的短刻和真正受益时的亮碎面。</summary>
internal sealed class SpiritPearlDrawing : IDisposable
{
    /// <summary>每地块的像素数和足以容纳短尾的画布边长。</summary>
    private const int Density = 14, BodySize = 64, ShadowSize = 16;

    /// <summary>短刻依真实飞行时间留下，间隔和寿命用世界秒。</summary>
    private const float TrailBeat = .048f, TrailLife = .105f;

    /// <summary>从深暖缘到偏浅的光核，贴地影另用低饱和暗色。</summary>
    private const string Ink = "#513A34", Amber = "#A26940", Gold = "#D69757",
        Pale = "#F3C981", Core = "#FFF3C8", Flash = "#FFFBE1", Shade = "#302722";

    /// <summary>空中画层的像素中心。</summary>
    private static readonly Vector2 Middle = Vector2.one * (BodySize * .5f);

    /// <summary>本次施放独占的背层地影、人物前层及碎面种子。</summary>
    private readonly PixelWorldCanvas shadow, air;
    private readonly int seed;

    /// <summary>仍可看见的已经脱离珠体的短刻，以及下一次留刻时点。</summary>
    private readonly Queue<(Vector3 Point, float At)> trail = new();
    private float nextMark = TrailBeat;

    /// <summary>地影贴地提交，珠身与碎面随实际离地高度投影。</summary>
    /// <param name="root">本次世界施放的共用画层父物件。</param>
    /// <param name="seed">此次施放的稳定种子。</param>
    internal SpiritPearlDrawing(Transform root, int seed)
    {
        this.seed = seed;
        shadow = new PixelWorldCanvas(root, "明珠 · 地影", RenderSortingLayerNames.Objects_4, -108,
            ShadowSize, ShadowSize, Density);
        air = new PixelWorldCanvas(root, "明珠 · 珠光", RenderSortingLayerNames.EffectsTop_5, 1,
            BodySize, BodySize, Density);
    }

    /// <summary>在真实飞行段中取到彼此断开的短刻，每个短刻留在脱离处。</summary>
    /// <param name="from">路段实际起点。</param>
    /// <param name="to">路段实际终点。</param>
    /// <param name="start">起点的世界时点。</param>
    /// <param name="end">终点的世界时点。</param>
    internal void LeaveTrail(Vector3 from, Vector3 to, float start, float end)
    {
        while (nextMark <= end)
        {
            if (nextMark >= start && (to - from).sqrMagnitude > .00001f)
                trail.Enqueue((Vector3.Lerp(from, to, Mathf.InverseLerp(start, end, nextMark)), nextMark));
            nextMark += TrailBeat;
        }
    }

    /// <summary>将实际珠心投到画布上，沿光珠和结果的真实时点绘制。</summary>
    /// <param name="position">实际珠心，包含离地高度。</param>
    /// <param name="contact">成功时的实际接触点。</param>
    /// <param name="direction">珠子最后的飞行来向。</param>
    /// <param name="time">本次施放已经过的世界时间。</param>
    /// <param name="endAge">停飞后经过的时间，仍在飞行时为负。</param>
    /// <param name="restored">受术者是否实际获得灵力。</param>
    internal void Draw(Vector3 position, Vector3 contact, Vector2 direction, float time, float endAge, bool restored,
        Vector3? size = null)
    {
        Vector3 scale = size ?? Vector3.one;
        float plane = Mathf.Sqrt(scale.x * scale.y);
        air.SetWorldScale(plane, scale.z);
        shadow.SetWorldScale(scale.x, scale.y);
        Vector2 centre = Project(position);
        air.Place(centre, false);
        air.Clear();
        shadow.Place(position, false);
        shadow.Clear();

        while (trail.Count > 0 && time - trail.Peek().At >= TrailLife) trail.Dequeue();
        foreach (var mark in trail)
        {
            float life = (time - mark.At) / TrailLife;
            Vector2 delta = Project(mark.Point) - centre;
            Vector2 at = Middle + new Vector2(delta.x / plane, delta.y / scale.z) * Density;
            air.Box(at.x, at.y, life < .36f ? 2f : 1f, 1f, life < .36f ? Gold : Amber, .90f * (1f - life));
        }

        float fade = 1f - Mathf.InverseLerp(0f, .15f, endAge);
        if (restored)
        {
            Vector2 delta = Project(contact) - centre;
            DrawContact(Middle + new Vector2(delta.x / plane, delta.y / scale.z) * Density,
                new Vector2(direction.x, -direction.y), endAge);
        }
        else
            DrawPearl(time, fade, endAge < 0f);

        float height = Mathf.Clamp01(position.z / 2f);
        Vector2 ground = Vector2.one * (ShadowSize * .5f);
        shadow.Disc(ground, Mathf.Lerp(3f, 4.3f, height), 1.15f + height * .45f,
            Shade, fade * Mathf.Lerp(.54f, .23f, height));
        shadow.Publish();
        air.Publish();
    }

    /// <summary>紧凑的圆珠先松开压扁的下缘，暖色壳内的小光核随飞行略微偏转。</summary>
    /// <param name="time">起飞后经过的时间。</param>
    /// <param name="fade">退暗余量。</param>
    /// <param name="flying">尚在飞行时保留光核。</param>
    private void DrawPearl(float time, float fade, bool flying)
    {
        if (fade <= 0f) return;
        float form = Mathf.Lerp(.28f, 1f, fade);
        float launch = 1f - Mathf.InverseLerp(0f, .095f, time);
        float roll = Mathf.Sin(time * 16f);
        air.Disc(Middle, (4.4f + launch * .65f) * form, (3.9f - launch * .85f) * form, Ink, fade);
        air.Disc(Middle + new Vector2(-.35f, -.35f) * form, 3.65f * form, 3.05f * form, Amber, fade);
        air.Disc(Middle + new Vector2(-.75f + roll * .36f, -.65f) * form, 2.75f * form, 2.4f * form, Gold, fade);
        if (!flying) return;
        Vector2 core = Middle + new Vector2(-.9f + roll * .55f, -1f) * form;
        air.Disc(core, 2.05f * form, 1.55f * form, Pale, fade);
        air.Box(core.x - .7f, core.y - .6f, 2f, 1f, Core, fade);
    }

    /// <summary>触点先压出一片薄亮面，随后三块不等长的细面错拍分开并翻暗。</summary>
    /// <param name="point">实际接触位置在画布上的像素点。</param>
    /// <param name="forward">珠子飞来的屏幕方向。</param>
    /// <param name="age">实际到账后经过的时间。</param>
    private void DrawContact(Vector2 point, Vector2 forward, float age)
    {
        Vector2 across = new(-forward.y, forward.x);
        float flash = 1f - Mathf.InverseLerp(0f, .068f, age);
        if (flash > 0f)
        {
            air.Poly(Pale, flash, point - across * 4.6f - forward, point + across * 3.9f,
                point + across * 1.6f + forward * 2.3f, point - across * 2.5f + forward);
            air.Bar(point - across * 2.5f, point + across * 2.1f, .8f, Flash, flash);
        }

        for (int index = 0; index < 3; index++)
        {
            float delay = index * .026f;
            float life = (age - delay) / .18f;
            if (life < 0f || life >= 1f) continue;
            float noise = PixelMotion.Noise(seed, index);
            Vector2 drift = (across * (index - 1) + forward * (index == 1 ? .88f : .25f - noise * .5f)).normalized;
            Vector2 side = new(-drift.y, drift.x);
            Vector2 at = point + drift * (1.7f + PixelMotion.EaseOut(life) * (5f + noise * 3f));
            float length = Mathf.Lerp(3.1f + noise, 1.2f, life);
            float width = Mathf.Lerp(1.15f, .4f, life);
            float opacity = 1f - Mathf.InverseLerp(.48f, 1f, life);
            air.Poly(life < .34f ? Pale : Gold, opacity, at + drift * length,
                at + side * width, at - drift * (length * .48f), at - side * (width * .62f));
        }
    }

    /// <summary>将实际高度投到原版画面的上方，地影直接使用原平面位置。</summary>
    /// <param name="point">包含真实离地高度的位置。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>收掉本次施放使用的两层画面。</summary>
    public void Dispose()
    {
        air.Dispose();
        shadow.Dispose();
    }
}
