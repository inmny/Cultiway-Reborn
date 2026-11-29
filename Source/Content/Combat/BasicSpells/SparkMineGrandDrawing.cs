using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SparkMineCast
{
    /// <summary>悬壳从同一地面支点向上生长，画布向上留出开壳余量。</summary>
    private const int GrandWidth = 128, GrandHeightPixels = 144;

    /// <summary>画布上移量，底部仍覆盖实际放电的圆。</summary>
    private const float GrandLift = 2.4f;

    /// <summary>巨相空中层与普通鸣珠共用正式锁点，投影和放电另画在原地。</summary>
    private void CreateGrandDrawing()
    {
        air = Own(new PixelWorldCanvas(Root, "鸣珠 · 六瓣雷壳", RenderSortingLayerNames.EffectsTop_5, 1,
            GrandWidth, GrandHeightPixels, Density));
        air.Place(centre + Vector2.up * GrandLift, false);
    }

    /// <summary>把生长参数转换成离地高度，最大高度受画布尺寸约束。</summary>
    /// <param name="elapsed">真实锁点后经过的秒数。</param>
    private float GrandHeight(float elapsed) => .65f + .8f * GrandGrowth(elapsed);

    /// <summary>按本珠自身的聚电时间长出悬壳。</summary>
    /// <param name="elapsed">真实锁点后经过的秒数。</param>
    private float GrandGrowth(float elapsed) => Clamp(appearance.At(elapsed, appearance.Seconds), 1f, 6f);

    /// <summary>六瓣雷壳向上聚成珠，放电时沿其脚下的六条雷沟拆开，然后层层收回。</summary>
    private void DrawGrand()
    {
        ground.Clear();
        air.Clear();
        bool fired = pulseAt >= 0f;
        float charge = Clamp01(time / ChargeFor);
        float age = fired ? time - pulseAt : 0f;
        float opening = fired ? SmoothStep(0f, 1f, Clamp01(age / .16f)) : 0f;
        float life = fired ? 1f - Clamp01(age / DischargeDrawingTime) : 1f;
        float growth = GrandGrowth(fired ? ChargeFor : time);
        float height = GrandHeight(fired ? ChargeFor : time) * (1f - .74f * opening);
        float shellRadius = .26f + .31f * growth;
        float turn = PixelMotion.Noise(Seed, 4) * PI;
        float radiusPixels = pulseRadius * Density;
        Vector2 hub = new(0f, height);

        if (!fired || age < FlashFor)
            DrawRim(fired ? Clamp01(age / FlashFor) : charge, fired);
        ground.Disc(groundOrigin, radiusPixels * .55f, radiusPixels * .36f, Ink, life * .56f);
        ground.Disc(groundOrigin, radiusPixels * .27f, radiusPixels * .19f, Blue, life * (fired ? .9f : .43f));

        // 先画珠后侧的壳瓣，中间落下珠芯，再画靠镜头的壳瓣。
        for (int side = 0; side < 2; side++)
        {
            for (int index = 0; index < 6; index++)
            {
                float angle = turn + index * PI / 3f;
                Vector2 radial = new(Cos(angle), Sin(angle));
                if ((radial.y >= 0f) != (side == 0)) continue;
                float texture = PixelMotion.Noise(Seed, index + 20);
                float local = Sqrt(life) * (fired ? 1f - .28f * opening * texture : Lerp(.57f, .99f, charge));
                DrawGrandSpoke(radial, radiusPixels, texture, charge, opening, local, fired);
                DrawGrandPetal(radial, hub, shellRadius, growth, texture, charge, opening, local, fired);
            }
            if (side == 0)
                DrawGrandCore(hub, shellRadius * (1f - .82f * opening), life);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>以实际电圈为边界画六条折沟，放电后让较长的分支先暗下去。</summary>
    /// <param name="radial">地面向外的方向。</param>
    /// <param name="radius">真实电圈的像素半径。</param>
    /// <param name="texture">本条雷沟稳定的偏折系数。</param>
    /// <param name="charge">聚电进度。</param>
    /// <param name="opening">放电和开壳的进度。</param>
    /// <param name="alpha">当前雷沟的亮度。</param>
    /// <param name="fired">是否已到实际放电拍。</param>
    private void DrawGrandSpoke(Vector2 radial, float radius, float texture, float charge, float opening, float alpha,
        bool fired)
    {
        Vector2 axis = new(radial.x, -radial.y);
        Vector2 tangent = new(-axis.y, axis.x);
        Vector2 root = groundOrigin + axis * (radius * .12f);
        Vector2 bend = groundOrigin + (axis * .46f + tangent * Lerp(-.15f, .15f, texture)) * radius;
        Vector2 tip = groundOrigin + axis * (radius * (fired ? Lerp(.96f, .72f, opening) : Lerp(.58f, .97f, charge)));
        float halfWidth = radius * (fired ? Lerp(.16f, .032f, opening) : .10f);
        ground.Poly(Ink, alpha, root + tangent * halfWidth, bend + tangent * halfWidth, tip,
            bend - tangent * halfWidth, root - tangent * halfWidth);
        ground.Poly(fired ? Blue : Ink, alpha, bend - tangent * halfWidth, tip,
            bend + tangent * halfWidth * .49f, root);
        ground.Bar(root, bend, halfWidth * .56f, fired ? White : Blue, alpha);
        ground.Bar(bend, tip, halfWidth * .31f, fired ? Pale : Cyan, alpha * .83f);
        Vector2 split = Vector2.Lerp(bend, tip, .55f) + tangent * (radius * .14f);
        ground.Bar(bend, split, halfWidth * .28f, Cyan, alpha * (fired ? 1f - .5f * opening : charge));
    }

    /// <summary>画本瓣雷壳两面。放电时壳口从珠心敞开，尾部沿径向翻落。</summary>
    /// <param name="radial">瓣脚朝向的真实平面方向。</param>
    /// <param name="hub">珠芯相对于锁点的坐标。</param>
    /// <param name="shellRadius">壳口的大小。</param>
    /// <param name="growth">本珠当前的巨相大小。</param>
    /// <param name="texture">稳定的壳瓣高低差。</param>
    /// <param name="charge">聚电进度。</param>
    /// <param name="opening">壳瓣翻落进度。</param>
    /// <param name="alpha">本瓣剩余亮度。</param>
    /// <param name="fired">是否已放电。</param>
    private void DrawGrandPetal(Vector2 radial, Vector2 hub, float shellRadius, float growth, float texture,
        float charge, float opening, float alpha, bool fired)
    {
        Vector2 tangent = new(-radial.y, radial.x * .48f);
        Vector2 shoulder = hub + radial * (shellRadius * (.68f + opening * .7f)) +
            Vector2.up * (growth * (.15f + .07f * texture) * (1f - opening));
        Vector2 root = radial * (pulseRadius * Lerp(.84f, .59f, charge));
        Vector2 toe = Vector2.Lerp(root + Vector2.up * (.18f + .28f * (1f - charge)),
            radial * (pulseRadius * .90f), opening);
        Vector2 mouth = hub + radial * (shellRadius * Lerp(.27f, 1.26f, opening));
        Vector2 edge = shoulder + tangent * (shellRadius * Lerp(.49f, .16f, opening));
        Vector2 back = shoulder - tangent * (shellRadius * Lerp(.42f, .12f, opening));
        Vector2 knee = Vector2.Lerp(shoulder, toe, .52f) + tangent * (shellRadius * .23f * (1f - opening));
        air.Poly(Ink, alpha, GrandPixel(mouth), GrandPixel(edge), GrandPixel(knee), GrandPixel(toe), GrandPixel(back));
        air.Poly(radial.y < 0f ? Cyan : Blue, alpha, GrandPixel(mouth), GrandPixel(shoulder), GrandPixel(toe),
            GrandPixel(knee), GrandPixel(edge));
        air.Bar(GrandPixel(mouth), GrandPixel(shoulder), Lerp(1.45f, .45f, opening), fired ? White : Pale, alpha);
        air.Bar(GrandPixel(shoulder), GrandPixel(toe), Lerp(.91f, .36f, opening), Cyan, alpha * .88f);
    }

    /// <summary>用厚暗背、侧面和斜亮面画出可辨的珠芯，壳开后芯体迅速收小。</summary>
    /// <param name="hub">珠芯相对于锁点的坐标。</param>
    /// <param name="radius">珠芯实际绘制半径。</param>
    /// <param name="alpha">剩余亮度。</param>
    private void DrawGrandCore(Vector2 hub, float radius, float alpha)
    {
        Vector2 middle = GrandPixel(hub);
        float span = radius * Density;
        Vector2 crown = middle + new Vector2(-.20f, -.91f) * span;
        Vector2 left = middle + new Vector2(-.86f, -.34f) * span;
        Vector2 right = middle + new Vector2(.83f, -.44f) * span;
        Vector2 lowLeft = middle + new Vector2(-.63f, .66f) * span;
        Vector2 lowRight = middle + new Vector2(.56f, .72f) * span;
        Vector2 glint = middle + new Vector2(-.26f, .08f) * span;
        air.Poly(Ink, alpha, crown, right, lowRight, lowLeft, left);
        air.Poly(Blue, alpha, glint, right, lowRight, lowLeft);
        air.Poly(Cyan, alpha, crown, right, glint, lowLeft, left);
        air.Poly(White, alpha, crown, Vector2.Lerp(crown, right, .61f), glint, left);
    }

    /// <summary>把相对于电圈的支点和高度投到空中画布上。</summary>
    /// <param name="point">相对地面锁点的投影坐标，纵坐标已加离地高度。</param>
    private static Vector2 GrandPixel(Vector2 point) => new(GrandWidth * .5f + point.x * Density,
        GrandHeightPixels * .5f + (GrandLift - point.y) * Density);
}
