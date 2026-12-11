using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>混元适应对最近一种元素积累的减伤。</summary>
public struct FormationDamageAdaptation : IComponent
{
    /// <summary>最近一次承伤的主元素。</summary>
    public int Element;

    /// <summary>连续承受该元素的次数。</summary>
    public int ConsecutiveHits;

    /// <summary>该元素当前积累的减伤比例。</summary>
    public float Reduction;
}
