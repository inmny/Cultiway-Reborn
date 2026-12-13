using Friflo.Engine.ECS;

namespace Cultiway.Core.Components;

public struct CraftOccupyingRelation : ILinkRelation
{
    public Entity item;
    /// <summary>一开始的投料次序，从一计数，旧存档为零。</summary>
    public int sequence;

    public Entity GetRelationKey()
    {
        return item;
    }
}