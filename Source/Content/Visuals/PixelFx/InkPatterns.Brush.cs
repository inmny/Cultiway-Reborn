using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    // 将永字的点、折、钩、撇和捺依落笔顺序写出，起落粗细不同。
    private static readonly Vector2[] Ductus =
    {
        new(-.18f,.98f),new(.12f,.76f),new(-.45f,.49f),new(.08f,.59f),
        new(.08f,.59f),new(.07f,-.68f),new(.07f,-.68f),new(-.23f,-.48f),
        new(-.87f,.12f),new(-.34f,.2f),new(-.34f,.2f),new(-.55f,-.25f),
        new(-.55f,-.25f),new(-.94f,-.55f),new(.79f,.41f),new(.26f,.01f),
        new(.09f,.22f),new(.49f,-.35f),new(.49f,-.35f),new(.96f,-.56f)
    };

    /// <summary>一笔一画显出永字。笔尖与新落下的墨迹共用一个位置，收笔后才钤印。</summary>
    internal static void Tablet(InkLines lines, in InkPose pose, in Pigment ink)
    {
        float phase = pose.Phase;
        float a = Clamp01(Min(phase, 1 - phase) * 7);
        Vector2 at = pose.At + Vector2.up * 1.38f;
        lines.Picture(ArtTiles.Paper, at, 2.23f, 0, a, true);
        float step = Clamp01((phase - .08f) * 1.46f) * Ductus.Length;
        Vector2 tip = at + Ductus[0] * .71f;
        for (int i = 0; i < Ductus.Length; i += 2)
        {
            float t = Clamp01((step - i) * .5f);
            if (t <= 0) break;
            Vector2 from = at + Ductus[i] * .71f;
            tip = Vector2.Lerp(from, at + Ductus[i + 1] * .71f, t);
            lines.Line(from, tip, i == 4 ? .14f : .092f, "#201d2c", a);
            lines.Spot(from, .068f, "#201d2c", a);
        }
        if (phase < .79f)
            lines.Picture(ArtTiles.Brush, tip + new Vector2(.19f,.44f), .58f, 0, a);
        else
            lines.Picture(ArtTiles.Stamp, at + new Vector2(.72f, -.28f), .39f, 0, a);
    }
}
