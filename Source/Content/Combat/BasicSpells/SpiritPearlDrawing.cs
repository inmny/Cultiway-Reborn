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

/// <summary>远景明珠的厚壳、压低的倒影和到账后从触点翻开的碎面。</summary>
internal sealed class SpiritPearlGrandDrawing(Transform root, int seed) : IDisposable
{
    /// <summary>大珠保留原术暖金壳和淡内芯，每格使用八个画稿像素。</summary>
    private const int Size = 384, Density = 8;
    private const string Ink = "#513A34", Amber = "#A26940", Gold = "#D69757",
        Pale = "#F3C981", Core = "#FFF3C8";
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>地面反光与空中珠壳各有自己的遮挡和坐标。</summary>
    private readonly PixelWorldCanvas ground = new(root, "明珠巨相 · 地纹", RenderSortingLayerNames.Objects_4,
        -108, Size, Size, Density);
    private readonly PixelWorldCanvas air = new(root, "明珠巨相 · 琥珀珠面", RenderSortingLayerNames.EffectsTop_5,
        1, Size, Size, Density);

    /// <summary>以实际珠心或触点为中心，先画压在地面的断影，再画离地厚壳或到账余势。</summary>
    /// <param name="launch">明珠离手时的实际挂点。</param>
    /// <param name="position">珠子最后一次实际飞过的位置。</param>
    /// <param name="contact">停飞后使用的实际触点。</param>
    /// <param name="heading">实际飞行来向。</param>
    /// <param name="time">从本珠离手经过的秒数。</param>
    /// <param name="age">从停飞经过的秒数，负值表示仍在飞行。</param>
    /// <param name="scale">按本珠时钟成长后的画面倍率。</param>
    /// <param name="restored">是否确实补充了灵力。</param>
    internal void Draw(Vector3 launch, Vector3 position, Vector3 contact, Vector2 heading, float time, float age,
        float scale, bool restored)
    {
        Vector3 centre = restored ? contact : position;
        float size = 7.5f * Mathf.Clamp(scale, 1f, 12f);
        air.Place(centre, false);
        ground.Place(new Vector2(centre.x, centre.y), false);
        air.Clear();
        ground.Clear();
        Vector2 direction = new(heading.x, -heading.y);
        Vector2 hand = Middle + new Vector2(launch.x - centre.x, centre.y - launch.y) * Density;
        DrawDeliveryPath(hand, direction, age, size, restored);
        if (restored) DrawArrival(centre.z * Density, direction, age, size);
        else DrawShell(centre.z * Density, direction, time, age, size);
        ground.Publish();
        air.Publish();
    }

    /// <summary>暖金双棱沿离手点和当前珠心之间展开，到账后从手边逐段退向实际触点。</summary>
    private void DrawDeliveryPath(Vector2 hand, Vector2 direction, float age, float size, bool restored)
    {
        float retreat = age < 0f ? 0f : Mathf.Clamp01(age / (restored ? .68f : .32f));
        Vector2 start = Vector2.Lerp(hand, Middle, retreat);
        float reach = Vector2.Distance(start, Middle);
        if (reach < 1f) return;
        float fade = 1f - retreat;
        Vector2 across = new(-direction.y, direction.x);
        float width = Mathf.Min(reach * .48f, size * .58f) * fade;
        Vector2 split = Vector2.Lerp(start, Middle, .58f);
        ground.Poly(Ink, fade * .82f, start, split + across * width, Middle, split - across * width);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 elbow = split + across * (width * side);
            ground.Poly(Gold, fade, start, elbow, Middle, split + across * (width * side * .56f));
            ground.Bar(Vector2.Lerp(elbow, Middle, .16f), Vector2.Lerp(elbow, Middle, .72f), 2f, Pale, fade);
        }
    }

    /// <summary>飞行中的珠壳从掌边鼓起，暗背双棱转入亮面，影子沿真实路线滑过地表。</summary>
    private void DrawShell(float height, Vector2 direction, float time, float age, float size)
    {
        float fade = age < 0f ? 1f : 1f - Mathf.Clamp01(age / .32f);
        float width = size * (.64f + .30f * fade);
        float bodyHeight = size * (.52f + .48f * fade);
        Vector2 crown = Middle + Vector2.up * (height + bodyHeight * .65f);
        Vector2 rim = crown + Vector2.down * (bodyHeight * .72f);
        ground.Disc(Middle - direction * size * .19f, width, size * .26f, Ink, .56f * fade);
        ground.Bar(Middle - direction * size, Middle + direction * size * .58f, 1.3f, Gold, .75f * fade);
        air.Poly(Ink, fade, crown + Vector2.up * bodyHeight, crown + Vector2.right * width,
            rim + Vector2.right * (width * .73f), rim + Vector2.down * (bodyHeight * .56f),
            rim - Vector2.right * (width * .73f), crown - Vector2.right * width);
        air.Poly(Amber, fade, crown + Vector2.up * (bodyHeight * .85f), crown + Vector2.right * (width * .85f),
            rim + Vector2.right * (width * .55f), rim + Vector2.down * (bodyHeight * .37f), crown - Vector2.right * (width * .72f));
        // 壳的两侧向外掀开，露出旧壳的暗背和朝上的亮棱。
        float unfold = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / .24f)) * fade;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 outward = Vector2.right * side;
            Vector2 hinge = rim + outward * (width * .47f);
            Vector2 crest = crown + outward * (width * (1f + .70f * unfold)) + Vector2.up * (bodyHeight * .22f);
            Vector2 lip = Vector2.Lerp(hinge, crest, .60f) + Vector2.up * (bodyHeight * .31f * unfold);
            Vector2 heel = Vector2.Lerp(hinge, crest, .52f) + Vector2.down * (bodyHeight * .29f * unfold);
            air.Poly(Ink, unfold, hinge, lip, crest, heel);
            air.Poly(Gold, unfold, hinge, lip, crest, Vector2.Lerp(heel, lip, .45f));
            air.Bar(Vector2.Lerp(hinge, lip, .37f), crest, 2.2f, Pale, unfold);
        }
        float turn = Mathf.Sin(time * 13f);
        Vector2 shine = crown + Vector2.right * (turn * width * .22f) + Vector2.up * (bodyHeight * .18f);
        air.Poly(Gold, fade, shine + Vector2.up * (bodyHeight * .59f), shine + Vector2.right * (width * .58f),
            rim + Vector2.right * (width * .25f), shine - Vector2.right * (width * .64f));
        air.Disc(shine, width * .32f, bodyHeight * .38f, Pale, fade);
        air.Bar(shine + new Vector2(-width * .19f, -bodyHeight * .02f),
            shine + new Vector2(width * .11f, -bodyHeight * .24f), 1.7f, Core, fade);
    }

    /// <summary>实际到账后才从触点翻起碎面。贴地亮脉和不同高度的碎片按各自时点收尽。</summary>
    private void DrawArrival(float height, Vector2 direction, float age, float size)
    {
        float phase = Mathf.Clamp01(age / .80f);
        float spread = PixelMotion.EaseOut(phase);
        float fade = 1f - Mathf.InverseLerp(.18f, 1f, phase);
        Vector2 foot = Middle;
        Vector2 touch = foot + Vector2.up * height;
        Vector2 across = new(-direction.y, direction.x);
        float flash = 1f - Mathf.InverseLerp(0f, .17f, age);
        air.Bar(touch, touch + Vector2.up * size * (1.2f + spread * .5f), 1f + 3f * flash, Pale, flash);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * .25f;
            float noise = PixelMotion.Noise(seed, i);
            Vector2 ray = direction * Mathf.Cos(angle) + across * Mathf.Sin(angle);
            Vector2 tip = foot + ray * (size * (1.12f + noise * .29f) * spread);
            Vector2 bend = Vector2.Lerp(foot, tip, .48f) + across * ((noise - .5f) * 4f);
            Vector2 edge = new(-ray.y, ray.x);
            float rootWidth = size * .18f * spread * fade;
            ground.Poly(Ink, fade, Vector2.Lerp(foot, bend, phase), bend + edge * rootWidth,
                tip, bend - edge * (rootWidth * .6f));
            ground.Poly(Gold, fade, bend - edge * (rootWidth * .36f), bend + edge * (rootWidth * .65f), tip);
            ground.Bar(bend, tip, 2.4f * fade, Pale, fade);
            float lift = size * (.72f + noise * .86f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase * 1.12f));
            Vector2 shard = Vector2.Lerp(touch, tip, spread) + Vector2.up * lift;
            float length = size * (.36f + noise * .20f) * fade;
            air.Poly(Ink, fade, shard + ray * length, shard + edge * (length * .43f),
                shard - ray * (length * .53f), shard - edge * (length * .24f));
            air.Poly(Gold, fade, shard + ray * (length * .91f), shard + edge * (length * .30f),
                shard - ray * (length * .41f), shard - edge * (length * .14f));
            air.Bar(shard, shard + ray * (length * .78f), 1.8f, i % 3 == 0 ? Core : Pale, fade);
        }
    }

    /// <summary>珠面和地面余光同时归还画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
