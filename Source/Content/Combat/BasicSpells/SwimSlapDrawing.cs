using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用厚青色托起一片不齐的白浪缘，触身后只在原版游泳身位附近卷水。</summary>
internal sealed class SwimSlapDrawing : IDisposable
{
    /// <summary>巨浪折落以后，余水继续贴水收匀。</summary>
    internal const float CurtainFade = .88f;
    /// <summary>画布与像素都以原版人物的地图尺寸为参照。</summary>
    private readonly int size;
    private readonly float density;

    /// <summary>从水脚暗青、透青侧面到短促白沫的原色。</summary>
    private const string Dark = "#10505f", Shade = "#176879", Water = "#238c97",
        Fold = "#43b9b5", Pale = "#92e9e0", White = "#f2fffc";

    /// <summary>主体和远侧水珠在人物后面，只有近侧几滴盖到游泳身位。</summary>
    private readonly PixelWorldCanvas water, near;

    /// <summary>本次浪的来向、横向、种子与浅水边界。</summary>
    private readonly SwimSlapPath path;
    private readonly SpellAppearance appearance;
    private Vector2 forward, side;
    private readonly int seed;

    /// <summary>随浪头移动的画布中心，吸附到原版像素网格。</summary>
    private Vector2 centre;

    /// <summary>只创建本次施放需要的两个透明图层。</summary>
    /// <param name="root">本次施放的画层根。</param>
    /// <param name="path">实际原版浅水边界。</param>
    /// <param name="direction">短浪的来向。</param>
    /// <param name="seed">本次碎沫使用的固定种子。</param>
    /// <param name="appearance">短浪长成高水幕的速度和尺寸。</param>
    internal SwimSlapDrawing(Transform root, SwimSlapPath path, Vector2 direction, int seed, SpellAppearance appearance)
    {
        this.path = path;
        this.seed = seed;
        this.appearance = appearance;
        size = appearance.Target > 1f ? 320 : 48;
        density = appearance.Target > 1f ? 8f : 16f;
        SetFacing(direction);
        water = new PixelWorldCanvas(root, "泼潮 · 厚水", RenderSortingLayerNames.Objects_4, -91, size, size, density);
        near = new PixelWorldCanvas(root, "泼潮 · 近侧水珠", RenderSortingLayerNames.EffectsTop_5, 1, size, size, density);
    }

    internal void SetFacing(Vector2 direction)
    {
        forward = direction;
        side = new Vector2(-direction.y, direction.x);
    }

    /// <summary>画短浪的抬升和压合，命中才画围绕人物的水珠。</summary>
    /// <param name="front">浪最前端实际走到的位置。</param>
    /// <param name="elapsed">施放已经经过的世界秒数。</param>
    /// <param name="after">停止推进以来的世界秒数，推进时为负。</param>
    /// <param name="hit">是否真的碰到游泳者。</param>
    /// <param name="contact">实际接触点。</param>
    /// <param name="swimmer">原版游泳者的当前身位。</param>
    /// <param name="height">本次相碰的侧身高度。</param>
    /// <param name="returnFrom">回卷前的实际身位，普通前推不画回流。</param>
    internal void Draw(Vector2 front, float elapsed, float after, bool hit, Vector2 contact, Vector2 swimmer, float height,
        Vector2? returnFrom, float lift = 0f)
    {
        centre = new Vector2(Mathf.Round(front.x * density), Mathf.Round(front.y * density)) / density;
        water.Place(centre + Vector2.up * lift, false);
        near.Place(centre + Vector2.up * lift, false);
        water.Clear();
        near.Clear();

        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, SwimSlapCast.Gather, elapsed));
        float roll = Mathf.InverseLerp(SwimSlapCast.Gather, SwimSlapCast.Gather + .22f, elapsed);
        bool curtain = appearance.Target > 1f;
        float press = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, curtain ? .48f : .14f, after));
        float foam = 1f - Mathf.InverseLerp(curtain ? .23f : .025f,
            curtain ? CurtainFade : hit ? .23f : .16f, after);
        if (foam > 0f)
        {
            if (curtain) WaterCurtain(front, elapsed, rise, press, foam);
            else Crest(front, elapsed, rise, roll, press, foam, hit ? height : .15f);
        }
        if (returnFrom is { } from && foam > 0f) ReturnWake(from, swimmer, foam);
        if (hit)
        {
            Drops(contact, swimmer, height, after);
            if (curtain)
            {
                BreakingFoam(contact, after, returnFrom.HasValue);
                WashArc(contact, after, returnFrom.HasValue);
            }
        }

        water.Publish();
        near.Publish();
    }

    /// <summary>触到人物才从接点散开飞沫。回卷时，飞沫顺着回岸方向倒落。</summary>
    /// <param name="contact">实际水线触点。</param>
    /// <param name="after">触身后经过的世界时间。</param>
    /// <param name="returns">是否采用主浪的回卷方向。</param>
    private void BreakingFoam(Vector2 contact, float after, bool returns)
    {
        Vector2 direction = returns ? -forward : forward;
        for (int lane = -11; lane <= 11; lane++)
        {
            float taper = 1f - Mathf.Abs(lane) / 12f;
            float varied = global::PixelFx.PixelMotion.Noise(seed, lane + 28);
            float progress = (after - .014f * (1f - taper)) / (.14f + .16f * varied);
            if (progress < 0f || progress >= 1f) continue;
            Vector2 stop = path.Limit(contact, contact + (direction * (.24f + .32f * varied) +
                side * (lane * .086f)) * progress);
            float lift = progress * (1f - progress) * (2.4f + 4f * taper * varied);
            Vector2 pixel = Pixel(stop + Vector2.up * lift);
            water.Box(pixel.x, pixel.y, 1.5f + taper, 1.4f, varied > .4f ? White : Pale, 1f - progress);
        }
    }

    /// <summary>宽水脚长出多重卷棱，水脚收缩后上缘向水面塌落。</summary>
    /// <param name="front">实际浪缘中心。</param>
    /// <param name="elapsed">法术世界时间。</param>
    /// <param name="rise">起浪比例。</param>
    /// <param name="press">水幕压回水面的比例。</param>
    /// <param name="foam">消退后剩余的水沫。</param>
    private void WaterCurtain(Vector2 front, float elapsed, float rise, float press, float foam)
    {
        float growth = Mathf.Min(16f, appearance.At(elapsed, appearance.Seconds));
        float halfWidth = (.38f + .4f * rise) * growth * (1f + .14f * press);
        int lanes = Mathf.CeilToInt(halfWidth * density);
        for (int lane = -lanes; lane <= lanes; lane++)
        {
            float across = lane / (float)lanes;
            float taper = Mathf.Sqrt(Mathf.Max(0f, 1f - across * across));
            float fold = .62f + .38f * Mathf.Sin(lane * .38f - elapsed * 14f + seed * .11f);
            Vector2 rim = front + side * (across * halfWidth) - forward * ((1f - taper) * .23f * growth);
            if (!path.AllowsWater(rim) || !path.Limit(front, rim).Equals(rim)) continue;
            float crest = growth * rise * (.42f + .27f * fold) * taper * (1f - .96f * press);
            float tail = growth * (.27f + .27f * rise) * taper * (1f - .35f * press);
            int rows = Mathf.FloorToInt(Vector2.Distance(rim, path.Limit(rim, rim - forward * tail)) * density);
            for (int row = rows; row >= 0; row--)
            {
                Vector2 at = rim - forward * (row / density);
                float depth = row / (float)Mathf.Max(1, rows);
                Vector2 pixel = Pixel(at);
                float height = crest * (1f - depth * depth);
                float opacity = foam * taper * (.65f + .35f * rise);
                water.Box(pixel.x, pixel.y, 2.6f, 2.6f, depth > .6f ? Shade : Dark, opacity);
                string colour = depth > .58f ? Shade : depth > .22f ? Water : Fold;
                water.Box(pixel.x, pixel.y - height * density * .43f, 2.7f,
                    2f + height * density * .86f, colour, opacity);
                if (depth < .2f && crest > .2f)
                {
                    water.Box(pixel.x, pixel.y - height * density * .72f, 2.5f, 2.8f, Shade, opacity);
                    water.Box(pixel.x, pixel.y - height * density, fold > .76f ? 4.6f : 3.2f,
                        fold > .58f ? 4.2f : 3f, fold > .54f ? White : Pale, opacity);
                }
            }
        }
    }

    /// <summary>实际接水后两道碎白沫沿连通水面摊开，越到外圈越疏。</summary>
    /// <param name="contact">真实触点。</param>
    /// <param name="after">接触后的时间。</param>
    /// <param name="returns">主浪回卷时让水沫更多流向来路。</param>
    private void WashArc(Vector2 contact, float after, bool returns)
    {
        for (int ring = 0; ring < 2; ring++)
        {
            float age = (after - ring * .14f) / .68f;
            if (age <= 0f || age >= 1f) continue;
            float extent = Mathf.Min(16f, appearance.Target) * (.12f + .54f * Mathf.Sqrt(age));
            for (int step = 0; step < 64; step++)
            {
                float angle = step * (2f * Mathf.PI / 64f);
                float fray = global::PixelFx.PixelMotion.Noise(seed + ring * 7, step);
                Vector2 point = contact + extent * (side * Mathf.Sin(angle) +
                    forward * (.59f * Mathf.Cos(angle) + (returns ? -.16f : .16f)));
                if (!path.AllowsWater(point) || !path.Limit(contact, point).Equals(point)) continue;
                Vector2 pixel = Pixel(point);
                float alpha = (1f - age) * (.45f + .55f * fray);
                water.Box(pixel.x, pixel.y, 2.4f + 3.2f * fray, 2.7f, ring == 0 ? White : Pale, alpha);
            }
        }
    }

    /// <summary>两条向岸侧收紧的白沫只画在人物实际回卷走过的浅水上。</summary>
    /// <param name="from">受力前的真实身位。</param>
    /// <param name="swimmer">回卷后当前身位。</param>
    /// <param name="foam">水沫消散中的保留量。</param>
    private void ReturnWake(Vector2 from, Vector2 swimmer, float foam)
    {
        float moved = Vector2.Dot(from - swimmer, forward);
        if (moved < .06f) return;
        for (int lane = -1; lane <= 1; lane += 2)
        for (int step = 1; step <= 5; step++)
        {
            float progress = step / 5f;
            Vector2 point = from - forward * (moved * progress) + side * (lane * (.22f - .11f * progress));
            if (!path.AllowsWater(point)) continue;
            Vector2 pixel = Pixel(point);
            water.Box(pixel.x, pixel.y, 1.3f, 1.3f, step == 5 ? White : Pale, foam * progress);
        }
    }

    /// <summary>各段前缘先后翻亮，厚水从前端向后压薄并留出两侧的透水缝。</summary>
    /// <param name="front">实际前缘的中心。</param>
    /// <param name="elapsed">本次纹理变化的世界时间。</param>
    /// <param name="rise">浪从水面拱起的比例。</param>
    /// <param name="roll">浪缘向前翻卷的比例。</param>
    /// <param name="press">接触或落空以后压扁的比例。</param>
    /// <param name="alpha">这拍水色的保留量。</param>
    /// <param name="height">前缘相碰时的实际高度。</param>
    private void Crest(Vector2 front, float elapsed, float rise, float roll, float press, float alpha, float height)
    {
        float half = SwimSlapCast.CrestWidth * (.52f + .48f * rise + .26f * press);
        float tail = (.20f + .40f * rise - .13f * roll) * (1f - .48f * press);
        for (int lane = -7; lane <= 7; lane++)
        {
            float across = lane / 7f, edge = 1f - across * across;
            float ridge = Mathf.Sin(across * 5.4f - elapsed * 15f + seed * .13f);
            float tip = (.10f + .10f * roll) * (1f - edge) + .04f * (1f - ridge);
            float lift = height * rise * (.42f + .58f * edge) * (1f - press) + .047f * ridge * rise;
            Vector2 rim = front + side * (across * half) - forward * tip;
            Vector2 back = rim - forward * (tail * (.28f + .72f * edge));
            for (int strip = 7; strip >= 0; strip--)
            {
                float depth = strip / 7f;
                Vector2 point = Vector2.Lerp(rim, back, depth);
                if (!SwimSlapPath.IsShallow(path.TileAt(point))) continue;

                float crestHeight = Mathf.Max(0f, lift * (1f - depth * depth));
                Vector2 pixel = Pixel(point);
                float opacity = alpha * (.58f + .42f * rise);
                water.Box(pixel.x, pixel.y, 1.4f, 1.25f + crestHeight * density, depth > .54f ? Dark : Shade, opacity);
                pixel.y -= crestHeight * density;
                string colour = depth > .70f ? Shade : depth > .43f + ridge * .12f ? Water : Fold;
                float broken = Mathf.Sin(lane * 1.57f + elapsed * 12f + seed * .31f) + ridge * .48f;
                if (rise > .34f && depth < .23f && broken > -.68f + press * .82f)
                    colour = depth == 0f && broken > -.18f ? White : Pale;
                water.Box(pixel.x, pixel.y, 1.25f + (colour == White ? .9f * edge : 0f),
                    colour == White && broken > .55f ? 2f : 1.2f, colour, opacity);
            }
        }
    }

    /// <summary>以入水侧为起点，让两股水珠先绕身，再错拍落回水面。</summary>
    /// <param name="contact">最初产生水珠的触点。</param>
    /// <param name="swimmer">当下仍在水里的原版身位。</param>
    /// <param name="height">浪触到身侧的高度。</param>
    /// <param name="after">实际接触后经过的世界秒数。</param>
    private void Drops(Vector2 contact, Vector2 swimmer, float height, float after)
    {
        for (int index = 0; index < 9; index++)
        {
            float varied = global::PixelFx.PixelMotion.Noise(seed, index);
            float life = .16f + .12f * varied;
            float age = (after - index / 3 * .021f) / life;
            if (age < 0f || age >= 1f) continue;

            float angle = (index % 2 == 0 ? 1f : -1f) * (.19f + .55f * varied + age * (1.9f + .44f * varied));
            Vector2 around = -forward * Mathf.Cos(angle) + side * Mathf.Sin(angle);
            Vector2 point = Vector2.Lerp(contact, swimmer + around * (.20f + .22f * age + .12f * varied),
                Mathf.Clamp01(age * 4.4f));
            if (!SwimSlapPath.IsShallow(path.TileAt(point))) continue;

            float lift = height * (1f - age) + age * (1f - age) * (.62f + .72f * varied);
            Vector2 pixel = Pixel(point + Vector2.up * lift);
            float opacity = 1f - Mathf.InverseLerp(.40f, 1f, age);
            PixelWorldCanvas layer = point.y <= swimmer.y ? near : water;
            layer.Box(pixel.x, pixel.y, 1.8f, 2.1f, Water, opacity);
            layer.Box(pixel.x, pixel.y - .7f, age < .35f && varied > .38f ? 1.8f : 1f, 1f,
                age < .57f ? White : Pale, opacity);
        }
    }

    /// <summary>将原版平面或已投影的地图坐标转换为向下的绘图坐标。</summary>
    /// <param name="point">画面上的地图点。</param>
    private Vector2 Pixel(Vector2 point) =>
        new(size * .5f + (point.x - centre.x) * density, size * .5f - (point.y - centre.y) * density);

    /// <summary>归还人物前后的两张画布。</summary>
    public void Dispose()
    {
        near.Dispose();
        water.Dispose();
    }
}
