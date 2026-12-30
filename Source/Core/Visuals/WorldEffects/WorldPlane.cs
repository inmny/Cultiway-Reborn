using UnityEngine;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>从画面位置还原落脚线。地面、竖面和倾斜的笔画沿用同一种深度。</summary>
internal readonly struct WorldPlane
{
    /// <summary>是否参与场景深度。</summary>
    internal readonly bool Active;
    /// <summary>中心附近的地面纵坐标及斜率。</summary>
    private readonly float foot;
    private readonly Vector2 pivot, slope;
    /// <summary>斜线投影极短时，外接矩形的角点不能推到真实端点之外。</summary>
    private readonly float reach;

    private WorldPlane(Vector2 pivot, float foot, Vector2 slope, float reach = float.PositiveInfinity)
    {
        Active = true;
        this.pivot = pivot;
        this.foot = foot;
        this.slope = slope;
        this.reach = reach;
    }

    /// <summary>保持平面朝向与屏幕位置，略微靠近镜头。</summary>
    internal WorldPlane Closer(float amount) => new(pivot, foot - amount, slope, reach);

    /// <summary>画在地上的部分随地面起伏。</summary>
    internal static WorldPlane Floor => new(default, 0, Vector2.up);

    /// <summary>人形和绕身弧线按所属人物的脚点立起。</summary>
    internal static WorldPlane Upright(float ground) => new(default, ground, default);

    /// <summary>由笔画两端实际落脚坐标决定远近，保留画法已有的高度投影比例。</summary>
    internal static WorldPlane Along(Vector3 from, Vector3 to, float heightScale)
    {
        Vector2 a = new(from.x, from.y + from.z * heightScale);
        Vector2 b = new(to.x, to.y + to.z * heightScale);
        Vector2 axis = b - a;
        float length = axis.sqrMagnitude;
        return length < .0001f ? Upright((from.y + to.y) * .5f) :
            new WorldPlane((a + b) * .5f, (from.y + to.y) * .5f, axis * ((to.y - from.y) / length),
                Mathf.Abs(to.y - from.y) * .5f);
    }

    /// <summary>压平的普通画布维持原来的零深度。</summary>
    internal Vector3 Point(Vector2 point) => new(point.x, point.y, Active
        ? WorldProjection.Standing(foot + Mathf.Clamp(Vector2.Dot(slope, point - pivot), -reach, reach), point.y) : 0);
}
