using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>惊弦与复拍保持琴身在手，一侧偏音逐弦传开，再依照结果归齐或断开。</summary>
    internal static InkPattern Resound(float shock, float separation) =>
        (InkLines ink, in InkPose p, in Pigment color) =>
        {
            float t = p.Phase, alpha = Sin(PI * t);
            for (int i = 0; i < 7; i++)
            {
                float u = Clamp01((t - i * .053f) * 1.48f);
                float gap = separation * u * .48f;
                var centre = p.At + Vector2.up * (.24f + i * .2f + u * .51f);
                float offset = shock * (1 - u) * .51f * Sin(u * 11 + i * .8f);
                for (int side = -1; side <= 1; side += 2)
                {
                    var end = centre + new Vector2(side * (1.11f + .17f * Sin(t * PI)), offset);
                    var start = centre + new Vector2(side * gap, side * (offset + gap * .41f));
                    ink.Line(start, end, .065f, i % 2 == 0 ? color.Lit : color.Core, alpha, true);
                    ink.Spot(Vector2.Lerp(start, end, u), .082f, color.Fleck, alpha);
                }
            }
        };

    /// <summary>高境巨相以长空为琴柱，七弦从两侧依次向心间回振。</summary>
    internal static void SkyStrings(InkLines ink, in InkPose p, in Pigment color)
    {
        Vector2 origin = p.At + Vector2.up * p.Scale * .7f;
        for (int i = 0; i < 7; i++)
        {
            float wave = Sin(p.Time * 3 - i * .6f);
            float spread = (1.95f - i * .16f) * p.Scale;
            float lift = (.36f + i * .21f + wave * .06f) * p.Scale;
            Vector2 left = origin + new Vector2(-spread, lift);
            Vector2 right = origin + new Vector2(spread, lift);
            Vector2 middle = origin + new Vector2(.3f * wave, lift - .5f + .14f * wave);
            string tone = i % 2 == 0 ? color.Fleck : color.Lit;
            ink.Line(left, middle, .08f, tone, .45f + wave * .24f, true);
            ink.Line(middle, right, .08f, tone, .45f + wave * .24f, true);
            ink.Spot(left, .095f, color.Core, .8f, true);
            ink.Spot(right, .095f, color.Core, .8f, true);
        }
    }

    /// <summary>当前一阕的听、应、收决定弦光流向。发力来自本场实收，静止时只留下琴身和余光。</summary>
    internal static InkPattern Soundboard(int section) => (InkLines ink, in InkPose p, in Pigment color) =>
    {
        float t = p.Time;
        bool shaken = section == 3;
        float stroke = p.ActionAge < 0 ? 0 : Clamp01(1 - p.ActionAge / 1.45f);
        float s = p.Scale * (.83f + stroke * .14f);
        // 走动时琴尾稍稍落后。横置于手边，给人物面部和冠饰让出位置。
        Vector2 seat = p.At + p.X * .11f + Vector2.up * (.055f + .035f * Sin(2.8f * t));
        if (shaken) seat += new Vector2(.035f * Sin(t * 22), .048f * Cos(t * 19));
        Vector2 along = new Vector2(1, .115f + .04f * Sin(t * 2)) * s;
        Vector2 across = new Vector2(-.07f, 1) * s;
        // 漆面、岳山、龙龈与徽位。琴头稍宽，收尾处垂下两束流苏。
        ink.Line(seat - along * 1.16f, seat + along * 1.16f, .48f * s, color.Edge, .97f);
        ink.Line(seat - along * 1.14f, seat + along * 1.13f, .36f * s, color.Base);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 end = seat + along * side * 1.09f;
            ink.Line(end - across * .22f, end + across * .22f, .12f * s, color.Fleck);
            ink.Spot(end - along * .09f * side, .085f * s, color.Core);
            var tail = end - across * .2f;
            for (int i = 1; i <= 5; i++)
            {
                Vector2 next = end - across * (.2f + i * .085f) + along * (.07f * Sin(t * 4 - i * .57f) + i * side * .021f);
                ink.Line(tail, next, .073f, color.Mid);
                tail = next;
            }
            ink.Spot(tail, .069f, color.Fleck);
        }
        for (int i = 0; i < 7; i++)
        {
            Vector2 at = seat + across * ((i - 3) * .046f);
            float pluck = stroke * Max(0, Cos(11 * t - i * .84f));
            float y = pluck * .115f * Sin(18 * t + i * 2.6f);
            Vector2 middle = at + across * y + along * (.45f * Sin(t * 4));
            string hue = i % 3 == 0 ? color.Core : color.Lit;
            // 远处的七弦小于一个像素，只有被拨到的一根泛白。
            float light = (i % 3 == 0 ? .38f : .085f) + .59f * pluck;
            if (shaken && i % 2 == 0)
            {
                Vector2 end = middle - along * .16f + across * (.15f * Sin(t * 9 + i));
                ink.Line(at - along, end, .09f, color.Fleck, .88f);
                ink.Line(middle + along * .16f, at + along, .08f, color.Base);
                ink.Spot(end, .1f, color.Fleck);
                continue;
            }
            ink.Line(at - along, middle, .075f, hue, light);
            ink.Line(middle, at + along, .075f, hue, light);
            if (pluck > .58f) ink.Spot(middle + across * (.1f + .1f * pluck), .096f, color.Core, pluck);
        }
        if (stroke <= 0 || shaken) return;
        // 松风从两翼入弦，应声泛出水纹，收韵时回到丹田。
        for (int j = 0; j < 3; j++)
        {
            float u = Repeat(p.ActionAge * .93f + j / 3f, 1);
            float radius = s * (.32f + (section == 1 ? u : 1 - u) * 2.16f);
            float a = Sin(PI * u) * stroke;
            Vector2 last = default;
            for (int i = 0; i <= 24; i++)
            {
                float angle = i * PI / 12 + t * .75f;
                float lift = section == 0 ? (1 - u) * .95f : section == 2 ? u * 1.12f : 0;
                Vector2 pos = seat + new Vector2(Cos(angle) * radius,
                    Sin(angle) * radius * .42f + lift + .07f * Sin(3 * angle + t * 6));
                if (i > 0) ink.Line(last, pos, .079f, j == 1 ? color.Fleck : color.Lit, a, true);
                if ((i + j) % 6 == 0) ink.Spot(pos, .08f, color.Core, a, true);
                last = pos;
            }
        }
    };
}
