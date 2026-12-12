using System;
using Friflo.Engine.ECS;

namespace Cultiway.Core.SubWorlds.Objects;

/// <summary>声明一个 Entity 属于小世界 Actor 类别，并引用原版 ActorAsset。</summary>
internal struct SubWorldActor : IComponent
{
    internal SubWorldActor(string actorAssetId, long localId, long sourceActorId)
    {
        if (string.IsNullOrWhiteSpace(actorAssetId))
            throw new ArgumentException("ActorAsset ID 为空", nameof(actorAssetId));
        ActorAssetId = actorAssetId;
        LocalId = localId;
        SourceActorId = sourceActorId;
    }

    internal string ActorAssetId;
    /// <summary>小世界内可保存的角色编号。</summary>
    internal long LocalId;
    /// <summary>从主世界进入时的原人物编号。</summary>
    internal long SourceActorId;
}
