using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>近景主形共用的脚点、离地高度和肩线。脚不跟着躯干呼吸，末端比肩背晚半拍。</summary>
    private readonly struct Figure
    {
        /// <summary>真实脚点、肩部和向后拖出的末梢。</summary>
        internal readonly Vector2 Foot, Shoulder, Lag;
        /// <summary>本场时间、身量、施力与显形强度。</summary>
        internal readonly float Time, Size, Force, Alpha;
        /// <summary>未进入高阶时只画代表动作与分件。</summary>
        internal readonly int Step;

        /// <summary>位阶改变骨架数量与高度，运动只调整当拍姿势。</summary>
        internal Figure(in InkPose p)
        {
            Foot = p.At;
            Step = p.Aspect.Step;
            Time = p.Time;
            Force = p.Phase;
            Lag = Vector2.ClampMagnitude(p.X * .48f + p.Flow.Train * .41f, .93f);
            Size = p.Scale * (.63f + .041f * Step + .00065f * p.Aspect.Growth + .13f * Force);
            Alpha = Step < 5 ? .94f : .62f + .035f * (Step - 5) + .18f * Force;
            float lift = Step < 5 ? .65f : 1.53f + .22f * (Step - 5);
            Shoulder = Foot + Vector2.up * (lift + .11f * Sin(Time * 2.2f) + .29f * Force) * Size +
                Lag * .38f + (p.Flow.Follow + p.Stroke * Force) * (.42f * Size);
        }
    }

    /// <summary>将初现、主形、实物及其调用动作按同一份归属合成。</summary>
    internal static InkPattern MantleOf(InkPattern body, PixelImage image, Regalia motion) =>
        (InkLines l, in InkPose p, in Pigment c) =>
        {
            if (!p.Aspect.RelicOnly)
            {
                body(l, p, c);
                if (p.Aspect.Step < 3) Embrace(l, p, c, motion, p.At, .76f);
            }
            Insignia(l, p, c, image, motion, false);
        };

    /// <summary>副印与主印反向环身，只绘所持的第二种信物。</summary>
    internal static InkPattern Carry(PixelImage image, Regalia movement) => (InkLines l, in InkPose p, in Pigment c) =>
        Insignia(l, p, c, image, movement, true);

    /// <summary>容纳时从手边升向冠顶，进度决定缀珠数。支柱两印各有本色和前后位置。</summary>
    private static void Insignia(InkLines l, in InkPose p, in Pigment c, PixelImage image, Regalia movement, bool companion)
    {
        var state = p.Aspect;
        float s = p.Scale, t = p.Time;
        if (!companion && state.Crowned)
        {
            for (int i = -2; i <= 2; i++)
            {
                var baseAt = p.At + new Vector2(i * .19f, 1.32f - i * i * .025f) * s;
                var tip = baseAt + new Vector2(i * .037f, .34f - Abs(i) * .066f) * s;
                l.Line(baseAt, tip, .104f * s, Pigment.Bronze.Base);
                l.Line(baseAt, tip, .045f * s, Pigment.Bronze.Core);
                l.Spot(tip, .083f * s, c.Lit);
            }
        }
        if (state.Seal == SealStage.None) return;
        float join = state.Seal >= SealStage.Bound ? 1 : state.Joined * .01f;
        float lit = p.Invoked ? p.Phase : 0;
        float angle = t * .96f + (companion ? PI : 0);
        bool paired = state.Seal == SealStage.Paired;
        float swing = paired ? (companion ? 1 : -1) * (1.54f + .27f * Sin(t * .84f)) : 0;
        float high = state.Step < 5 ? 1.85f : 3.61f + .36f * (state.Step - 5);
        var at = p.At + s * new Vector2(Lerp(1.05f, swing, join),
            Lerp(.83f, high, join) + Sin(angle * (paired ? 1 : 2)) * (paired ? .5f : .13f) + .67f * lit);
        at += p.Stroke * (s * lit * .66f);
        float size = (.61f + .46f * join + .42f * lit) * s;
        l.Part(-.18f);
        if (state.Rite >= 0 && !companion)
        {
            // 仪式只锁三件。地上的来路按真实进度逐段点亮。
            for (int i = 0; i < 3; i++)
            {
                float a = i * PI * 2 / 3 + t * .66f;
                var pos = p.At + s * new Vector2(Cos(a) * 1.53f, .09f + .49f * Sin(a));
                l.Spot(pos, .16f * s, c.Edge, 1, Sin(a) > 0);
                l.Spot(pos, .096f * s, c.Core, 1, Sin(a) > 0);
                var end = Vector2.Lerp(pos, at, state.Rite * .01f);
                l.Line(pos, end, .064f * s, c.Lit, .78f, true);
            }
        }
        if (state.Seal >= SealStage.Binding)
        {
            int n = 1 + FloorToInt(join * 8);
            for (int i = 0; i < n; i++)
            {
                float a = angle + i * 2 * PI / 9;
                var tip = at + new Vector2(Cos(a), Sin(a) * .81f) * size * (.76f + lit * .22f);
                l.Spot(tip, .095f * size, c.Mid, .85f);
                l.Spot(tip + Vector2.up * size * .024f, .048f * size, c.Core, .95f);
                if (state.Seal >= SealStage.Throne)
                    l.Line(tip, tip + (tip - at) * (.33f + .14f * Sin(a * 4 + t * 3)), .052f * size, c.Lit, .83f);
            }
        }
        l.Part(paired && Sin(angle) > 0 ? .38f : -.36f);
        l.Picture(image, at, size, .14f * Sin(angle * 2), 1);
        if (companion || lit > .01f)
            Embrace(l, p, c, movement, at, companion ? .82f + .16f * lit : lit);
    }

    /// <summary>所有形体低阶先露一件可辨认的肢节，随后分列两肩。前进带动挂点，发力时从背后探出。</summary>
    private static void Relic(InkLines l, in Figure f, in Pigment c, PixelImage chip, int sides, float slant)
    {
        float t = f.Time, s = f.Size;
        for (int i = 0; i < sides; i++)
        {
            int side = i == 0 ? 1 : -1;
            float a = t * 2.2f + i * 1.8f;
            var pos = f.Shoulder + new Vector2(side * (1 + .19f * Cos(a) + f.Force * .43f), .25f + .23f * Sin(a)) * s;
            var root = pos + f.Lag * .52f - new Vector2(side * .19f, .64f) * s;
            Taper(l, root, pos + Vector2.right * (.45f * side * s), pos, .13f * s, c, .86f, true, 4);
            l.Picture(chip, pos, side * s * (1.05f + f.Force * .27f), slant * side + .18f * Sin(a), 1);
        }
    }

    /// <summary>低阶变为双肩形，高阶展开完整巨相。所有挂点随实际人身同时进退。</summary>
    private static void MantleBase(InkLines l, in Figure f, in Pigment c)
    {
        float s = f.Size;
        l.Spot(f.Foot, (.78f + .16f * f.Step) * s, c.Edge, .29f, true, .33f);
        if (f.Step >= 5)
        {
            // 颈下厚、腹部薄。层片的中线随肩摆动，最后一层仍在原版人物背后。
            for (int j = 4; j >= 0; j--)
            {
                float u = j / 5f;
                var spine = Vector2.Lerp(f.Shoulder, f.Foot, u) + f.Lag * (.26f * Sin(PI * u));
                float w = (1.06f - u * .66f) * s;
                var axis = spine + Vector2.up * (.05f * s);
                var point = spine - Vector2.up * (.61f * s);
                for (int i = -1; i <= 1; i += 2)
                {
                    var ridge = spine + new Vector2(i * w, .29f * s);
                    l.Face(ridge, axis, point, i > 0 ? c.Edge : c.Base, f.Alpha, true);
                    l.Line(ridge, point, .106f * s, c.Mid, f.Alpha, true);
                    l.Line(ridge, Vector2.Lerp(ridge, point, .58f), .052f * s, c.Lit, f.Alpha, true);
                }
                l.Spot(spine, (.13f - .05f * u) * s, c.Fleck, .86f, true);
            }
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var hip = f.Foot + new Vector2(.82f * side, .16f) * s;
            var crest = f.Shoulder + new Vector2(.76f * side, .27f) * s;
            var waist = Vector2.Lerp(hip, crest, .52f) + f.Lag * .57f;
            Taper(l, crest, waist, hip, s * .41f, c, .66f * f.Alpha, true);
            l.Spot(hip, .17f * s, c.Lit, .73f, true, .51f);
        }
    }
}
