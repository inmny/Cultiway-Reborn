using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;

namespace Cultiway.Content.Knowledge;

internal static partial class Scholarship
{
    internal static bool Student(ActorExtend person) =>
        person.HasCultisys<Xian>() || person.HasCultisys<Magic>() || person.HasCultisys<Knight>();

    /// <summary>书和当面传授都按真实执行来源认定体系。只学方法，使用时仍检查持械和身体条件。</summary>
    internal static string PathOf(Chapter page)
    {
        if (page.Kind == "Breath") return nameof(Knight);
        if (page.Skill.IsNull) return nameof(Xian);
        if (page.Skill.TryGetComponent(out SpecializedActiveAbility entry) &&
            entry.ProviderId == KnightTechniqueAbilityProvider.ProviderId) return nameof(Knight);
        return SkillCastResourceResolver.UsesResource(page.Skill, SkillCastResources.Mana) ? nameof(Magic) : nameof(Xian);
    }

    private static KnightTechniqueAsset Technique(Entity skill)
    {
        if (!skill.TryGetComponent(out SpecializedActiveAbility entry)) return null;
        return KnightTechniqueCatalog.TryGet(entry.EntryId, out var basis)
            ? basis : SpellV4Creations.Find(entry.EntryId)?.Knight?.Technique;
    }

    internal static int RankIn(ActorExtend owner, string path) => path switch
    {
        nameof(Knight) when owner.TryGetComponent(out Knight k) => k.level,
        nameof(Magic) when owner.TryGetComponent(out Magic m) => m.level,
        nameof(Xian) when owner.TryGetComponent(out Xian x) => x.level,
        _ => -1
    };

    internal static bool Qualified(ActorExtend owner, Chapter page)
    {
        if (page == null) return false;
        string path = PathOf(page);
        int level = RankIn(owner, path);
        if (level < 0) return false;
        if (path == nameof(Knight)) return page.Skill.IsNull ? level >= 1 :
            Technique(page.Skill) is { } technique && level >= technique.MinimumKnightLevel;
        if (path != nameof(Magic)) return true;
        return MagicAutonomyRules.IsAutonomousStudyCandidate(page.Skill) &&
            MagicSpellProfile.ResolveReadOnly(page.Skill) is { } profile &&
            profile.Ring <= Cultisyses.GetMaxSpellRing(level) &&
            (Knows(owner, page) || owner.E.GetRelations<MagicSpellKnowledgeRelation>().Length < Cultisyses.GetKnownSpellCapacity(level));
    }

    private static bool LearnAbility(ActorExtend owner, Chapter page)
    {
        if (!Transferable(page.Skill) || !Qualified(owner, page) ||
            SkillOwnershipService.Learn(owner, page.Skill, clone: true) != SkillOwnershipResult.Added) return false;
        string path = PathOf(page);
        if (path == nameof(Magic)) MagicKnowledgeService.Synchronize(owner);
        if (path == nameof(Knight)) KnightStyleMasteryService.Master(owner, Technique(page.Skill).Style);
        return true;
    }

    internal static void Credit(ActorExtend owner, string path, float months)
    {
        if (owner == null) return;
        if (path == nameof(Knight) && owner.HasCultisys<Knight>())
        {
            ref var k = ref owner.GetCultisys<Knight>();
            k.practice.Record(k.level, months);
        }
        if (path == nameof(Magic) && owner.HasCultisys<Magic>())
        {
            ref var m = ref owner.GetCultisys<Magic>();
            m.practice.Record(m.level, months);
        }
    }

    /// <summary>只传授节律和守势，舍去作者的训练量。量化后不会因一次细微浮动反复著书。</summary>
    private sealed class Rhythm { public int Tempo, Guard; }
    private static IEnumerable<Chapter> Manuals(ActorExtend owner)
    {
        if (!owner.TryGetComponent(out Knight k) || k.level < 1 || k.breath.Exercises < 3) yield break;
        var note = new Rhythm { Tempo = (int)Math.Round(k.breath.Tempo * 10), Guard = (int)Math.Round(k.breath.Guard * 10) };
        yield return Document("Breath", Format("BreathTitle", note.Tempo, note.Guard), note, k.level, null, null);
    }

    private static Subject BreathTopic()
    {
        var subject = Design<Rhythm>("Breath", (_, _) => {}, _ => null, _ => null,
            note => new PageFacts(Format("BreathDetail", note.Tempo, note.Guard)),
            Apply, validate: n => n.Tempo is >= 0 and <= 10 && n.Guard is >= 0 and <= 10, experiment: false);
        subject.Icon = Spell.Icon;
        subject.Sources = Manuals;
        subject.Study = (owner, page) => StudyNotes.Remember(owner, page) && subject.Practice(owner, page);
        return subject;

        static bool Apply(ActorExtend owner, Rhythm note)
        {
            if (!owner.TryGetComponent(out Knight check) || check.level < 1) return false;
            ref var k = ref owner.GetCultisys<Knight>();
            k.breath.Tempo = note.Tempo / 10f;
            k.breath.Guard = note.Guard / 10f;
            return true;
        }
    }
}
