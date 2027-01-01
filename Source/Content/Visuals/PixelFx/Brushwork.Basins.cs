using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class Brushwork
{
    /// <summary>蚀影从五处弯起阴爪。大影多生一节关节和两枚短趾，落脚方向及收口位置不变。</summary>
    internal static void PouncingShade(InkLines l, in InkPose p, in Pigment c)
    {
        float r = p.Scale, swell = InverseLerp(2.4f, 8, r);
        float peel = p.Contents == 1 ? p.Phase : 0;
        float a = Window(p.Working, 0, .28f) * (1 - Window(peel, .38f, 1));
        float twist = Atan2(p.X.y, p.X.x) + .48f;
        for (int i = 0; i < 5; i++)
        {
            float curl = p.Contents > 0 ? 1 : Window(p.Phase, .018f * i, .98f);
            float claw = p.Contents > 0 ? 1 - Window(peel, .11f + .031f * i, 1) : curl;
            float angle = twist + 1.256637f * i + .11f * Sin(i * 9.3f);
            var d = Ray(angle);
            var n = Vector2.Perpendicular(d);
            var root = p.At + d * r;
            var wrist = root - d * r * (.16f + .23f * claw) + n * r * (.19f - .13f * claw);
            var tip = Vector2.Lerp(root, p.At, .32f * p.Working + .68f * claw);
            float u = Sin(PI * claw);
            float rise = (.33f + .93f * swell) * (u + .21f * p.Working);
            float width = (.134f + .23f * swell) * (.52f + .48f * p.Working);
            var bend = Vector2.up * rise;
            var ridge = wrist + bend;
            bool back = d.y > .17f;
            Arc(l, p.At, Vector2.right * r, Vector2.up * r, angle - .56f, 1.08f, width * .57f, c, a * .75f, true, true);
            Spine(l, root, tip, n * (r * .114f), 1.47f * width, c, a * .41f, true);
            l.Part(wrist.y - p.At.y);
            Spine(l, root, ridge, n * (.26f * p.Working) + bend * .21f, width * 1.29f, c, a, back, .68f);
            Gloss(l, ridge, width * 1.07f, .83f, c, a, back);
            Spine(l, ridge, tip, bend * .51f - n * .21f, width, c, a, back);
            if (swell > .08f && l.Detail > .29f)
                for (int j = -1; j <= 1; j += 2)
                {
                    var end = Vector2.Lerp(tip, wrist, .31f) + n * (width * j * 1.5f);
                    Spine(l, ridge, end, bend * .42f + n * (j * .25f), width * .57f, c, a * swell, back);
                }
            if (peel > .02f)
                l.Spot(tip + n * (Sin(i * 4.03f) * .68f * peel) + Vector2.up * Sin(PI * peel),
                    .1f + .13f * swell, c.Fleck, a * (1 - peel), true);
        }
    }

    /// <summary>绊流沿实测外缘先压低水位，再让相邻的回钩先后断开。引足的水痕另由结算提供。</summary>
    internal static void Undercurl(InkLines l, in InkPose p, in Pigment c)
    {
        float r = p.Scale, high = InverseLerp(2.8f, 8, r);
        int count = 7 + RoundToInt(6 * high);
        float step = 2 * PI / count;
        for (int i = 0; i < count; i++)
        {
            float k = .5f + .5f * Cos(5.1f * i + p.Seed);
            float t = p.Contents == 1 ? Window(p.Phase, .14f * k, 1) : 0;
            float a = Window(p.Working, 0, .38f) * (1 - Window(t, .53f, 1));
            float size = (.39f + .49f * high) * (.73f + k * .33f);
            float angle = i * step + .13f * p.Working + .16f * t;
            var d = Ray(angle);
            var n = Vector2.Perpendicular(d);
            var low = p.At + d * (r * (1 - .36f * t));
            var foot = low - d * size * (.3f + .26f * t) - n * (.46f * size);
            var curve = n * (size * .73f);
            float lift = .33f + .41f * p.Working + (.77f + high * .49f) * Sin(PI * t);
            Arc(l, p.At, Vector2.right * r, Vector2.up * r, angle - .49f * step, .93f * step, .107f, c, a * .76f, true, true);
            l.Part(foot.y - p.At.y);
            bool back = d.y > .08f;
            Wavelet(l, foot, -d, size, lift, p.Time + k, c, a, back);
            var hook = p.At + d * r * (.82f - .42f * p.Working - .22f * t);
            Torrent(l, low, hook, curve, size * .21f, p.Time + k, c, a * .77f, true);
            if (l.Detail > .41f)
                l.Spot(hook + curve * .34f + Vector2.up * (.71f * Sin(PI * t)), size * .16f, c.Fleck, a, back);
        }
    }

    /// <summary>按实际起点和停步点划水。撞岸留下短碎沫，若完全未动则不画拖痕。</summary>
    internal static void TowWake(InkLines l, in InkPose p, in Pigment c)
    {
        float a = 1 - p.Phase;
        if (p.Contents != (int)SpellEventKind.Blocked && p.Section.sqrMagnitude > .0004f)
            Torrent(l, p.At + p.Section * a, p.At, p.Y * .19f, .19f, p.Time, c, a, true);
        if (p.Contents == (int)SpellEventKind.Blocked && p.Section.sqrMagnitude > .0004f) return;
        Wavelet(l, p.At - p.X * .21f, p.X, .49f, .31f + Sin(PI * p.Phase), p.Time, c, a, true);
    }
}
