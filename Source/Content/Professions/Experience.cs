using System;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>只记录实际见效的一次出手。持续术、连击和多目标共用一次观察。</summary>
internal static class Experience
{
    private const SpellEventKind Evidence = SpellEventKind.Damage | SpellEventKind.Healed | SpellEventKind.Blocked |
        SpellEventKind.StatusApplied | SpellEventKind.TileChanged | SpellEventKind.Grown | SpellEventKind.ResourceRestored |
        SpellEventKind.Reflected | SpellEventKind.Repaired | SpellEventKind.Pulled | SpellEventKind.StatusCleared;

    /// <summary>先区分实际生效与只有受理或空接触的记录。</summary>
    internal static bool Valid(SpellEvent fact) => (fact.Kind & Evidence) != 0 &&
        (fact.Kind is not (SpellEventKind.Damage or SpellEventKind.Healed) || fact.Amount > 0);

    internal static bool Observe(ActorExtend owner, Entity skill, SpellEvent fact, long staffId)
    {
        if (!Valid(fact) || skill.IsNull || owner.Base?.data == null || !owner.Base.isAlive() ||
            !MagicKnowledgeService.Contains(owner, skill)) return false;
        ref var note = ref owner.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(skill);
        note.Effective++;
        if (Organizations.Registry.Listening(owner.Base.id))
            Organizations.Registry.Observe(owner.Base.id, note.TrialOf==null?"Effect":"Trial",
                Knowledge.Scholarship.SpellPage(skill).Key);
        if (note.TrialOf == null && owner.HasCultisys<Magic>()) PersonalCore.Observe(owner, skill, note.Effective);
        if (staffId > 0 && owner.Base.getWeapon()?.data?.id == staffId) Armament.Train(owner.Base, Armament.Focus);
        note.ImprovementProgress += 1f;
        return true;
    }

    internal static int Preference(ActorExtend owner, Entity skill)
    {
        if (!MagicKnowledgeService.Contains(owner, skill)) return 0;
        var note = owner.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(skill);
        if (note.TrialOf != null) return 6;
        return note.Effective == 0 ? 0 : (int)Math.Min(4, note.Effective * 4 / Math.Max(1, note.TotalCastCount));
    }

    /// <summary>最近常用且奏效的招式逐渐成为专长。新方向能通过连续实践替代旧方向。</summary>
    internal static void Confirm(ActorExtend owner, KnightTechniqueAsset technique)
    {
        if (technique == null || !owner.HasCultisys<Knight>()) return;
        ref var fighter = ref owner.GetCultisys<Knight>();
        if (fighter.confidence <= 0) fighter.signature = technique.id;
        fighter.confidence = Math.Min(12, fighter.confidence + (fighter.signature == technique.id ? 1 : -1));
        fighter.practice.Record(fighter.level, .5f);
        Armament.Train(owner.Base, Armament.Form);
    }

    internal static bool Familiar(Knight fighter, KnightTechniqueAsset technique) =>
        fighter.confidence >= 2 && KnightTechniqueCatalog.TryGet(fighter.signature, out var basis) &&
        basis.Style == technique.Style;
}
