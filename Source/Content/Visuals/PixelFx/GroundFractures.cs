using System;
using System.Collections.Generic;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>触地时固定断面、折点与分叉。各画布按波前到达的时间依次显露裂口。</summary>
internal sealed class GroundFractures(int seed, float density)
{
    private readonly struct Segment(Vector2 start, Vector2 end, float at, float until, float width, float shoulder,
        string dark, string face, string rim)
    {
        internal readonly Vector2 Start = start, End = end;
        internal readonly float At = at, Until = until, Width = width, Shoulder = shoulder;
        internal readonly string Dark = dark, Face = face, Rim = rim;
    }

    private readonly List<Segment> pieces = new(72);
    private readonly Vector2[] slit = new Vector2[4], lip = new Vector2[5];

    /// <summary>主裂口沿可达方向延伸，横向折点和支裂也要落在本次作用区内。</summary>
    internal void Add(Vector2 edge, Vector2 across, float start, float length, float delay, float duration,
        float width, int noise, string dark, string face, string rim, Predicate<Vector2> allows = null)
    {
        Vector2 from = edge * start;
        float at = delay;
        for (int step = 1; step <= 7; step++)
        {
            float portion = step == 7 ? 1f : (step - .78f + Grain(noise + 3 + step) * .58f) / 7f;
            float distance = Lerp(start, length, portion);
            float turn = Lerp(-.68f, .68f, Grain(noise + 10 + step)) * portion;
            Vector2 to = edge * distance + across * turn;
            if (!Fits(from, to))
            {
                to = edge * distance;
                if (!Fits(from, to)) break;
            }
            float until = delay + portion * duration;
            float shoulder = step is 2 or 4 ? (Grain(noise + step) > .48f ? 1f : -1f) : 0f;
            Append(from, to, at, until, width * Lerp(1f, .29f, portion), shoulder);
            if (step == 3 && length > .43f)
            {
                float side = turn > 0f ? 1f : -1f;
                Vector2 fork = edge * (distance + length * .16f) + across * side * .55f;
                Vector2 tip = edge * (distance + length * .29f) + across * side * .91f;
                if (Fits(to, fork))
                {
                    Append(to, fork, until, until + .054f, width * .38f, 0f);
                    if (Fits(fork, tip)) Append(fork, tip, until + .054f, until + .091f, width * .23f, 0f);
                }
            }
            from = to;
            at = until;
        }

        bool Fits(Vector2 a, Vector2 b) => allows == null || allows(b) && allows((a + b) * .5f);
        void Append(Vector2 a, Vector2 b, float begin, float end, float weight, float side) =>
            pieces.Add(new Segment(Plane(a), Plane(b), begin, end, weight, side, dark, face, rim));
    }

    private Vector2 Plane(Vector2 offset) => new(offset.x * density, -offset.y * density);
    private float Grain(int index) => PixelMotion.Noise(seed, index);

    /// <summary>裂口的位置相对落点固定，人物与画布移动时只换投影原点。</summary>
    internal void Draw(PixelWorldCanvas canvas, Vector2 origin, float age, float remain)
    {
        if (remain <= 0f) return;
        foreach (var piece in pieces)
        {
            if (age <= piece.At) continue;
            float reveal = InverseLerp(piece.At, piece.Until, age);
            Vector2 start = origin + piece.Start;
            Vector2 end = origin + Vector2.Lerp(piece.Start, piece.End, reveal);
            float width = piece.Width * Lerp(1f, .84f, InverseLerp(.38f, .86f, age));
            Vector2 tangent = (piece.End - piece.Start).normalized;
            Vector2 side = Vector2.Perpendicular(tangent);
            Vector2 root = start - tangent * width * .52f;
            slit[0] = root - side * width * .59f;
            slit[1] = root + side * width * .79f;
            slit[2] = end + side * width * .57f;
            slit[3] = end - side * width * .40f;
            canvas.Poly(piece.Dark, remain * .88f, slit);
            if (piece.Shoulder == 0f || reveal < .25f) continue;
            side *= piece.Shoulder * width;
            lip[0] = start + side * .40f;
            lip[1] = Vector2.Lerp(start, end, .24f) + side * 1.51f;
            lip[2] = Vector2.Lerp(start, end, .68f) + side * 2.10f;
            lip[3] = end;
            lip[4] = Vector2.Lerp(start, end, .68f) + side * .39f;
            canvas.Poly(piece.Face, remain * .89f, lip);
            canvas.Bar(lip[1], lip[2], .43f, piece.Rim, remain * .63f);
        }
    }
}
