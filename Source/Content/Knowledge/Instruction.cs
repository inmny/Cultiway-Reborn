using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Knowledge;

/// <summary>来源只影响资格和传授深度。实际所学始终由知识门类交付。</summary>
internal enum Lesson { Reading, Tuition, Lecture, Guidance }

internal static partial class Scholarship
{
    /// <summary>只查本人正式所学。持有器物与掌握做法分开。</summary>
    internal static bool Knows(ActorExtend person, Chapter page) =>
        Topic(page)?.Known?.Invoke(person, page) ?? StudyNotes.Read(person).Any(p => p.Key == page.Key);

    /// <summary>交流前和交付时分别确认身份、门规和正式知识来源。</summary>
    internal static bool Shareable(ActorExtend teacher, ActorExtend student, Chapter page)
    {
        if (teacher == null || student == null || teacher == student || !Qualified(student, page) ||
            page == null || Topic(page) == null) return false;
        if (Organizations.Registry.Current.CanTeach(teacher.Base, student.Base, PathOf(page))) return true;
        if (Society.For(PathOf(page))?.MayTeach(teacher, student) == true) return true;
        if (teacher.sect != null && (teacher.sect != student.sect ||
            !SectScripturePolicy.MayRead(student.Base, ItemLevel.FromValue(page.Rank).Stage))) return false;
        return teacher.sect != null || student.GetMaster() == teacher.Base ||
            teacher.GetMaster() == student.Base || teacher.Base.hasTrait(ActorTraits.OpenSource);
    }

    /// <summary>读书、面授与公开讲道的唯一学习入口。只有真实增长才结算传授。</summary>
    internal static bool Receive(ActorExtend student, Chapter page, ActorExtend teacher, Lesson mode)
    {
        var subject = Topic(page);
        if (subject == null || !Qualified(student, page)) return false;
        if (mode != Lesson.Reading)
        {
            if (teacher == null || teacher == student || !Valid(page)) return false;
            if (mode == Lesson.Tuition && student.GetMaster() != teacher.Base) return false;
            if (mode == Lesson.Lecture && (teacher.sect == null || teacher.sect != student.sect)) return false;
            if (mode == Lesson.Guidance && !Shareable(teacher, student, page)) return false;
            if (subject != Method && (!Knows(teacher, page) || Knows(student, page))) return false;
        }
        bool changed = subject == Method ? LearnMethod(student, page, teacher, mode) : subject.Study(student, page);
        if (!changed) return false;
        Organizations.Registry.Observe(student.Base.id,"Learn",page.Key,teacher?.Base?.id??0);
        string path = PathOf(page);
        // 合流口诀只提供复试线索，不能给两边各记一遍修炼。
        if(page.Kind!=nameof(WayText))
        {
            Credit(student, path, 2);
            Credit(teacher, path, 1);
        }
        if (teacher != null) Society.For(path)?.Contribute(teacher, 1);
        if (mode == Lesson.Tuition)
        {
            MasterApprenticeTools.UpdateRelationAfterTeaching(teacher, student, subject == Method);
            OpportunityWorld.Current.Contribute(teacher, FortuneUse.Study);
            ManualTraining.Progress(teacher, PracticeEvent.Teach, .25f);
            // 同一场亲授只触发一份寄托，卷册、讲席与单纯的掌握度赋值不签约。
            if (subject != Method || !OpportunityWorld.Current.Initiate(teacher, student, page.Id))
                Artifacts.Pledges.Teach(teacher, student);
        }
        if (mode is Lesson.Guidance or Lesson.Tuition)
            ActorChronicle.Add(student.Base, "Study", page.Id, page.Title, person: teacher.Base);
        return true;
    }

    /// <summary>统一主修和旁修的读写。讲席按原听讲上限累计，亲授按关系与师父实际水平取上限。</summary>
    private static bool LearnMethod(ActorExtend student, Chapter page, ActorExtend teacher, Lesson mode)
    {
        var method = Libraries.Manager.CultibookLibrary.get(page.Id);
        if (method == null) return false;
        float old = SectLectureService.GetKnownMastery(student, method);
        float depth = teacher == null ? 100 : SectLectureService.GetKnownMastery(teacher, method);
        if (depth <= 0) return false;
        bool adopt = student.GetMainCultibook() == null && mode != Lesson.Lecture;
        bool main = adopt || student.GetMainCultibook() == method;
        float next = mode switch
        {
            Lesson.Tuition => Mathf.Min(depth * MasterApprenticeTools.CalculateTeachEfficiency(teacher, student), 80f),
            Lesson.Lecture => Mathf.Min(SectConst.SectLectureCultibookMasteryCap, old +
                (old <= 0 ? SectConst.SectLectureNewCultibookGain : SectConst.SectLectureKnownCultibookGain) *
                SectTraitRules.GetTeachingGainMultiplier(teacher.sect)),
            _ => Mathf.Min(old + 1, main ? 100 : 50)
        };
        if (teacher != null) next = Mathf.Min(depth, next);
        return ReceiveMethod(student, method, next, teacher, adopt);
    }

    /// <summary>读书、讲道和遗府实际传下同一份分层资料。重复取得同一深度不会再触发奖励。</summary>
    internal static bool ReceiveMethod(ActorExtend student, Libraries.CultibookAsset method, float next,
        ActorExtend teacher, bool adopt)
    {
        if (next <= SectLectureService.GetKnownMastery(student, method)) return false;
        if (adopt) student.SetMainCultibook(method);
        bool main = student.GetMainCultibook() == method;
        if (main) student.AddMainCultibookMastery(next - student.GetMainCultibookMastery());
        student.Master(method, next);
        if (method.Pattern is { } pattern)
        {
            var notes = student.GetOrAddComponent<ActorCultibookState>().Notes ??= new ManualNotes();
            int n = pattern.Lines.Length;
            int pages = (1 << System.Math.Min(n, 1 + (int)(Mathf.Clamp(next, 0, 100) * n / 100))) - 1;
            if (teacher != null && teacher.TryGetComponent(out ActorCultibookState taught) &&
                taught.Notes?.Find(method.id) is { Pages: > 0 } study)
                pages &= study.Pages;
            notes.Receive(method.id, next, main, n, pages);
            if (adopt && teacher != null) SchoolPractice.Inherit(student,teacher,method);
            if (!main && student.GetMainCultibook()?.Pattern != null && notes.Current != null)
                notes.Current.Insight = Mathf.Min(100, notes.Current.Insight + 2 * PathSupport.Interest(student, method));
            if (!main && !notes.Chosen && student.GetMainCultibook()?.Pattern != null &&
                !ModClass.I.SubWorldManager.IsAway(student.Base))
                ManualTraining.Auto(student);
        }
        return true;
    }
}
