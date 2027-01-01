using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal sealed partial class Inlay
{
    /// <summary>依板缘预裁鱼鳞状搭接面。每片保留露头、暗榫和顺生长方向的节疤。</summary>
    internal static Inlay Shingles(Vector2[] rim, in Pigment c, int seed, int rows, int columns)
    {
        Vector2 min = rim[0], max = min;
        foreach (Vector2 p in rim)
        {
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        float dx = (max.x - min.x) / columns, dy = (max.y - min.y) / rows;
        var result = new Inlay();
        for (int j = 0; j <= rows; j++)
        for (int i = 0; i <= columns; i++)
        {
            int index = j * (columns + 1) + i;
            float nick = PixelMotion.Noise(seed, index);
            float knot = PixelMotion.Noise(seed, index + 61);
            float x = min.x + (i + (j % 2 == 0 ? 0 : .5f) + .1f * (nick - .5f)) * dx;
            float y = min.y + (j + .25f - .29f * knot) * dy;
            Vector2 At(float u, float v) => new(x + (u + .13f * v * (nick - .5f)) * dx, y + v * dy);
            Vector2 lowest = At(.18f * (nick - .5f), -.24f - .28f * nick);
            Vector2 a = At(-.47f, .99f), b = At(-.54f, .37f), d = At(-.32f, -.23f);
            Vector2 e = At(.38f, -.12f), f = At(.51f, .73f);
            result.Set(c.Edge, rim, a, b, d, lowest, e, f);
            result.Set(knot < .34f ? c.Base : c.Mid, rim, At(-.39f, .82f), At(-.41f, .31f),
                At(-.29f, -.14f), lowest + Vector2.up * (dy * .12f), At(.29f, -.04f), At(.43f, .86f));
            result.Set(knot < .38f ? c.Mid : c.Lit, rim, At(-.38f, .67f),
                At(-.41f, .13f), At(-.23f, -.14f), At(-.17f, .29f), At(-.04f, .83f));
            result.Set(c.Edge, rim, At(.33f, .77f), At(.12f, .23f), At(.18f, .05f), At(.22f, .26f));
            if (nick < .36f)
            {
                result.Set(c.Base, rim, At(-.15f, .29f), At(0, .05f), At(.14f, .33f), At(-.03f, .6f));
                result.Set(c.Fleck, rim, At(-.07f, .31f), At(-.01f, .21f), At(.02f, .49f));
            }
            else if (knot > .56f)
                result.Set(c.Core, rim, At(-.41f, .36f), At(-.29f, -.09f), At(-.17f, -.04f), At(-.3f, .09f));
        }
        return result;
    }
}
