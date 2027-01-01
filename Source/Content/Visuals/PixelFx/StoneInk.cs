using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>山石分件。苍青背阴，岩台朝左上受光，金砂只嵌在断层里。各片共用原画像素大小。</summary>
internal static class StoneInk
{
    private static PixelImage Cut(params string[] rows)
    {
        int width = 0;
        foreach (string row in rows) width = Max(width, row.Length);
        var image = new PixelSurface(width, rows.Length);
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            if (rows[y][x] == '.') continue;
            Rgba32 color = rows[y][x] switch
            {
                'k' => new(36, 39, 52),
                'd' => new(52, 60, 75),
                's' => new(69, 86, 94),
                'r' => new(100, 119, 119),
                'l' => new(153, 160, 140),
                't' => new(197, 191, 156),
                'h' => new(244, 224, 173),
                'b' => new(80, 54, 46),
                'g' => new(29, 66, 57),
                'm' => new(56, 104, 65),
                'p' => new(110, 147, 68),
                'a' => new(174, 184, 83),
                'o' => new(182, 100, 37),
                'y' => new(249, 174, 55),
                'w' => new(255, 237, 139),
                'c' => new(230, 237, 212),
                'u' => new(159, 195, 177),
                _ => throw new System.FormatException("岩石画稿没有这个颜色")
            };
            image.Set(x, rows.Length - y - 1, color);
        }
        return image.Capture();
    }

    // 主脊向右收，顶部残坪露出两阶。受光的长裂面止于横断的苔带。
    private static readonly PixelImage Crest = Cut(
        "...........gggg",
        ".........gpaapmg",
        "........gappmmggd",
        ".......dhtmmggrrsd",
        ".......ltthtlrrssd",
        "......dtllrrrsrdsd",
        "......ltsrlrsssdddk",
        ".....dhlrrlssdrsddk",
        ".....ltlsrlssdrdsdk",
        "...ggtllrrssdssdsddk",
        "..gaphlrrslrsdsdrsdk",
        ".gapmmlrsllrrdddrsdk",
        ".dtmmgrsrtlsrdsdrddk",
        ".ltlrrsdtllrsdsdsssgg",
        ".rslrsdhtlrrsddssgpmg",
        "dtrlsdltllrsrddsgmmgdk",
        "ltsrsdtlrrssdsdrsrsddk",
        "lrrssrtlsrsdddrssdsdddk",
        "rrdssllrsrdssdsdddskddk",
        "sdsrrsrrsdssddsdksddkk",
        "dsrsdssdssdddkkkddkk",
        ".kddsdkdddkkkkkkk",
        "...kkkkkkk");

    private static readonly PixelImage Bluff = Cut(
        "......gppg",
        ".....gpaapmg",
        "....gpmmgmmpgg",
        "...dhhtlttmmmgd",
        "...ltlllrrlrssdk",
        "..dtlrrrlssrdsdk",
        "..ltlsrsrdssdsddk",
        "..lrdrssrdsdddrsdk",
        ".dlrlldsrdsdksrssk",
        ".tlltrdsrssdkssddkg",
        "dhltrsslrsddssdgpmg",
        "ltlrrsdrsddssgppmgdk",
        "lrrssrdrrsslmmgrssdk",
        "srsrrdlsrdrsrrdsdkk",
        ".drssdrrssrsddkkk",
        "..dsdddssddkkk",
        "...kkkkdkkk");
    private static readonly PixelImage Spire = Cut(
        ".......pg",
        "......gpmg",
        "......htlgd",
        ".....dtlrrsk",
        ".....llrrssk",
        ".....lrrdsdk",
        "....dtlrdsdk",
        "....tlsrsddk",
        "....tlrrssdsk",
        "...dtlrsrdsdk",
        "...lrsrlssddk",
        "..dtssrlssdddk",
        "..tlsrrrdsdsdk",
        "..lrrlsrdddsdk",
        ".dlrrlrssddssdk",
        "dtrrslrssdrsddk",
        "tlrssrrsdsdsddk",
        "lrsdlrsdsddsdk",
        "srrdrssdsdddk",
        ".dsdssddsdkk",
        "..kkddkkkk");
    private static readonly PixelImage Shrub = Cut(
        "....ppa",
        "..gmpmpg",
        ".ggggmggg",
        "....kb..pm",
        ".ppg.bkggmg",
        "mmggkkbk",
        ".....kbk",
        "....kbkk");

    private static readonly PixelImage Pine = Cut(
        "....ppaap",
        "...pmmppmmg",
        "..gmmmgggg...pp",
        "....gbk....gpmmpg",
        ".pmpggbbkk.ggmggg",
        "pmmmg..kbkkbk",
        ".ggggkbkkbk",
        "........kbbk",
        ".........kbk",
        "........kbkk",
        ".......kbbbkk");

    private static readonly PixelImage Shoulder = Cut(
        ".....gpg",
        "...gappmg",
        "..gmmggmgd",
        ".dhtttlrssk",
        ".tlrlrrsddk",
        "dhlrlssrddk",
        "ltsslssdssd",
        "rldrrsdsssdk",
        "rsdtlsddrsdk",
        "srrrsddssddk",
        "dsrssddkdkk",
        ".dddkdkkk",
        "..kkkk");
    private static readonly PixelImage Step = Cut(
        ".....ggg",
        "...gppmggd",
        ".dtllmmgssd",
        "dhtlllrrrsdk",
        "tlrlrrrsdddk",
        "lrsrsdsddsdk",
        "sdsrsdsdddk",
        ".dssdkkdkk",
        "..kkk");

    // 岩根上缘留一条斜台，往下碎成数块，收在暗金的印底。
    private static readonly PixelImage Root = Cut(
        "...gmmgg................gg",
        ".gappmmggr...........gppmmgg",
        "gpmggtlrrsrr....ggggmmmggrrsd",
        "dhtlrrrssrllrrgpppmgggssrssdk",
        ".tlrssdssltllrmggggsrsdddsddk",
        ".srrsddrrrsrsddssdssrrsdksdk",
        "..rrdsdsrsdddkdddsdsdssddkk",
        "..dsddokdddkddkkdddkkoyodk",
        "...kdooyyyooooodoooyyodkk",
        ".....kkddooyyyyyooodkkk",
        ".......kkdddddddddkkk",
        "..........kkddkkk",
        "............kk");
    private static readonly PixelImage Sigil = Cut(
        "....yo",
        ".yo.wk.yo",
        ".wk.wk.wk",
        ".wyywyywk",
        ".oooyoook",
        "...oyo",
        "..oyyyo");
    private static readonly PixelImage Chip = Cut(".llr","tlrs","rsdk",".dk");
    private static readonly PixelImage Mist = Cut(
        "........cc",
        ".......cuucc...c",
        "..ccc.cuuuucuccuc",
        "cuuuuuuuuuuuuuuuucc",
        "...uuuuuuuu...uu");

    /// <summary>以实际截面的侧轴与行进轴布置岩肩，山脊向上立。聚合后只有松梢、云和浮石继续动。</summary>
    internal static void Summit(InkLines lines, in InkPose p, in Pigment color)
    {
        bool preparing = p.ActionAge < 0;
        float form = preparing ? p.Phase : 1;
        float bind = SmoothStep(0, 1, InverseLerp(.06f, .86f, form));
        float open = 1 - bind;
        float s = p.Scale;
        float unit = (.033f * s + .025f * p.Section.y) * (.55f + .45f * bind);
        // 动作相位在离手处接续，不依赖某一配方的蓄力秒数。
        float t = preparing ? (form - 1) * .5f : p.Time;
        float drop = preparing ? 0 : SmoothStep(0, 1, InverseLerp(.55f, 1, p.Phase));
        float a = p.Working;
        Vector2 at = p.At;
        Vector2 up = Vector2.up * unit;
        Vector2 right = Vector2.right * unit;
        Vector2 side = p.Y * (.27f + .45f * open);
        Vector2 fore = p.X * (p.Section.x * (.5f + open));
        Vector2 root = at - up * (6 + 6 * open);
        // 主脊、崖松和两翼独立选片。相同阵位跨帧、读档后仍是一座山。
        int variant = p.Seed & 7;
        PixelImage peak = (variant % 3) switch { 1 => Bluff, 2 => Spire, _ => Crest };
        bool high = variant % 3 == 0;
        bool west = (variant & 1) == 0;
        Vector2 crown = at + up * (peak.Height * .5f - 6.5f + 9 * open);
        crown += right * (west ? 1 : -1.5f);
        bool rear = p.Behind;

        void Stone(PixelImage part, Vector2 centre, float offset, float fade) =>
            lines.Picture(part, centre, unit * part.Width, 0, fade, rear, offset);

        Vector2 shoulder = side - fore * .48f;
        Vector2 ledge = fore - side * .77f;
        float lean = west ? 1 : -1;
        Stone(west ? Shoulder : Step, at + shoulder - right * 6 + up * (high ? -1 : 1), shoulder.y, a);
        Stone(west ? Step : Shoulder, at + ledge + right * 6 - up * (high ? 1 : 0), ledge.y, a);
        Stone(peak, crown, 0, a * SmoothStep(0, 1, form * 2));
        PixelImage foliage = high ? Pine : Shrub;
        var branch = crown + up * (peak.Height * .5f + foliage.Height * .5f - 2);
        if (variant % 3 == 2) branch = at + right * (6 * lean) + up * 6 + ledge;
        if (variant % 4 != 1)
            lines.Picture(foliage, branch, unit * foliage.Width * lean, .045f * Sin(8 * t + p.Seed) - .09f * drop,
                a * bind, rear, -.04f * s);
        float lip = -.38f * s;
        Stone(Root, root, lip, a);
        Stone(Sigil, root - up * (1 + drop), lip - .025f, a * (.74f + .26f * drop));

        int count = lines.Detail > .36f ? 7 : 3;
        for (int i = 0; i < count; i++)
        {
            float phase = p.Seed % 17 + 2.4f * i;
            float angle = phase + t * (1.8f + .37f * (i % 3)) - 2 * open;
            Vector2 drift = new Vector2(Cos(angle), .42f * Sin(angle)) * (s * (.76f + .55f * open));
            drift -= p.X * (drop * s * (.24f + .08f * i));
            var stone = at + drift + up * (3 * Sin(phase + 6 * t) - 5 + 10 * drop);
            lines.Picture(Chip, stone, unit * (2 + i % 3), angle, a, rear, drift.y);
            if (i % 2 == 0) lines.Spot(stone + up * 2, unit * .65f, "#ffdb76", a, rear);
        }
        if (lines.Detail < .23f) return;
        for (int i = 0; i < 3; i++)
        {
            float q = 2.1f * i + t * 2.8f + p.Seed % 7;
            float depth = .42f * s * Sin(q);
            Vector2 wind = new Vector2(.72f * s * Cos(q), depth);
            wind -= p.X * (s * (.1f + drop * .48f));
            lines.Picture(Mist, at + wind + up * (i * 4 - 4 + drop * 5),
                unit * (14 + 4 * i), -.04f, a * (.81f - .22f * drop), rear, depth);
        }
    }

    /// <summary>碎砾只从实际触点抛起。近处先落，细屑带着金砂多走半程。</summary>
    internal static void Scatter(InkLines lines, in InkPose p, in Pigment color)
    {
        int count = lines.Detail > .36f ? 15 : 7;
        float s = p.Scale;
        for (int i = 0; i < count; i++)
        {
            float f = Min(1, p.Phase * (1 + .19f * (i % 4)));
            float q = i * 2.4f + p.Seed % 11;
            Vector2 ray = new Vector2(Cos(q), .64f * Sin(q)) + p.X * .24f;
            var foot = ray * (s * (.23f + .98f * (2 - f) * f));
            var at = p.At + foot + Vector2.up * (s * f * (1 - f) * (1 + .74f * (i % 3)));
            float a = 1 - f * f;
            lines.Picture(Chip, at, s * (.09f + .055f * (i % 3)) * (1 - f * .54f), q + f * 4, a, false, foot.y);
            lines.Spot(at - ray * (.14f * s), s * .034f, "#ffdc81", a);
        }
    }
}
