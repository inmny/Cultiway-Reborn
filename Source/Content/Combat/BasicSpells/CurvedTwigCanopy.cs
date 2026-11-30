using System;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CurvedTwigCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>木芽经过的地方短暂撑起木冠，冠面从前方的真实触点折回地面。</summary>
internal sealed partial class CurvedTwigDrawing
{
    /// <summary>用足下的根影辨认弯路，再沿已走过的木纹绘制逐次长起的枝冠。</summary>
    /// <param name="elapsed">从起势起经过的世界秒数。</param>
    /// <param name="tip">木芽当前姿态，收势时为停止的姿态。</param>
    private void DrawCanopy(float elapsed, BudPose tip, float progress, End ending, float stoppedAt, Vector3 stopPoint,
        float settleTime, float travelTime, Func<float, BudPose> poseAt, Func<Vector2, Vector2> side)
    {
        float age = ending == End.Flying ? elapsed : stoppedAt;
        float grown = Mathf.Min(8f, appearance.At(age, appearance.Seconds));
        float fall = ending == End.Flying ? 0f : Mathf.Clamp01((elapsed - stoppedAt) / settleTime);
        float open = Mathf.SmoothStep(.14f, 1f, Mathf.Clamp01(age / (ReleaseAt + travelTime * .42f)));
        float span = (.45f + grown * 1.02f) * open;
        float height = (.75f + grown * 1.38f) * open;
        float alpha = 1f - fall * fall;
        Vector3 point = ending == End.Flying ? tip.Center : stopPoint;
        Vector2 ground = Pixel(new Vector3(point.x, point.y, 0f));
        shadeLayer.Disc(ground, (.45f + span * .7f) * Density, (.2f + span * .3f) * Density, Bark, .28f * alpha);

        const int ribs = 9;
        for (int index = 0; index < ribs; index++)
        {
            float fraction = (index + .5f) / ribs;
            BudPose node = poseAt(progress * fraction);
            float localFall = Mathf.Clamp01(fall * 1.6f - (1f - fraction) * .6f);
            float arch = Mathf.Lerp(.26f, 1f, Mathf.Sin(fraction * Mathf.PI));
            float ribWidth = span * arch * Mathf.Lerp(1f, .62f, localFall);
            float ribHeight = height * arch * (1f - localFall * localFall);
            float opacity = alpha * Mathf.Lerp(.82f, .98f, fraction);
            Vector3 root = node.Center;
            root.z = 0f;
            Vector2 across = side(node.Direction);
            Vector2 ink = Pixel(root);
            float fan = Mathf.Lerp(-.85f, .6f, fraction);
            Vector2 far = (across + node.Direction * fan).normalized;
            Vector2 near = (-across + node.Direction * fan).normalized;
            Vector2 start = Pixel(root + (Vector3)(near * ribWidth));
            Vector2 end = Pixel(root + (Vector3)(far * ribWidth));
            Vector2 fore = Pixel(root + (Vector3)(node.Direction * ribWidth * .96f));
            Vector2 heel = Pixel(root - (Vector3)(node.Direction * ribWidth * .42f));
            shadeLayer.Poly(Bark, opacity * .53f, start, fore, end, heel);
            shadeLayer.Poly(Wet, opacity * .35f, start, fore, ink, heel);

            // 左右各有一根翻起的枝条，叶脉随枝条倒下，触点处最先折回。
            DrawCanopyLimb(root, node.Direction, near, ribWidth * .82f, ribHeight * .57f, opacity);
            DrawCanopyLimb(root, node.Direction, far, ribWidth, ribHeight, opacity);
        }
    }

    /// <summary>画出贴地暗根、抬起的木面和顺着枝梢翻开的两片长叶。</summary>
    /// <param name="root">真实弯路在地面上的一点。</param>
    /// <param name="heading">此处的弯路方向。</param>
    /// <param name="across">这根枝条向外翻开的方向。</param>
    /// <param name="span">枝条在地面方向上撑开的距离。</param>
    /// <param name="height">枝梢的离地高度。</param>
    /// <param name="opacity">折回地面时剩下的可见程度。</param>
    private void DrawCanopyLimb(Vector3 root, Vector2 heading, Vector2 across, float span, float height, float opacity)
    {
        Vector2 heel = At(0f, -.16f, 0f), shoulder = At(.34f, -.12f, .52f), crook = At(.68f, .09f, .86f);
        Vector2 tip = At(1f, .45f, 1f);
        Vector2 innerHeel = At(.13f, .22f, .05f), innerShoulder = At(.52f, .31f, .42f);
        Vector2 innerCrook = At(.82f, .29f, .76f);
        bodyLayer.Poly(Bark, opacity, heel, shoulder, crook, tip, innerCrook, innerShoulder, innerHeel);
        bodyLayer.Poly(Sapwood, opacity, At(.09f, -.03f, .08f), shoulder, crook, tip,
            At(.73f, .24f, .8f), At(.44f, .18f, .45f));
        bodyLayer.Poly(Core, opacity, At(.28f, -.06f, .38f), At(.67f, .11f, .82f), tip,
            At(.62f, .22f, .69f));

        Vector2 lowerLeaf = At(.87f, -.7f, .63f), upperLeaf = At(1.08f, .97f, 1.05f);
        bodyLayer.Poly(Leaf, opacity, shoulder, At(.43f, -.54f, .57f), At(.67f, -.81f, .56f),
            lowerLeaf, At(.92f, -.48f, .79f), crook);
        bodyLayer.Poly(Vein, opacity, shoulder, lowerLeaf, At(.64f, -.34f, .58f));
        bodyLayer.Poly(Leaf, opacity, crook, At(.70f, .62f, .78f), At(.89f, 1.02f, .89f),
            upperLeaf, At(1.15f, .59f, 1.03f), tip);
        bodyLayer.Poly(PaleLeaf, opacity, crook, upperLeaf, At(.94f, .45f, .96f));
        bodyLayer.Poly(Cut, opacity * .8f, At(.64f, .08f, .82f), At(.85f, .30f, .94f),
            At(.78f, .24f, .88f));

        // 从枝弯再探出一片向前压低的长叶，和高叶之间保留透地空隙。
        Vector2 leafRoot = At(.39f, .19f, .46f), leafTip = At(.13f, 1.85f, .39f);
        Vector2 leafSpine = At(.34f, 1.12f, .51f);
        bodyLayer.Poly(Bark, opacity, leafRoot, At(.65f, .68f, .66f),
            At(.54f, 1.35f, .62f), leafTip, At(.04f, 1.18f, .34f), At(.15f, .59f, .36f));
        bodyLayer.Poly(Leaf, opacity, leafRoot, At(.59f, .7f, .63f),
            At(.5f, 1.34f, .59f), leafTip, leafSpine);
        bodyLayer.Poly(Vein, opacity, leafRoot, leafSpine, leafTip, At(.26f, 1.09f, .48f));

        Vector2 At(float side, float along, float lift) =>
            Pixel(root + (Vector3)(across * (side * span) + heading * (along * span)) + Vector3.forward * (lift * height));
    }
}
