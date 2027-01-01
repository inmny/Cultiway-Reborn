using Cultiway.Core.Skills.Utils;
using System;
using System.Linq;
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
    /// <summary>各载体从本人现有事实推断见闻至创新，无需再保存一份随时可能过期的等级。</summary>
    internal static string Depth(ActorExtend owner, Chapter page)
    {
        int stage = Grade();
        return ("Cultiway.Study.Depth" + stage).Localize();

        int Grade()
        {
            if (!Knows(owner, page)) return Qualified(owner, page) ? 1 : 0;
            if (page.Skill.IsNull)
            {
                if (page.Kind == "Breath" && owner.TryGetComponent(out Knight student))
                    return student.breath.Exercises >= 12 ? 5 : student.breath.Exercises >= 3 ? 3 : 2;
                return 2;
            }
            // 书本持有的是副本，必须按作品签名回到读者自己使用的原件。
            foreach (var skill in owner.GetLearnedSkillsInOrder())
            {
                if (skill.IsNull || skill != page.Skill && SkillContainerSignature.Build(skill) != page.Id) continue;
                if (skill.TryGetComponent(out SpellV4Author author) && author.ActorId == owner.Base.id &&
                    !MagicSpellProgressionService.Draft(owner, skill)) return 6;
                if (owner.TryGetComponent(out Magic mage) && MagicKnowledgeService.Contains(owner, skill))
                {
                    var fact = owner.E.GetRelation<MagicSpellKnowledgeRelation, Entity>(skill);
                    if (fact.ImprovementCount > 0) return 6;
                    if (fact.Effective >= 8) return 5;
                    if (Preparation.Inscribed(owner, mage, fact, out _)) return 4;
                    return fact.TotalCastCount >= 3 ? 3 : 2;
                }
                if (owner.TryGetComponent(out Knight fighter) && Technique(skill) is { } move)
                    return fighter.signature == move.id && fighter.confidence >= 8 ? 5 :
                        fighter.signature == move.id && fighter.confidence >= 2 ? 4 :
                        Experience.Familiar(fighter, move) ? 3 : 2;
                break;
            }
            return 2;
        }
    }

    internal static bool Student(ActorExtend person) =>
        person.HasCultisys<Xian>() || person.HasCultisys<Yao>() || person.HasCultisys<Magic>() || person.HasCultisys<Knight>();

    /// <summary>书和当面传授都按真实执行来源认定体系。只学方法，使用时仍检查持械和身体条件。</summary>
    internal static string PathOf(Chapter page)
    {
        if(page.Kind==nameof(WayText))
        {
            var source=JsonConvert.DeserializeObject<WayText>(page.Data);
            return Core.Progression.ProgressionService.GetRegistered(source.First)?.id??nameof(Xian);
        }
        if (page.Kind is "Breath" or "Routine") return nameof(Knight);
        if (page.Kind == "Theory") return nameof(Magic);
        if (page.Skill.IsNull) return nameof(Xian);
        if (page.Skill.TryGetComponent(out SpecializedActiveAbility entry) &&
            entry.ProviderId == KnightTechniqueAbilityProvider.ProviderId) return nameof(Knight);
        // 妖力、斗气和灵力可以承载同一式。传承跟随卷中记录的供力者，不随写书人或读者的主修改变。
        if (page.Skill.TryGetComponent(out SkillContainer skill) &&
            skill.CastResourceRequirement?.ResourceAssetIds is { } supplies)
            foreach (var resource in supplies)
                if (Ways.Source(resource) is { } sourcePath) return sourcePath.id;
        return nameof(Xian);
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
        nameof(Yao) when owner.TryGetComponent(out Yao beast) => beast.level,
        _ => -1
    };

    internal static bool Qualified(ActorExtend owner, Chapter page)
    {
        if (page == null) return false;
        if(page.Kind==nameof(WayText))return Understand(owner,page);
        string path = PathOf(page);
        int level = RankIn(owner, path);
        if (level < 0) return false;
        if (page.Kind is "Theory" or "Routine") return level >= 1;
        if (!page.Skill.IsNull && !HeavenScrolls.Admitted(SpellId(page.Skill), level)) return false;
        if (path == nameof(Knight))
        {
            if (page.Skill.IsNull) return level >= 1;
            if (Technique(page.Skill) is { } technique) return level >= technique.MinimumKnightLevel;
            // 兵器卷中的独立招式沿用习武时的持械与段位条件，不假借原生战技的流派。
            return ArtRoot.For(SpellV4Catalog.RecipeFor(SpellId(page.Skill))) is { Martial: true } root &&
                root.Knows(owner, PracticeLine.None);
        }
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
        if (path == nameof(Knight) && Technique(page.Skill) is { } move) KnightStyleMasteryService.Master(owner, move.Style);
        return true;
    }

    internal static void Credit(ActorExtend owner, string path, float months)
    {
        if (owner == null) return;
        if (path == nameof(Knight) && owner.HasCultisys<Knight>())
        {
            ref var k = ref owner.GetCultisys<Knight>();
            k.practice.Record(k.level, months);
            Ways.Practised(owner,Cultisyses.Knight,months);
        }
        if (path == nameof(Magic) && owner.HasCultisys<Magic>())
        {
            ref var m = ref owner.GetCultisys<Magic>();
            m.practice.Record(m.level, months);
            Ways.Practised(owner,Cultisyses.Magic,months);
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
        subject.Icon = Method.Icon;
        subject.Sources = Manuals;
        // 教习可能是从实战归纳出这份行法的，不能要求他先读过自己的书。
        subject.Known = (owner, page) => StudyNotes.Read(owner).Any(p => p.Key == page.Key) ||
            Manuals(owner).Any(p => p.Key == page.Key);
        subject.Score = (owner, page, _) => !Qualified(owner, page) || subject.Known(owner, page) ? 0 : 150;
        subject.Study = (owner, page) => !subject.Known(owner, page) && StudyNotes.Remember(owner, page) &&
            subject.Practice(owner, page);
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
