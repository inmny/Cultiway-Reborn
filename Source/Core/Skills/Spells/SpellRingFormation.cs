using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>环阵先将全部实际阵位铺开，出手以后保留其余阵位原来的间隔。</summary>
internal static class SpellRingFormation
{
    internal const float FormSeconds = .22f;
    internal const float FirstRelease = .46f;
    internal const float AngularSpeed = .63f;
    internal const int MinimumBeat = 130;
    internal const float BeatSeconds = MinimumBeat * .001f;
    internal const int MaximumOpeningCount = 18;

    /// <summary>等角阵位的半径应能容下相邻的实际形体。</summary>
    internal static float Radius(int count, float minimum, float spacing) =>
        count < 2 ? minimum : Mathf.Max(minimum, spacing / (2f * Mathf.Sin(Mathf.PI / count)));

    /// <summary>所有阵位使用同一个角相位，只按稳定序号等分。</summary>
    internal static Vector2 Radial(int index, int count, float phase)
    {
        float angle = phase + index * (2f * Mathf.PI / count);
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    /// <summary>同时成阵，先快后慢停到应有的等角位置。</summary>
    internal static Vector3 Form(Vector3 origin, Vector3 slot, float age) =>
        Vector3.LerpUnclamped(origin, slot, 1f - Mathf.Pow(1f - Mathf.Clamp01(age / FormSeconds), 3f));
}
