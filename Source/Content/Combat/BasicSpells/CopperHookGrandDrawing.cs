using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class CopperHookDrawing
{
    /// <summary>巨钩从绳端向外绕到真实钩尖，凹口留给被扣中的人物。</summary>
    private static readonly Vector2[] GrandJaw =
    [
        new(-1.18f, -.12f), new(-.62f, -.12f), new(-.30f, -.49f), new(.24f, -.62f),
        new(.64f, -.35f), new(.76f, .07f), new(.57f, .44f), new(.22f, .46f),
        new(0f, 0f), new(.36f, .16f), new(.37f, -.18f), new(.11f, -.30f),
        new(-.24f, -.21f), new(-.52f, .10f), new(-1.18f, .12f)
    ];

    /// <summary>记录钩身达到满幅时的真实位置，供固定远景验收。</summary>
    private bool grandOpened;

    /// <summary>从实际钩头伸出空心铜腹，铺开活动节索与地面的锚座、影子。</summary>
    /// <param name="point">本拍真实钩头位置，回收时随绳尾靠拢。</param>
    /// <param name="axis">翻扣后的钩柄朝向。</param>
    /// <param name="hand">侧锚的系绳点。</param>
    /// <param name="grip">钩扣的闭合程度。</param>
    /// <param name="slack">绳索从松到紧的程度。</param>
    /// <param name="returning">收回的比例。</param>
    /// <param name="opacity">当前画面的能见度。</param>
    /// <param name="time">从收腕起经过的世界秒数。</param>
    /// <param name="windup">蓄势时长。</param>
    /// <param name="released">铜钩是否已经离手。</param>
    private void DrawGrandHook(Vector3 point, Vector2 axis, Vector3 hand, float grip, float slack,
        float returning, float opacity, float time, float windup, bool released)
    {
        float growth = appearance.At(time, appearance.Seconds);
        float unfold = Mathf.SmoothStep(.24f, 1f, Mathf.InverseLerp(0f, windup + .18f, time));
        float breadth = growth * unfold * (1f - .73f * returning);
        float crest = .48f * breadth;
        Vector2 across = new(-axis.y, axis.x);
        if (axis.x < 0f) across = -across;
        Vector2 footPoint = point;
        Vector2 tail = footPoint - axis * (1.13f * breadth);
        float elevation = point.z + crest * .38f;
        float seat = Mathf.Lerp(.72f, 1.14f, unfold) * (1f - .64f * returning);
        Vector2 anchorPixel = Canvas(hand);
        ground.Disc(anchorPixel, 22f * seat, 13f * seat, "#392a26", .87f * opacity);
        ground.Disc(anchorPixel, 16f * seat, 8.5f * seat, "#945d43", opacity);
        ground.Disc(anchorPixel, 7f * seat, 4.2f * seat, "#362620", opacity);
        cord.Bar(Canvas((Vector2)hand - Vector2.up * (.11f * seat)), Canvas((Vector2)hand + Vector2.up * (.64f * seat)),
            6.5f * seat, "#6e3d30", opacity);
        cord.Bar(Canvas((Vector2)hand + Vector2.right * (.12f * seat)), Canvas((Vector2)hand + new Vector2(.12f, .64f) * seat),
            2.2f * seat, "#df9b62", opacity);
        DrawGrandChain(tail, elevation, hand, slack, breadth, opacity);
        DrawGrandJaw(footPoint, axis, across, point.z, breadth, crest, grip, opacity);

        if (!grandOpened && released && time >= appearance.Seconds && returning == 0f)
        {
            grandOpened = true;
            grandOpening?.Invoke(point, crest, breadth);
        }
    }

    /// <summary>沿钩尾到侧锚的真实连线画交叠铜节，收紧时各节转平。</summary>
    /// <param name="tail">巨钩尾部的地面投影。</param>
    /// <param name="elevation">钩柄与铜节相接的高度。</param>
    /// <param name="hand">侧锚的系绳点。</param>
    /// <param name="slack">绳索的松垂程度。</param>
    /// <param name="breadth">当前展开宽度。</param>
    /// <param name="opacity">退场时的透明度。</param>
    private void DrawGrandChain(Vector2 tail, float elevation, Vector3 hand, float slack, float breadth, float opacity)
    {
        Vector2 difference = tail - (Vector2)hand;
        if (difference.sqrMagnitude < .04f) return;
        int links = Mathf.CeilToInt(difference.magnitude / .66f);
        float rim = Mathf.Lerp(2.2f, 5f, Mathf.Clamp01((breadth - 1f) * .35f));
        Vector2 previous = Canvas((Vector2)hand + Vector2.up * hand.z);
        for (int index = 1; index <= links; index++)
        {
            float t = (float)index / links;
            Vector2 at = (Vector2)hand + difference * t;
            float arch = Mathf.Sin(t * Mathf.PI);
            float height = Mathf.Lerp(hand.z, elevation, t) + arch * (.85f - 1.27f * slack);
            Vector2 next = Canvas(at + Vector2.up * height);
            ground.Bar(Canvas(at - difference / links), Canvas(at), 2.6f, "#392a26", .51f * opacity);
            cord.Bar(previous, next, rim, "#432b24", opacity);
            Vector2 middle = Vector2.Lerp(previous, next, .53f);
            cord.Bar(Vector2.Lerp(previous, next, .10f) - Vector2.up * (rim * .30f),
                middle - Vector2.up * (rim * .30f), index % 2 == 0 ? rim * .51f : rim * .34f, "#cb8351", opacity);
            cord.Disc(middle, rim * .42f, rim * .36f, "#744834", opacity);
            previous = next;
        }
    }

    /// <summary>把有凹口的铜钩沿真实接触点展开，正面、暗侧和棱边各有独立厚度。</summary>
    /// <param name="point">实际钩头投影。</param>
    /// <param name="axis">钩口这一拍的旋转方向。</param>
    /// <param name="across">钩口的横向。</param>
    /// <param name="low">钩尖的真实接触高度。</param>
    /// <param name="breadth">地面方向的展开幅度。</param>
    /// <param name="crest">铜腹的纵向厚度。</param>
    /// <param name="grip">翻扣的程度。</param>
    /// <param name="opacity">接近收尽时的透明度。</param>
    private void DrawGrandJaw(Vector2 point, Vector2 axis, Vector2 across, float low, float breadth,
        float crest, float grip, float opacity)
    {
        for (int index = 0; index < GrandJaw.Length; index++)
        {
            Vector2 shape = GrandJaw[index];
            Vector2 horizontal = point + (axis * shape.x + across * (shape.y * (1f - .16f * grip))) * breadth;
            float tip = index == 8 ? 0f : index is 7 or 9 ? .48f : 1f;
            grandShadow[index] = Canvas(horizontal);
            grandBottom[index] = Canvas(horizontal + Vector2.up * low);
            grandTop[index] = Canvas(horizontal + Vector2.up * (low + crest * tip));
        }
        ground.Poly("#332824", .54f * opacity, grandShadow);
        metal.Poly("#5a3026", opacity, grandBottom);
        for (int index = 0; index < GrandJaw.Length; index++)
        {
            int next = (index + 1) % GrandJaw.Length;
            if (grandTop[next].x <= grandTop[index].x) continue;
            metal.Poly(index < 7 ? "#976043" : "#724332", opacity,
                grandBottom[index], grandBottom[next], grandTop[next], grandTop[index]);
        }
        metal.Poly("#ca824d", opacity, grandTop);
        for (int index = 2; index < 8; index++)
        {
            metal.Bar(grandTop[index], grandTop[index + 1], 1.55f + grip * .9f, "#f8c984", opacity);
            if (index % 2 == 0)
                metal.Disc(Vector2.Lerp(grandTop[index], grandBottom[index], .51f), 2.1f, 2.1f, "#e6a46b", opacity);
        }
    }

    /// <summary>逐拍更新巨钩轮廓，画布提交时复制各点。</summary>
    private readonly Vector2[] grandShadow = new Vector2[GrandJaw.Length],
        grandBottom = new Vector2[GrandJaw.Length], grandTop = new Vector2[GrandJaw.Length];
}
