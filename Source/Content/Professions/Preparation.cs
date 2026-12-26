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

    /// <summary>熟练度优先，平手时按学习时间和原有关系顺序。相邻施法可以借用另一模型的回路。</summary>
    internal static float Delay(ActorExtend actor, Entity skill)
    {
        if (!actor.TryGetComponent(out Magic mage) || !MagicKnowledgeService.Contains(actor, skill)) return 0;
        var current = actor.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(skill);
        int rank = 0;
        bool after = false, circuit = false;
        double now = World.world.map_stats.world_time;
        foreach (var other in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
        {
            if (other.SkillContainer == skill) { after = true; continue; }
            if (other.SkillContainer.IsNull || other.TrialOf != null) continue;
            if (other.TotalCastCount > current.TotalCastCount || other.TotalCastCount == current.TotalCastCount &&
                (other.LearnedWorldTime < current.LearnedWorldTime ||
                 other.LearnedWorldTime == current.LearnedWorldTime && !after)) rank++;
            double elapsed = now - other.LastUsedWorldTime;
            if (mage.level >= 3 && other.TotalCastCount > 0 && elapsed >= 0 && elapsed <= 3) circuit = true;
        }
        var profile = MagicSpellProfile.ResolveReadOnly(skill);
        int ring = profile?.Ring ?? 0;
        if (PersonalCore.Applies(mage, profile)) return -.23f - (circuit ? .08f : 0f);
        bool inscribed = current.TrialOf == null && rank < Capacity(mage.level) && current.TotalCastCount > 0;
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
