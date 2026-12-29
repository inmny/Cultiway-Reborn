using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>从身体两侧向外量距离。关节、衣袖和翅膀都使用身体所在场景的投影。</summary>
    private readonly struct Joint(Vector2 root, float side, float scale)
    {
        internal Vector2 Point(float across, float height) => root + new Vector2(side * across, height) * scale;
    }

    /// <summary>慢提快落，行功时再扬起、下压、回弹。由肩到翼尖依次错开。</summary>
    private static float Stroke(in InkPose p, float speed, float lag)
    {
        float angle = (p.Time - lag) * speed;
        float idle = Sin(angle + .31f * Sin(angle));
        var reach = Vector2.Lerp(p.Flow.Reach, p.Flow.Follow, lag * 4);
        float travel = Saturate(p.Flow.Train.magnitude);
        return (.46f + .36f * travel) * idle + .94f * p.Flow.Gather - .93f * reach.magnitude
            + .46f * p.Flow.Rise - .53f * p.Flow.Recoil + Pulse(p.ActionAge, lag, .39f, .33f)
            - .91f * Pulse(p.ActionAge, lag + .41f, .32f, .58f);
    }

    /// <summary>羽片与膜翅共用肩、腕和弯曲切面。翅眼附在翅面上，随开合收窄。</summary>
    private static InkPattern FanWings(int count, float lift, float reach, bool eyes) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = p.Scale;
            float speed = eyes ? 5.3f : 3.15f;
            float shoulder = Stroke(p, speed, 0);
            float wrist = Stroke(p, speed, .086f);
            for (int side = -1; side <= 1; side += 2)
            {
                // 转身时迎风一侧收紧，另一侧张开。长羽朝来路拖后。
                var pull = p.Flow.Train;
                float bank = side * (pull.x * .17f + .16f * p.Flow.Reach.x);
                var bone = new Joint(p.At, side, s);
                var root = bone.Point(.22f, lift);
                var hinge = bone.Point(.76f + .15f * wrist, lift + .41f + .32f * shoulder);
                var joint = bone.Point(1.19f + .12f * wrist, lift + .64f + .51f * wrist) + p.X * .31f;
                l.Face(root, hinge, joint, ink.Base, 1, true);
                for (int i = count - 1; i >= 0; i--)
                {
                    float u = i / (float)(count - 1);
                    float wave = Stroke(p, speed, .16f + .13f * u);
                    float fold = Max(.69f, 1 - .17f * Abs(wave) + .085f * wrist + bank);
                    float length = reach * (1 - .38f * u) * fold;
                    float height = lift + 1.43f - 1.92f * u + wave * (1.08f - .51f * u);
                    // 迎风侧的翼尖不能翻到腕内，倾斜时保留从长羽到短羽的间距。
                    float span = Max(1.69f - .56f * u, .48f + length + side * pull.x * .51f);
                    var tip = bone.Point(span, height + bank * .89f + pull.y * .51f);
                    var start = Vector2.Lerp(root, joint, .57f * (1 - u));
                    var arc = Vector2.Lerp(hinge, tip, .34f) + Vector2.down * (.41f * u + .21f * wave) * s;
                    float width = (eyes ? .46f : .18f) * s * fold;
                    Leaf(l, start, arc - start, tip - start, width, ink, 1, true, -side);
                    if (eyes && i != 1)
                    {
                        var eye = .16f * start + .48f * arc + .36f * tip;
                        l.Spot(eye, .68f * width, ink.Edge, 1, true);
                        l.Spot(eye, .45f * width, ink.Fleck, 1, true);
                        l.Spot(eye, .22f * width, ink.Core, 1, true, 1.6f);
                    }
                }
                l.Line(root, hinge, .21f * s, ink.Base, 1, true);
                l.Line(root, hinge, .102f * s, ink.Lit, 1, true);
                l.Line(hinge, joint, .12f * s, ink.Core, 1, true);
            }
        };

    /// <summary>宽袖合掌捧光，重甲提拳下砸。肩、肘、腕和飘带按同一节拍依次响应。</summary>
    private static InkPattern Arms(float lift, float width, float reach, bool armor) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = p.Scale * (1 + .11f * p.Phase);
            var center = p.At + p.X * .36f + Vector2.up * (s * (lift + .073f * Sin(p.Time * 2.7f)));
            float gather = Max(Pulse(p.ActionAge, .07f, .53f, .92f), Max(p.Flow.Gather, .82f * p.Flow.Rise));
            float drop = Pulse(p.ActionAge, .59f, .22f, .54f);
            float sway = Sin(p.Time * 2.7f - .8f);
            for (int side = -1; side <= 1; side += 2)
            {
                var bone = new Joint(center, side, s);
                var shoulder = bone.Point(.84f, 0);
                var elbow = bone.Point(1.32f + .21f * gather, -.46f + .6f * gather - .38f * drop);
                float x = reach + (armor ? .41f * gather + .25f * drop : -.68f * gather);
                float y = armor ? .14f * sway + .82f * gather - 1.34f * drop
                    : .1f * sway - .27f + .39f * gather - .14f * drop;
                float lead = Max(0, side * p.Flow.Reach.x);
                float guard = Max(0, -side * p.Flow.Reach.x);
                var wrist = bone.Point(x + .91f * lead - .51f * guard, y + .49f * guard
                    + .42f * p.Flow.Ready + p.Flow.Reach.y - .73f * lead);
                elbow += p.Flow.Follow * .48f + Vector2.down * (.41f * p.Flow.Recoil);
                var tail = elbow + new Vector2(side * (.32f + .22f * sway), -.79f + .28f * sway) * s + p.Flow.Train * .71f;
                if (!armor)
                    Taper(l, elbow, tail + new Vector2(-side * .68f, .23f) * s, tail, width * s, ink, .88f, true);
                l.Line(shoulder, elbow, width * s, ink.Base, .97f, true);
                l.Line(elbow, wrist, (width + .12f) * s, ink.Edge, .89f, true);
                l.Line(elbow, wrist, width * s, ink.Mid, 1, true);
                l.Line(elbow, wrist, .12f * s, ink.Lit, 1, true);
                var cuff = Vector2.Lerp(wrist, elbow, .28f);
                var rim = Vector2.Perpendicular(wrist - elbow).normalized * (width * s * .6f);
                l.Line(cuff + rim, cuff - rim, .12f * s, ink.Core, 1, true);
                if (armor)
                {
                    // 拳甲沿腕部朝向逐节叠起，留出指节间的暗槽。
                    var axis = (wrist - elbow).normalized;
                    var across = Vector2.Perpendicular(axis);
                    l.Line(wrist - rim, wrist + rim, .58f * s, ink.Edge, 1, true);
                    for (int j = -1; j <= 1; j++)
                    {
                        var knuckle = wrist + across * (.22f * j * s);
                        l.Line(knuckle - axis * .18f * s, knuckle + axis * .16f * s, .196f * s, ink.Mid, 1, true);
                        l.Spot(knuckle + axis * .11f * s, .083f * s, ink.Core, 1, true);
                    }
                }
                else
                {
                    l.Spot(wrist, width * .52f * s, ink.Base, 1, true);
                    l.Spot(wrist, width * .34f * s, ink.Core, 1, true);
                    var pearl = wrist + Vector2.up * (.32f + .07f * sway) * s
                        - Vector2.right * (side * .26f * gather * s);
                    l.Spot(pearl, (.18f + .12f * gather) * s, ink.Lit, .61f, true);
                    l.Spot(pearl, .13f * s, ink.Core, 1, true);
                }
            }
        };
}
