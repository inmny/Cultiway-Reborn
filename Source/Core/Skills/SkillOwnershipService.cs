using Cultiway.Const;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Utils;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills;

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
    /// <summary>按正式掌握关系查重。研读报价和发放术式必须看到同一份所学。</summary>
    internal static bool Knows(ActorExtend owner, string signature)
    {
        foreach (var owned in owner.GetLearnedSkillsInOrder())
            if (SkillContainerSignature.Build(owned) == signature) return true;
        return false;
    }

    /// <summary>把一份还未掌握的法术记到人物身上。</summary>
    public static SkillOwnershipResult Learn(ActorExtend owner, Entity container, bool clone = false)
    {
        if (!GeneralSettings.EnableSkillSystems) return SkillOwnershipResult.Disabled;
        if (container.IsNull || !container.TryGetComponent(out SkillContainer skill) ||
            container.HasComponent<SourceGrantedSkill>()) return SkillOwnershipResult.Invalid;
        if (skill.Asset.SealedOnly) return SkillOwnershipResult.Disabled;

        if (Knows(owner, SkillContainerSignature.Build(container))) return SkillOwnershipResult.Duplicate;

        if (clone) container = container.Store.CloneEntity(container);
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
        if (skill.Asset.SealedOnly) return SkillOwnershipResult.Disabled;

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
