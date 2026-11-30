using Cultiway.Const;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.Components;
using Cultiway.Core.Skills.Shared.Utils;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Shared;

public enum SkillOwnershipResult
{
    Added,
    Replaced,
    Forgotten,
    Duplicate,
    NotOwned,
    Invalid,
    Disabled
}

public static class SkillOwnershipService
{
    public static SkillOwnershipResult Learn(ActorExtend owner, Entity container, bool clone = false)
        => Learn(owner, container, clone, false);

    /// <summary>原档允许恢复暂时停用的已学关系。</summary>
    internal static SkillOwnershipResult Restore(ActorExtend owner, Entity container) =>
        Learn(owner, container, false, true);

    /// <summary>新授予检查是否暂停，恢复保持原来的知识记录。</summary>
    private static SkillOwnershipResult Learn(ActorExtend owner, Entity container, bool clone, bool restoring)
    {
        if (!GeneralSettings.EnableSkillSystems) return SkillOwnershipResult.Disabled;
        if (container.IsNull || !container.TryGetComponent(out SkillContainer skill) ||
            container.HasComponent<SourceGrantedSkill>()) return SkillOwnershipResult.Invalid;
        if (!restoring && (skill.Asset.Suspended || skill.Asset.SealedOnly)) return SkillOwnershipResult.Disabled;

        if (clone)
        {
            container = container.Store.CloneEntity(container);
            if (container.Tags.Has<TagOccupied>())
            {
                container.RemoveTag<TagOccupied>();
            }
            if (container.Tags.Has<TagRecycle>()) container.RemoveTag<TagRecycle>();
        }

        var signature = SkillContainerSignature.Build(container);
        foreach (var owned in owner.GetLearnedSkillsInOrder())
        {
            if (SkillContainerSignature.Build(owned) == signature)
            {
                return SkillOwnershipResult.Duplicate;
            }
        }

        if (container.Tags.Has<TagOccupied>()) container.RemoveTag<TagOccupied>();
        if (container.Tags.Has<TagRecycle>()) container.RemoveTag<TagRecycle>();
        owner.AttachLearnedSkill(container);
        return SkillOwnershipResult.Added;
    }

    public static SkillOwnershipResult Forget(ActorExtend owner, Entity container)
    {
        if (!owner.DetachLearnedSkill(container)) return SkillOwnershipResult.NotOwned;
        return SkillOwnershipResult.Forgotten;
    }

    public static SkillOwnershipResult Replace(ActorExtend owner, Entity oldContainer, Entity newContainer)
    {
        if (!GeneralSettings.EnableSkillSystems) return SkillOwnershipResult.Disabled;
        if (!owner.OwnsLearnedSkill(oldContainer)) return SkillOwnershipResult.NotOwned;
        if (newContainer.IsNull || !newContainer.TryGetComponent(out SkillContainer skill) ||
            newContainer.HasComponent<SourceGrantedSkill>()) return SkillOwnershipResult.Invalid;
        if (skill.Asset.Suspended || skill.Asset.SealedOnly) return SkillOwnershipResult.Disabled;

        var signature = SkillContainerSignature.Build(newContainer);
        foreach (var owned in owner.GetLearnedSkillsInOrder())
        {
            if (owned == oldContainer) continue;
            if (SkillContainerSignature.Build(owned) != signature) continue;
            return SkillOwnershipResult.Duplicate;
        }

        if (newContainer.Tags.Has<TagOccupied>()) newContainer.RemoveTag<TagOccupied>();
        if (newContainer.Tags.Has<TagRecycle>()) newContainer.RemoveTag<TagRecycle>();
        if (!owner.ReplaceLearnedSkill(oldContainer, newContainer)) return SkillOwnershipResult.NotOwned;

        return SkillOwnershipResult.Replaced;
    }
}
