using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlameRingDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class FlameRingCast
{
    /// <summary>在城区火沿实际到过的地块上，逐片竖起、翻开并压回火褶。</summary>
    /// <param name="canvas">与城区地面同一比例的前景画布。</param>
    /// <param name="foot">真实到达地块的中心在画布上的像素位置。</param>
    /// <param name="outward">从起势点指向当前地块的地图方向。</param>
    /// <param name="passed">火沿超过这格的距离，以地块计。</param>
    /// <param name="elapsed">本次火沿经过的世界秒数。</param>
    /// <param name="growth">按实际推进时间取得的外观倍率。</param>
    /// <param name="density">画布每格的像素数。</param>
    /// <param name="seed">由该格坐标取出的稳定形状种子。</param>
    internal static void DrawDistrictGrandCrest(PixelWorldCanvas canvas, Vector2 foot, Vector2 outward,
        float passed, float elapsed, float growth, float density, int seed)
    {
        float ripple = .5f + .5f * Sin(seed * .71f - elapsed * 13f);
        float raise = SmoothStep(0f, 1f, InverseLerp(0f, Lerp(.64f, .95f, ripple), passed));
        float fold = SmoothStep(0f, 1f, InverseLerp(1.02f, 2.78f, passed));
        float height = density * Lerp(.86f, 1.55f, ripple) * growth * raise * (1f - .88f * fold);
        float opacity = raise * (1f - fold);
        if (height < 1f || opacity < .04f) return;

        Vector2 radial = new Vector2(outward.x, -outward.y);
        Vector2 side = new Vector2(-outward.y, -outward.x) * (density * .70f);
        float curl = Lerp(.12f, -.72f, fold) * density;
        Vector2 Point(float across, float depth, float lift) => foot + side * across +
            radial * (depth * density + curl * lift * lift) + Vector2.down * (height * lift);

        // 暗根占住旧火沿，翻起的外面与内侧亮面各留出实色面积。
        canvas.Poly(Crust, opacity, Point(-1f, -.45f, 0f), Point(-.81f, -.12f, .30f),
            Point(-.55f, -.24f, .61f), Point(-.33f, -.05f, .50f), Point(.16f, .17f, 1f),
            Point(.37f, -.12f, .73f), Point(.70f, -.16f, .45f), Point(1f, -.36f, .12f),
            Point(.71f, -.52f, 0f));
        canvas.Poly(Red, opacity, Point(-.89f, -.35f, .04f), Point(-.56f, -.15f, .49f),
            Point(-.31f, -.05f, .40f), Point(.17f, .14f, .94f), Point(.22f, -.10f, .55f),
            Point(.64f, -.19f, .33f), Point(.86f, -.31f, .10f), Point(.31f, -.41f, .05f));
        canvas.Poly(Orange, opacity, Point(-.66f, -.29f, .08f), Point(-.44f, -.08f, .40f),
            Point(-.21f, .01f, .43f), Point(.14f, .14f, .84f), Point(.13f, -.01f, .52f),
            Point(.48f, -.15f, .25f), Point(.24f, -.28f, .09f));
        if (ripple > .42f && fold < .66f)
            canvas.Poly(Yellow, opacity, Point(-.49f, -.22f, .10f), Point(-.17f, -.01f, .40f),
                Point(.10f, .09f, .67f), Point(.03f, -.06f, .39f), Point(.27f, -.18f, .15f));
    }
}
