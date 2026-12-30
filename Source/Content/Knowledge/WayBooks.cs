using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Knowledge;

/// <summary>只保存传下去的口诀、出处与作者当年的凭据。读者没有作者的两门修为。</summary>
internal sealed class WayText
{
    /// <summary>真正配合过的两路及各自题名。</summary>
    public string First, Second, Left, Right;

    /// <summary>本版著者、创始人和上一版的内容编号。</summary>
    public long Author, Founder;

    /// <summary>前一版的定稿编号，初创为空。</summary>
    public string Previous;

    /// <summary>卷首实际成败数，及独立版本的代数。</summary>
    public int Worked, Missed, Generation;

    /// <summary>定稿时两种用法，绘图不依赖作者仍在。</summary>
    public WayGift Lead, Aid;

    /// <summary>后人须真正以自己的两门本事复试，不能把印证次数写入读者。</summary>
    internal bool Valid() => Author > 0 && Founder > 0 && Generation is > 0 and <= 1000 &&
                             !string.IsNullOrEmpty(First) && !string.IsNullOrEmpty(Second) && First != Second &&
                             !string.IsNullOrEmpty(Left) && !string.IsNullOrEmpty(Right) &&
                             Worked is >= 3 and <= 100000 &&
                             Missed is >= 0 and <= 100000 && First.Length <= 256 && Second.Length <= 256 &&
                             (Generation > 1) == !string.IsNullOrEmpty(Previous) &&
                             (byte)Lead <= (byte)WayGift.Insight && (byte)Aid <= (byte)WayGift.Insight;
}

internal static partial class Scholarship
{
    /// <summary>刻书、当面授课、藏经阁和原版阅读共用的门类。</summary>
    private static Subject UnionTopic()
    {
        var topic = Design<WayText>(nameof(WayText), (art, t) => art.Braided(t.Lead, t.Aid), _ => null, _ => null,
            t => new PageFacts(Format("WayDetail", t.Left, t.Right, t.Generation, t.Worked, t.Missed)),
            (_, _) => false, validate: t => t.Valid(), experiment: false);
        topic.Icon = Method.Icon;
        topic.Score = (student, page, _) => Qualified(student, page) && !Knows(student, page) ? 180 : 0;
        topic.Study = (student, page) =>
        {
            if (!Valid(page) || !Qualified(student, page) || Knows(student, page)) return false;
            var text = JsonConvert.DeserializeObject<WayText>(page.Data);
            var ledger = Ways.Read(student);
            if (ledger != null && ledger.Tie(text.First, text.Second) == null)
            {
                int needed = (ledger.Find(text.First) == null ? 1 : 0) + (ledger.Find(text.Second) == null ? 1 : 0);
                if (ledger.Links.Count >= 24 || ledger.Studies.Count + needed > Ways.StudyLimit) return false;
            }

            if (!StudyNotes.Remember(student, page)) return false;
            Ways.Receive(student, text, page.Key);
            return true;
        };
        return topic;
    }

    /// <summary>只要求看得懂其中一条路。行功和出招仍需双方来历俱全。</summary>
    internal static bool Understand(ActorExtend student, Chapter page)
    {
        if (student == null || !Valid(page)) return false;
        var text = JsonConvert.DeserializeObject<WayText>(page.Data);
        return CanRead(text.First) || CanRead(text.Second);

        bool CanRead(string id) => ProgressionService.GetRegistered(id)?.IsOwnedBy(student) ??
                                   (Libraries.Manager.CultibookLibrary.get(id) is { } manual &&
                                    student.GetMaster(manual) > 0);
    }

    /// <summary>以真实前篇为父本登记一个版本。无法核对先本时不冒称续作。</summary>
    internal static bool ComposeWays(ActorExtend person, WayMatch pair, bool commit)
    {
        var bond = pair.Bond;
        if (bond == null || bond.Depth < 3 || bond.Written != null || person.Base.language == null ||
            person.Base.isFighting() ||
            !person.Base.isAlive() || !person.Base.isAdult() || !person.Base.isSapient() ||
            ModClass.I.SubWorldManager.IsAway(person.Base)) return false;
        Chapter older = bond.Guide == null ? null : StudyNotes.Read(person).FirstOrDefault(p => p.Key == bond.Guide);
        if (bond.Guide != null && (older == null || !Valid(older) || bond.Worked - bond.AtReading < 3)) return false;
        var first = pair.Lead;
        var second = pair.Aid;
        var resources = new[] { Ways.Reservoir(first.Path), pair.Second };
        if (!SkillCastPayment.CanPay(person, resources, SkillCastResourceRequirementMode.AllOf, 4)) return false;
        var parent = older != null ? JsonConvert.DeserializeObject<WayText>(older.Data) : null;
        var record = new WayText
        {
            First = first.Id, Second = second.Id, Left = first.Title, Right = second.Title, Lead = first.Gift,
            Aid = second.Gift,
            Author = person.Base.id, Founder = parent?.Founder ?? person.Base.id, Previous = older?.Key,
            Generation = (parent?.Generation ?? 0) + 1, Worked = bond.Worked, Missed = bond.Missed
        };
        if (!record.Valid()) return false;
        string title = Format(parent == null ? "WayTitle" : "WayRenewed", Ways.Name(first, second), record.Generation);
        var page = Document<WayText>(nameof(WayText), title, record, 1, null, null);
        if (!Valid(page) || KnowledgeRegistry.Find(page.Key) != null) return false;
        var basis = older;
        if (basis == null && (first.Volume ?? second.Volume ??
                (first.Path == Cultisyses.Xian || second.Path == Cultisyses.Xian ? person.GetMainCultibook() : null)) is
            { } manual)
            basis = MethodPage(manual, person.GetMaster(manual));
        if (basis == null)
            foreach (var skill in person.GetLearnedSkillsInOrder())
                if (Transferable(skill) && skill.GetComponent<SkillContainer>().SkillEntityAssetID == bond.LastUse)
                {
                    basis = SpellPage(skill);
                    break;
                }

        // 无师自悟的首本可据真实亲证而立。改订必须有上文核对过的前篇。
        if (basis == null && (record.Generation > 1 || string.IsNullOrEmpty(bond.LastUse))) return false;
        if (!commit) return true;
        using var payment = SkillCastPayment.TryBegin(person, resources, SkillCastResourceRequirementMode.AllOf, 4);
        if (payment == null) return false;
        if (basis == null)
        {
            if (!StudyNotes.Remember(person, page)) return false;
            ResearchService.Complete(person, page);
        }
        else ResearchService.Complete(person, page, basis);

        bond.Written = page.Key;
        bond.Generation = record.Generation;
        bond.Founder = record.Founder;
        payment.Commit();
        ResultArt.Show(WaySign.Text, person.Base);
        ActorChronicle.Add(person.Base, "WayWrite", title, rank: record.Generation);
        return true;
    }

    /// <summary>立派、继任或著成后，持有写经权限的人方可把亲笔原卷送入本门。书毁不会自行补回。</summary>
    internal static bool Lodge(ActorExtend author, WayBond bond)
    {
        if (bond.Written == null || author.sect is not { } sect || bond.Shelf == sect.id ||
            !SectScripturePolicy.CanContribute(author.Base, sect) || author.Base.language == null ||
            ModClass.I.SubWorldManager.IsAway(author.Base)) return false;
        var page = StudyNotes.Read(author).FirstOrDefault(x => x.Key == bond.Written);
        if (page == null) return false;
        var book = Write(author.Base, new[] { page });
        if (book == null) return false;
        if (!SectScriptureService.TryStoreContribution(sect, author.Base, book))
        {
            Discard(book);
            return false;
        }

        bond.Shelf = sect.id;
        return true;
    }
}