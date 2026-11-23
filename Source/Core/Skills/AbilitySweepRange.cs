using System;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>用两端的保守包围范围找可能同时相交的时间段，实际接触仍由形状求交决定。</summary>
internal readonly struct AbilitySweepRange
{
    private readonly Vector3 beforeMin, beforeMax, afterMin, afterMax;
    private readonly bool valid;

    internal AbilitySweepRange(Vector3 beforeMin, Vector3 beforeMax, Vector3 afterMin, Vector3 afterMax,
        float deviation, float speed)
    {
        // 弧偏差包住转弯。按实际坐标留出插值和顶点换算的浮点余量。
        Vector3 coordinates = Vector3.Max(Vector3.Max(beforeMax, afterMax), -Vector3.Min(beforeMin, afterMin));
        float scale = Mathf.Max(1f, Mathf.Max(coordinates.x, Mathf.Max(coordinates.y, coordinates.z)));
        if (!float.IsNaN(speed)) scale = Mathf.Max(scale, speed);
        Vector3 margin = Vector3.one * (deviation + .00002f + .000004f * scale);
        this.beforeMin = beforeMin - margin;
        this.beforeMax = beforeMax + margin;
        this.afterMin = afterMin - margin;
        this.afterMax = afterMax + margin;
        valid = true;
    }

    /// <summary>从普通胶囊或箱体的真实端点建立前后范围。</summary>
    internal static AbilitySweepRange FromAxes(in AbilityCapsule from, in AbilityCapsule to,
        float deviation = 0f, float speed = float.NaN)
    {
        Vector3 startRadius = Vector3.one * from.Radius + from.HalfExtents,
            endRadius = Vector3.one * to.Radius + to.HalfExtents;
        return new AbilitySweepRange(Vector3.Min(from.A, from.B) - startRadius, Vector3.Max(from.A, from.B) + startRadius,
            Vector3.Min(to.A, to.B) - endRadius, Vector3.Max(to.A, to.B) + endRadius, deviation, speed);
    }

    internal bool MayMeet(in AbilitySweepRange other) => MayMeetWithin(other, 0f, 1f);

    /// <summary>在实际作用时段内做保守筛选，定时作用可以只检查一个时点。</summary>
    internal bool MayMeetWithin(in AbilitySweepRange other, float from, float until)
    {
        if (!valid || !other.valid) return true;
        double enter = from, exit = Math.Min(1d, until);
        if (enter > exit) return false;
        for (int axis = 0; axis < 3; axis++)
        {
            if (!Clip((double)beforeMax[axis] - other.beforeMin[axis], (double)afterMax[axis] - other.afterMin[axis],
                    ref enter, ref exit) ||
                !Clip((double)other.beforeMax[axis] - beforeMin[axis], (double)other.afterMax[axis] - afterMin[axis],
                    ref enter, ref exit)) return false;
        }
        return true;
    }

    /// <summary>在左右边界差为非负的时间内才可能相交，边界相等时仍保留候选。</summary>
    private static bool Clip(double before, double after, ref double enter, ref double exit)
    {
        if (before < 0d && after < 0d) return false;
        if (before < 0d) enter = Math.Max(enter, before / (before - after));
        else if (after < 0d) exit = Math.Min(exit, before / (before - after));
        return !(enter > exit);
    }
}
