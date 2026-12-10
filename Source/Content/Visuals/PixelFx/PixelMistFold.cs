using Cultiway.Core.Visuals;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>依流向摊开的云尘，根部较厚，卷边分成暗层、翻面和薄光。</summary>
internal static class PixelMistFold
{
    internal static void Draw(PixelWorldCanvas canvas, Vector2 point, Vector2 x, Vector2 y, Vector2 push,
        string dark, string middle, string bright, float opacity, float grain)
    {
        float width = x.magnitude, height = y.magnitude;
        Vector2 tail = point - x * 1.13f + y * .20f;
        Vector2 rear = point - x * .89f - y * .17f;
        Vector2 shoulder = point - x * .62f - y * Lerp(.40f, .66f, grain);
        Vector2 notch = point - x * .36f - y * .32f;
        Vector2 neck = point - x * .18f - y * .75f + push * .38f;
        Vector2 crown = point + x * .14f - y * Lerp(.79f, 1.11f, grain) + push * .55f;
        Vector2 brow = crown + x * Lerp(.22f, .43f, 1f - grain) + y * .12f;
        Vector2 curl = point + x * .65f - y * .47f + push * .73f;
        Vector2 lead = point + x * .96f - y * .23f + push;
        Vector2 root = point + x * .35f + y * .31f;
        canvas.Poly(dark, opacity * .60f, tail, rear, shoulder, notch, neck, crown, brow, curl,
            lead, root + x * .47f, root, point - x * .46f + y * .29f);
        canvas.Poly(middle, opacity * .54f, tail, rear + y * .18f, notch + y * .20f,
            neck + y * .57f, curl + y * .24f, lead, root + x * .40f, root, point - x * .44f + y * .33f);
        canvas.Poly(bright, opacity * .43f, neck + y * .18f, crown, brow, curl,
            brow + y * .29f, crown + y * .33f, point - x * .13f);
        canvas.Disc(lead + push * .40f - y * .24f, width * .12f, height * .10f, dark, opacity * .39f);
        canvas.Disc(brow - y * .25f + x * .19f, width * .13f, height * .08f, bright, opacity * .27f);
    }
}
