using Cultiway.Core.SubWorlds.Generation;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Core.Visuals.Forms.FormPalette;

namespace Cultiway.Content.SpiritVeins;

internal sealed partial class WonderGate
{
    /// <summary>门基与拱架取同一材质的背光、切面和高光。</summary>
    private static readonly Color32[][] rock =
    [
        Ramp(0x212839,0x485163,0x829090,0xc6d2bb,0xfff6ce),
        Ramp(0x211d25,0x54352f,0x925935,0xd19049,0xffda83),
        Ramp(0x171f40,0x2d4360,0x4f9fae,0x95e5da,0xd9fff2),
        Ramp(0x1a2636,0x26535a,0x408578,0x7ac97b,0xd6ef97),
        Ramp(0x30253d,0x523e63,0x86669d,0xc39cbe,0xffdeb1)
    ];
    /// <summary>介质只改变门内的光和向外漫出的反光。</summary>
    private static readonly Color32[][] light =
    [
        Ramp(0x283d66,0x6299b0,0xaff0ff,0xfff8dd), Ramp(0x0d193c,0x12548a,0x40d2d3,0xebfff4),
        Ramp(0x3d1725,0xc23321,0xff951c,0xfff7a1), Ramp(0x180e34,0x5b368c,0xbb75ef,0xffe5ff),
        Ramp(0x120f23,0x2b2141,0x65578a,0xcbbed6), Ramp(0x142d36,0x17614f,0xa0f075,0xfffac2)
    ];

    /// <summary>从背面的承重部件到迎光的开口逐层装配。原建筑的脚点作为门槛。</summary>
    private static void Assemble(Color32[] pixels, int stride, int foot, RegionComposition plan, int stage)
    {
        var baseInk = rock[plan.Foundation];
        var beam = rock[plan.Support % rock.Length];
        var flow = light[plan.Medium];
        int cx = stride / 2;
        void Put(int x, int y, Color32[] ramp, int shade)
        {
            int col = cx + x, row = foot + y;
            if ((uint)col >= stride || (uint)row >= pixels.Length / stride) return;
            var color = ramp[Clamp(shade, 0, 31)];
            pixels[row * stride + col] = Color32.Lerp(color, rock[1][6], .27f * stage);
        }
        // 等高线控制台阶，水潭、井和桥的通行面向地面放平。
        bool flat = plan.Opening is Aperture.Well or Aperture.Pool or Aperture.Bridge or Aperture.Landing;
        int rise = flat ? 5 : 10;
        for (int y = -7; y <= 6; y++)
        for (int x = -19; x <= 19; x++)
        {
            int step = Abs(x) + Abs(y) * 2;
            if (step > 20 || y > 0 && Abs(x) < 10) continue;
            int shade = (y + 8) % 3 == 0 ? 7 : 20;
            Put(x, y, baseInk, step >= 19 ? 2 : (x + 2 * y) % 8 == 0 ? 11 : shade + (x < 0 ? 3 : 0));
        }
        for (int side = -1; side <= 1; side += 2)
        {
            int length = 8 + (plan.Support * 5 + side * 2) % 11;
            for (int h = 0; h < length; h++)
            {
                int shift = plan.Support switch
                {
                    1 => RoundToInt(3 * Sin(h * .34f)), 2 => h / 3, 3 => -h / 3, 4 => h % 4 == 0 ? 1 : 0, _ => 0
                };
                int width = 4 - 3 * h / length;
                for (int j = -width; j <= width; j++)
                    Put(side * (14 + shift) + j, h + 1, beam, Abs(j) == width ? 2 : j < 0 ? 23 : h % 5 == 0 ? 6 : 13);
            }
        }
        // 开口、倒角、深腔和少量反光。左右边线使用相同的像素坐标，避免出缝。
        for (int y = -rise - 2; y <= rise + 3; y++)
        for (int x = -14; x <= 14; x++)
        {
            float u = x / 9f, v = (float)y / rise;
            float d = plan.Opening switch
            {
                Aperture.Crack => Abs(u * 2.1f - v * .68f + .14f * Sin(y)) + Abs(v) * .75f,
                Aperture.Cave => Max(Abs(u) + .47f * Max(0, v), Abs(v)),
                Aperture.Bridge => Max(Abs(u) + v * .27f, Abs(v)),
                Aperture.Landing => Abs(u) * .77f + Abs(v),
                Aperture.Roots => Sqrt(u * u + v * v) + .10f * Sin(x * .7f + y * .37f),
                Aperture.Pool => Sqrt(u * u + v * v) + .08f * Cos(x),
                Aperture.Portal => Max(Abs(u), Abs(v) + Abs(u) * .42f),
                _ => Sqrt(u * u + v * v)
            };
            if (d > 1.22f) continue;
            int py = rise + y;
            if (d > .91f)
            {
                int seam = (int)(Atan2(v,u) * 20 + 100) % 7;
                Put(x, py, baseInk, d > 1.14f || seam == 0 ? 3 : v > u ? 26 : 13);
                continue;
            }
            int gleam = RoundToInt(19 * d * d + 3 * Sin(x * .6f + y * .3f));
            if (d > .8f || (x * x + 19 * y + 300) % 61 == 0) gleam = 28;
            Put(x, py, flow, gleam);
        }
        if (plan.Opening is Aperture.Bridge or Aperture.Landing)
        {
            for (int i = 0; i < 7; i++)
            for (int x = -5 - i / 2; x <= 5 + i / 2; x++)
            {
                int ink = i % 2 == 0 ? 6 : 22;
                if (Abs(x) >= 5 + i / 2) Put(x, -i, flow, 25);
                else Put(x, -i, baseInk, ink);
            }
        }
        if (plan.Opening is Aperture.Well or Aperture.Pool || plan.Crown == 0) return;
        for (int x = -10; x <= 10; x++)
        {
            int y = rise * 2 + 1 + (plan.Crown switch { 1 => 2 - Abs(x) / 4, 2 => Abs(x) / 4, 3 => Abs(x % 4), _ => 0 });
            Put(x, y, baseInk, 5);
            Put(x, y + 1, baseInk, 21);
            if (x % 5 == 0) Put(x, y + 2, flow, 28);
        }
    }
}
