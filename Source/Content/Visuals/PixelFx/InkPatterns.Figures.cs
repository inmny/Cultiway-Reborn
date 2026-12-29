using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>小型法相只编码轮廓与明暗。登记时合并一行里相邻的同色笔画，不为人物创建贴图。</summary>
    private static InkPattern Effigy(float width, float bottom, float alpha, params string[] rows)
    {
        var spans = new List<(float X, float Y, float End, char Tone)>();
        int columns = 0;
        foreach (var row in rows) columns = Max(columns, row.Length);
        for (int y = 0; y < rows.Length; y++)
        {
            var row = rows[y];
            for (int x = 0; x < row.Length;)
            {
                int end = x + 1;
                while (end < row.Length && row[end] == row[x]) end++;
                if (row[x] != '.') spans.Add((x - row.Length * .5f, rows.Length - y, end - row.Length * .5f, row[x]));
                x = end;
            }
        }
        var marks = spans.ToArray();
        return (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = p.Scale * (1 + .11f * p.Phase);
            float unit = width * s / columns;
            var root = p.At + p.X * .36f + Vector2.up * (s * (bottom + .073f * Sin(p.Time * 2.7f)));
            foreach (var mark in marks)
            {
                string tone = mark.Tone switch
                {
                    '1' => ink.Base, '2' => ink.Mid, '3' => ink.Lit, '4' => ink.Core, '5' => ink.Fleck, _ => ink.Edge
                };
                var a = root + new Vector2(mark.X, mark.Y) * unit;
                var b = root + new Vector2(mark.End, mark.Y - 1) * unit;
                float opacity = mark.Tone is '4' or '5' ? 1 : alpha;
                l.Face(a, new Vector2(b.x, a.y), b, tone, opacity, true);
                l.Face(a, b, new Vector2(a.x, b.y), tone, opacity, true);
            }
        };
    }

    internal static readonly InkPattern
        Diadem = Effigy(1.09f, 1.87f, .98f,
            ".....4.....","4...343...4","34..353..43",".343323343.",".223343322.","..1111111.."),
        Buckler = Effigy(.84f, .14f, 1,
            "....40....","..043340..","0433322340","0332443220","0322222220",
            "0322443220","0322443220",".03244220.",".03233220.","..032220..","...0320...","....00...."),
        Incarnation = Effigy(1.28f, 1.37f, .94f,
            ".....34....","....243....","...13331...","...24443...","...34343...",
            "....343....","..2334322..",".234333332.","..3224223..",".233242332.","34333233343",".222111222."),
        Sage = Stack(Effigy(2.96f, .28f, .79f,
            "........343........",".......13431.......","......0333330......","......1444441......",
            ".....123434321.....",".....123343321.....",".....32.343.23.....","...3332334332333...",
            "..324432343234423..",".....322242223.....",".....221232112.....",".....123222321.....",
            ".....132212231.....","....13221012231....","...2321100011232...","..43310.....01334..",
            ".3321.........1233."), Arms(1.56f, .34f, .94f, false)),
        Sentinel = Stack(Effigy(3.22f, .35f, .88f,
            ".........4.........","...4....343....4...","...33..23332..33...","...2321334331232...",
            "....23333433332....",".....022343220.....",".....304404403.....",".....310303013.....",
            ".43..031020130..34.","1333220333330223331","3443322011102233443","1322233324233322231",
            "......1234321......","......1233321......",".......21212.......","........111........"),
            Arms(1.24f, .56f, 1.24f, true)),
        Ancestor = Effigy(2.74f, 1.01f, .94f,
            "4...............4","34.............43","324.....4.....423","3134...343...4313",
            "31133224342233113","32112333333211223",".321223242322123.",".344322343223443.",
            "..3054223224503..","..3305222225033..","...13233433231...","..3221340431223..",
            ".32..1233321..23.","....421111124....",".....4.....4.....");

    /// <summary>贴身的硬甲随肩移动。</summary>
    private static InkPattern Vanes(int count, float radius, float rise, float spread, float lift) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = Expand(p);
            for (int side = -1; side <= 1; side += 2)
            {
                float wave = Sin(p.Time * 3.4f);
                var baseAt = p.At + new Vector2(.29f * side, lift) * s;
                for (int j = count - 1; j >= 0; j--)
                {
                    float u = count == 1 ? 0 : j / (float)(count - 1);
                    float stroke = wave * .08f + .17f * p.Phase;
                    var root = baseAt + new Vector2(side * .05f, -.34f * u) * s;
                    var tip = root + new Vector2(side * radius * (1 - .27f * u),
                        rise - u * spread + stroke * radius) * s + p.X * .57f;
                    var mid = Vector2.Lerp(root, tip, .52f) + Vector2.down * (.16f + .06f * u) * s;
                    var lower = mid + Vector2.down * .24f * s;
                    l.Face(root, lower, tip, ink.Edge, 1, true);
                    l.Face(root, mid, tip, ink.Mid, 1, true);
                    l.Line(root, tip, .103f, j % 2 == 0 ? ink.Lit : ink.Fleck, 1, true);
                    l.Line(Vector2.Lerp(root, tip, .76f), tip, .078f, ink.Core, 1, true);
                }
            }
        };

    internal static readonly InkPattern
        Bracers = Vanes(1, .44f, .23f, 0, .46f),
        Shoulders = Vanes(2, .56f, .3f, .05f, .78f),
        Pinions = FanWings(7, .74f, 1.85f, false),
        Fangs = Vanes(2, .58f, .49f, .28f, .53f),
        Pennant = Pennons(1, .88f, 1.36f, true),
        Standard = Pennons(2, .79f, 1.29f, false);

    /// <summary>旗杆由肩背向上支起，布面从固定端向外传递波动。长旗和三角旗共用镶边。</summary>
    private static InkPattern Pennons(int count, float length, float rise, bool pointed) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = Expand(p);
            for (int j = 0; j < count; j++)
            {
                float side = j == 0 ? -1 : 1;
                var root = p.At + new Vector2(.28f * side, .25f) * s;
                var top = root + new Vector2(side * .35f, rise) * s + p.X * .43f;
                l.Line(root, top, .146f, ink.Edge, 1, true);
                l.Line(root, top, .077f, ink.Lit, 1, true);
                l.Spot(top, .11f, ink.Core, 1, true);
                var last = top - Vector2.up * .14f;
                var low = last - Vector2.up * .79f * s;
                for (int i = 1; i <= 7; i++)
                {
                    float u = i / 7f;
                    var end = top + new Vector2(side * length * u, .13f * u * Sin(5 * u - p.Time * 5) - .14f) * s;
                    var hem = end - Vector2.up * (.79f * s * (pointed ? 1 - u : 1));
                    string tone = i % 4 == 0 ? ink.Base : ink.Mid;
                    l.Face(last, low, end, tone, .98f, true);
                    l.Face(end, hem, low, tone, .98f, true);
                    l.Line(last, end, .076f, ink.Lit, 1, true);
                    l.Line(low, hem, .081f, ink.Edge, 1, true);
                    if (i == 4) l.Line(end, hem, .08f, ink.Core, 1, true);
                    last = end;
                    low = hem;
                }
            }
        };

    /// <summary>成对平移的两个承托点，切面沿同一条曲线逐段收尖。</summary>
    private static InkPattern FanOf(int pairs, float height, float reach, float width, float curve) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = Expand(p);
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < pairs; i++)
            {
                float u = pairs == 1 ? .5f : i / (float)(pairs - 1);
                float phase = p.Time * 2.74f + u * 2;
                var root = p.At + new Vector2(side * .31f, .16f);
                var tip = root + new Vector2(side * reach * (1 - .64f * u), height * (.24f + .76f * u)
                    + .14f * Sin(phase)) * s + p.X * .67f;
                var bend = Vector2.Lerp(root, tip, .55f) + new Vector2(side * curve, .11f * Cos(phase)) * s;
                Taper(l, root, bend, tip, width * s, ink, .95f, true, 7);
                l.Line(Vector2.Lerp(tip, bend, .24f), tip, .093f, ink.Core, .93f, true);
            }
        };

    internal static readonly InkPattern
        Fan = FanOf(4, 2.24f, 1.44f, .59f, .68f),
        Tusks = FanOf(1, 2.91f, 1.23f, .36f, .76f),
        Foxfire = FanOf(1, .92f, .67f, .26f, .24f);

    /// <summary>重甲外沿立起一圈岩片，贴地的碎棱跟随受力抬起。</summary>
    internal static void Rampart(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int side = -1; side <= 1; side += 2)
        for (int i = 0; i < 3; i++)
        {
            var root = p.At + new Vector2(side * (.46f + i * .35f), -.11f);
            var peak = root + new Vector2(.24f * side, 1.56f - i * .39f + .053f * Sin(p.Time * 3 + i)) * Expand(p);
            var rim = root + new Vector2(.46f * side, .38f);
            l.Face(root, peak, rim, ink.Edge, 1, true);
            l.Face(root, Vector2.Lerp(root, peak, .83f), rim, ink.Base, 1, true);
            l.Face(root, rim, rim - Vector2.up * .47f, ink.Mid, .98f, true);
            l.Line(peak, rim, .124f, ink.Lit, 1, true);
        }
    }
}
