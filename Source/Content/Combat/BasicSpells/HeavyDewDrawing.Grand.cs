using Cultiway.Content.Combat.Affixes;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class HeavyDewDrawing
{
    /// <summary>冠面的背水、厚侧、浅水和受光水棱。</summary>
    private const string CrownDark = "#102F39", CrownDeep = "#246B73", CrownWater = "#58B7B7",
        CrownSpill = "#A7E8D9", CrownEdge = "#E5FFE8";

    /// <summary>落点标记取真实作用半径，厚露只使用外观倍率。</summary>
    private readonly float radius;
    /// <summary>本次厚露从成团到铺开的增长曲线。</summary>
    private readonly SpellAppearance appearance;
    /// <summary>画布上由施术者指向真实落点的方向。</summary>
    private readonly Vector2 outward;
    /// <summary>远端长翼比近端更宽，后方水脊比前方更高。</summary>
    private readonly float wingLength, crestHeight;
    /// <summary>一倍大小使用原来的露团和水叶。</summary>
    private bool IsGrand => appearance.Target > 1f;

    /// <summary>先显示真实落区，再从实际飞行位置向左右展开一段厚露冠。</summary>
    /// <param name="bottom">实际飞行位置的地面投影。</param>
    /// <param name="height">真实碰撞前沿的离地高度。</param>
    /// <param name="fall">离手后的下落进度。</param>
    /// <param name="gather">露团聚拢的进度。</param>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    private void GrandFlight(Vector2 bottom, float height, float fall, float gather, float elapsed)
    {
        ground.Clear();
        water.Clear();
        float scale = appearance.At(elapsed, appearance.Seconds);
        float size = radius * Density;
        Vector2 projection = ToPixels(bottom - aim);
        float advance = Lerp(.32f, 1f, gather);
        Vector2 track = Centre + projection * Lerp(.9f, .1f, advance);
        ground.Bar(Centre + projection, track, Lerp(2.4f, 4.5f, gather), CrownDark, .80f);
        ground.Bar(Centre + projection, track, Lerp(1.25f, 2.1f, gather), CrownSpill, .90f);
        ground.Disc(Centre, size, size, CrownDark, .44f + .26f * fall);
        ground.Disc(Centre, size * .80f, size * .80f, CrownSpill, .36f + .26f * fall);
        ground.Disc(Centre, size * .65f, size * .65f, CrownDeep, .63f);
        water.Place(bottom + Vector2.up * height, false);
        float spread = scale * Lerp(4.5f, 10.4f, gather) * Lerp(.76f, 1f, fall);
        float rise = scale * Lerp(5f, 14.5f, gather) * Lerp(1f, .61f, fall);
        Crown(spread, rise, Lerp(.35f, .57f, fall), fall, .5f + .5f * gather);
        Publish();
    }

    /// <summary>画出带有前后厚度的冠面和三道长短不一的水舌。</summary>
    /// <param name="span">冠翼的半宽，按画布像素计。</param>
    /// <param name="rise">中央水舌抬起的高度，按画布像素计。</param>
    /// <param name="depth">前后铺开的深度与半宽之比。</param>
    /// <param name="curl">水脊从内卷到外倾的进度。</param>
    /// <param name="alpha">这一段冠面的可见程度。</param>
    private void Crown(float span, float rise, float depth, float curl, float alpha)
    {
        span *= wingLength;
        rise *= crestHeight;
        Vector2 tangent = new(-outward.y, outward.x);
        float shoreSpan = Lerp(1.32f, 1.58f, curl);
        Vector2 At(float across, float radial, float high = 0f)
        {
            Vector2 plane = tangent * (across * span) + outward * (radial * span * depth);
            return Centre + new Vector2(plane.x * shoreSpan, plane.y - high * rise);
        }

        water.Poly(CrownDark, alpha, At(-1.08f, -.56f), At(-.58f, -.84f), At(.08f, -1f),
            At(.61f, -.81f), At(1.02f, -.49f), At(1.12f, .24f), At(.66f, .73f), At(.04f, 1f),
            At(-.63f, .73f), At(-1.15f, .28f));
        water.Poly(CrownDeep, alpha, At(-1.05f, -.33f), At(-.57f, -.64f), At(.07f, -.77f),
            At(.62f, -.60f), At(.98f, -.30f), At(1.05f, .17f), At(.58f, .62f), At(0f, .80f),
            At(-.60f, .57f), At(-1.08f, .18f));

        float lean = Lerp(-.15f, .35f, curl);
        Tongue(-.74f, -.16f, -.54f, .57f, lean);
        Tongue(-.45f, .55f, -.05f, 1f, lean * .8f);
        Tongue(.16f, 1.01f, .56f, .72f, lean + .07f);
        water.Poly(CrownSpill, alpha, At(-.98f, -.02f), At(-.55f, .20f), At(-.09f, .36f),
            At(.30f, .33f), At(.75f, .13f), At(.98f, -.12f), At(.72f, .33f), At(.27f, .53f),
            At(-.13f, .58f), At(-.59f, .38f));

        void Tongue(float left, float right, float peak, float height, float tilt)
        {
            water.Poly(CrownDark, alpha, At(left, -.31f), At(left + .1f, -.33f, .3f * height),
                At(peak - .1f, tilt, .80f * height), At(peak + .16f, tilt, height),
                At(right - .06f, tilt + .18f, .66f * height), At(right, .38f), At(peak, .59f));
            water.Poly(CrownWater, alpha, At(left + .05f, -.24f), At(peak - .09f, tilt, .72f * height),
                At(peak + .13f, tilt, .91f * height), At(right - .10f, tilt + .18f, .63f * height),
                At(right - .05f, .32f), At(peak, .46f));
            water.Poly(CrownSpill, alpha, At(peak - .16f, tilt, .58f * height),
                At(peak - .05f, tilt, .77f * height), At(peak + .13f, tilt, .90f * height),
                At(right - .13f, tilt + .14f, .65f * height), At(peak + .12f, .33f, .34f * height));
            water.Bar(At(peak - .03f, tilt, .77f * height), At(peak + .16f, tilt + .03f, .86f * height),
                Max(1f, span * .027f), CrownEdge, alpha);
            Vector2 roll = At(peak + .12f, .34f, (.42f - .16f * curl) * height);
            water.Disc(roll, span * .073f, Max(1f, rise * .037f), CrownSpill, alpha * .82f);
            water.Disc(roll + Vector2.up, span * .046f, Max(.8f, rise * .016f), CrownEdge, alpha * .90f);
        }
    }

    /// <summary>冠面在真实落点压扁，翼缘与后续落下的冠面相接，然后逐层退去。</summary>
    /// <param name="age">触地后的世界秒数。</param>
    /// <param name="foot">实际附上削弱的人物脚点。</param>
    /// <param name="contactTime">至触地的世界秒数。</param>
    private void GrandLand(float age, Vector2? foot, float contactTime)
    {
        ground.Clear();
        water.Clear();
        water.Place(aim, false);
        float scale = appearance.At(contactTime, appearance.Seconds);
        float crush = SmoothStep(0f, 1f, age / .19f);
        float retreating = SmoothStep(0f, 1f, InverseLerp(.70f, 1.01f, age));
        float fade = 1f - retreating;
        float span = scale * Lerp(10.4f, 12.2f, crush) * Lerp(1f, .75f, retreating);
        float rise = scale * Lerp(8.85f, 2.05f, crush) * Lerp(1f, .45f, retreating);
        Crown(span, rise, Lerp(.57f, .64f, crush), 1f, fade);

        float rim = radius * Density * Lerp(.45f, 1f, SmoothStep(0f, 1f, age / .24f));
        ground.Disc(Centre, rim, rim, CrownDark, fade * .52f);
        ground.Disc(Centre, rim * .82f, rim * .82f, CrownWater, fade * .40f);
        Grains(age - .18f, false);
        if (foot is { } point)
        {
            wetFlower.Clear();
            WetBlossom(Centre + ToPixels(point - aim), age, scale);
            wetFlower.Publish();
        }
        Publish();
    }

    /// <summary>真实削弱后，在命中脚点弹起离地较低的水花，花瓣落回原处。</summary>
    /// <param name="mark">成功受术者的实际脚点。</param>
    /// <param name="age">触地后的世界秒数。</param>
    /// <param name="scale">落地时的外观大小。</param>
    private void WetBlossom(Vector2 mark, float age, float scale)
    {
        if (age >= .62f) return;
        float open = SmoothStep(.2f, 1f, Clamp01(age / .16f));
        float alpha = 1f - InverseLerp(.37f, .62f, age);
        ground.Disc(mark, scale * 5.4f * open, scale * 3.4f * open, CrownDark, alpha);
        wetFlower.Disc(mark, scale * 3.9f * open, scale * 2.3f * open, CrownDark, alpha);
        wetFlower.Disc(mark, scale * 2.7f * open, scale * 1.4f * open, CrownSpill, alpha);
        for (int index = 0; index < 5; index++)
        {
            float beat = InverseLerp(.035f + index * .021f, .56f, age);
            if (beat <= 0f) continue;
            float angle = .24f + index * 2f * PI / 5f;
            Vector2 axis = new(Cos(angle), .65f * Sin(angle));
            Vector2 across = new(-axis.y, axis.x);
            float spread = scale * Lerp(1.3f, 7.3f, SmoothStep(0f, 1f, beat));
            Vector2 split = mark + axis * spread;
            Vector2 tip = split - Vector2.up * (scale * 4.8f * Sin(PI * beat));
            wetFlower.Poly(CrownDark, alpha, mark, split + across * (scale * 1.8f), tip,
                split - across * (scale * 1.65f));
            wetFlower.Poly(CrownSpill, alpha, Vector2.Lerp(mark, split, .25f), split + across * (scale * 1.05f), tip,
                split - across * (scale * .74f));
            wetFlower.Disc(tip, scale * .73f, scale * .61f, CrownEdge, alpha);
        }
        wetFlower.Disc(mark, scale * 1.4f, scale * .9f, CrownEdge, alpha);
    }

    /// <summary>受阻时只在实际挡面撕散前缘，清掉原定落点的预告。</summary>
    /// <param name="point">实际挡面位置。</param>
    /// <param name="height">挡面上的实际离地高度。</param>
    /// <param name="age">受阻后的世界秒数。</param>
    /// <param name="duration">受阻后总收势时间。</param>
    /// <param name="contactTime">至受阻的世界秒数。</param>
    private void GrandBlock(Vector2 point, float height, float age, float duration, float contactTime)
    {
        ground.Clear();
        water.Clear();
        water.Place(point + Vector2.up * height, false);
        float scale = appearance.At(contactTime, appearance.Seconds);
        float progress = Clamp01(age / duration);
        Vector2 side = new(-retreat.y, retreat.x);
        Crown(scale * Lerp(6f, 3f, progress), scale * 6f, .31f, progress, 1f - progress);
        Leaf(age, (retreat + side * .37f).normalized, 10f * scale, 2.6f * scale, duration);
        Leaf(age - .025f, (retreat - side * .48f).normalized, 8f * scale, 2.1f * scale, duration - .025f);
        Grains(age, true);
        Publish();
    }
}
