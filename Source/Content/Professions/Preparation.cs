using System;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>从本人已经掌握的模型重建铭刻顺序。只在主动起手或查看详情时读取，不维护第二套模型清单。</summary>
internal static class Preparation
{
    internal static int Capacity(int level) => level < 2 ? 0 : level - 1;

    /// <summary>只接受当前本人掌握的正式模型，不自动挤走已经指定的其他位置。</summary>
    internal static bool Toggle(ActorExtend actor, Entity skill)
    {
        if (!actor.TryGetComponent(out Magic mage) || !actor.Base.isAlive() || skill.IsNull ||
            !actor.OwnsLearnedSkill(skill) || !MagicKnowledgeService.Contains(actor, skill)) return false;
        ref var mark = ref actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(skill);
        if (mark.TrialOf != null) return false;
        if (mark.Pinned) { mark.Pinned = false; return true; }
        if (Pinned(actor) >= Capacity(mage.level)) return false;
        mark.Pinned = true;
        return true;
    }

    /// <summary>手动位与自动位共享容量。</summary>
    internal static int Pinned(ActorExtend owner)
    {
        int count = 0;
        foreach (var note in owner.E.GetRelations<MagicSpellKnowledgeRelation>())
            if (!note.SkillContainer.IsNull && note.TrialOf == null && note.Pinned) ++count;
        return count;
    }

    /// <summary>释法和人物志只使用这一份排序。固定、次数、学习时间和关系顺序依次破同分。</summary>
    internal static bool Inscribed(ActorExtend actor, Magic mage, MagicSpellKnowledgeRelation current, out bool circuit)
    {
        int rank = 0;
        bool after = false;
        circuit = false;
        double now = World.world.map_stats.world_time;
        foreach (var other in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
        {
            if (other.SkillContainer == current.SkillContainer) { after = true; continue; }
            if (other.SkillContainer.IsNull || other.TrialOf != null) continue;
            if (other.Pinned != current.Pinned ? other.Pinned :
                other.TotalCastCount > current.TotalCastCount || other.TotalCastCount == current.TotalCastCount &&
                (other.LearnedWorldTime < current.LearnedWorldTime ||
                 other.LearnedWorldTime == current.LearnedWorldTime && !after)) rank++;
            double elapsed = now - other.LastUsedWorldTime;
            if (mage.level >= 3 && other.TotalCastCount > 0 && elapsed >= 0 && elapsed <= 3) circuit = true;
        }
        return current.TrialOf == null && rank < Capacity(mage.level) && (current.Pinned || current.TotalCastCount > 0);
    }

    /// <summary>相邻施法可以借用另一模型的回路。</summary>
    internal static float Delay(ActorExtend actor, Entity skill)
    {
        if (!actor.TryGetComponent(out Magic mage) || !MagicKnowledgeService.Contains(actor, skill)) return 0;
        var current = actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(skill);
        bool inscribed = Inscribed(actor, mage, current, out bool circuit);
        var profile = MagicSpellProfile.ResolveReadOnly(skill);
        int ring = profile?.Ring ?? 0;
        if (PersonalCore.Applies(mage, profile)) return -.23f - (circuit ? .08f : 0f);
        return (inscribed ? -.12f : .12f + ring * .025f) - (circuit ? .08f : 0f)
            - Armament.Read(actor.Base, Armament.Focus) * .0008f;
    }

    /// <summary>只调整当次起手。法阵成形、兵器动作和锁定窗口仍保留各自下限。</summary>
    internal static SpellRecipe Adjust(SpellRecipe source, float delay)
    {
        if (source == null || delay == 0f) return source;
        var copy = source.Copy();
        copy.Windup = Math.Max(Math.Max(source.Windup * .5f, source.Source?.LockAhead ?? 0),
            source.Preparation + delay);
        return copy;
    }
}

/// <summary>节律随实际发力改变。快节奏侧重回气，重击侧重训练，防御动作兼顾受击恢复。</summary>
public struct Breathing
{
    public float Tempo, Guard;
    public int Exercises;

    internal void Exercise(KnightTechniqueAsset technique)
    {
        float weight = 1f / Math.Min(12, 1 + Exercises);
        float rapid = Math.Max(1, technique.AiAttackSegments) / Math.Max(1f, technique.Cooldown);
        Tempo += (Math.Min(1, rapid) - Tempo) * weight;
        Guard += ((technique.AiIgnoreResourceReserveWhenCritical || technique.AiDamageMultiplier <= 0 ? 1 : 0) - Guard) * weight;
        Exercises = Math.Min(1000000, Exercises + 1);
    }

    internal readonly float Recovery(int level, bool hit = false) =>
        level < 1 || Exercises == 0 && Tempo == 0 && Guard == 0 ? 1 : 1 + .3f * (hit ? Guard : Tempo);
    internal readonly float Training(int level) => level < 1 || Exercises == 0 && Tempo == 0 && Guard == 0 ? 1 : 1 + .2f * (1 - Tempo);
}
