using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>灵渊储备从环境收存、尚未返还的灵气。</summary>
public struct FormationSpiritReserve : IComponent
{
    /// <summary>当前实际储存量。</summary>
    public float Wakan;
}
