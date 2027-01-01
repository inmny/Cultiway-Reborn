using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Const;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>贴着实际鞭形翻亮水面，并只从触身的一点挤出水珠。</summary>
internal sealed class WaterLashDrawing : IDisposable
{
    /// <summary>画布与原版地图共用固定的像素网格。</summary>
    private const int Density = 16;
    private readonly int size;
    private readonly PixelWorldCanvas air, ground;
    private readonly int seed;
    /// <summary>水带铺开的地图横向，以及本招的外观增长节奏。</summary>
    private readonly Vector2 forward, side;
    private readonly SpellAppearance appearance;

    /// <summary>喷溅与脚下水滴共用水带的色阶。</summary>
    private const string SprayShadow = "#195576", SprayWater = "#448FB8", SprayLight = "#9BE8E7", PressLight = "#D9FFF0";

    /// <summary>复用每段的屏幕中心线与宽度，画一条连续的有色水面。</summary>
    private readonly Sliver[] slivers = new Sliver[WaterLashPath.Segments];
    private readonly List<Vector2> stripPoints = new(WaterLashPath.Segments * 3);

    /// <summary>画面上的一段轴线、边缘和实际段宽。</summary>
    /// <param name="begin">屏幕起点。</param>
    /// <param name="end">屏幕终点。</param>
    /// <param name="radius">像素半宽。</param>
    private readonly struct Sliver(Vector2 begin, Vector2 end, float radius)
    {
        internal readonly Vector2 Begin = begin, Delta = end - begin;
        internal readonly float Length = (end - begin).sqrMagnitude;
        internal readonly float Radius = radius;
    }

    /// <summary>水带画在人物前，脚下影和落下的水珠投在真实地图点。</summary>
    /// <param name="root">本次施放的原版绘制节点。</param>
    /// <param name="seed">错开水珠各自运动的施放种子。</param>
    /// <param name="direction">出鞭方向。</param>
    /// <param name="appearance">系列设置的目标大小和长成时间。</param>
    internal WaterLashDrawing(Transform root, int seed, Vector2 direction, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        forward = direction;
        side = new Vector2(-direction.y, direction.x);
        size = appearance.Target > 1f ? 544 : 112;
        air = new PixelWorldCanvas(root, "水鞭 · 翻面", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        ground = new PixelWorldCanvas(root, "水鞭 · 脚下", RenderSortingLayerNames.Objects_4, -96, size, size, Density);
    }

    /// <summary>先由实际路径画液带，再在实触点压亮和落珠。受阻或空挥直接收回。</summary>
    /// <param name="path">给碰撞使用的同一根水带。</param>
    /// <param name="elapsed">施放已经经过的世界秒数。</param>
    /// <param name="recoveredAt">开始收鞭的时点，尚未开始时为负。</param>
    /// <param name="touched">鞭梢是否确实碰到指定敌人。</param>
    /// <param name="contact">真实触身的表面点及高度。</param>
    /// <param name="acrossContact">实际最后一小段的来向。</param>
    internal void Draw(WaterLashPath path, float elapsed, float recoveredAt, bool touched, Vector3 contact, Vector2 acrossContact)
    {
        float age = elapsed - recoveredAt;
        float gather = Mathf.InverseLerp(0f, WaterLashCast.Windup, elapsed);
        float swing = Mathf.InverseLerp(WaterLashCast.Windup, WaterLashCast.Windup + WaterLashCast.Swing, elapsed);
        float shrink = recoveredAt < 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
            touched ? .044f : .018f, WaterLashCast.Recoil, age));
        Vector2 sky = Place(air, (Project(path.Points[0]) + Project(path.Tip)) * .5f);
        Vector2 floor = Place(ground, ((Vector2)path.Points[0] + (Vector2)path.Tip) * .5f);
        if (shrink < 1f)
        {
            DrawStrip(path, sky, floor, path.Last * (1f - shrink), gather, swing, shrink);
        }

        if (appearance.Target > 1f)
        {
            float growth = Mathf.Clamp01((appearance.At(elapsed, appearance.Seconds) - 1f) / 3f);
            float close = recoveredAt < 0f ? 0f : Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.03f, touched ? .24f : WaterLashCast.Recoil, age));
            DrawCrest(path, sky, floor, path.Last * (1f - close), growth, swing, close);
            if (touched)
                DrawWash(contact, acrossContact, floor, age, growth);
            if (shrink < 1f)
                air.Bar(Pixel(Project(path.Points[0]), sky), Pixel(Project(path.Points[1]), sky),
                    2.4f, PressLight, growth * (1f - shrink));
        }

        if (touched)
        {
            DrawPress(contact, acrossContact, sky, age);
            DrawDrops(contact, acrossContact, sky, floor, age);
        }
        air.Publish();
        ground.Publish();
    }

    /// <summary>沿实际水带翻起宽卷，地图留水影，背面、折沿和水筋分别起伏。</summary>
    /// <param name="path">供碰撞使用的水带轴线。</param>
    /// <param name="sky">空中画布中心。</param>
    /// <param name="floor">地面画布中心。</param>
    /// <param name="last">尚未收回的鞭形节数。</param>
    /// <param name="growth">巨相长成的比例。</param>
    /// <param name="swing">实际挥舞进度。</param>
    /// <param name="shrink">收鞭进度。</param>
    private void DrawCrest(WaterLashPath path, Vector2 sky, Vector2 floor, float last, float growth, float swing, float shrink)
    {
        float strength = growth * (1f - shrink);
        if (strength <= .015f || last <= 0f) return;
        float opacity = Mathf.Lerp(.56f, .94f, growth) * (1f - shrink);
        for (int index = 0; index < Mathf.CeilToInt(last); index++)
        {
            float step = Mathf.Clamp01(last - index);
            Vector3 begin = path.Points[index];
            Vector3 end = Vector3.Lerp(begin, path.Points[index + 1], step);
            var a = CrestAt(begin, index / last, strength, swing);
            var b = CrestAt(end, (index + step) / last, strength, swing);
            ground.Poly("#154562", opacity * .72f, Pixel(begin, floor), Pixel(a.Foot, floor),
                Pixel(b.Foot, floor), Pixel(end, floor));
            ground.Bar(Pixel(a.Foot, floor), Pixel(b.Foot, floor), 4.2f * strength, SprayLight, opacity * .77f);
            air.Poly(SprayShadow, opacity, Pixel(Project(begin), sky), Pixel(a.Edge, sky),
                Pixel(b.Edge, sky), Pixel(Project(end), sky));
            air.Poly("#3CA9CC", opacity, Pixel(a.Rib, sky), Pixel(a.Edge, sky), Pixel(b.Edge, sky), Pixel(b.Rib, sky));
            air.Bar(Pixel(a.Edge, sky), Pixel(b.Edge, sky), 4.8f * strength, SprayLight, opacity);
            if (index % 2 == 0)
                air.Bar(Pixel(a.Rib, sky), Pixel(b.Edge, sky), 2.7f * strength, PressLight, opacity * .80f);
        }
    }

    /// <summary>每节水带的投影边缘、上翻鞭沿与内侧翻面线。</summary>
    /// <param name="point">原水带在该处的地图位置及高度。</param>
    /// <param name="along">从根到尚可见的鞭尖的比例。</param>
    /// <param name="strength">巨相当前长成与收束的合计比例。</param>
    /// <param name="swing">甩鞭进度控制水带先偏向两侧再反卷。</param>
    private (Vector2 Foot, Vector2 Edge, Vector2 Rib) CrestAt(Vector3 point, float along, float strength, float swing)
    {
        float arch = Mathf.Sin(Mathf.PI * along) * strength;
        float fold = Mathf.Sin(2f * Mathf.PI * (along - swing * .44f));
        Vector2 foot = (Vector2)point + arch * (forward * (5.8f - 2.6f * fold) + side * (2.6f + 3.2f * fold));
        Vector2 edge = foot + arch * forward * (3.7f + 2.4f * fold) +
            Vector2.up * (point.z + arch * (9.2f + 2.5f * fold));
        Vector2 rib = Vector2.Lerp(Project(point), edge, .56f + .12f * fold);
        return (foot, edge, rib);
    }

    /// <summary>梢尖碰到敌人才从触点向两侧铺出贴地泡线，随落水散尽。</summary>
    /// <param name="contact">真实触身点。</param>
    /// <param name="direction">鞭梢在触身时的来向。</param>
    /// <param name="floor">地面画布中心。</param>
    /// <param name="age">接触以来经过的秒数。</param>
    /// <param name="growth">巨相到达的大小。</param>
    private void DrawWash(Vector3 contact, Vector2 direction, Vector2 floor, float age, float growth)
    {
        float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .20f, age));
        float fade = 1f - Mathf.InverseLerp(.08f, WaterLashCast.Fade, age);
        Vector2 tangent = new(-direction.y, direction.x);
        Vector2 origin = contact;
        for (int wing = -1; wing <= 1; wing += 2)
        {
            Vector2 bend = origin + open * growth * (wing * tangent * 2.3f - direction * .7f);
            Vector2 end = origin + open * growth * (wing * tangent * 4.7f - direction * 2.7f);
            ground.Bar(Pixel(origin, floor), Pixel(bend, floor), 5.2f * fade, SprayShadow, fade * .82f);
            ground.Bar(Pixel(bend, floor), Pixel(end, floor), 3.4f * fade, SprayLight, fade * .92f);
        }
    }

    /// <summary>沿真实折弯铺色，亮带从鞭根向鞭梢推进并从水面的一侧翻向另一侧。</summary>
    /// <param name="path">实际折弯和节段厚度。</param>
    /// <param name="sky">空中画布中心。</param>
    /// <param name="floor">地面画布中心。</param>
    /// <param name="last">本拍尚可见的最后一小段。</param>
    /// <param name="gather">收带的进度。</param>
    /// <param name="swing">甩开的进度。</param>
    /// <param name="shrink">收回的进度。</param>
    private void DrawStrip(WaterLashPath path, Vector2 sky, Vector2 floor, float last, float gather, float swing, float shrink)
    {
        Vector2 low = Vector2.one * size, high = Vector2.zero;
        int count = Mathf.CeilToInt(last);
        if (count == 0) return;
        float opacity = Mathf.Lerp(.77f, 1f, gather) * (1f - .64f * shrink);
        for (int index = 0; index < count; index++)
        {
            Vector3 begin = path.Points[index];
            Vector3 end = Vector3.Lerp(begin, path.Points[index + 1], Mathf.Clamp01(last - index));
            Vector2 startPixel = Pixel(Project(begin), sky), endPixel = Pixel(Project(end), sky);
            float width = path.WidthAt(index + 1) * Density * (1f - .48f * shrink);
            slivers[index] = new Sliver(startPixel, endPixel, width);
            Vector2 pad = Vector2.one * width;
            low = Vector2.Min(low, Vector2.Min(startPixel, endPixel) - pad);
            high = Vector2.Max(high, Vector2.Max(startPixel, endPixel) + pad);
            ground.Bar(Pixel(begin, floor), Pixel(end, floor), width * .36f, "#1C4255",
                opacity * Mathf.Lerp(.27f, .12f, Mathf.Clamp01(begin.z)));
        }

        // 保留鞭梢这一小段水沫，随水带方向掉头，收带时和最后一截一起退去。
        int tip = count - 1;
        ref readonly Sliver lip = ref slivers[tip];
        var start = slivers[Mathf.Max(0,tip-3)].Begin;
        air.Between(ArtTiles.Spume, start, lip.Begin + lip.Delta, lip.Radius * 2.34f, opacity);
        stripPoints.Clear();
        for (int index = 0; index < count; index++)
        {
            ref readonly Sliver shape = ref slivers[index];
            stripPoints.Add(shape.Begin);
            stripPoints.Add(shape.Delta);
            stripPoints.Add(new Vector2(shape.Length, shape.Radius));
        }
        air.SpellInk(PixelSpellInk.WaterLash, Rect.MinMaxRect(low.x, low.y, high.x, high.y),
            new Vector4(gather, swing, shrink, opacity), new Vector4(count, WaterLashPath.Segments), data: stripPoints);
    }

    /// <summary>真实触点先压成横向水唇，再缩成两块错时断开的实色。</summary>
    /// <param name="contact">实际触身位置与离地高度。</param>
    /// <param name="direction">鞭梢来向。</param>
    /// <param name="centre">空中画布中心。</param>
    /// <param name="age">从真实触身开始经过的世界秒数。</param>
    private void DrawPress(Vector3 contact, Vector2 direction, Vector2 centre, float age)
    {
        if (age >= .091f) return;
        float open = Mathf.InverseLerp(.018f, .091f, age);
        float fade = 1f - open;
        Vector2 tangent = new(direction.x, -direction.y);
        Vector2 side = new(-tangent.y, tangent.x);
        Vector2 point = Pixel(Project(contact), centre);
        Vector2 foot = point - tangent * (1.25f + open * 1.8f);
        Vector2 upper = point + side * (2.05f + open * 1.6f);
        Vector2 lower = point - side * (1.85f + open * 1.15f);
        air.Poly(SprayShadow, fade, foot - side * .8f, upper, point + tangent * .60f, lower);
        air.Poly(open < .5f ? PressLight : SprayLight, fade,
            foot + side * .18f, upper - side * .38f, point + tangent * .35f, lower + side * .38f);
        if (open > .21f)
            air.Disc(lower - tangent * (.65f + open), .75f, .62f, SprayLight, fade * .83f);
    }

    /// <summary>水珠带着卷曲的侧向余势从触点脱落，落回对应地图表面。</summary>
    /// <param name="contact">实际触身位置与离地高度。</param>
    /// <param name="direction">鞭梢来向。</param>
    /// <param name="sky">空中画布中心。</param>
    /// <param name="floor">地面画布中心。</param>
    /// <param name="age">从真实触身开始经过的世界秒数。</param>
    private void DrawDrops(Vector3 contact, Vector2 direction, Vector2 sky, Vector2 floor, float age)
    {
        Vector2 side = new(-direction.y, direction.x);
        for (int index = 0; index < 7; index++)
        {
            float elapsed = age - (.021f + index * .007f);
            float land = Mathf.Lerp(.091f, .149f, PixelMotion.Noise(seed, index * 3));
            if (elapsed < 0f || elapsed >= land + .070f) continue;
            float fall = Mathf.Clamp01(elapsed / land);
            float spray = PixelMotion.EaseOut(fall);
            float spread = Mathf.Lerp(.14f, .49f, PixelMotion.Noise(seed, index * 3 + 1)) * (index % 2 == 0 ? 1f : -1f);
            float back = Mathf.Lerp(.10f, .36f, PixelMotion.Noise(seed, index * 3 + 2));
            Vector2 point = (Vector2)contact + (side * spread - direction * back) * spray;
            float height = contact.z * (1f - fall * fall) + .17f * Mathf.Sin(Mathf.PI * fall);
            float radius = index < 3 ? 1.40f : .77f;
            if (elapsed < land)
            {
                Vector2 pixel = Pixel(point + Vector2.up * height, sky);
                air.Disc(pixel, radius, radius * 1.12f, SprayShadow, .91f);
                air.Disc(pixel - new Vector2(.35f, .46f), radius * .64f, radius * .58f, SprayLight, .92f);
            }
            else
            {
                float fade = 1f - Mathf.InverseLerp(land, land + .070f, elapsed);
                Vector2 pixel = Pixel(point, floor);
                ground.Disc(pixel, radius * 1.36f, radius * .54f, SprayShadow, fade * .82f);
                ground.Disc(pixel - new Vector2(.35f, .27f), radius * .68f, radius * .42f, SprayWater, fade);
            }
        }
    }

    /// <summary>把画布对齐固定地图像素，避免人物移动时整块画面抖动。</summary>
    /// <param name="canvas">要摆放的画层。</param>
    /// <param name="point">想要靠近的世界坐标。</param>
    private static Vector2 Place(PixelWorldCanvas canvas, Vector2 point)
    {
        Vector2 centre = new(Mathf.Round(point.x * Density) / Density, Mathf.Round(point.y * Density) / Density);
        canvas.Place(centre, false);
        canvas.Clear();
        return centre;
    }

    /// <summary>原版俯视画面沿画面竖向显示离地高度。</summary>
    /// <param name="point">实际地图坐标及高度。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>将世界点换成从画布顶端往下数的像素坐标。</summary>
    /// <param name="point">地图平面或已投影的世界点。</param>
    /// <param name="centre">画布的对齐中心。</param>
    private Vector2 Pixel(Vector2 point, Vector2 centre) => new(
        size * .5f + (point.x - centre.x) * Density, size * .5f - (point.y - centre.y) * Density);

    /// <summary>一起回收空中和地面画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
