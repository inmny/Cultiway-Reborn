using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>龙威震荡或龙相震击当前积累的层数。</summary>
public struct FormationDragonMomentum : IComponent
{
    /// <summary>积累这些层数的具体形成效果编号。</summary>
    public string EffectId;

    /// <summary>未触发震荡的剩余层数。</summary>
    public int Stacks;
}
