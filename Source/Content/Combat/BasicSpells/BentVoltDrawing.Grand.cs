using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class BentVoltDrawing
{
    /// <summary>高处折面收完后，贴地电痕再退一拍。</summary>
    internal const float GrandFade = 1.02f;

    /// <summary>短齿沿预告路线依次张开。中心细线标记真路线，外侧暗面交代巨相将翻起的方向。</summary>
    /// <param name="path">与实际放电共用的折线。</param>
    /// <param name="limit">挡面裁切后可见的长度。</param>
    /// <param name="progress">还在蓄势的进度。</param>
    private void DrawGrandPreview(BentVoltPath path, float limit, float progress)
    {
        float breadth = 2f + 8f * Mathf.Min(appearance.Target - 1f, 5f) * progress;
        Ribbon(ground, path, 0f, limit, 4.7f, Deep, .94f);
        for (float mark = .24f; mark < limit; mark += .33f)
        {
            float opening = Mathf.InverseLerp(mark / limit * .62f, mark / limit * .62f + .34f, progress);
            if (opening <= 0f) continue;
            Vector2 foot = OnGround(path.At(mark));
            Vector2 axis = ToScreen(path.DirectionAt(mark));
            Vector2 across = new(-axis.y, axis.x);
            Vector2 edge = across * breadth * opening;
            ground.Poly(Deep, .92f, foot - axis * 5f, foot + edge, foot + axis * 5f, foot - edge * .76f);
            ground.Poly(Blue, .90f, foot - axis * 3f, foot + edge * .90f, foot + axis * 3f, foot - edge * .48f);
            ground.Bar(foot - edge * .48f, foot + edge * .88f, 2.25f, Ice, .86f);
        }
    }

    /// <summary>每段实际经过后逐段翻成有亮侧和暗侧的折脊，远处的空路保持空白。</summary>
    /// <param name="path">真雷头经过的折线。</param>
    /// <param name="distance">真雷头已到达的位置。</param>
    /// <param name="flightAge">实际放电经过的时间。</param>
    /// <param name="settle">停住后经过的时间，行进时为零。</param>
    private void DrawGrandWake(BentVoltPath path, float distance, float flightAge, float settle)
    {
        float grown = Mathf.Min(appearance.At(flightAge, appearance.Seconds), 6f) - 1f;
        for (int leg = 0; leg < BentVoltPath.LegCount; leg++)
        {
            float start = path.Marks[leg], end = Mathf.Min(distance, path.Marks[leg + 1]);
            if (end <= start) break;
            Vector3 first = path.At(start), tip = path.At(end);
            Vector2 axis = ToScreen((Vector2)(tip - first)).normalized;
            Vector2 across = new Vector2(-axis.y, axis.x) * (leg % 2 == 0 ? 1f : -1f);
            float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .62f, end - start));
            float near = Mathf.InverseLerp(path.Length, 0f, distance - end);
            float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.21f + .06f * leg, .67f + .06f * leg, settle));
            float groundLight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.30f, GrandFade, settle));
            float width = (4f + 13.5f * grown) * open;
            float height = (8f + 25f * grown) * open * Mathf.Lerp(.67f, 1f, near);
            DrawGrandLeg(first, tip, axis, across, width, height, fold, groundLight);
        }
    }

    /// <summary>沿真路径画出底座，再让高处的电折面露出侧边、亮筋和断开的尾尖。</summary>
    /// <param name="first">该段实际起点。</param>
    /// <param name="tip">该段实际走到的位置。</param>
    /// <param name="axis">前进方向的画布坐标。</param>
    /// <param name="across">这一段翻向的侧面。</param>
    /// <param name="width">贴地折面的宽度。</param>
    /// <param name="height">高处电脊的高度。</param>
    /// <param name="fold">电体已经落下的比例。</param>
    /// <param name="groundLight">贴地电痕剩余的亮度。</param>
    private void DrawGrandLeg(Vector3 first, Vector3 tip, Vector2 axis, Vector2 across, float width, float height,
        float fold, float groundLight)
    {
        Vector2 foot = OnGround(first), floorTip = OnGround(tip);
        Vector2 wide = across * width * Mathf.Lerp(.52f, 1f, groundLight);
        Vector2 split = Vector2.Lerp(foot, floorTip, .47f);
        ground.Poly(Deep, groundLight * .86f, foot, split + wide, floorTip, split - wide * .78f);
        ground.Poly(Blue, groundLight * .72f, foot, split + wide * .82f, floorTip, split - wide * .39f);
        ground.Bar(split + wide * .76f, floorTip, 2.2f, Ice, groundLight * .84f);
        ground.Bar(split - wide * .66f, floorTip, 1.6f, Ice, groundLight * .65f);

        if (fold >= 1f) return;
        float alpha = 1f - fold;
        height *= Mathf.Lerp(1f, .16f, fold);
        Vector2 low = OnAir(first), end = OnAir(tip);
        Vector2 middle = Vector2.Lerp(low, end, .52f);
        // 电体向屏幕两侧分开，脚下的电痕仍按地图方向画。
        float direction = across.x < 0f ? -1f : 1f;
        Vector2 spread = new Vector2(direction, across.y * .22f) * width;
        DrawRaisedSide(low, end, middle, axis, -spread * 1.49f, height * .58f, alpha * .96f);
        DrawRaisedSide(low, end, middle, axis, spread * 1.66f, height, alpha);
    }

    /// <summary>同一折口的两翼分别立起，由带缺口的实色电面搭回真实雷头。</summary>
    /// <param name="start">真路径的段脚。</param>
    /// <param name="tip">真路径本段走到的位置。</param>
    /// <param name="middle">两翼分开的段中位置。</param>
    /// <param name="axis">雷头来向。</param>
    /// <param name="wing">这侧翼展。</param>
    /// <param name="height">这侧翻起的高度。</param>
    /// <param name="alpha">这侧剩余亮度。</param>
    private void DrawRaisedSide(Vector2 start, Vector2 tip, Vector2 middle, Vector2 axis, Vector2 wing, float height, float alpha)
    {
        Vector2 lift = Vector2.down * height;
        Vector2 crest = middle + wing * .88f + lift;
        Vector2 tooth = middle + wing * .43f + lift * .73f;
        Vector2 shoulder = middle + wing * .21f + lift * .48f + axis * 6f;
        Vector2 lip = middle + wing * 1.07f + lift * .42f;
        Vector2 root = middle + wing * .78f + lift * .08f;
        // 分开填充各块折面，避免交叠轮廓在远处只剩几条亮线。
        air.Poly(Deep, alpha, start, crest, root);
        air.Poly(Deep, alpha, crest, lip, root);
        air.Poly(Deep, alpha, crest, root, tip);
        air.Poly(Blue, alpha, Vector2.Lerp(start, crest, .25f), crest, Vector2.Lerp(start, root, .63f));
        air.Poly(Blue, alpha, root, lip, Vector2.Lerp(root, tip, .68f));
        air.Poly(Blue, alpha, crest, lip, tip);
        air.Poly(Ice, alpha, crest, tooth, tip);
        air.Poly(Ice, alpha, crest, lip, Vector2.Lerp(lip, root, .49f));
        air.Bar(tooth, shoulder, 2.8f, White, alpha);
        air.Bar(shoulder, tip, 2.2f, Ice, alpha);
        Vector2 fork = crest + wing * .21f - axis * 6f;
        air.Bar(crest, fork, 2f, Ice, alpha);
        air.Bar(fork, fork - axis * 7f - lift * .25f, 1.3f, Blue, alpha);
    }

    /// <summary>用停点挂住向后劈开的岔口，空收较轻，挡面与人物有更清楚的接触亮脊。</summary>
    /// <param name="point">真实停点。</param>
    /// <param name="direction">停住前的实际方向。</param>
    /// <param name="age">停下后经过的时间。</param>
    /// <param name="ending">具体停下的原因。</param>
    private void DrawGrandStop(Vector3 point, Vector2 direction, float age, BentVoltCast.Ending ending)
    {
        float alpha = 1f - Mathf.SmoothStep(0f, 1f, age / .35f);
        if (alpha <= 0f) return;
        float size = Mathf.Min(appearance.Target, 6f) * alpha *
            (ending == BentVoltCast.Ending.Empty ? .52f : 1f);
        Vector2 contact = OnAir(point), axis = ToScreen(direction);
        Vector2 across = new(-axis.y, axis.x);
        Vector2 main = contact - axis * (2.8f * size) - Vector2.up * (6f * size);
        Vector2 branch = contact - axis * (4.1f * size) + across * (2.3f * size) - Vector2.up * (2.5f * size);
        air.Poly(Deep, alpha, contact, main, main - axis * 2f - Vector2.up * 4f);
        air.Poly(Blue, alpha, contact, branch, main - across * size);
        air.Bar(contact, main, 2.3f * alpha, Ice, alpha);
        air.Bar(contact, Vector2.Lerp(contact, main, .55f), 1.15f, White, alpha);
    }
}
