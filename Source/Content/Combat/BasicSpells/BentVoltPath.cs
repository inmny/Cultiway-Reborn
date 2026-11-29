using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一条始终往点选方向推进、偏向一侧后折回终点的固定线路。</summary>
internal sealed class BentVoltPath
{
    /// <summary>三次改向将整条线分成四段。</summary>
    internal const int LegCount = 4;

    /// <summary>同高的折点和从起点量出的累计距离，预告、扫掠与尾光都从这里取样。</summary>
    internal readonly Vector3[] Knots = new Vector3[LegCount + 1];
    internal readonly float[] Marks = new float[LegCount + 1];

    /// <summary>从身前挂点到点选末端的实际路程。</summary>
    internal float Length => Marks[LegCount];

    /// <summary>用同一侧的三处折点塑出开头上挑、中段伸出和末段回折。</summary>
    /// <param name="origin">施术者身前的高度基准。</param>
    /// <param name="forward">从施术者到点选的方向。</param>
    /// <param name="reach">点选距离。</param>
    internal void Set(Vector3 origin, Vector2 forward, float reach)
    {
        Vector3 axis = (Vector3)forward * reach;
        Vector3 side = new Vector3(-axis.y, axis.x, 0f);
        Knots[0] = origin + (Vector3)forward * Mathf.Min(.24f, reach * .17f) + side * .026f;
        Knots[1] = origin + axis * .25f + side * .24f;
        Knots[2] = origin + axis * .51f + side * .33f;
        Knots[3] = origin + axis * .72f + side * .13f;
        Knots[4] = origin + axis;
        for (int leg = 0; leg < LegCount; leg++)
            Marks[leg + 1] = Marks[leg] + Vector3.Distance(Knots[leg], Knots[leg + 1]);
    }

    /// <summary>读取整条路上一个距离对应的真实位置。</summary>
    /// <param name="distance">沿折线从起点量出的距离。</param>
    internal Vector3 At(float distance)
    {
        int leg = LegAt(distance);
        return Vector3.Lerp(Knots[leg], Knots[leg + 1], Mathf.InverseLerp(Marks[leg], Marks[leg + 1], distance));
    }

    /// <summary>折点处取下一段来向，末端保留最后一段的来向。</summary>
    /// <param name="distance">沿折线从起点量出的距离。</param>
    internal Vector2 DirectionAt(float distance)
    {
        int leg = LegAt(distance);
        return ((Vector2)(Knots[leg + 1] - Knots[leg])).normalized;
    }

    /// <summary>找出包含当前距离的折线段。</summary>
    /// <param name="distance">沿折线从起点量出的距离。</param>
    private int LegAt(float distance)
    {
        int leg = 0;
        while (leg < LegCount - 1 && distance >= Marks[leg + 1]) leg++;
        return leg;
    }
}
