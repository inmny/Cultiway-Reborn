using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Knowledge;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>只记这一版的亲授、异说与亲证。人物离场后保留当时落款，不持有场景对象。</summary>
public sealed class SchoolRecord
{
    /// <summary>授业者与提出异见者。两者可以不同。</summary>
    public long Teacher, Peer;
    /// <summary>授业时、论道时的称呼与真正收到的旁本。</summary>
    public string Mentor, Speaker, Alternative, Problem;
    /// <summary>本人所处传承代数、所传弟子数、同一反例次数、付费修正次数。</summary>
    public int Generation = 1, Pupils, Errors, Remedies;
    /// <summary>听过的旧错仅供参考，不充作自己经历的反例。</summary>
    public string Warning;
    /// <summary>实练月份的下次问道、问题起点、再证和改修追踪。</summary>
    public float Next = 3, Since, Tested, Direct;
    /// <summary>听取异说以后是否亲自作过一次成功的复试。</summary>
    public bool Verified;
    /// <summary>上次同场可传授的门径数量。</summary>
    public int Choices;
    /// <summary>异说传到本人这一代的辈分，只有改为主修才作师承显示。</summary>
    public int AlternativeGeneration = 1;
    /// <summary>同地目睹原依托断绝，改道后只保留来处。</summary>
    public bool Lost;
    public string Former;
    /// <summary>旧路改修的尝试次数，失败也计入。</summary>
    public int Attempts;
}

/// <summary>现场人物用已付清的实修接触同道，实际传书交给知识系统，成篇和改道均用原人物状态。</summary>
internal static class SchoolPractice
{
    /// <summary>人物志和任务只读当前版。</summary>
    internal static SchoolRecord Read(ActorExtend person) =>
        person.TryGetComponent(out ActorCultibookState state) ? state.Notes?.Current?.School : null;

    /// <summary>未成篇者只从正在行功的同一路入门。求师者多等一些时日，无人肯教仍可自悟。</summary>
    internal static bool Begin(ActorExtend owner, CultivateMethodAsset method, float total, float credit)
    {
        if (total < 1 || !owner.HasElementRoot() || !owner.Base.asset.civ) return false;
        bool seek = owner.Base.hasTrait(ActorTraits.Seeker.id);
        if (method?.Course == null && !seek) return false;
        if ((int)total != (int)(total - credit) && Meet(owner, true, method, true)) return true;
        return total < 24 && seek;
    }

    /// <summary>只在第一次正式传下主篇时记辈分，不复制师父的经历、真气或反例。</summary>
    internal static void Inherit(ActorExtend pupil, ActorExtend mentor, CultibookAsset book)
    {
        if (mentor == null || book.GetCultivateMethod()?.Course == null ||
            !mentor.TryGetComponent(out ActorCultibookState teacher) ||
            teacher.Notes?.Find(book.id) is not { } source ||
            pupil.GetComponent<ActorCultibookState>().Notes?.Current is not { } study || study.School != null) return;
        var old = source.School ??= new SchoolRecord();
        old.Pupils++;
        study.School = new SchoolRecord
        {
            Teacher = mentor.Base.id,
            Mentor = mentor.Base.getName(),
            Generation = old.Generation + 1,
            Warning = old.Problem ?? old.Warning
        };
        ActorChronicle.Add(pupil.Base, "ReceiveLine", book.Name, rank: old.Generation + 1, person: mentor.Base);
        ActorChronicle.Add(mentor.Base, "PassLine", pupil.Base.getName(), rank: old.Generation + 1);
        var teaching = (book.GetCultivateMethod()?.Course as ArtCourse)?.Gesture.Teach;
        ResultArt.Show(teaching ?? PracticeArt.TeachWay, pupil.Base, mentor.Base);
    }

    /// <summary>优先听真正实践过、能解此人疑难的老师。亲授同门也看是否了解上一代留下的旧错。</summary>
    internal static int Rank(float mastery, float months, int passed, bool experienced, bool amended) =>
        (int)Math.Min(100, mastery) + (int)Math.Min(36, months) + Math.Min(8, passed) * 2 +
        (experienced ? 35 : 0) + (amended ? 90 : 0);

    /// <summary>课业与异说共享筛选。先验本地关系、知识、阅卷资格，再由授业入口复验。</summary>
    private static bool Meet(ActorExtend student, bool first, CultivateMethodAsset method, bool commit)
    {
        if (student.Base.isFighting() || !student.HasElementRoot()) return false;
        int choices = 0;
        var question = Read(student)?.Problem;
        var mentor = WayInsight.Near(student, other =>
        {
            if (other.Base.isFighting() || other.GetMainCultibook() is not { Pattern: not null } text ||
                text.GetCultivateMethod() is not { Course: not null } route || method != null && (method == route) != first ||
                !other.TryGetComponent(out ActorCultibookState state) || state.MainMastery < 12 ||
                state.Notes?.Current?.Months is not >= 5 || student.GetMaster(text) > 0 ||
                Read(other)?.Teacher == student.Base.id) return false;
            if (!Scholarship.Shareable(other, student, Scholarship.MethodPage(text, state.MainMastery))) return false;
            choices++;
            return true;
        }, other =>
        {
            var state = other.GetComponent<ActorCultibookState>();
            var study = state.Notes.Current;
            var line = study.School;
            return Rank(state.MainMastery, study.Months, line?.Pupils ?? 0,
                question != null && (line?.Problem == question || line?.Warning == question),
                state.MainCultibook.Correction != null && line?.Remedies > 0);
        });
        if (mentor == null || !commit) return mentor != null;
        var book = mentor.GetMainCultibook();
        var page = Scholarship.MethodPage(book, mentor.GetMainCultibookMastery());
        if (!Scholarship.Receive(student, page, mentor, Lesson.Guidance)) return false;
        var record = Read(student);
        if (record == null) return false;
        record.Choices = choices;
        if (first) return student.GetMainCultibook() == book;
        record.Peer = mentor.Base.id;
        record.Speaker = mentor.Base.getName();
        record.Alternative = book.id;
        record.AlternativeGeneration = (Read(mentor)?.Generation ?? 1) + 1;
        record.Tested = 0;
        record.Verified = false;
        WayInsight.CopyHints(student, mentor);
        ActorChronicle.Add(student.Base, "HearDissent", book.Name, person: mentor.Base);
        ResultArt.Show((book.GetCultivateMethod()?.Course as ArtCourse)?.Gesture.Teach ?? PracticeArt.TeachWay, student.Base, mentor.Base);
        return true;
    }

    /// <summary>旁听限一份正在验证的异说。已知的旁本不会重复产生授业收益。</summary>
    internal static bool Debate(ActorExtend person, bool commit)
    {
        if (Read(person) is not { Alternative: null } ||
            person.GetMainCultibook()?.GetCultivateMethod() is not { Course: not null } method) return false;
        return Meet(person, false, method, commit);
    }

    /// <summary>只接受失手当时的本人。不同问题分开计数，未解决的失依优先。</summary>
    internal static void Doubt(ActorExtend owner, string problem, bool lost = false)
    {
        if (!owner.TryGetComponent(out ActorCultibookState state) ||
            state.MainCultibook?.GetCultivateMethod()?.Course == null || state.Notes?.Current is not { } study) return;
        var record = study.School ??= new SchoolRecord();
        if (record.Lost) return;
        if (record.Problem != problem || lost)
        {
            record.Errors = 0;
            record.Tested = 0;
            record.Verified = false;
            record.Since = record.Direct;
            if (lost || problem == record.Warning) record.Next = record.Direct;
            record.Problem = problem;
            ActorChronicle.Add(owner.Base, lost ? "LostGround" : "DoubtLine", state.MainCultibook.Name);
        }
        record.Errors = Math.Min(255, record.Errors + 1);
        record.Lost |= lost;
    }

    /// <summary>必须在异说传到之后，亲历同一问题并成功解过一次。</summary>
    internal static void Confirm(ActorExtend owner, string problem)
    {
        if (Read(owner) is { Alternative: not null, Errors: >= 2 } record && record.Problem == problem)
            record.Verified = true;
    }

    /// <summary>同一反例重现后仍需异说、后续实证和改良资格。纯数值判定可分批执行。</summary>
    internal static bool Tested(int errors, float trials, float months, float insight, float mastery) =>
        errors >= 2 && trials >= 6 && months >= 36 && insight >= 24 && mastery >= 100;

    /// <summary>只在主修的有效回执后推进，托管、暂停和兼修不代替试法。</summary>
    internal static void Practised(ActorExtend owner, float credit)
    {
        var state = owner.GetComponent<ActorCultibookState>();
        if (state.Notes?.Current is not { } study) return;
        var record = study.School ??= new SchoolRecord();
        record.Direct += credit;
        if (record.Verified) record.Tested = Math.Min(100000, record.Tested + credit);
        if (record.Direct < record.Next || state.Notes.Chosen || owner.Base.isFighting()) return;
        record.Next = record.Direct + (record.Lost ? 3 : 6);
        if (record.Alternative == null && (record.Errors > 0 || owner.Base.hasTrait(ActorTraits.Seeker.id)))
            Debate(owner, true);
        if (record.Lost)
        {
            if (owner.Base.hasTrait(ActorTraits.Seeker.id)) Turn(owner, true);
        }
        else if (record.Errors >= 2 && record.Tested >= 6) Amend(owner, true);
    }

    /// <summary>只在现场看见自己的原件断绝时求变。异界、离册及过路人没有这段经历。</summary>
    internal static void LostAnchor(OpportunityWorld.Artwork piece)
    {
        if (piece.Stage != 3 || piece.Holder <= 0 || World.world.units.get(piece.Holder) is not { } actor ||
            !actor.TryGetExtend(out var person) || person.GetMainCultibook()?.CultivateMethodId != piece.Method ||
            !OpportunityWorld.Station(actor, out var space, out int tile) || space.Id != piece.Space ||
            (space.Center(tile) - space.Center(piece.Site)).sqrMagnitude > 25) return;
        Doubt(person, "Anchor", true);
    }

    /// <summary>普通择法和主动改道共用来路。真正换成本人听过的异说时，能追到当时讲授者。</summary>
    internal static void Switched(ManualNotes notes, CultibookAsset previous, CultibookAsset current)
    {
        if (previous == null || current?.GetCultivateMethod()?.Course == null ||
            notes?.Find(previous.id)?.School is not { } earlier || notes.Current is not { } study) return;
        var record = study.School ??= new SchoolRecord();
        record.Former = previous.Name;
        if (earlier.Alternative != current.id || record.Teacher > 0) return;
        record.Mentor = earlier.Speaker;
        record.Teacher = earlier.Peer;
        record.Generation = earlier.AlternativeGeneration;
    }

    /// <summary>只改练亲自学过的异说。原转修流程处理成败、旧篇、暂存真气与掌握损耗。</summary>
    internal static bool Turn(ActorExtend owner, bool commit)
    {
        if (Read(owner) is not { Lost: true, Alternative: not null } record ||
            !owner.TryGetComponent(out ActorCultibookState state) || record.Direct - record.Since < 3 ||
            state.Notes.Changed > 0 && GrowthOutlook.Today - state.Notes.Changed < 90 ||
            !OpportunityWorld.Station(owner.Base, out _, out _) || owner.Base.isFighting()) return false;
        var target = Libraries.Manager.CultibookLibrary.get(record.Alternative);
        if (target?.Pattern == null || target.GetCultivateMethod() is not { Course: not null } method ||
            method == state.MainCultibook.GetCultivateMethod() || owner.GetMaster(target) <= 0 ||
            method.CanCultivate?.Invoke(owner) == false || method.Course.Available(owner) <= 0) return false;
        if (!commit) return true;
        record.Attempts++;
        if (!owner.TrySwitchMainCultibook(target))
        {
            ActorChronicle.Add(owner.Base, "FailTurn", target.Name);
            ResultArt.Show(PracticeArt.Reread, owner.Base);
            return true;
        }
        record.Lost = false;
        ActorChronicle.Add(owner.Base, "TurnLine", target.Name);
        ResultArt.Show(PracticeArt.Renew, owner.Base);
        return true;
    }

    /// <summary>只增订短法。每道反例只从旁本借一个尚未拥有的作用，新篇仍须本法亲练才能开启。</summary>
    internal static bool Amend(ActorExtend owner, bool commit)
    {
        if (Read(owner) is not { Lost: false, Alternative: not null } record ||
            !owner.TryGetComponent(out ActorCultibookState state) || state.Notes.Current is not { } study ||
            state.MainCultibook is not { Primer: true, Clause: null, Correction: null, Pattern: not null } old ||
            old.Lines.Length >= 10 || old.SkillPool?.Count > 0 ||
            !Tested(record.Errors, record.Tested, study.Months, study.Insight, state.MainMastery) ||
            !PathSupport.CanRevise(owner) || !OpportunityWorld.Station(owner.Base, out _, out _) ||
            owner.Base.isFighting() || owner.GetCultisys<Xian>().wakan < 8) return false;
        var peer = Libraries.Manager.CultibookLibrary.get(record.Alternative);
        if (peer?.Pattern == null || owner.GetMaster(peer) <= 0) return false;
        // 只推演旁本公开首篇的行功方式，不能从未学过的深层照抄法术。
        var direction = peer.Pattern.Lines[0].Source;
        var action = direction switch
        {
            PracticeEvent.Respond => Discipline.Guard,
            PracticeEvent.Journey => Discipline.Reach,
            _ => Discipline.Insight
        };
        if ((old.Pattern.Channels & (1 << (int)action)) != 0)
            action = (old.Pattern.Channels & (1 << (int)Discipline.Gather)) == 0 ? Discipline.Gather : Discipline.Mend;
        if (!commit) return true;
        using var payment = WakanResourceService.BeginAbility(owner, 8);
        if (payment == null) return false;
        var text = Supplement(old, record.Problem, action);
        payment.Commit();
        study.Insight -= 12;
        owner.Master(text, 45);
        owner.SetMainCultibook(text);
        owner.AddMainCultibookMastery(45);
        // 增订也是一次更换主修。沿用择法观察期，不能刚因重学降了掌握，当天就被旧本的分数挤掉。
        state.Notes.Changed = GrowthOutlook.Today;
        var next = state.Notes.Open(text.id, 45);
        next.School = new SchoolRecord
        {
            Teacher = record.Teacher,
            Mentor = record.Mentor,
            Generation = record.Generation,
            Former = old.Name,
            Warning = record.Problem,
            Peer = record.Peer,
            Alternative = record.Alternative,
            Speaker = record.Speaker,
            Choices = record.Choices, AlternativeGeneration = record.AlternativeGeneration
        };
        HistoryFacts.Teaching(owner.Base, text.id, text.Name, old.id, old.Name);
        ActorChronicle.Add(owner.Base, "AmendLine", text.Name);
        ResultArt.Show(PracticeArt.SealWork, owner.Base);
        return true;
    }

    /// <summary>同一底本、问题和作用共用一份短篇，不复制技能实体，不改旧书。</summary>
    private static CultibookAsset Supplement(CultibookAsset old, string problem, Discipline action)
    {
        var id = $"{old.id}.{problem}.{(int)action}";
        var library = Libraries.Manager.CultibookLibrary;
        if (library.get(id) is { } copy) return copy;
        var lines = new byte[old.Lines.Length + 1];
        Array.Copy(old.Lines, lines, old.Lines.Length);
        lines[lines.Length - 1] = (byte)(((int)old.GetCultivateMethod().Course.SourceEvent << 4) | (int)action);
        var text = new CultibookAsset
        {
            id = id,
            Primer = true,
            Correction = problem,
            Lines = lines,
            CultivateMethodId = old.CultivateMethodId,
            Name = old.Name + "·" + ("Cultiway.Line." + problem).Localize(),
            Description = old.Description + " " + ("Cultiway.Line." + problem + ".Info").Localize(),
            ElementReq = old.ElementReq,
            ElementAffinityThreshold = old.ElementAffinityThreshold,
            MinLevel = old.MinLevel,
            MaxLevel = old.MaxLevel,
            Level = old.Level,
            Semantics = old.Semantics,
            FinalStats = old.FinalStats,
            ConflictConditions = old.ConflictConditions,
            SynergyConditions = old.SynergyConditions
        };
        return library.AddDynamic(text);
    }

    /// <summary>修订本最后一篇已练成才可耗用本人储备应对原来的问题。</summary>
    internal static int Remedy(ActorExtend person, string problem, int count)
    {
        if (count <= 0 || person.GetMainCultibook() is not { Correction: not null } text || text.Correction != problem ||
            !ManualTraining.TryFlow(person, out var notes, out var flow) || flow.Levels < text.Pattern.Lines.Length) return 0;
        int used = Math.Min(count, (int)(notes.Energy / 2));
        notes.Energy -= used * 2;
        (notes.Current.School ??= new SchoolRecord()).Remedies += used;
        return used;
    }
}
