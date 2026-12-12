using PixelFx;
using Point = System.Numerics.Vector2;

namespace Cultiway.Content.Visuals;

internal static partial class TalismanVfxManager
{
    private static readonly PixelImage[] SealFrames = BuildSeal();
    private static readonly PixelImage[] ScrollFrames = BuildScroll();
    private static readonly PixelImage Shred = Chip();
    private static readonly PixelImage Writing = InkRibbon();
    private static readonly PixelImage SealLight = Gleam(false);
    private static readonly PixelImage ReleaseFlash = Gleam(true);

    /// <summary>逐格裁去燃尽的纸面，给剩下的折角保留炭边和火头。</summary>
    private static PixelImage[] BuildSeal(bool[,] strokes = null)
    {
        string[] glyph = [
            "..##.###..", "...#.#....", "####.#.##.", "...###.#..", "..##.#.##.",
            "..#..#..#.", "..#..##.#.", "...##.#...", "#...####..", ".##.#..#..",
            "..###..##.", ".##.##..#.", "##..#.###.", "...##....."
        ];
        var frames = new PixelImage[11];
        for (int frame = 0; frame < frames.Length; frame++)
        {
            var paper = new PixelSurface(22, 42);
            for (int y = 0; y < 42; y++)
            for (int x = 0; x < 22; x++)
            {
                int left = y < 3 ? 3 + y / 2 : y > 36 ? 2 + (y - 36) / 2 : 2 + y / 15 % 2;
                int right = y < 6 ? 17 + y / 3 : y > 37 ? 21 - (y - 37) : 19 + y / 17 % 2;
                int top = x < 8 ? 40 - x / 4 : 40 + (x - 8) / 10;
                int bottom = x < 10 ? x / 4 : (21 - x) / 5;
                if (x < left || x > right || y < bottom || y > top) continue;
                float grain = PixelMotion.Noise(341, x / 2 + y / 2 * 23);
                float fuel = .12f + .62f * (41 - y) / 41f + .20f * (11 - System.Math.Abs(x - 11)) / 11f
                    + (grain - .5f) * .15f;
                float flame = frame / 10f - fuel;
                if (frame > 0 && flame > .045f) continue;
                int u = x - 6, v = (34 - y) / 2;
                bool ink = x >= 6 && u < glyph[0].Length && y <= 34 && v < glyph.Length &&
                    (strokes == null ? glyph[v][u] == '#' : strokes[u, v]);
                bool rim = x == left || x == right || y == top || y == bottom;
                Rgba32 color = rim ? new(64, 32, 38) : ink ? new(135, 40, 42) :
                    grain > .69f ? new(255, 221, 132) : new(239, 181, 86);
                if (!rim && (x == left + 2 || x == right - 2 || y == top - 3 || y == bottom + 4)) color = new(181, 91, 46);
                if (!rim && (y == top - 1 || x == left + 1)) color = new(255, 232, 159);
                if (frame > 0 && flame > -.13f)
                    color = flame > .008f ? new(255, 244, 165) : flame > -.038f ? new(255, 132, 38) : new(107, 47, 39);
                paper.Set(x, y, color);
            }
            frames[frame] = paper.Capture();
        }
        return frames;
    }

    /// <summary>卷轴两根轴杆保持厚度，横向的纸幅和字行逐格展出。</summary>
    private static PixelImage[] BuildScroll(bool[,] strokes = null)
    {
        var frames = new PixelImage[15];
        for (int frame = 0; frame < frames.Length; frame++)
        {
            int width = 14 + frame * 3;
            var paper = new PixelSurface(width, 24);
            for (int x = 4; x < width - 4; x++)
            {
                int fold = x % 13 < 3 ? 1 : 0;
                for (int y = 4 + fold; y <= 19 - fold; y++)
                {
                    float grain = PixelMotion.Noise(53, x / 3 + y * width);
                    bool edge = y == 4 + fold || y == 19 - fold;
                    bool ink = x > 8 && x < width - 9 && y is 8 or 9 or 12 or 15 or 16 &&
                        (x + y * 3) % (y == 12 ? 9 : 6) < (y == 12 ? 5 : 4);
                    Rgba32 color = edge ? new(62, 46, 55) : ink ? new(58, 70, 92) :
                        y < 8 ? new(180, 137, 89) : grain > .80f ? new(247, 232, 188) : new(225, 193, 139);
                    if (y == 18 - fold) color = new(255, 240, 195);
                    paper.Set(x, y, color);
                }
            }
            DrawRoller(paper, 0);
            DrawRoller(paper, width - 7);
            if (strokes != null && width > 26)
            {
                for (int x = 0; x < 14; x++)
                for (int y = 0; y < 10; y++)
                {
                    int u = width / 2 + x - 7;
                    if (u < 7 || u >= width - 7) continue;
                    paper.Set(u, 7 + y, strokes[y, x] ? new Rgba32(123, 37, 42) : new Rgba32(243, 214, 155));
                }
            }
            else if (width > 27)
            {
                int center = width / 2;
                paper.Polygon(new Rgba32(77, 55, 77), new Point(center - 5, 12), new Point(center, 17),
                    new Point(center + 5, 12), new Point(center, 7));
                paper.Polygon(new Rgba32(195, 222, 197), new Point(center - 2, 12), new Point(center, 15),
                    new Point(center + 2, 12), new Point(center, 9));
            }
            frames[frame] = paper.Capture();
        }
        return frames;
    }

    private static void DrawRoller(PixelSurface paper, int x)
    {
        paper.Fill(new PixelRect(x + 1, 1, 5, 22), new Rgba32(64, 37, 43));
        paper.Fill(new PixelRect(x + 2, 2, 3, 20), new Rgba32(150, 90, 52));
        paper.Fill(new PixelRect(x + 2, 4, 1, 16), new Rgba32(220, 160, 89));
        paper.Fill(new PixelRect(x, 1, 7, 3), new Rgba32(77, 50, 54));
        paper.Fill(new PixelRect(x, 20, 7, 3), new Rgba32(77, 50, 54));
        paper.Fill(new PixelRect(x + 1, 2, 5, 1), new Rgba32(233, 176, 104));
        paper.Fill(new PixelRect(x + 1, 21, 5, 1), new Rgba32(254, 225, 151));
    }

    private static PixelImage InkRibbon()
    {
        var ink = new PixelSurface(27, 7);
        var dark = new Rgba32(33, 51, 66);
        var pale = new Rgba32(242, 255, 233);
        for (int i = 0; i < 4; i++)
        {
            int x = 1 + i * 6, y = i % 2;
            ink.Fill(new PixelRect(x, y, 5, 5), dark);
            ink.Fill(new PixelRect(x + 1, y + 3, 3, 1), pale);
            ink.Fill(new PixelRect(x + 2, y + 1, 1, 3), pale);
            ink.Set(x + 3, y + 1, pale);
        }
        return ink.Capture();
    }

    private static PixelImage Chip()
    {
        var chip = new PixelSurface(8, 6);
        chip.Polygon(new Rgba32(84, 74, 83), new Point(0, 1), new Point(5, 0), new Point(8, 4), new Point(3, 6));
        chip.Polygon(new Rgba32(251, 242, 214), new Point(1, 2), new Point(4, 1), new Point(7, 4), new Point(3, 5));
        return chip.Capture();
    }

    private static PixelImage Gleam(bool split)
    {
        var flash = new PixelSurface(19, 19);
        var glow = new Rgba32(255, 240, 184, 215);
        flash.Polygon(glow, new Point(1, 9), new Point(7, 11), new Point(9, 17), new Point(11, 12),
            new Point(18, 10), new Point(12, 7), new Point(10, 1), new Point(8, 7));
        flash.Fill(new PixelRect(8, 7, 4, 5), new Rgba32(255, 255, 255));
        if (split)
        {
            flash.Polygon(glow, new Point(1, 12), new Point(6, 14), new Point(7, 18), new Point(3, 15));
            flash.Polygon(glow, new Point(12, 5), new Point(17, 6), new Point(19, 8), new Point(14, 7));
        }
        return flash.Capture();
    }
}
