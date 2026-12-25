using Cultiway.Core.Components;
using Cultiway.Core.Knowledge;
using Cultiway.Content.Knowledge;
using Cultiway.Core.Coordination;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Sects;

/// <summary>
/// 从讲师所学选择合适的篇目，按真实到场者结算。
/// </summary>
public static class SectLectureService
{
    /// <summary>
    /// 判断单位当前是否具备讲法内容和可受益听众。
    /// </summary>
    public static bool CanLectureCultibook(Actor lecturer, Sect sect)
    {
        return Select(lecturer, sect, false, out _, out _);
    }

    /// <summary>只要求功法的既有调用同样走选篇规则。</summary>
    public static bool TryPickLecture(Actor lecturer, Sect sect, out CultibookAsset method, out List<Actor> audience)
    {
        bool found = Select(lecturer, sect, true, out var page, out audience);
        method = found ? Libraries.Manager.CultibookLibrary.get(page.Id) : null;
        return found;
    }

    internal static CoordinatedActivityService Space(Actor actor) =>
        ModClass.I.SubWorldManager.Locate(actor, out var runtime, out _) ? runtime.Activities : CoordinatedActivityService.Main;

    /// <summary>从本人所学和本界门人选题。按可受益人数和门派偏好决定，不占用听众。</summary>
    internal static bool Select(Actor lecturer, Sect sect, bool methodsOnly, out Chapter page, out List<Actor> audience)
    {
        page = null;
        audience = null;
        if (lecturer.isRekt() || sect.isRekt() || lecturer.GetExtend().sect != sect) return false;
        var host = Space(lecturer);
        // 新入门的弟子已有正式师承，宗门成员表会在下一次人口更新才刷新。
        var local = host.Space == null ? sect.getUnits() :
            ModClass.I.SubWorldManager.GetVisitors(host.Space).Select(pair => pair.Actor);
        var members = lecturer.GetExtend().GetApprentices().Select(person => person.Base).Concat(local)
            .Where(a => a != lecturer && host.Present(a) && a.GetExtend().sect == sect &&
                !a.HasSectRole(SectRoles.NoGrade)).Distinct().Take(96).ToArray();
        if (members.Length == 0) return false;
        float best = 0;
        foreach (var lesson in Interaction.Meetings.Lessons(lecturer.GetExtend()).Take(32))
        {
            bool method = Scholarship.Topic(lesson) == Scholarship.Method;
            if (methodsOnly && !method) continue;
            var candidates = members.Where(a => Need(a, lesson) > 0).ToList();
            float score = candidates.Count * (method ? SectTraitRules.GetLectureWeightMultiplier(sect,
                Libraries.Manager.CultibookLibrary.get(lesson.Id)) : 1);
            if (score <= best) continue;
            best = score;
            page = lesson;
            audience = candidates;
        }
        return page != null;
    }

    /// <summary>只给确实有进步空间的人发邀请。主修与旁修合并检查。</summary>
    internal static float Need(Actor actor, Chapter page)
    {
        if (!SectScripturePolicy.MayRead(actor, ItemLevel.FromValue(page.Rank).Stage)) return 0;
        var student = actor.GetExtend();
        if (Scholarship.Topic(page) != Scholarship.Method) return Scholarship.Knows(student, page) ? 0 : 1;
        var method = Libraries.Manager.CultibookLibrary.get(page.Id);
        return method == null ? 0 : Mathf.Min(SectConst.SectLectureCultibookMasteryCap, page.Depth) - GetKnownMastery(student, method);
    }

    /// <summary>保留按功法发起的讲席入口。</summary>
    public static int ApplyLecture(Actor lecturer, Sect sect, CultibookAsset method, IReadOnlyList<Actor> audience) =>
        method == null ? 0 : Deliver(lecturer, sect, Scholarship.MethodPage(method, GetKnownMastery(lecturer.GetExtend(), method)), audience);

    /// <summary>逐个复查到场者。只计确实学会或增长掌握度的人。</summary>
    internal static int Deliver(Actor lecturer, Sect sect, Chapter page, IReadOnlyList<Actor> audience)
    {
        if (page == null || audience == null || sect.isRekt() || lecturer.isRekt()) return 0;
        int count = 0;
        int maximum = SectTraitRules.GetLectureMaxAudience(sect);
        var host = Space(lecturer);
        foreach (var actor in audience.Distinct())
        {
            if (count >= maximum) break;
            if (!host.Present(actor) || actor.GetExtend().sect != sect || Need(actor, page) <= 0) continue;
            if (Scholarship.Receive(actor.GetExtend(), page, lecturer.GetExtend(), Lesson.Lecture)) count++;
        }
        return count;
    }

    /// <summary>返回角色对指定功法的已知掌握程度，并合并主修功法记录。</summary>
    public static float GetKnownMastery(ActorExtend ae, CultibookAsset cultibook)
    {
        float mastery = ae.GetMaster(cultibook);
        if (ae.GetMainCultibook() == cultibook)
        {
            mastery = Mathf.Max(mastery, ae.GetMainCultibookMastery());
        }

        return mastery;
    }

}
