using System.Runtime.CompilerServices;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Components;

namespace Cultiway.Content.CollectiveProjects;

/// <summary>按成员自己的学习版本排除无工程能力者。组织从当前成员取并集，不保存上一座城的人员名单。</summary>
internal static class ProjectAbilityIndex
{
    /// <summary>只保存技能结构，资源、职业、装备、冷却和地块权限每次重查。</summary>
    private sealed class Knowledge
    {
        /// <summary>本次识别时的学习版本。</summary>
        internal uint Revision;
        /// <summary>已学地块能力中是否存在可供工程继续核查的候选。</summary>
        internal bool HasProject;
    }

    /// <summary>人物对象释放时自动移除对应记录。</summary>
    private static ConditionalWeakTable<ActorExtend, Knowledge> known = new();

    /// <summary>换世界后重新识别本图已登记的术式。</summary>
    internal static void Clear() => known = new();

    /// <summary>构造和借用法宝按实际持有关系查。角色新学、替换或遗忘后重新读取已学表。</summary>
    internal static bool MayWork(ActorExtend member)
    {
        if (ArtifactCastingLink.IsManifestation(member)) return true;
        if (member.GetLearnedSkillsInOrder().Count == 0) return false;
        if (known.TryGetValue(member, out var record) && record.Revision == member.LearnedSkillRevision)
            return record.HasProject;
        record ??= known.GetValue(member, static _ => new Knowledge());
        record.Revision = member.LearnedSkillRevision;
        record.HasProject = HasWorldWork(member);
        return record.HasProject;
    }

    /// <summary>读取正式地块管线和四代原理，尚未检查当前能否付款。</summary>
    private static bool HasWorldWork(ActorExtend member)
    {
        foreach (var skill in member.GetLearnedSkillsInOrder())
        {
            if (skill.IsNull) continue;
            if (skill.TryGetComponent(out SpecializedActiveAbility entry))
            {
                if (ActionLessons.IsWork(entry)) return true;
                if (entry.ProviderId == LearnedSpellV4Abilities.Provider &&
                    TileOperationV4.ProjectFor(entry.EntryId) != null) return true;
            }
            else if (skill.TryGetComponent(out SkillContainer container) && container.EffectPipeline?.HasTileEffects == true)
                return true;
        }
        return false;
    }
}
