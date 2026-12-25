using System;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Language;
using Cultiway.Utils.Extension;
using static Cultiway.Content.Knowledge.Scholarship;
using static Cultiway.Core.Chronicles.WorldChronicle;

namespace Cultiway.Content.Knowledge;

/// <summary>序言只取交稿时的依据，读者只谈实际新学过的篇章。对谈在查阅时组织，不当成曾发生的会面。</summary>
internal static class BookVoices
{
    private const string Prefix = "Cultiway.Voice.";
    internal static string Term(string key, params object[] values) => string.Format(Words.Term(Prefix + key), values);
    private static string Key(long id) => "volume:" + id;
    private static string TopicKey(Chapter page) => "knowledge:" + page.Key;

    /// <summary>以文章主旨拟题。底本的同名注解与实质修订按目录区分。</summary>
    internal static string Title(Chapter[] pages, BookEdition edition)
    {
        var outline = new BookOutline(pages);
        string main = (outline.Main.Title ?? Topic(outline.Main).Name).Trim('《', '》');
        if (edition != null)
        {
            string title = NameParts.Stem(edition.Title.Trim('《', '》'), "·增订", "·笺注");
            return Term(Unchanged(pages, edition) ? "AnnotatedTitle" : "EditedTitle", title);
        }
        if (outline.Subjects.Length > 1)
        {
            var kinds = outline.Subjects.Select(p => Topic(p)?.Name).Distinct().ToArray();
            return kinds.Length == 1 ? Term("Collection", kinds[0]) :
                Term("Miscellany", JoinNames(kinds.Take(3)));
        }
        if (outline.Appendix.Length > 0) return Term("Guide", main);
        return main;
    }

    private static bool Unchanged(Chapter[] pages, BookEdition edition) =>
        edition.Original.SequenceEqual(pages.Select(p => p.Key));

    /// <summary>性格取自人物已有特质，同一套措辞用于著书、评点和问答。</summary>
    internal static string Manner(Actor actor) => actor.hasTrait("wise") ? "Careful" :
        actor.hasTrait("ambitious") ? "Bold" : actor.hasTrait("content") ? "Modest" :
        actor.hasTrait("honest") ? "Direct" : "Plain";

    private static string Office(Actor actor) => actor.GetSectDisplayRole()?.id;

    internal static string Role(string id) => !string.IsNullOrEmpty(id) ?
        ModClass.L.SectRoleLibrary.get(id)?.GetName() : null;

    internal static Imprint Sign(Actor actor, Chapter[] pages)
    {
        var imprint = new Imprint { Manner = Manner(actor), Role = Office(actor), Year = Stamp(actor).Year };
        if (actor.GetExtend().E.TryGetComponent(out Inquiry inquiry) && inquiry.Reason != Motive.None &&
            pages.Any(page => page.Key == inquiry.Result)) imprint.Motive = inquiry.Reason.ToString();
        return imprint;
    }

    /// <summary>只有书架正式收下才写入历史。记事失败不能撤销已经完成的交付。</summary>
    internal static void Published(Actor actor, Book book)
    {
        if (!CanWrite(actor)) return;
        var pages = Volume.Contents(book).ToArray();
        var edition = Volume.Printing(book);
        string kind = edition == null ? "Publish" : Unchanged(pages, edition) ? "Annotate" : "Revise";
        var parties = Context(actor);
        parties.Add(new Witness(Key(book.id), book.data.name, "work"));
        if (edition != null) parties.Add(new Witness(Key(edition.Parent), edition.Title, "original"));
        WorldChronicle.Book.Append(new Fact(Stamp(actor), kind, parties.ToArray(),
            value: pages.Length, major: true));
    }

    /// <summary>新学才记。复习已有知识不反复生成批语，也不重复统计流派。</summary>
    internal static void Learned(Actor actor, Book book, Chapter[] acquired)
    {
        if (!CanWrite(actor)) return;
        var parties = Context(actor);
        parties.Add(new Witness(Key(book.id), book.data.name, "work"));
        var main = new BookOutline(acquired).Main;
        parties.Add(new Witness(TopicKey(main), main.Title, "lesson"));
        WorldChronicle.Book.Append(new Fact(Stamp(actor), "LearnVolume", parties.ToArray(),
            subject: Office(actor), value: acquired.Length, reason: Manner(actor)));
    }

    /// <summary>按真实书号查阅近期史料，不把其他版本的读者算作本册读者。</summary>
    internal static Fact[] Notes(Book book) => WorldChronicle.Book.Read(Key(book.id), 32)
        .Where(f => f.Kind == "LearnVolume" && f.Role("work").Key == Key(book.id)).ToArray();

    /// <summary>作者自序。原话优先，缺少旧作者资料时不补写。</summary>
    internal static string Preface(string author, Chapter[] pages, Imprint imprint, BookEdition edition)
    {
        if (imprint == null || imprint.Preface != null) return imprint?.Preface;
        var outline = new BookOutline(pages);
        var speaker = new Speaker(new Referent(outline.Main.Key, author), imprint.Manner, imprint.Role);
        var plan = new ContentPlan();
        if (!string.IsNullOrEmpty(imprint.Motive))
            speaker.Tell(plan, Meaning.Event, "motive", "Motive." + imprint.Motive, 80);
        if (edition != null)
        {
            speaker.Tell(plan, Meaning.Change, "edition", Unchanged(pages, edition) ? "Annotate" : "Revise",
                100, edition.Title.Trim('《', '》'));
            string changes = BookIntroduction.Amendments(edition);
            if (!string.IsNullOrEmpty(changes))
                plan.Add(new Evidence(speaker.Who, Meaning.Change, "changes"), Phrase.Literal(changes), 95);
        }
        else if (outline.Subjects.Length > 1)
            speaker.Tell(plan, Meaning.Relation, "subjects", "Collect", 96,
                JoinNames(outline.Subjects.Select(p => Topic(p)?.Name).Distinct()));
        else speaker.Tell(plan, Meaning.Relation, "main", "Write", 100, outline.Main.Title);
        if (outline.Appendix.Length > 0)
            speaker.Tell(plan, Meaning.Relation, "appendix", "Accompany", 78,
                Words.Current.Count(outline.Appendix.Length), JoinNames(outline.Appendix.Select(p => p.Title)));
        speaker.Tell(plan, Meaning.Relation, "closing", "Closing", 90);
        return plan.Write(WritingStyle.Manual, Chinese ? 125 : 310).Text;
    }

    /// <summary>评价与心得取自同一份研读回执。只解读回执指明的篇目。</summary>
    internal static string Reflection(Fact record, Chapter[] pages, BookEdition edition, bool review)
    {
        var lesson = record.Role("lesson");
        var chapter = pages.FirstOrDefault(p => TopicKey(p) == lesson.Key);
        var speaker = new Speaker(new Referent(record.Lead.Key, record.Lead.Name), record.Reason, record.Subject);
        var plan = new ContentPlan();
        speaker.Tell(plan, Meaning.Event, record.Id.ToString(), review ? "Review" : "Read", 100,
            lesson.Name, Words.Current.Count(record.Value));
        if (chapter != null)
        {
            var facts = PageFacts.Of(chapter);
            var changes = BookIntroduction.Amendments(edition, Array.IndexOf(pages, chapter));
            if (!string.IsNullOrEmpty(changes))
                plan.Add(new Evidence(speaker.Who, Meaning.Change, chapter.Key), Phrase.Literal(changes), 96, 1);
            if (review)
            {
                var point = facts.Body.Focus(Meaning.Relation, Meaning.State, Meaning.Ability)
                    .Write(WritingStyle.Plain, Chinese ? 55 : 130);
                if (!string.IsNullOrEmpty(point.Text))
                    speaker.Tell(plan, Meaning.Relation, chapter.Key, "Consider", 93, point.Text);
                speaker.Tell(plan, Meaning.Relation, chapter.Key, "Advice", 88, lesson.Name);
            }
            else plan.Include(facts.Body.Focus(Meaning.Ability, Meaning.State, Meaning.Relation), 1);
        }
        return plan.Write(WritingStyle.Manual, Chinese ? 132 : 310).Text;
    }

    /// <summary>真实会面按读者和原篇同时检索。不把同题他人的交谈记在当前读者名下。</summary>
    internal static Fact LastMeeting(Actor reader, Chapter[] pages)
    {
        var identity = Person(reader.id);
        return WorldChronicle.Book.Read(identity, 96).FirstOrDefault(f => f.Kind == "Converse" &&
            (f.Lead.Key == identity || f.Role("peer").Key == identity) &&
            pages.Any(p => TopicKey(p) == f.Role("work").Key));
    }

    /// <summary>只向仍在同门的作者或有研读凭据的同门请教。后者只回答亲自学过的一篇。</summary>
    internal static LanguageResult Ask(Actor reader, Book book, Chapter[] pages, Fact[] notes, bool detail)
    {
        var sect = reader.GetExtend().sect;
        bool Available(Actor actor) => actor != null && actor != reader && !actor.isRekt() && actor.isAlive() &&
            sect != null && actor.TryReadExtend(out var owner) && owner.sect == sect;
        var respondent = World.world.units.get(book.data.author_id);
        var chapter = new BookOutline(pages).Main;
        if (!Available(respondent))
        {
            var witness = notes.FirstOrDefault(f => Available(World.world.units.get(Chronicle.PersonId(f.Lead))));
            if (witness == null) return null;
            respondent = World.world.units.get(Chronicle.PersonId(witness.Lead));
            chapter = pages.FirstOrDefault(p => TopicKey(p) == witness.Role("lesson").Key);
            if (chapter == null) return null;
        }
        Speaker Current(Actor actor) => new(new Referent(Person(actor.id), actor.getName()), Manner(actor), Office(actor));
        var pupil = Current(reader);
        var tutor = Current(respondent);
        string address = reader.GetExtend().GetMaster() == respondent ? Term("Teacher") :
            Role(tutor.Role) ?? Term("Peer");
        var dialogue = new Exchange();
        var facts = PageFacts.Of(chapter);
        bool precise = detail && !string.IsNullOrWhiteSpace(facts.Detail);
        dialogue.Speak(pupil, chapter.Key, pupil.Say(precise ? "AskDetails" : "Ask", address, chapter.Title));
        var answer = precise ? facts.Detail : facts.Body.Focus(Meaning.Ability, Meaning.State, Meaning.Relation)
            .Write(WritingStyle.Manual, Chinese ? 82 : 180).Text;
        dialogue.Speak(tutor, chapter.Key, tutor.Say(precise ? "Details" : "Answer", answer));
        return dialogue.Read();
    }
}
