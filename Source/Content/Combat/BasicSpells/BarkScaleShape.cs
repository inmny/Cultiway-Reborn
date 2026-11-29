using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>有斜面和厚度的木鳞，轮廓同时供挡箭与绘制使用。</summary>
internal readonly struct BarkScaleShape
{
    /// <summary>板面举起的角度、半厚度和铰边的离地高度。</summary>
    internal const float StandingAngle = 66f, HalfDepth = .14f, RootHeight = .09f;

    /// <summary>沿着板面逆时针排列的边缘，横向为宽度，纵向从铰边往鳞尖。</summary>
    internal static readonly Vector2[] Rim =
    [
        new(-.88f, 0f), new(.74f, 0f), new(1.10f, .42f), new(.96f, 1.15f),
        new(.40f, 1.56f), new(-.36f, 1.45f), new(-1.07f, .83f)
    ];

    /// <summary>世界里的铰边、出手方向和沿铰边的方向。</summary>
    internal readonly Vector2 Root, Forward;
    internal readonly Vector3 Across;

    /// <summary>把固定轮廓放到本次选中的地面点。</summary>
    /// <param name="root">铰边的地图位置。</param>
    /// <param name="forward">从施术者指向铰边的方向。</param>
    internal BarkScaleShape(Vector2 root, Vector2 forward)
    {
        Root = root;
        Forward = forward;
        Across = new Vector3(-forward.y, forward.x, 0f);
    }

    /// <summary>沿铰边转动后，板面向上和向外的两个方向。</summary>
    /// <param name="angle">从贴地位置翻起的角度。</param>
    internal (Vector3 Rise, Vector3 Face) Axes(float angle)
    {
        float radians = angle * Mathf.Deg2Rad;
        float lift = Mathf.Sin(radians), reach = Mathf.Cos(radians);
        return ((Vector3)Forward * reach + Vector3.forward * lift,
            (Vector3)Forward * lift - Vector3.forward * reach);
    }

    /// <summary>将真实箭路转成板面坐标，逐边裁取进入实木的第一点。</summary>
    /// <param name="from">箭本步前态。</param>
    /// <param name="to">箭本步后态。</param>
    /// <param name="scale">这一刻木鳞的实际尺寸倍率。</param>
    /// <param name="entry">最先进入实体的路径比例。</param>
    internal bool Crosses(Vector3 from, Vector3 to, float scale, out float entry)
    {
        Vector3 start = Local(from, scale), end = Local(to, scale);
        entry = 0f;
        float exit = 1f;
        if (!Clip(HalfDepth - start.z, HalfDepth - end.z, ref entry, ref exit) ||
            !Clip(HalfDepth + start.z, HalfDepth + end.z, ref entry, ref exit)) return false;
        for (int index = 0; index < Rim.Length; index++)
        {
            Vector2 corner = Rim[index], edge = Rim[(index + 1) % Rim.Length] - corner;
            Vector2 inward = new(-edge.y, edge.x);
            if (!Clip(Vector2.Dot(inward, (Vector2)start - corner),
                      Vector2.Dot(inward, (Vector2)end - corner), ref entry, ref exit)) return false;
        }
        return true;
    }

    /// <summary>取站稳时的板内横向、板面向上距离及厚度方向位置。</summary>
    /// <param name="point">包含离地高度的世界位置。</param>
    /// <param name="scale">本次木鳞的实际尺寸倍率。</param>
    internal Vector3 Local(Vector3 point, float scale)
    {
        Vector3 offset = point - new Vector3(Root.x, Root.y, RootHeight);
        (Vector3 rise, Vector3 face) = Axes(StandingAngle);
        return new Vector3(Vector3.Dot(offset, Across), Vector3.Dot(offset, rise), Vector3.Dot(offset, face)) / scale;
    }

    /// <summary>只保留位于某面以内的路径比例。</summary>
    /// <param name="start">起点到该面的有向距离。</param>
    /// <param name="end">终点到该面的有向距离。</param>
    /// <param name="entry">剩余路径的首端。</param>
    /// <param name="exit">剩余路径的尾端。</param>
    private static bool Clip(float start, float end, ref float entry, ref float exit)
    {
        if (start < 0f && end < 0f) return false;
        if (start < 0f) entry = Mathf.Max(entry, start / (start - end));
        else if (end < 0f) exit = Mathf.Min(exit, start / (start - end));
        return entry <= exit;
    }
}
