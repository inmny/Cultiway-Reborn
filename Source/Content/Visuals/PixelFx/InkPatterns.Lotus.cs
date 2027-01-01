using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>结算莲台。先稳住花托，沿来向依次开瓣，离体后才允许翻卷漂落。</summary>
    internal static InkPattern Lotus(PixelImage petal, int count) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            Vector2 at = p.At - Vector2.up * .49f;
            float a = Envelope(p.Phase);
            float turn = p.X.sqrMagnitude < .01f ? 0 : Atan2(p.X.y, p.X.x);
            l.Spot(at, 1.74f * EaseOut(p.Phase * 4), ink.Edge, a * .31f, true, .49f);
            Corolla(l, p, petal, count, at, 2.39f, turn, a, true);
        };

    /// <summary>常驻莲座和高悬法相共用同一排瓣，根部随身，瓣梢随步、出手与收力。</summary>
    internal static InkPattern Bloom(int count, float lift = 0) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = Expand(p);
            Vector2 root = p.At + Vector2.up * (lift - .08f) * s + p.X * .24f;
            Corolla(l, p, ArtTiles.BloodPetal, count + 2, root, 1.23f * s, .35f, .93f, false);
        };

    /// <summary>每瓣独立取根、尖、卷曲与落脚线。近瓣侧卧，后瓣仰起，中间给人物留出一段净空。</summary>
    private static void Corolla(InkLines l, in InkPose p, PixelImage petal, int count, Vector2 at,
        float size, float turn, float alpha, bool transient)
    {
        float t = p.Phase;
        float grow = transient ? EaseOut(t * 6) : 1;
        float pulse = Max(p.Flow.Drive, p.Flow.Rise);
        float stem = size * grow;
        l.Picture(ArtTiles.SeedPod, at + Vector2.up * (.035f * stem), .6f * stem, 0, alpha, true, .03f);
        for (int ring = 0; ring < (transient ? 3 : 2); ring++)
        {
            int n = count - 2 * ring;
            for (int i = 0; i < n; i++)
            {
                float q = turn + (i + .42f * ring) * 2 * PI / n;
                float key = Noise(p.Seed, 17 * ring + i);
                float age = t - .045f * ring - .052f * key - .036f * Cos(q - turn);
                float wave = Sin(p.Time * 3.1f - q * 2 - ring);
                float bloom = transient ? SmoothStep(0, 1, (age - .018f) * 3.8f) :
                    Mathf.Clamp01(.73f + .11f * wave + .27f * pulse - .46f * p.Flow.Gather);
                float fall = transient ? SmoothStep(0, 1, (age - .49f) * 3.6f) : 0;
                float a = alpha * (1 - fall) * (transient ? SmoothStep(0, 1, age * 13) : 1);
                if (a <= .01f) continue;
                q += .14f * bloom + .036f * wave;
                float x = Cos(q), y = Sin(q);
                float far = SmoothStep(0, 1, (y + .5f) / .9f);
                float spread = (.26f + .76f * bloom) * (1 - ring * .21f) * (.94f + .12f * key);
                float height = (.24f + .76f * far) * (1 - .68f * bloom + ring * .17f) + .033f * wave;
                Vector2 radius = new(x, .58f * y);
                var root = at + radius * (stem * (.24f + .03f * ring));
                var tip = at + (radius * spread + Vector2.up * height) * stem;
                float width = stem * (.45f - .049f * ring) * (.8f + .2f * bloom);
                if (transient)
                {
                    float loft = fall * (1 - fall);
                    root += (radius * (1.14f * fall) + Vector2.up * loft + Vector2.right * (.31f * loft * wave)) * size;
                    tip = Vector2.Lerp(tip, root + Ray(q + 4 * fall) * (.41f * size), fall);
                    width *= 1 - .84f * Sin(PI * fall);
                }
                else tip += p.Flow.Train * (.32f + .13f * x) + p.Flow.Reach * .31f;
                float foot = y * stem * (.23f + .24f * spread + .6f * fall);
                // 花心与后瓣在人物身后，近瓣立在脚边。只有真实脱落的瓣才越过根部。
                bool rear = y > -.34f || !transient && at.y > p.At.y + .62f;
                l.Between(petal, root, tip, x < 0 ? -width : width, a, foot, rear);
                if (l.Detail > .38f && ring == 1 && y > -.56f)
                {
                    float lean = .32f + .24f * bloom;
                    var bud = Vector2.Lerp(root, tip, lean) + Vector2.up * (.061f * stem);
                    l.Line(root, bud, .054f, "#ffad46", .81f * a, true);
                    l.Spot(bud, .046f * stem, "#ffed99", a, true);
                }
            }
        }
    }
}
