using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IronHammerCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class IronHammerDrawing
{
    /// <summary>从真实落击的窄槌脚往上加宽，在槌肩、两层钢箍与槌背之间留下折面。</summary>
    private static readonly (float Height, float Width, float Depth)[] GrandRings =
    [(-1f, 1f, 1f), (-.68f, 1.16f, 1.15f), (-.22f, .94f, .92f),
     (.12f, 1.06f, 1.07f), (.25f, 1.06f, 1.07f), (.77f, .99f, .98f), (1f, .71f, .78f)];

    /// <summary>连续长大直到合模，尺寸以上方画布能容下的范围为限。</summary>
    /// <param name="age">自起手以来的秒数。</param>
    internal float GrandScale(float age) => Min(12f, appearance.At(age, appearance.Seconds));

    /// <summary>从手边举起槌头，在锁定的槌脚上方翻正，再沿原碰撞入口向下沉落。</summary>
    /// <param name="age">自起手以来的秒数。</param>
    /// <param name="after">距离确认触地或受阻的秒数。负值代表尚未接触。</param>
    private (Vector3 Grip, Vector3 Head, Vector3 Axis, Vector3 Up, float Size) GrandHammerAt(float age, float after)
    {
        if (after >= 0f && blockedPoseAt >= 0f)
        {
            var stoppedPose = GrandHammerAt(blockedPoseAt, -1f);
            return (stoppedPose.Grip, blockedHead, stoppedPose.Axis, stoppedPose.Up, stoppedPose.Size);
        }

        float raise = SmoothStep(0f, 1f, InverseLerp(0f, ReleaseTime, age));
        float fall = DropProgress(age);
        float size = GrandScale(Min(age, ReleaseTime));
        float tilt = Sin(raise * PI * .5f) * (1f - fall) * .72f;
        Vector3 axis = (Vector3)forward * Cos(tilt) + Vector3.forward * Sin(tilt);
        Vector3 up = Vector3.Cross(axis, side);
        Vector3 grip = foot + (Vector3)forward * .40f + Vector3.forward * (bodyHeight * .68f);
        Vector3 head = (Vector3)Vector2.Lerp((Vector2)foot, impact, raise);
        head.z = Lerp(grip.z + raise * size * .86f, headHeight, fall);
        return (grip, head, axis, up, size);
    }

    /// <summary>分开画真实受击边界和升起的铁体，触地或受阻后由接触点散开。</summary>
    /// <param name="age">自起手以来的秒数。</param>
    /// <param name="after">距离确认接触的秒数。</param>
    private void DrawGrand(float age, float after)
    {
        if (after < 0f)
        {
            float mark = InverseLerp(0f, .23f, age);
            DrawOval(impact, halfDepth, halfWidth, Ink, .78f * mark);
            DrawOval(impact, halfDepth * .86f, halfWidth * .88f, Silver, .45f * mark);
            ground.Bar(Project(impact - side * halfWidth), Project(impact + side * halfWidth), 1.5f, Edge, mark);
        }
        else if (blockedPoseAt < 0f)
        {
            float flash = 1f - InverseLerp(.03f, .18f, after);
            DrawOval(impact, halfDepth, halfWidth, Ink, 1f - InverseLerp(.13f, .47f, after));
            DrawOval(impact, halfDepth * .84f, halfWidth * .90f, Flash, flash);
        }

        var (grip, head, axis, up, size) = GrandHammerAt(age, after);
        float dissolve = InverseLerp(.07f, .44f, after);
        float alpha = InverseLerp(.04f, .15f, age) * (1f - dissolve);
        if (alpha > 0f)
        {
            DrawShaft(grip, head, 2.1f, alpha);
            DrawGrandHead(head, axis, up, size, alpha, dissolve, after is >= 0f and < .08f);
        }
        if (after >= 0f)
            for (int index = 0; index < 7; index++) DrawChip(after * .65f, index);
    }

    /// <summary>下钢脚收在实际判定内，槌肩向两侧鼓起，槌背用厚铁箍扣住。</summary>
    /// <param name="head">真实槌脚上方的主体锚点。</param>
    /// <param name="axis">槌头向前的轴。</param>
    /// <param name="up">与槌头一起翻转的上方。</param>
    /// <param name="size">已经长出的尺寸。</param>
    /// <param name="alpha">当前可见度。</param>
    /// <param name="dissolve">触地后各段向上错开的程度。</param>
    /// <param name="flash">实际接触的一拍是否点亮钢脚。</param>
    private void DrawGrandHead(Vector3 head, Vector3 axis, Vector3 up, float size, float alpha, float dissolve, bool flash)
    {
        PixelWorldCanvas layer = InFront(head) ? front : back;
        Vector3 Vertex(int ring, int index)
        {
            var (height, width, depth) = GrandRings[ring];
            Vector2 rim = Outline[index];
            float shoulder = InverseLerp(-1f, -.22f, height);
            float rise = (height + 1f) * .5f;
            return head + axis * (rim.x * depth * Lerp(halfDepth, .37f * size, shoulder)) +
                (Vector3)side * (rim.y * width * Lerp(halfWidth, .61f * size, shoulder)) +
                up * (-headHeight + rise * (.76f * size + dissolve * 3f));
        }

        for (int ring = 0; ring < GrandRings.Length - 1; ring++)
        for (int index = 0; index < Outline.Length; index++)
        {
            int next = (index + 1) % Outline.Length;
            Vector3 a = Vertex(ring, index), b = Vertex(ring, next);
            Vector3 c = Vertex(ring + 1, next), d = Vertex(ring + 1, index);
            Vector3 normal = Vector3.Cross(b - a, d - a);
            if (Vector3.Dot(normal, View) <= 0f) continue;
            string color = ring == 0 && flash ? Flash : ring == 3 ? Silver : IronFace(normal, ring == 0 ? 0 : 2);
            Vector2 pa = Project(a), pb = Project(b), pc = Project(c), pd = Project(d);
            layer.Poly(color, alpha, pa, pb, pc, pd);
            if (ring is 2 or 4 && size >= 3f)
            {
                // 每面留下三条钢肋，远景仍能区分成排的铆接与槌肩外缘。
                for (int rib = 1; rib <= 3; rib++)
                {
                    float across = rib * .25f;
                    Vector2 lower = Vector2.Lerp(pa, pb, across), upper = Vector2.Lerp(pd, pc, across);
                    layer.Bar(Vector2.Lerp(lower, upper, .16f), Vector2.Lerp(lower, upper, .83f), 2.6f, Ink, alpha);
                    layer.Disc(Vector2.Lerp(lower, upper, .80f), 2.2f, 2.2f, Edge, alpha);
                }
            }
        }

        int cap = Vector3.Dot(up, View) >= 0f ? GrandRings.Length - 1 : 0;
        var pixels = new Vector2[Outline.Length];
        for (int index = 0; index < pixels.Length; index++) pixels[index] = Project(Vertex(cap, index));
        layer.Poly(cap == 0 && flash ? Flash : IronFace(cap == 0 ? -up : up, 1), alpha, pixels);
    }
}
