using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>环阵先将全部实际阵位铺开，出手以后保留其余阵位原来的间隔。</summary>
internal readonly struct SpellRingFormation(int count, float radius, float phase, float angularSpeed = SpellRingFormation.AngularSpeed)
{
    internal const float FormSeconds = .22f;
    internal const float FirstRelease = .46f;
    internal const float AngularSpeed = .63f;
    internal const int MinimumBeat = 130;
    internal const int MaximumOpeningCount = 18;

    /// <summary>等角阵位的半径应能容下相邻的实际形体。</summary>
    internal static float Radius(int count, float minimum, float spacing) =>
        count < 2 ? minimum : Mathf.Max(minimum, spacing / (2f * Mathf.Sin(Mathf.PI / count)));

    /// <summary>所有阵位使用同一个角相位，只按稳定序号等分。</summary>
    internal Vector3 Slot(Vector3 anchor, int index, float age = 0f) =>
        anchor + (Vector3)(Radial(index, age) * radius);

    internal SpellLaunchPose Sample(Vector3 anchor, Vector3 origin, int index, float age,
        float formSeconds = FormSeconds, float stagger = 0f)
    {
        Vector2 radial = Radial(index, age);
        float progress = Mathf.Clamp01((age - stagger) / Mathf.Max(.01f, formSeconds - stagger));
        float remaining = 1f - progress;
        Vector3 destination = anchor + (Vector3)(radial * radius);
        Vector3 point = Vector3.LerpUnclamped(origin, destination, 1f - remaining * remaining * remaining);
        Vector3 velocity = new Vector3(-radial.y, radial.x) * (radius * angularSpeed);
        return new SpellLaunchPose(point, velocity, radial.y > .06f);
    }

    private Vector2 Radial(int index, float age)
    {
        float angle = phase + age * angularSpeed + index * (2f * Mathf.PI / count);
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    internal static float Phase(Vector2 forward) => Mathf.Atan2(forward.y, forward.x);

}
