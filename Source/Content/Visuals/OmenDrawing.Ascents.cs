using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

/// <summary>按共用的星位、层数、收放曲线和纹样绘制升境。地面联系只读取仍然存在的支点。</summary>
internal static partial class OmenDrawing
{
    private static readonly PixelImage Edge = Ink(
        "..4..","..4..",".242.",".342.",".342.",".342.",".342.","23432","..3..","..4..");
    private static readonly PixelImage Feather = Ink(
        "......4","....343","...3432","..3442.",".2332..","1322...","21.....");
    private static readonly PixelImage Facet = Ink(
        "...4...","..343..",".34232.","3443242",".34232.","..342..","...2...");
    private static readonly PixelImage Pennant = Ink(
        "4.........","34444.....","34433344..","3423433344","34433344..","33434.....","3.........","2.........");
    private static readonly PixelImage Vow = Ink(
        "...4...","2344432","3224223","3244423","3224223",".32423.","..343..","...3...");

    /// <summary>主纹的内外轮廓保留暗边，便于在天空、草地和水面辨认。</summary>
    private static readonly PixelImage[] Crests =
    [
        Ink(".....4.....","..3..4..3..",".234444432.","12..343..21",".234444432.","..1.222.1..","..3444443..","13433233431"),
        Pill, Soul,
        Ink("......4......",".....343.....","....24442....",".....343.....","...3234323...","..342343243..",".34223432243.","342.34343.243","2..3342433..2","..243242342..",".24322422342.","2432222222342"),
        Facet,
        Ink("....4....","..33433..",".32.4.23.","42.343.24",".32.4.23.","..33433..","....4...."),
        Ink("...343...","..42224..",".4333324.","323444323","423242324","323444323",".4233324.","..42224..","...343..."),
        Star,
        Ink(".....4.....","4...343...4","34..242..43","23422422342",".244444442.",".322343223.","..4444444..","....232...."),
        Vow,
        Ink("....4....","...443...","..23232..",".3434343.","234444432","322242223",".3424243.",".2424242.","..23232.."),
        Pennant,
        Ink("2.2.4.2.2","334444433","232333232","232343232","334444433","233222332","243...342","232...232"),
        Ink("4.........4","44...4...44","344.343.443",".344444443.",".224343422.","..2344432..","....343....",".....4....."),
        Ink("......4......","..2..343..2..","..4.34443.4..",".34.23432.43.","3444.242.4443","4334444443334","23.2344432.32","23.3244423.32","4..3442443..4","..243222342..","..332...233..",".343.....343."),
        Ink("..4.4..",".34.43.","4.....4","3.343.3",".34443.","2443442",".32.23."),
        Ink("4.......4","34.....43","243...342",".34.4.43.",".2424242.","..34443..","...343...","....4...."),
        Ink("...344...","..43.....",".43......","34...4...","34..343..","34...4...",".43.....3","..443334.","...3443.."),
        Ink("4.........4","34...4...43","234.343.432",".344444443.",".432242234.",".344242443.","..3244423..","...34343...","....242....",".....3.....")
    ];
    private static readonly Color[] inks =
    [
        new(.38f, 1, .83f), new(.71f, .52f, 1), new(1, .41f, .23f), new(.96f, .67f, .28f)
    ];

    private static void Strand(MapSpriteEffects pen, Vector2 a, Vector2 b, float size, Color color)
    {
        Vector2 v = b - a;
        float angle = Atan2(v.y, v.x) * Rad2Deg;
        int count = Clamp(CeilToInt(v.magnitude / size * 1.4f), 1, 16);
        for (int k = 0; k < count; k++)
            pen.Stamp(Stream, a + v * ((k + .5f) / count), size, color, angle);
    }

    /// <summary>主纹先收后升，外层按各自排列展开。高度和光从同一地点时钟取样。</summary>
    private static void Ascend(MapSpriteEffects floor, MapSpriteEffects sky, Ascent plan, Vector2 foot, float phase, bool map)
    {
        float lift = SmoothStep(0, 1, phase * 3.7f);
        float fade = SmoothStep(0, 1, (1 - phase) * 4.1f);
        float bright = SmoothStep(0, 1, phase * 9) * fade;
        float wave = Sin(phase * PI);
        float radius = (1.15f + .15f * plan.Rays + .23f * plan.Layers) * (.3f + .7f * lift) * (.62f + .38f * fade);
        float scale = map ? 2.25f : 1;
        radius *= scale;
        Color ink = inks[(int)plan.Pattern];
        Color tip = Color.Lerp(ink, new Color(1,.98f,.81f), .7f);
        Vector2 center = foot + Vector2.up * scale * (1.9f + 1.7f * lift + .34f * plan.Layers + .25f * Sin(phase * 9));
        float turn = phase * PI * 2;
        if (!map)
        {
            Arc(floor, foot, radius, .41f, turn, 5.65f, 24, .61f, Fade(ink, bright * .8f));
            for (int k = 0; k < 2; k++)
            {
                float u = Repeat(phase * 3 + .5f * k, 1);
                var p = Vector2.Lerp(foot, center, u) + Vector2.right * ((k == 0 ? 1 : -1) * radius * .54f * Sin(u * PI));
                sky.Elevate(p.y - foot.y);
                sky.Stamp(Star, p, .42f, Fade(tip, bright * Sin(PI * u)));
            }
        }
        sky.Elevate(center.y - foot.y);
        for (int layer = 0; layer < (map ? 1 : plan.Layers); layer++)
        {
            float amount = SmoothStep(0, 1, (phase - layer * .05f) * 4);
            float extent = radius * (.78f + .22f * amount - .13f * layer);
            float spin = turn * (layer % 2 == 0 ? 1 : -1) + layer * .86f;
            var hue = Fade(layer % 2 == 0 ? ink : tip, bright * amount * (1 - .12f * layer));
            for (int i = 0; i < plan.Rays; i++)
            {
                float step = PI * 2 / plan.Rays;
                float a = spin + i * step;
                float u = (float)i / (plan.Rays - 1) * 2 - 1;
                Vector2 pos;
                switch (plan.Pattern)
                {
                    case FormationShape.Spiral:
                        float reach = extent * (1 + .18f * Sin(2 * spin + i));
                        pos = center + Orbit(a, reach, .70f);
                        sky.Stamp(Edge, pos, scale * (.52f + .19f * wave), hue, a * Rad2Deg - 90 + 38 * wave);
                        if (!map) Arc(sky, center, reach, .70f, a - step * .69f, step * .63f, 6, .32f, hue);
                        break;
                    case FormationShape.Polygon:
                        float squash = .8f + .18f * Cos(turn + layer);
                        pos = center + Orbit(a, extent, squash);
                        int skip = layer > 0 && plan.Rays > 4 ? 2 : 1;
                        Strand(sky, pos, center + Orbit(a + step * skip, extent, squash), scale * .41f, hue);
                        sky.Stamp(Facet, pos, scale * (.48f + .09f * Cos(3 * turn + i)), Fade(tip, hue.a), spin * 45);
                        break;
                    case FormationShape.Rank:
                        float wing = plan.Crest is Emblem.Wing or Emblem.Warrior ? .8f * Cos(turn * 2) : 0;
                        pos = center + new Vector2(u * extent, (Abs(u) * (.66f + wing) - .49f - layer * .29f) * extent);
                        sky.Stamp(layer == 0 ? Vow : Edge, pos, scale * (.77f - .11f * layer), hue, -u * (18 + 12 * wave));
                        if (!map && Abs(u) > .96f)
                            sky.Stamp(Pennant, pos + Vector2.up * scale, scale * 1.04f, Fade(Gold, hue.a), 8 * Sin(3 * turn));
                        break;
                    default:
                        float breathe = 1 + .11f * Sin(3 * turn + i * .6f);
                        pos = center + Orbit(a, extent * breathe, .76f);
                        sky.Stamp(Feather, pos, scale * (.76f + .19f * Sin(2 * a)), hue, a * Rad2Deg - 47);
                        if (!map) sky.Stamp(Star, center + (pos-center)*1.2f, .3f, Fade(tip,hue.a));
                        break;
                }
            }
        }
        float width = scale * (.98f + .21f * plan.Layers + .09f * plan.Rays) * (.55f + .45f * lift);
        var crest = Crests[(int)plan.Crest];
        sky.Elevate(center.y - foot.y + .09f);
        sky.Stamp(crest, center + Vector2.down * .09f, width * 1.12f, Fade(new Color(.13f,.12f,.24f), bright));
        sky.Elevate(center.y - foot.y);
        sky.Stamp(crest, center, width, Fade(tip, bright));
        sky.Stamp(Star, center + Vector2.up * width * .58f, .6f * scale, Fade(Color.white, bright * wave));
        sky.Elevate(0);
    }

    /// <summary>地面连线由两端真实编号决定。断桩、破墙或采尽时当场消失。</summary>
    private static void LandmarksOfRise(MapSpriteEffects floor, MapSpriteEffects above, OpportunityWorld world,
        OmenSpace land, Vector2 offset, double now)
    {
        foreach (var d in world.Domains)
        {
            if (d.Space != land.Id || d.Closed) continue;
            var plan = d.Plan;
            var origin = land.Center(d.From) + offset;
            if (!SpatialVisualEffects.IsRelevant(origin, 12)) continue;
            float time = (float)(now - d.Born);
            float strength = Clamp01((float)(d.Until - now)) * SmoothStep(0, 1, time * 3);
            Color ink = plan.Array?.Tint ?? inks[(int)plan.Pattern];
            var root = d.Parts[0];
            if (!land.Standing(root.Cell, root.Building, root.Asset)) continue;
            if (d.Array != null) DrawArray(floor, above, d, land, offset, time, strength);
            if (plan.Duty == Service.Passage)
            {
                var other = d.Parts[1];
                if (!land.Standing(other.Cell, other.Building, other.Asset)) continue;
                Vector2 end = offset + land.Center(d.To);
                for (int side = 0; side < 2; side++)
                {
                    Vector2 gate = side == 0 ? origin : end;
                    Arc(floor, gate, .95f, .52f, time * 3, 5.98f, 16, .48f, Fade(ink, strength));
                    for (int k = 0; k < 13; k++)
                    {
                        float a = PI * k / 12;
                        above.Elevate(Sin(a) * 2.22f);
                        above.Stamp(Facet, gate + new Vector2(Cos(a), Sin(a)*2.22f), .32f, Fade(ink,strength), a*Rad2Deg);
                    }
                }
                for (int i = 0; i < 9; i++)
                {
                    float t = Repeat(time*.7f + i/9f, 1);
                    var p = Vector2.Lerp(origin, end, t) + Vector2.up * (.21f + Sin(t*PI)*.5f);
                    above.Elevate(.21f + Sin(t * PI) * .5f);
                    above.Stamp(Stream, p, .56f, Fade(i%3==0 ? Gold : ink, Sin(t*PI)*strength), 180);
                }
            }
            above.Elevate(0);
            foreach (var p in d.Parts)
            {
                if (p.Gone || p.Building <= 0 || !land.Standing(p.Cell,p.Building,p.Asset)) continue;
                Vector2 at = land.Center(p.Cell) + offset;
                Arc(floor, at, .88f, .46f, time*1.9f, 5.6f, 10, .41f, Fade(ink,.82f*strength));
                above.Elevate(.45f);
                if (p.Worker > 0)
                    Arc(above, at+Vector2.up*.45f,.78f,.84f,0,6.28f*Clamp01((float)(now-p.Since)/1.1f),13,.35f,Gold);
                above.Elevate(.72f);
                if (plan.Duty == Service.Hatch && d.Used < plan.Uses)
                    above.Stamp(Pill, at+Vector2.up*.72f,.6f+.1f*Sin(time*8),Gold);
                float lift = Repeat(time * .6f + p.Cell*.121f, 1);
                above.Elevate(.35f + lift * 2.3f);
                above.Stamp(Star, at + new Vector2(Sin(lift*6)*.47f, .35f + lift*2.3f), .38f, Fade(ink, Sin(PI*lift)*strength));
                above.Elevate(0);
            }
        }
    }
}
