using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content;

/// <summary>肩侧只佩一印。地图和卷中都先在本场取身份与供养，再交给共用笔画队列。</summary>
internal readonly struct WaySign(
    InkPattern mark,
    Pigment ink,
    float unity,
    bool sleeping,
    bool broken,
    float height,
    string source)
{
    /// <summary>实际显出旁形的体系，只有成功入画后才会收起重复的境界标识。</summary>
    internal readonly string Source = source;

    /// <summary>只读取已冻结分件的画笔。</summary>
    private readonly InkPattern shape = mark;

    private readonly Pigment color = ink;

    /// <summary>合流程度与当前分件尺度。</summary>
    private readonly float join = unity, size = height;

    private readonly bool still = sleeping, fray = broken;

    /// <summary>只缓存有限的原画和不变的画笔，画笔不查人物、时钟、字典或相机。</summary>
    private static readonly Dictionary<InkReel, InkPattern> pins = new();

    /// <summary>查本人所修、当下有效的依托和形体，交付后不再引用人物。</summary>
    internal static WaySign Read(ActorExtend owner, BaseCultisysAsset main, BaseCultisysAsset other)
    {
        var ledger = Ways.Read(owner);
        if (other == null && ledger?.Links.Count is not > 0) return default;
        var pair = Ways.Match(owner, main, live: false);
        var aid = pair.Bond != null ? pair.Aid : other == null ? default : WaySource.Resolve(owner, other.id);
        if (aid.Path == null) return default;
        int tier = pair.Bond?.Depth ?? 0;
        bool damaged = ledger?.Scars > 0 || ledger?.Stress >= 62 || pair.Bond?.Faults >= 3;
        bool sleep = damaged || ledger?.Pace == WayPace.Rest || !aid.Supported(owner) ||
                     pair.Bond != null && !pair.Lead.Supported(owner);
        InkReel art;
        Pigment material;
        float scale = 1;
        if (ledger?.Twin is { United: false } twin && pair.Bond != null &&
            pair.Bond == ledger.Tie(Cultisyses.Xian.id, Cultisyses.Yao.id))
        {
            bool intact = Ways.TwinReady(owner, twin) != null;
            damaged |= !intact;
            sleep |= !intact;
            art = intact && twin.Share > 0 ? T.SpiritChild : T.PairedPearl;
            material = Pigment.Bronze;
            scale = 1.26f;
        }
        else if (aid.Path == Cultisyses.Magic)
        {
            art = T.SkyShard;
            material = Pigment.Arc;
        }
        else if (aid.Path == Cultisyses.Knight)
        {
            art = T.OathShield;
            material = Pigment.Flame;
        }
        else if (aid.Path == Cultisyses.Yao)
        {
            art = T.BeastWick;
            material = Pigment.Bronze;
        }
        else if (PracticeArt.ByMethod(aid.Volume?.CultivateMethodId ?? CultivateMethods.Active(owner)?.id) is { } hand)
        {
            art = hand.Tool;
            material = hand.Ink;
        }
        else
        {
            (art, material) = (aid.Volume == null ? ImmortalPractice.Select(owner) : aid.Line) switch
            {
                PracticeLine.Strings => (T.Zither, Pigment.Spirit),
                PracticeLine.Stones => (T.Board, Pigment.Glass),
                PracticeLine.Script => (T.Inkstone, Pigment.Glass),
                PracticeLine.Landscape => (T.Scroll, Pigment.Spirit),
                PracticeLine.Footpath => (T.Staff, Pigment.Spirit),
                PracticeLine.Balance => (T.Bar, Pigment.Bronze),
                PracticeLine.Blood => (T.RedChalice, PracticeArt.Restore.Ink),
                PracticeLine.Echo => (T.SoulRibbon, PracticeArt.Summon.Ink),
                PracticeLine.Ossuary => (T.OssuaryMask, PracticeArt.Raise.Ink),
                PracticeLine.Nest => (T.Gossamer, PracticeArt.Hatch.Ink),
                PracticeLine.Battle => (T.WarFang, PracticeArt.Guard.Ink),
                PracticeLine.Hunger => (T.Eclipse, PracticeArt.Graft.Ink),
                PracticeLine.Dream => (T.HungryEye, PracticeArt.Seed.Ink),
                PracticeLine.Fate => (T.FateCash, PracticeArt.Pay.Ink),
                _ => (T.JadeEdge, Pigment.Spirit)
            };
        }

        if (!pins.TryGetValue(art, out var brush))
        {
            brush = Paint(art);
            pins.Add(art, brush);
        }

        return new WaySign(brush, material, tier * .25f, sleep, damaged, scale, aid.Path.id);
    }

    /// <summary>识海安定后由肩侧收到掌边，运动的余势、受创退让、破境上举随主形同拍。失去供养时垂落。</summary>
    internal bool Submit(SpellInkBatch queue, IInkTarget layer, in InkPose p)
    {
        if (shape == null) return false;
        float t = p.Time;
        var f = p.Flow;
        float link = still ? 0 : join;
        float a = t * 1.66f;
        float s = Sin(a), c = Cos(a);
        float side = (p.Seed & 1) == 0 ? 1 : -1;
        float flight = still ? 0 : .1f + .14f * link;
        float wobble = fray ? .042f * Sin(13 * t) : 0;
        var offset = new Vector2(side * (1.68f - .31f * link + c * flight + .17f * f.Recoil),
            (still ? .61f : 1.33f) + flight * s + wobble + .33f * f.Rise);
        var centre = p.At + new Vector2(side * .27f, .86f) * p.Scale;
        var at = p.At + p.Scale * offset + f.Train * .35f + f.Follow * (.16f + .53f * link);
        float angle = side * ((still ? -.61f : .21f) + s * .17f + f.Gather * .3f - .42f * f.Drive) + wobble;
        var axis = new Vector2(Cos(angle), Sin(angle));
        var pose = new InkPose(at, centre - at, axis, t, link, (still ? .58f : .81f + .08f * link) * size * p.Scale,
            p.Seed,
            behind: !still && s > .68f, flow: f, ground: p.Ground, working: fray ? 1 : still ? .58f : 0,
            night: p.Night);
        return queue.Add(layer, shape, pose, color, 2, true);
    }

    /// <summary>断续、单线、双线与回环只读本次实际印证。失和留下裂光，不再以光线连人。</summary>
    private static InkPattern Paint(InkReel art) => (InkLines l, in InkPose p, in Pigment ink) =>
    {
        float join = p.Phase, w = p.Scale, t = p.Time;
        bool back = p.Behind;
        float alpha = 1 - .49f * p.Working;
        var at = p.At;
        if (join >= .5f && l.Detail > .18f)
        {
            var bend = new Vector2(-p.X.y, p.X.x);
            int count = join >= .75f ? 2 : 1;
            for (int thread = 0; thread < count; thread++)
            {
                var prev = at;
                for (int i = 1; i <= 6; i++)
                {
                    float u = i / 6f;
                    float lift = Sin(PI * u) * (.21f * Sin(u * 6.28f - 3.9f * t + thread * PI) + .13f);
                    var next = at + p.X * u + bend * lift;
                    if (join > .5f || i != 4)
                        l.Line(prev, next, .045f, thread == 0 ? ink.Lit : ink.Fleck,
                            (.3f + .42f * join) * Sin(PI * (u - .08f)), true);
                    prev = next;
                }
            }

            if (join >= 1 || p.Flow.Drive > .15f) l.Spot(at, .64f * w, ink.Mid, .24f, true);
        }

        if (p.Working >= 1)
            l.Line(at + new Vector2(-.34f, .2f) * w, at + new Vector2(.32f, -.23f) * w,
                .09f, "#ec5255", .87f, true);
        art.Draw(l, t, at, w, Atan2(p.Y.y, p.Y.x), alpha, back);
        if (l.Detail > .25f && p.Working == 0)
        {
            float arc = t * 2.54f;
            for (int i = 0; i < (join >= 1 ? 3 : 1); i++, arc += 2.0944f)
            {
                var dot = at + new Vector2(.55f * Cos(arc), .26f * Sin(arc) + .17f * Cos(arc)) * w;
                l.Spot(dot, .093f * w, ink.Mid, .85f, back || Sin(arc) > .16f);
                l.Spot(dot, .049f * w, ink.Core, .99f, back || Sin(arc) > .16f);
            }
        }
    };

    /// <summary>相接、受挫、失和与分神只由实际交付唤起。与常驻画稿共用异界时钟。</summary>
    internal static readonly ResultArt.Cue Blend = new("两脉相应", 1.2f, Pigment.Jade, Knot, Infall),
        Joined = new("两法合流", 1.68f, Pigment.Bronze, Knot, Rising),
        Reply = new("元婴还手", .84f, Pigment.Flame, Knot, Sparks),
        Fracture = new("两法相冲", 1.24f, Pigment.Flame, Sunder, Scatter),
        Split = new("分神照影", 1.86f, Pigment.Arc, Birth, Rising),
        Recover = new("调息复脉", 1.36f, Pigment.Spirit, Knot),
        Text = new("合流著书", 1.72f, Pigment.Bronze, ArtMotion.Exchange(T.Book, .83f), Knot);

    /// <summary>两道来气在掌前相扣，两半分别从人物身后与掌前经过。</summary>
    private static void Knot(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase, fade = Sin(t * PI);
        for (int j = 0; j < 2; j++)
        {
            float a = t * 7.8f + j * PI;
            Vector2 prev = default;
            for (int i = 0; i < 11; i++, a += .23f)
            {
                float x = Cos(a) * (1.42f - .68f * t), z = Sin(a);
                var tip = p.At + new Vector2(x, .19f + .71f * t + .36f * z + .29f * x * (j == 0 ? 1 : -1));
                if (i > 0) l.Line(prev, tip, .054f + .01f * i, j == 0 ? ink.Lit : ink.Fleck, i * .085f * fade, z > 0);
                if (i == 10) l.Spot(tip, .125f, ink.Core, fade, z > 0);
                prev = tip;
            }
        }
    }

    /// <summary>两道气劲向两边退开，中途折断。</summary>
    private static void Sunder(InkLines l, in InkPose p, in Pigment ink)
    {
        float t = p.Phase;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1;
            var start = p.At + new Vector2(side * (.17f + t * .97f), .7f - t * t * .8f);
            for (int j = 0; j < 6; j++)
            {
                var next = start + new Vector2(.127f * side, (j % 2 == 0 ? .29f : -.19f) - t * .26f);
                if (j != 3) l.Line(start, next, .121f, ink.Mid, 1 - t);
                l.Spot(next, .064f, ink.Core, 1 - t);
                start = next;
            }
        }
    }

    /// <summary>沿分出的弧线托起小婴，结束后交回常驻位置。</summary>
    private static void Birth(InkLines l, in InkPose p, in Pigment ink)
    {
        Knot(l, p, ink);
        float t = p.Phase;
        var at = p.At + new Vector2(.93f * Sin(t * PI), .43f + 1.37f * t);
        T.SpiritChild.Draw(l, p.Time, at, .63f + .5f * t, .16f * Sin(5 * t), Sin(PI * t), false);
    }
}