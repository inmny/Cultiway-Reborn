using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class WaterOrbDrawing
{
    /// <summary>普通水团保持一倍，巨相按本阵位自己的时钟长成。</summary>
    /// <param name="elapsed">自本阵位起手算起的世界秒数。</param>
    private float VisualAt(float elapsed) => appearance.Target > 1f
        ? appearance.At(elapsed, appearance.Seconds) : 1f;

    /// <summary>从圆心向外展开蓝色短弧，标出这一发实际能溅到的地方。</summary>
    /// <param name="gather">聚水进度。</param>
    /// <param name="flight">飞行进度。</param>
    private void DrawGrandWarning(float gather, float flight)
    {
        const int marks = 12;
        float phase = PixelMotion.Noise(seed, 141) * .36f;
        float reach = radius * Density;
        float inner = Lerp(.52f, .81f, SmoothStep(0f, 1f, gather));
        float opacity = Lerp(.39f, .9f, gather);
        for (int mark = 0; mark < marks; mark++)
        {
            float angle = phase + mark * (2f * PI / marks);
            Vector2 left = new(Cos(angle), Sin(angle));
            Vector2 right = new(Cos(angle + .35f), Sin(angle + .35f));
            ground.Poly(Ink, opacity, groundCentre + left * reach * inner, groundCentre + left * reach * .97f,
                groundCentre + right * reach * .97f, groundCentre + right * reach * inner);
            ground.Bar(groundCentre + left * reach * .91f, groundCentre + right * reach * .91f,
                1.1f + .55f * flight, Pale, opacity);
        }
    }

    /// <summary>在巨相水团内画向后流动的弧形水脊，让宽阔水面仍看得出流向。</summary>
    /// <param name="width">水团半宽，单位为像素。</param>
    /// <param name="length">水团半长，单位为像素。</param>
    /// <param name="tail">水团指向尾部的世界方向。</param>
    /// <param name="flow">水脊的滚动相位。</param>
    private void DrawGrandBody(float width, float length, Vector2 tail, float flow)
    {
        Vector2 axis = new(tail.x, -tail.y);
        Vector2 side = new(-axis.y, axis.x);
        for (int ridge = 0; ridge < 3; ridge++)
        {
            float along = Repeat(.075f * flow + ridge / 3f, 1f);
            float strength = Sin(PI * along);
            Vector2 middle = airCentre + axis * (length * Lerp(-.49f, .55f, along));
            Vector2 wing = side * (width * Lerp(.47f, .67f, strength));
            Vector2 back = axis * (length * .15f);
            Vector2 lip = axis * (length * .12f * strength);
            air.Poly(Ink, .62f * strength, middle - wing, middle + lip, middle + wing,
                middle + wing * .72f + back, middle + lip + back * .48f, middle - wing * .72f + back);
            air.Poly(Pale, .83f * strength, middle - wing * .92f, middle + lip, middle + wing * .79f,
                middle + wing * .41f + back * .43f, middle + lip + back * .34f, middle - wing * .64f);
        }
    }

    /// <summary>每个实触先向两侧托起宽厚浪冠，浪头沿岸滚下，后面留下一层低矮的回水。</summary>
    /// <param name="age">真实触地后经过的世界秒数。</param>
    /// <param name="forward">来向在像素画布上的方向。</param>
    /// <param name="giant">当前水冠的外观倍率。</param>
    /// <returns>本帧实际画出的最高浪头，单位为地块。</returns>
    private float DrawCrowns(float age, Vector2 forward, float giant)
    {
        Vector2 side = new(-forward.y, forward.x);
        float footprint = radius * Density;
        float highest = 0f;
        for (int crest = 0; crest < 2; crest++)
        {
            float life = InverseLerp(.012f + .078f * crest, .355f + .064f * crest, age);
            if (life <= 0f || life >= 1f) continue;

            float spread = PixelMotion.EaseOut(life);
            float span = footprint * Lerp(.23f, .97f, spread);
            float reach = footprint * Lerp(.09f, crest == 0 ? .94f : .71f, spread);
            float lift = (20f + 18f * (giant - 1f)) * Pow(Max(0f, Sin(PI * life)), .53f) * (crest == 0 ? 1f : .33f);
            float roll = SmoothStep(0f, 1f, InverseLerp(.24f, .78f, life));
            float opacity = SmoothStep(0f, 1f, InverseLerp(0f, .17f, life)) *
                (1f - SmoothStep(0f, 1f, InverseLerp(.64f, 1f, life)));

            const int segments = 10;
            for (int segment = 0; segment < segments; segment++)
            {
                float from = segment / (float)segments;
                float to = (segment + 1f) / segments;
                Vector2 foot = CrownFoot(forward, side, reach, span, from);
                Vector2 nextFoot = CrownFoot(forward, side, reach, span, to);
                if (!allows(landing + new Vector2(foot.x, -foot.y) / Density) ||
                    !allows(landing + new Vector2(nextFoot.x, -nextFoot.y) / Density)) continue;

                float leftHeight = CrownLift(lift, from);
                float rightHeight = CrownLift(lift, to);
                Vector2 leftLip = foot + forward * (leftHeight * Lerp(-.25f, .37f, roll)) - Vector2.up * leftHeight;
                Vector2 rightLip = nextFoot + forward * (rightHeight * Lerp(-.25f, .37f, roll)) - Vector2.up * rightHeight;
                Vector2 leftFold = Vector2.Lerp(foot, leftLip, .56f) - forward * (leftHeight * .12f);
                Vector2 rightFold = Vector2.Lerp(nextFoot, rightLip, .56f) - forward * (rightHeight * .12f);
                DrawCrownSegment(foot, nextFoot, leftLip, rightLip, leftFold, rightFold,
                    opacity * (crest == 0 ? 1f : .62f));
                highest = Max(highest, Max(leftHeight, rightHeight));
            }
        }
        return highest / Density;
    }

    /// <summary>从触点左右展宽并同时向岸推，浪脚始终落在实际溅水半径里。</summary>
    /// <param name="forward">向岸的方向。</param>
    /// <param name="side">沿岸的方向。</param>
    /// <param name="reach">本帧向岸推进的像素距离。</param>
    /// <param name="span">本帧沿岸的像素半宽。</param>
    /// <param name="along">沿水冠从左至右的位置。</param>
    private static Vector2 CrownFoot(Vector2 forward, Vector2 side, float reach, float span, float along)
    {
        float across = 2f * along - 1f;
        return side * (span * across) + forward * (reach * Sqrt(Max(0f, 1f - across * across)));
    }

    /// <summary>浪头中间保持宽阔，只在两侧落低，并在卷边上留起伏。</summary>
    /// <param name="lift">本帧最大浪高，单位为像素。</param>
    /// <param name="along">沿水冠从左至右的位置。</param>
    private float CrownLift(float lift, float along) =>
        lift * Pow(Max(0f, Sin(PI * along)), .43f) * (.91f + .09f * Cos(17f * along + seed));

    /// <summary>分别画贴地深水、立起的水身和翻过去的亮水边。</summary>
    /// <param name="foot">左侧浪脚。</param>
    /// <param name="nextFoot">右侧浪脚。</param>
    /// <param name="leftLip">左侧的卷边顶端。</param>
    /// <param name="rightLip">右侧的卷边顶端。</param>
    /// <param name="leftFold">左侧水身与卷边的分界。</param>
    /// <param name="rightFold">右侧水身与卷边的分界。</param>
    /// <param name="opacity">当前浪头的可见程度。</param>
    private void DrawCrownSegment(Vector2 foot, Vector2 nextFoot, Vector2 leftLip, Vector2 rightLip,
        Vector2 leftFold, Vector2 rightFold, float opacity)
    {
        ground.Poly(Ink, .94f * opacity, groundCentre + foot, groundCentre + nextFoot,
            groundCentre + nextFoot * .36f, groundCentre + foot * .36f);
        ground.Poly(Blue, .93f * opacity, groundCentre + foot * .9f, groundCentre + nextFoot * .9f,
            groundCentre + nextFoot * .48f, groundCentre + foot * .48f);
        ground.Bar(groundCentre + foot * .93f, groundCentre + nextFoot * .93f, 1.7f, Pale, opacity);
        air.Poly(Ink, .93f * opacity, airCentre + foot, airCentre + nextFoot,
            airCentre + rightFold, airCentre + leftFold);
        air.Poly(Blue, .94f * opacity, airCentre + Vector2.Lerp(foot, leftFold, .27f),
            airCentre + Vector2.Lerp(nextFoot, rightFold, .27f), airCentre + rightLip, airCentre + leftLip);
        air.Poly(Pale, .90f * opacity, airCentre + leftFold, airCentre + rightFold,
            airCentre + rightLip, airCentre + leftLip);
        air.Bar(airCentre + leftLip, airCentre + rightLip, 1.2f, Glint, opacity);
    }
}
