using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>走脉时亮点随波峰前行。</summary>
    internal static void PulseLine(InkLines l, in InkPose p, in Pigment ink)
    {
        float u = p.Phase, a = Sin(PI * u);
        var root = p.At + Vector2.up * 1.52f;
        var last = root - Vector2.right * 1.55f;
        for (int i = 1; i <= 28; i++)
        {
            float x = i / 28f;
            var here = root + new Vector2(3.1f * (x - .5f), .46f * Sin((x - u) * 29) * Exp(-100 * (x - u) * (x - u)));
            l.Line(last, here, .128f, ink.Edge, a);
            l.Line(last, here, .069f, ink.Core, a);
            if (Abs(x - u) < .02f) l.Spot(here, .115f, ink.Fleck, a);
            last = here;
        }
    }
}
