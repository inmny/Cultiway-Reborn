using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Systems.Logic;

/// <summary>只读当前装备关系。退装、托管和转交的原件额外同步一次，保证归还占用。</summary>
public sealed class ArtifactAbilityLifecycleSystem : BaseSystem, IWorldStateClearable
{
    private HashSet<Entity> previous = new();
    private HashSet<Entity> equipped = new();
    private readonly List<Entity> pending = new();

    protected override void OnUpdateGroup()
    {
        // 先复制关系，再允许挂接、部署和脱离改变实体结构。
        ModClass.I.W.EntityRelations<EquippedArtifactRelation>().For((ref EquippedArtifactRelation link, Entity _) =>
        {
            if (equipped.Add(link.artifact)) pending.Add(link.artifact);
        });
        foreach (var old in previous)
            if (!equipped.Contains(old)) pending.Add(old);
        previous.Clear();
        (previous, equipped) = (equipped, previous);

        ArtifactAbilityLifecycle.ApplyPendingDeploymentChanges();
        foreach (var item in pending)
            if (!item.IsNull && !item.Tags.Has<TagRecycle>() && !item.Tags.Has<TagUncompleted>() &&
                item.HasComponent<ArtifactAbilitySet>() && item.HasComponent<ArtifactAbilityRuntime>())
                ArtifactAbilityLifecycle.Synchronize(item);
        pending.Clear();
        ArtifactAbilityLifecycle.ApplyPendingDeploymentReleases();
        ArtifactReactions.Flush(null);
    }

    /// <summary>换图不可沿用旧实体和旧挂点。</summary>
    public void ClearWorldState()
    {
        previous.Clear();
        equipped.Clear();
        pending.Clear();
        ArtifactAbilityLifecycle.ClearPending();
        ArtifactReactions.Clear();
    }
}
